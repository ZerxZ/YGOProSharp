using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace YGOProSharp.Generators;

/// <summary>
/// Roslyn 增量源代码生成器（面向 YGOProSharp.EgoOcg）：
/// 1) 扫描标注 [GenerateEgoLuaBindings] 的 partial class 与 [EgoLuaMethod]，
///    编译期自动生成无反射 API 目录与强类型 TryInvoke 分发器；
/// 2) 扫描标注 [EgoLuaConstantGroup] 的内部枚举与 [EgoLuaExternalEnum] 的外部枚举声明，
///    编译期自动生成零反射 EgoLuaConstantCatalog.All 常量表；
/// 3) 扫描标注 [EgoBuiltInCardScript] 的 IEgoCardScript 实现类，自动生成 EgoBuiltInCardScripts.RegisterAll()；
/// 4) 扫描标注 [EgoWireMessage] 的 readonly partial record struct，自动生成零分配 WriteBody / TryReadBody。
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class EgoOcgBindingGenerator : IIncrementalGenerator
{
    private const int AllLuaTargets = 0b1111; // EgoLuaApiCompat.All
    private const string BridgeAttrName = "YGOProSharp.EgoOcg.Scripting.GenerateEgoLuaBindingsAttribute";
    private const string MethodAttrName = "YGOProSharp.EgoOcg.Scripting.EgoLuaMethodAttribute";
    private const string BuiltInScriptAttrName = "YGOProSharp.EgoOcg.Scripting.EgoBuiltInCardScriptAttribute";
    private const string ConstantGroupAttrName = "YGOProSharp.EgoOcg.Scripting.EgoLuaConstantGroupAttribute";
    private const string ConstantAttrName = "YGOProSharp.EgoOcg.Scripting.EgoLuaConstantAttribute";
    private const string IgnoreAttrName = "YGOProSharp.EgoOcg.Scripting.EgoLuaIgnoreAttribute";
    private const string ExternalEnumAttrName = "YGOProSharp.EgoOcg.Scripting.EgoLuaExternalEnumAttribute";
    private const string ExternalEnumAliasAttrName = "YGOProSharp.EgoOcg.Scripting.EgoLuaExternalEnumAliasAttribute";
    private const string WireMessageAttrName = "YGOProSharp.EgoOcg.Protocol.EgoWireMessageAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // 1. Bridge 生成器
        IncrementalValuesProvider<BridgeModel?> bridges = context.SyntaxProvider.ForAttributeWithMetadataName(
            BridgeAttrName,
            predicate: static (node, _) => node is ClassDeclarationSyntax,
            transform: static (ctx, _) => ExtractBridgeModel(ctx))
            .Where(static m => m is not null);

        context.RegisterSourceOutput(bridges, static (spc, model) =>
        {
            if (model is null)
                return;
            spc.AddSource($"{model.ClassName}.GeneratedLuaBindings.g.cs", SourceText.From(EmitBridgeBindings(model), Encoding.UTF8));
        });

        // 2. 内部枚举常量 + 外部枚举常量合并生成 EgoLuaConstantCatalog.g.cs
        IncrementalValuesProvider<ImmutableArray<LuaConstantModel>> internalEnumConstants =
            context.SyntaxProvider.ForAttributeWithMetadataName(
                ConstantGroupAttrName,
                predicate: static (node, _) => node is EnumDeclarationSyntax,
                transform: static (ctx, _) => ExtractInternalEnumConstants(ctx));

        IncrementalValuesProvider<ExternalCatalogModel?> externalCatalogs =
            context.SyntaxProvider.ForAttributeWithMetadataName(
                ExternalEnumAttrName,
                predicate: static (node, _) => node is ClassDeclarationSyntax,
                transform: static (ctx, _) => ExtractExternalCatalog(ctx))
                .Where(static m => m is not null);

        IncrementalValueProvider<(ImmutableArray<ImmutableArray<LuaConstantModel>> Internal, ImmutableArray<ExternalCatalogModel?> External)> combinedConstants =
            internalEnumConstants.Collect().Combine(externalCatalogs.Collect());

        context.RegisterSourceOutput(combinedConstants, static (spc, pair) =>
        {
            ExternalCatalogModel? catalogTarget = pair.External.FirstOrDefault(static x => x is not null);
            List<LuaConstantModel> all = [];

            if (catalogTarget is not null)
                all.AddRange(catalogTarget.Constants);

            foreach (ImmutableArray<LuaConstantModel> batch in pair.Internal)
            {
                if (!batch.IsDefaultOrEmpty)
                    all.AddRange(batch);
            }

            if (all.Count == 0)
                return;

            string ns = catalogTarget?.Namespace ?? "YGOProSharp.EgoOcg.Scripting";
            string className = catalogTarget?.ClassName ?? "EgoLuaConstantCatalog";
            spc.AddSource($"{className}.GeneratedConstants.g.cs", SourceText.From(EmitConstantCatalog(ns, className, all), Encoding.UTF8));
        });

        // 3. 内置 C# 卡脚自动注册表
        IncrementalValuesProvider<BuiltInCardScriptModel?> builtIns = context.SyntaxProvider.ForAttributeWithMetadataName(
            BuiltInScriptAttrName,
            predicate: static (node, _) => node is ClassDeclarationSyntax,
            transform: static (ctx, _) => ExtractBuiltInScript(ctx))
            .Where(static m => m is not null);

        context.RegisterSourceOutput(builtIns.Collect(), static (spc, items) =>
        {
            ImmutableArray<BuiltInCardScriptModel> valid = items
                .Where(static x => x is not null)
                .Select(static x => x!)
                .OrderBy(static x => x.CardCode)
                .ToImmutableArray();

            if (valid.IsDefaultOrEmpty)
                return;

            spc.AddSource("EgoBuiltInCardScripts.g.cs", SourceText.From(EmitBuiltInRegistry(valid), Encoding.UTF8));
        });

        // 4. 声明式线协议消息 [EgoWireMessage] 零分配编解码生成器
        IncrementalValuesProvider<WireMessageModel?> wireMessages = context.SyntaxProvider.ForAttributeWithMetadataName(
            WireMessageAttrName,
            predicate: static (node, _) => node is RecordDeclarationSyntax or StructDeclarationSyntax,
            transform: static (ctx, _) => ExtractWireMessage(ctx))
            .Where(static m => m is not null);

        context.RegisterSourceOutput(wireMessages.Collect(), static (spc, items) =>
        {
            ImmutableArray<WireMessageModel> valid = items
                .Where(static x => x is not null)
                .Select(static x => x!)
                .OrderBy(static x => x.TypeName, StringComparer.Ordinal)
                .ToImmutableArray();

            if (valid.IsDefaultOrEmpty)
                return;

            spc.AddSource("EgoWireMessages.GeneratedCodecs.g.cs", SourceText.From(EmitWireMessageCodecs(valid), Encoding.UTF8));
        });
    }

    private static WireMessageModel? ExtractWireMessage(GeneratorAttributeSyntaxContext ctx)
    {
        if (ctx.TargetSymbol is not INamedTypeSymbol structSymbol || !structSymbol.IsValueType)
            return null;

        AttributeData? attr = ctx.Attributes.FirstOrDefault();
        if (attr is null || attr.ConstructorArguments.Length < 1 || attr.ConstructorArguments[0].Value is null)
            return null;

        int gameMessageValue = Convert.ToInt32(attr.ConstructorArguments[0].Value, CultureInfo.InvariantCulture);

        // 选取参数最多的公共实例构造函数（即主构造函数）
        IMethodSymbol? primaryCtor = structSymbol.InstanceConstructors
            .Where(static c => c.DeclaredAccessibility == Accessibility.Public && !c.IsImplicitlyDeclared)
            .OrderByDescending(static c => c.Parameters.Length)
            .FirstOrDefault();

        ImmutableArray<WireFieldModel>.Builder fields = ImmutableArray.CreateBuilder<WireFieldModel>();
        if (primaryCtor is not null)
        {
            foreach (IParameterSymbol p in primaryCtor.Parameters)
            {
                ITypeSymbol fieldType = p.Type;
                bool isEnum = fieldType.TypeKind == TypeKind.Enum;
                SpecialType wireSpecial = isEnum && fieldType is INamedTypeSymbol en && en.EnumUnderlyingType is not null
                    ? en.EnumUnderlyingType.SpecialType
                    : fieldType.SpecialType;

                string wireKind = wireSpecial switch
                {
                    SpecialType.System_Byte => "byte",
                    SpecialType.System_Boolean => "bool",
                    SpecialType.System_UInt16 => "ushort",
                    SpecialType.System_Int32 => "int",
                    SpecialType.System_UInt32 => "uint",
                    _ => string.Empty
                };

                if (string.IsNullOrEmpty(wireKind))
                    return null;

                fields.Add(new WireFieldModel(
                    p.Name,
                    fieldType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                    wireKind,
                    isEnum));
            }
        }

        string ns = structSymbol.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : structSymbol.ContainingNamespace.ToDisplayString();

        return new WireMessageModel(ns, structSymbol.Name, gameMessageValue, fields.ToImmutable());
    }

    private static string EmitWireMessageCodecs(ImmutableArray<WireMessageModel> messages)
    {
        StringBuilder sb = new(16384);
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using System.Buffers;");
        sb.AppendLine("using YGOProSharp.Abstractions.Ocg.Enums;");
        sb.AppendLine("using YGOProSharp.EgoOcg.Core;");
        sb.AppendLine();

        foreach (IGrouping<string, WireMessageModel> group in messages.GroupBy(static m => m.Namespace))
        {
            if (!string.IsNullOrEmpty(group.Key))
            {
                sb.Append("namespace ").AppendLine(group.Key);
                sb.AppendLine("{");
            }

            foreach (WireMessageModel msg in group)
            {
                sb.Append("    public readonly partial record struct ").Append(msg.TypeName).AppendLine(" : IEgoWireMessage");
                sb.AppendLine("    {");
                sb.Append("        public GameMessage MessageType => (GameMessage)").Append(msg.GameMessageValue).AppendLine(";");
                sb.AppendLine();
                sb.AppendLine("        public void WriteBody(EgoBinaryWriter writer)");
                sb.AppendLine("        {");
                foreach (WireFieldModel f in msg.Fields)
                {
                    string expr = f.IsEnum ? $"({f.WireKind}){f.Name}" : f.Name;
                    string writeCall = f.WireKind switch
                    {
                        "byte" => $"writer.WriteByte({expr});",
                        "bool" => $"writer.WriteBool({expr});",
                        "ushort" => $"writer.WriteUInt16({expr});",
                        "int" => $"writer.WriteInt32({expr});",
                        "uint" => $"writer.WriteUInt32({expr});",
                        _ => string.Empty
                    };
                    sb.Append("            ").AppendLine(writeCall);
                }
                sb.AppendLine("        }");
                sb.AppendLine();
                sb.Append("        public static bool TryReadBody(ref SequenceReader<byte> reader, out ").Append(msg.TypeName).AppendLine(" message)");
                sb.AppendLine("        {");
                sb.AppendLine("            message = default;");
                for (int i = 0; i < msg.Fields.Length; i++)
                {
                    WireFieldModel f = msg.Fields[i];
                    string localVar = $"f{i}";
                    switch (f.WireKind)
                    {
                        case "byte":
                            sb.Append("            if (!reader.TryRead(out byte ").Append(localVar).AppendLine(")) return false;");
                            break;
                        case "bool":
                            sb.Append("            if (!reader.TryRead(out byte ").Append(localVar).AppendLine("_raw)) return false;");
                            sb.Append("            bool ").Append(localVar).Append(" = ").Append(localVar).AppendLine("_raw != 0;");
                            break;
                        case "ushort":
                            sb.Append("            if (!reader.TryReadLittleEndian(out short ").Append(localVar).AppendLine("_raw)) return false;");
                            sb.Append("            ushort ").Append(localVar).Append(" = unchecked((ushort)").Append(localVar).AppendLine("_raw);");
                            break;
                        case "int":
                            sb.Append("            if (!reader.TryReadLittleEndian(out int ").Append(localVar).AppendLine(")) return false;");
                            break;
                        case "uint":
                            sb.Append("            if (!reader.TryReadLittleEndian(out int ").Append(localVar).AppendLine("_raw)) return false;");
                            sb.Append("            uint ").Append(localVar).Append(" = unchecked((uint)").Append(localVar).AppendLine("_raw);");
                            break;
                    }
                }

                sb.Append("            message = new ").Append(msg.TypeName).Append('(');
                for (int i = 0; i < msg.Fields.Length; i++)
                {
                    if (i > 0) sb.Append(", ");
                    WireFieldModel f = msg.Fields[i];
                    if (f.IsEnum)
                        sb.Append('(').Append(f.CSharpType).Append(")f").Append(i);
                    else
                        sb.Append('f').Append(i);
                }
                sb.AppendLine(");");
                sb.AppendLine("            return true;");
                sb.AppendLine("        }");
                sb.AppendLine("    }");
                sb.AppendLine();
            }

            if (!string.IsNullOrEmpty(group.Key))
                sb.AppendLine("}");
        }

        return sb.ToString();
    }

    private static BridgeModel? ExtractBridgeModel(GeneratorAttributeSyntaxContext ctx)
    {
        if (ctx.TargetSymbol is not INamedTypeSymbol classSymbol)
            return null;

        ImmutableArray<LuaMethodModel>.Builder methods = ImmutableArray.CreateBuilder<LuaMethodModel>();
        foreach (ISymbol member in classSymbol.GetMembers())
        {
            if (member is not IMethodSymbol method || method.MethodKind != MethodKind.Ordinary)
                continue;

            AttributeData? attr = method.GetAttributes()
                .FirstOrDefault(static a => a.AttributeClass?.ToDisplayString() == MethodAttrName);
            if (attr is null || attr.ConstructorArguments.Length < 2)
                continue;

            string library = attr.ConstructorArguments[0].Value as string ?? string.Empty;
            string luaName = attr.ConstructorArguments[1].Value as string ?? method.Name;
            if (string.IsNullOrWhiteSpace(library) || string.IsNullOrWhiteSpace(luaName))
                continue;

            string summary = string.Empty;
            int compatFlags = AllLuaTargets;
            bool isInstanceMethod = library is "Card" or "Effect" or "Group";

            foreach (KeyValuePair<string, TypedConstant> named in attr.NamedArguments)
            {
                switch (named.Key)
                {
                    case "Summary":
                        summary = named.Value.Value as string ?? string.Empty;
                        break;
                    case "Compat":
                        if (named.Value.Value is int i)
                            compatFlags = i;
                        break;
                    case "IsInstanceMethod":
                        if (named.Value.Value is bool b)
                            isInstanceMethod = b;
                        break;
                }
            }

            ImmutableArray<LuaParamModel>.Builder parameters = ImmutableArray.CreateBuilder<LuaParamModel>();
            foreach (IParameterSymbol param in method.Parameters)
            {
                string csharpType = param.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                string luaType = MapToLuaType(param.Type);
                bool hasDefault = param.HasExplicitDefaultValue;
                string defaultExpr = hasDefault ? FormatDefaultLiteral(param) : string.Empty;
                bool isEnum = param.Type.TypeKind == TypeKind.Enum;
                string enumUnderlying = isEnum && param.Type is INamedTypeSymbol enumNamed && enumNamed.EnumUnderlyingType is not null
                    ? enumNamed.EnumUnderlyingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                    : string.Empty;

                parameters.Add(new LuaParamModel(
                    param.Name,
                    csharpType,
                    luaType,
                    hasDefault,
                    defaultExpr,
                    isEnum,
                    enumUnderlying,
                    param.Type.NullableAnnotation == NullableAnnotation.Annotated));
            }

            bool returnsVoid = method.ReturnsVoid;
            string returnLuaType = returnsVoid ? "nil" : MapToLuaType(method.ReturnType);
            methods.Add(new LuaMethodModel(
                library,
                luaName,
                method.Name,
                summary,
                compatFlags,
                isInstanceMethod,
                returnsVoid,
                returnLuaType,
                parameters.ToImmutable()));
        }

        string ns = classSymbol.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : classSymbol.ContainingNamespace.ToDisplayString();

        return new BridgeModel(ns, classSymbol.Name, methods.ToImmutable());
    }

    private static ImmutableArray<LuaConstantModel> ExtractInternalEnumConstants(GeneratorAttributeSyntaxContext ctx)
    {
        if (ctx.TargetSymbol is not INamedTypeSymbol enumSymbol || enumSymbol.TypeKind != TypeKind.Enum)
            return ImmutableArray<LuaConstantModel>.Empty;

        AttributeData? groupAttr = ctx.Attributes.FirstOrDefault();
        if (groupAttr is null || groupAttr.ConstructorArguments.Length < 2)
            return ImmutableArray<LuaConstantModel>.Empty;

        string groupName = groupAttr.ConstructorArguments[0].Value as string ?? enumSymbol.Name;
        string prefix = groupAttr.ConstructorArguments[1].Value as string ?? string.Empty;
        int defaultCompat = AllLuaTargets;
        bool useUpperSnake = true;

        foreach (KeyValuePair<string, TypedConstant> named in groupAttr.NamedArguments)
        {
            if (named.Key == "Compat" && named.Value.Value is int ci)
                defaultCompat = ci;
            else if (named.Key == "UseUpperSnakeCase" && named.Value.Value is bool b)
                useUpperSnake = b;
        }

        bool isFlags = HasFlagsAttribute(enumSymbol);
        ImmutableArray<LuaConstantModel>.Builder list = ImmutableArray.CreateBuilder<LuaConstantModel>();

        foreach (ISymbol member in enumSymbol.GetMembers())
        {
            if (member is not IFieldSymbol field || !field.HasConstantValue || field.ConstantValue is null)
                continue;

            if (field.GetAttributes().Any(static a => a.AttributeClass?.ToDisplayString() == IgnoreAttrName))
                continue;

            int compat = defaultCompat;
            string? explicitName = null;

            AttributeData? fieldAttr = field.GetAttributes()
                .FirstOrDefault(static a => a.AttributeClass?.ToDisplayString() == ConstantAttrName);
            if (fieldAttr is not null)
            {
                if (fieldAttr.ConstructorArguments.Length >= 1 && fieldAttr.ConstructorArguments[0].Value is string s && !string.IsNullOrWhiteSpace(s))
                    explicitName = s;
                foreach (KeyValuePair<string, TypedConstant> named in fieldAttr.NamedArguments)
                {
                    if (named.Key == "Compat" && named.Value.Value is int fci)
                        compat = fci;
                }
            }

            string luaName = explicitName ?? (prefix + (useUpperSnake ? ToUpperSnakeCase(field.Name) : field.Name.ToUpperInvariant()));
            ulong value = ToUInt64(field.ConstantValue);
            list.Add(new LuaConstantModel(groupName, luaName, value, compat, isFlags));
        }

        return list.ToImmutable();
    }

    private static ExternalCatalogModel? ExtractExternalCatalog(GeneratorAttributeSyntaxContext ctx)
    {
        if (ctx.TargetSymbol is not INamedTypeSymbol classSymbol)
            return null;

        Dictionary<(string EnumFullName, string MemberName), (string LuaName, int Compat)> aliases = new();
        foreach (AttributeData attr in classSymbol.GetAttributes())
        {
            if (attr.AttributeClass?.ToDisplayString() != ExternalEnumAliasAttrName)
                continue;
            if (attr.ConstructorArguments.Length < 3)
                continue;
            if (attr.ConstructorArguments[0].Value is not INamedTypeSymbol enumSym)
                continue;
            string memberName = attr.ConstructorArguments[1].Value as string ?? string.Empty;
            string luaName = attr.ConstructorArguments[2].Value as string ?? string.Empty;
            if (string.IsNullOrWhiteSpace(memberName) || string.IsNullOrWhiteSpace(luaName))
                continue;

            int compat = -1;
            foreach (KeyValuePair<string, TypedConstant> named in attr.NamedArguments)
            {
                if (named.Key == "Compat" && named.Value.Value is int ci)
                    compat = ci;
            }
            aliases[(enumSym.ToDisplayString(), memberName)] = (luaName, compat);
        }

        ImmutableArray<LuaConstantModel>.Builder list = ImmutableArray.CreateBuilder<LuaConstantModel>();
        foreach (AttributeData attr in classSymbol.GetAttributes())
        {
            if (attr.AttributeClass?.ToDisplayString() != ExternalEnumAttrName)
                continue;
            if (attr.ConstructorArguments.Length < 3)
                continue;
            if (attr.ConstructorArguments[0].Value is not INamedTypeSymbol enumSym || enumSym.TypeKind != TypeKind.Enum)
                continue;

            string groupName = attr.ConstructorArguments[1].Value as string ?? enumSym.Name;
            string prefix = attr.ConstructorArguments[2].Value as string ?? string.Empty;
            int defaultCompat = AllLuaTargets;
            bool useUpperSnake = true;
            foreach (KeyValuePair<string, TypedConstant> named in attr.NamedArguments)
            {
                if (named.Key == "Compat" && named.Value.Value is int ci)
                    defaultCompat = ci;
                else if (named.Key == "UseUpperSnakeCase" && named.Value.Value is bool b)
                    useUpperSnake = b;
            }

            bool isFlags = HasFlagsAttribute(enumSym) || groupName is "Location" or "Position" or "Type" or "Attribute";
            string enumFullName = enumSym.ToDisplayString();

            foreach (ISymbol member in enumSym.GetMembers())
            {
                if (member is not IFieldSymbol field || !field.HasConstantValue || field.ConstantValue is null)
                    continue;

                ulong value = ToUInt64(field.ConstantValue);
                string luaName;
                int compat = defaultCompat;
                if (aliases.TryGetValue((enumFullName, field.Name), out (string LuaName, int Compat) alias))
                {
                    luaName = alias.LuaName;
                    if (alias.Compat >= 0)
                        compat = alias.Compat;
                }
                else
                {
                    luaName = prefix + (useUpperSnake ? ToUpperSnakeCase(field.Name) : field.Name.ToUpperInvariant());
                }

                list.Add(new LuaConstantModel(groupName, luaName, value, compat, isFlags));
            }
        }

        string ns = classSymbol.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : classSymbol.ContainingNamespace.ToDisplayString();

        return new ExternalCatalogModel(ns, classSymbol.Name, list.ToImmutable());
    }

    private static BuiltInCardScriptModel? ExtractBuiltInScript(GeneratorAttributeSyntaxContext ctx)
    {
        if (ctx.TargetSymbol is not INamedTypeSymbol classSymbol)
            return null;

        AttributeData? attr = ctx.Attributes.FirstOrDefault();
        if (attr is null || attr.ConstructorArguments.Length < 1)
            return null;

        uint cardCode = attr.ConstructorArguments[0].Value switch
        {
            uint u => u,
            int i => (uint)i,
            _ => 0U
        };
        if (cardCode == 0)
            return null;

        string displayName = attr.ConstructorArguments.Length >= 2 && attr.ConstructorArguments[1].Value is string s
            ? s
            : classSymbol.Name;

        return new BuiltInCardScriptModel(
            cardCode,
            displayName,
            classSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
    }

    private static string EmitBridgeBindings(BridgeModel model)
    {
        StringBuilder sb = new(16384);
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using YGOProSharp.EgoOcg.Core;");
        sb.AppendLine();
        if (!string.IsNullOrEmpty(model.Namespace))
        {
            sb.Append("namespace ").AppendLine(model.Namespace);
            sb.AppendLine("{");
        }

        sb.Append("    public sealed partial class ").AppendLine(model.ClassName);
        sb.AppendLine("    {");

        sb.AppendLine("        public static IReadOnlyList<EgoLuaMethodSpec> GeneratedMethods { get; } =");
        sb.AppendLine("        [");
        foreach (LuaMethodModel m in model.Methods.OrderBy(static x => x.Library, StringComparer.Ordinal).ThenBy(static x => x.LuaName, StringComparer.Ordinal))
        {
            sb.Append("            new EgoLuaMethodSpec(")
              .Append(Quote(m.Library)).Append(", ")
              .Append(Quote(m.LuaName)).Append(", ")
              .Append(Quote(m.CSharpName)).Append(", ")
              .Append(Quote(m.Summary)).Append(", ")
              .Append(Quote(m.ReturnLuaType)).Append(", ")
              .Append("(EgoLuaApiCompat)").Append(m.CompatFlags).Append(", ")
              .Append(m.IsInstanceMethod ? "true" : "false").Append(", ");

            if (m.Parameters.IsEmpty)
            {
                sb.Append("Array.Empty<EgoLuaParamSpec>()");
            }
            else
            {
                sb.Append("[");
                for (int i = 0; i < m.Parameters.Length; i++)
                {
                    LuaParamModel p = m.Parameters[i];
                    if (i > 0) sb.Append(", ");
                    sb.Append("new EgoLuaParamSpec(")
                      .Append(Quote(p.Name)).Append(", ")
                      .Append(Quote(p.LuaType)).Append(", ")
                      .Append(p.HasDefault ? "true" : "false")
                      .Append(")");
                }
                sb.Append("]");
            }

            sb.AppendLine("),");
        }
        sb.AppendLine("        ];");
        sb.AppendLine();

        sb.AppendLine("        public bool TryInvoke(string library, string methodName, ReadOnlySpan<object?> args, out object? result)");
        sb.AppendLine("        {");
        sb.AppendLine("            result = null;");
        sb.AppendLine("            switch (library)");
        sb.AppendLine("            {");

        foreach (IGrouping<string, LuaMethodModel> group in model.Methods.GroupBy(static m => m.Library).OrderBy(static g => g.Key, StringComparer.Ordinal))
        {
            sb.Append("                case ").Append(Quote(group.Key)).AppendLine(":");
            sb.AppendLine("                    switch (methodName)");
            sb.AppendLine("                    {");
            foreach (LuaMethodModel m in group.OrderBy(static x => x.LuaName, StringComparer.Ordinal))
            {
                sb.Append("                        case ").Append(Quote(m.LuaName)).AppendLine(":");
                sb.AppendLine("                        {");
                for (int i = 0; i < m.Parameters.Length; i++)
                    EmitArgConversion(sb, m.Parameters[i], i);

                sb.Append("                            ");
                if (!m.ReturnsVoid)
                    sb.Append("result = ");
                sb.Append(m.CSharpName).Append("(");
                for (int i = 0; i < m.Parameters.Length; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append("arg").Append(i);
                }
                sb.AppendLine(");");
                sb.AppendLine("                            return true;");
                sb.AppendLine("                        }");
            }
            sb.AppendLine("                        default: return false;");
            sb.AppendLine("                    }");
        }

        sb.AppendLine("                default: return false;");
        sb.AppendLine("            }");
        sb.AppendLine("        }");
        sb.AppendLine("    }");

        if (!string.IsNullOrEmpty(model.Namespace))
            sb.AppendLine("}");

        return sb.ToString();
    }

    private static string EmitConstantCatalog(string ns, string className, IReadOnlyList<LuaConstantModel> constants)
    {
        StringBuilder sb = new(16384);
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using YGOProSharp.EgoOcg.Core;");
        sb.AppendLine();
        if (!string.IsNullOrEmpty(ns))
        {
            sb.Append("namespace ").AppendLine(ns);
            sb.AppendLine("{");
        }

        sb.Append("    public static partial class ").AppendLine(className);
        sb.AppendLine("    {");
        sb.AppendLine("        public static IReadOnlyList<EgoLuaConstantSpec> All { get; } =");
        sb.AppendLine("        [");

        HashSet<string> emittedNames = new(StringComparer.Ordinal);
        foreach (LuaConstantModel c in constants)
        {
            if (!emittedNames.Add(c.LuaName))
                continue;
            sb.Append("            new EgoLuaConstantSpec(")
              .Append(Quote(c.GroupName)).Append(", ")
              .Append(Quote(c.LuaName)).Append(", ")
              .Append("0x").Append(c.Value.ToString("X", CultureInfo.InvariantCulture)).Append("UL, ")
              .Append("(EgoLuaApiCompat)").Append(c.CompatFlags).Append(", ")
              .Append(c.IsFlagsEnum ? "true" : "false")
              .AppendLine("),");
        }

        sb.AppendLine("        ];");
        sb.AppendLine("    }");
        if (!string.IsNullOrEmpty(ns))
            sb.AppendLine("}");
        return sb.ToString();
    }

    private static void EmitArgConversion(StringBuilder sb, LuaParamModel p, int index)
    {
        string argName = "arg" + index;
        string fallback = p.HasDefault ? p.DefaultExpr : $"default({p.CSharpType})!";
        sb.Append("                            ")
          .Append(p.CSharpType).Append(' ').Append(argName).Append(" = args.Length > ").Append(index);
        // 数字和枚举的可选参数允许显式 nil 占位。布尔仍按 Lua 真值规则处理，引用类型保留 null。
        if (p.HasDefault && (p.IsEnum || p.LuaType is "integer" or "number"))
            sb.Append(" && args[").Append(index).Append("] is not null");
        sb.Append(" ? ");

        if (p.IsEnum)
            sb.Append('(').Append(p.CSharpType).Append(")ConvertArg<").Append(p.EnumUnderlying).Append(">(args[").Append(index).Append("])");
        else
            sb.Append("ConvertArg<").Append(p.CSharpType).Append(">(args[").Append(index).Append("])");

        sb.Append(" : ").Append(fallback).AppendLine(";");
    }

    private static string EmitBuiltInRegistry(ImmutableArray<BuiltInCardScriptModel> scripts)
    {
        StringBuilder sb = new(2048);
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("namespace YGOProSharp.EgoOcg.Scripting");
        sb.AppendLine("{");
        sb.AppendLine("    /// <summary>");
        sb.AppendLine("    /// 由 Roslyn 源生成器自动汇总的内置 C# 卡脚注册入口。");
        sb.AppendLine("    /// </summary>");
        sb.AppendLine("    public static class EgoBuiltInCardScripts");
        sb.AppendLine("    {");
        sb.Append("        public static int Count => ").Append(scripts.Length).AppendLine(";");
        sb.AppendLine();
        sb.AppendLine("        public static EgoScriptRegistry RegisterAll(EgoScriptRegistry registry)");
        sb.AppendLine("        {");
        foreach (BuiltInCardScriptModel item in scripts)
        {
            sb.Append("            // ").AppendLine(item.DisplayName);
            sb.Append("            registry.RegisterScript(").Append(item.CardCode).Append("U, new ").Append(item.FullTypeName).AppendLine("());");
        }
        sb.AppendLine("            return registry;");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static bool HasFlagsAttribute(INamedTypeSymbol enumSymbol) =>
        enumSymbol.GetAttributes().Any(static a => a.AttributeClass?.ToDisplayString() == "System.FlagsAttribute");

    private static ulong ToUInt64(object constantValue) => constantValue switch
    {
        byte b => b,
        sbyte sb => unchecked((ulong)sb),
        short s => unchecked((ulong)s),
        ushort us => us,
        int i => unchecked((ulong)i),
        uint ui => ui,
        long l => unchecked((ulong)l),
        ulong ul => ul,
        _ => Convert.ToUInt64(constantValue, CultureInfo.InvariantCulture)
    };

    private static string ToUpperSnakeCase(string identifier)
    {
        if (string.IsNullOrEmpty(identifier))
            return string.Empty;

        StringBuilder sb = new(identifier.Length + 4);
        for (int i = 0; i < identifier.Length; i++)
        {
            char ch = identifier[i];
            if (i > 0 && char.IsUpper(ch))
            {
                char prev = identifier[i - 1];
                bool prevLowerOrDigit = char.IsLower(prev) || char.IsDigit(prev);
                bool nextLower = i + 1 < identifier.Length && char.IsLower(identifier[i + 1]);
                if (prevLowerOrDigit || (char.IsUpper(prev) && nextLower))
                    sb.Append('_');
            }
            sb.Append(char.ToUpperInvariant(ch));
        }
        return sb.ToString();
    }

    private static string MapToLuaType(ITypeSymbol type)
    {
        string name = type.Name;
        if (name == "EgoCard") return "Card";
        if (name == "EgoEffect") return "Effect";
        if (name == "EgoGroup") return "Group";
        if (type.TypeKind == TypeKind.Enum) return "integer";
        return type.SpecialType switch
        {
            SpecialType.System_Boolean => "boolean",
            SpecialType.System_String => "string",
            SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_Int16 or SpecialType.System_UInt16
                or SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64 => "integer",
            SpecialType.System_Single or SpecialType.System_Double => "number",
            SpecialType.System_Void => "nil",
            _ => "any"
        };
    }

    private static string FormatDefaultLiteral(IParameterSymbol param)
    {
        object? val = param.ExplicitDefaultValue;
        if (val is null) return "default!";
        if (val is bool b) return b ? "true" : "false";
        if (val is string s) return Quote(s);
        if (param.Type.TypeKind == TypeKind.Enum)
            return $"({param.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}){Convert.ToInt64(val, CultureInfo.InvariantCulture)}";
        if (val is ulong ul) return ul.ToString(CultureInfo.InvariantCulture) + "UL";
        if (val is uint ui) return ui.ToString(CultureInfo.InvariantCulture) + "U";
        return Convert.ToString(val, CultureInfo.InvariantCulture) ?? "default!";
    }

    private static string Quote(string value) => SymbolDisplay.FormatLiteral(value ?? string.Empty, quote: true);

    private sealed class BridgeModel(string ns, string className, ImmutableArray<LuaMethodModel> methods)
    {
        public string Namespace { get; } = ns;
        public string ClassName { get; } = className;
        public ImmutableArray<LuaMethodModel> Methods { get; } = methods;
    }

    private sealed class ExternalCatalogModel(string ns, string className, ImmutableArray<LuaConstantModel> constants)
    {
        public string Namespace { get; } = ns;
        public string ClassName { get; } = className;
        public ImmutableArray<LuaConstantModel> Constants { get; } = constants;
    }

    private sealed class LuaConstantModel(string groupName, string luaName, ulong value, int compatFlags, bool isFlagsEnum)
    {
        public string GroupName { get; } = groupName;
        public string LuaName { get; } = luaName;
        public ulong Value { get; } = value;
        public int CompatFlags { get; } = compatFlags;
        public bool IsFlagsEnum { get; } = isFlagsEnum;
    }

    private sealed class LuaMethodModel(
        string library,
        string luaName,
        string csharpName,
        string summary,
        int compatFlags,
        bool isInstanceMethod,
        bool returnsVoid,
        string returnLuaType,
        ImmutableArray<LuaParamModel> parameters)
    {
        public string Library { get; } = library;
        public string LuaName { get; } = luaName;
        public string CSharpName { get; } = csharpName;
        public string Summary { get; } = summary;
        public int CompatFlags { get; } = compatFlags;
        public bool IsInstanceMethod { get; } = isInstanceMethod;
        public bool ReturnsVoid { get; } = returnsVoid;
        public string ReturnLuaType { get; } = returnLuaType;
        public ImmutableArray<LuaParamModel> Parameters { get; } = parameters;
    }

    private sealed class LuaParamModel(
        string name,
        string csharpType,
        string luaType,
        bool hasDefault,
        string defaultExpr,
        bool isEnum,
        string enumUnderlying,
        bool isNullable)
    {
        public string Name { get; } = name;
        public string CSharpType { get; } = csharpType;
        public string LuaType { get; } = luaType;
        public bool HasDefault { get; } = hasDefault;
        public string DefaultExpr { get; } = defaultExpr;
        public bool IsEnum { get; } = isEnum;
        public string EnumUnderlying { get; } = enumUnderlying;
        public bool IsNullable { get; } = isNullable;
    }

    private sealed class BuiltInCardScriptModel(uint cardCode, string displayName, string fullTypeName)
    {
        public uint CardCode { get; } = cardCode;
        public string DisplayName { get; } = displayName;
        public string FullTypeName { get; } = fullTypeName;
    }

    private sealed class WireMessageModel(string ns, string typeName, int gameMessageValue, ImmutableArray<WireFieldModel> fields)
    {
        public string Namespace { get; } = ns;
        public string TypeName { get; } = typeName;
        public int GameMessageValue { get; } = gameMessageValue;
        public ImmutableArray<WireFieldModel> Fields { get; } = fields;
    }

    private sealed class WireFieldModel(string name, string csharpType, string wireKind, bool isEnum)
    {
        public string Name { get; } = name;
        public string CSharpType { get; } = csharpType;
        public string WireKind { get; } = wireKind;
        public bool IsEnum { get; } = isEnum;
    }
}
