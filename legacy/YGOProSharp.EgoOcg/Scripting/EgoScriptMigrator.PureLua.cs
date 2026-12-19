using YGOProSharp.EgoOcg.Core;
#if EGOCG_HAS_ERASCRIPT
using System.Text.RegularExpressions;
using EraScript;
using EraScript.Ast;
using EraScript.CodeGen;
#endif

namespace YGOProSharp.EgoOcg.Scripting;

public static partial class EgoScriptMigrator
{
    /// <summary>只做静态编译。导出过程中不运行用户脚本，不嵌入宿主函数或兼容层。</summary>
    public static EgoMigrationReport ExportPureLua(
        string eraSource, EgoLuaApiTarget target, EgoMigrationOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eraSource);
        options ??= new();
        uint code = options.TargetCardCode ?? options.CardKey?.ComputeSyntheticWireCode() ?? 99000001U;
        List<string> warnings = [];
        if (options.TargetCardCode is null && options.CardKey?.TryGetLegacyCode(out _) != true)
            warnings.Add($"未提供数字卡密，使用 {code}。请核对卡库和文件名。");

        EgoMigrationReport Fail(string message) => new(false, "", code, warnings, [], [message]);
        if (code == 0)
            return Fail("卡密必须大于 0。");
#if EGOCG_HAS_ERASCRIPT
        string file = $"c{code}.ers";
        EraCompiler compiler = new(EraScriptEgoRuntime.BuildEgoCatalog(target));
        compiler.DiagnosticOptions.EnableLuaCompatHints = false;
        var emit = EraEmitOptions.ForTarget(target == EgoLuaApiTarget.YgoCompat ? LuaTarget.Lua53 : LuaTarget.Lua54)
            with { EmitLua54ConstAttributes = false };
        var result = compiler.Compile(eraSource, file, emitOptions: emit);
        string[] diagnostics = result.Diagnostics.Select(d => $"{file}:{d.Span.Line} [{d.Code}] {d.Message}").ToArray();
        if (!result.Success || result.Ast is null || result.TypeInfo is null)
            return new(false, "", code, warnings, [], diagnostics);

        try
        {
            string lua = result.Ast.Declarations.Any(d => d is FunctionDecl { Name: "initial_effect" })
                ? EmitNativeCard(result, emit, code, target)
                : EmitDeclarativeCard(result.Ast, code, target, options.CardName);

            return new(true, lua, code, warnings, [], diagnostics);
        }
        catch (InvalidDataException ex)
        {
            return Fail($"{file} {ex.Message}");
        }
#else
        return Fail("未启用 EraScript 编译器，无法导出纯 OCG Lua。");
#endif
    }

#if EGOCG_HAS_ERASCRIPT
    private static string EmitNativeCard(EraCompileResult result, EraEmitOptions options, uint code, EgoLuaApiTarget target)
    {
        EraScriptFile file = result.Ast!;
        foreach (var call in result.TypeInfo!.ExprTypes.Keys.OfType<CallExpr>())
        {
            if (call.Callee is MemberExpr { Target: IdentExpr { Name: "Duel" }, MemberName: "LoadScript" } &&
                (call.Arguments.FirstOrDefault()?.Value is not StringLiteralExpr path ||
                 !path.Value.EndsWith(".lua", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"第 {call.Span.Line} 行 Duel.LoadScript 必须指定 .lua 文件。");
        }
        // 去掉模块导出标记再发射，保留局部函数与闭包，避免 return { initial_effect = ... }。
        List<EraDecl> declarations = [];
        foreach (var decl in file.Declarations)
        {
            declarations.Add(decl switch
            {
                FunctionDecl { Attributes.Count: 0 } fn when fn.Name != "setup" => fn with { IsExport = false },
                TopLevelStmtDecl { Statement: VarDeclStmt or ExprStmt } stmt => stmt with { IsExport = false },
                _ => throw new InvalidDataException($"第 {decl.Span.Line} 行不能与原生 initial_effect 混用。")
            });
        }
        string lua = EraScriptEgoRuntime.EmitOcgLua(result, options, file with { Declarations = declarations });
        bool ygo = target == EgoLuaApiTarget.YgoCompat;
        string table = ygo ? $"c{code}" : "s";
        // 用户脚本也可能声明局部 s（例如从 EDO Lua 逆向迁移的脚本）。
        if (declarations.Any(d => d is TopLevelStmtDecl { Statement: VarDeclStmt v } && v.Name == table))
            table = "ocg_script";
        string header = ygo
            ? (table == "ocg_script" ? $"local ocg_script=c{code}\n" : "")
            : $"local {table},id=GetID()\n";
        const string entry = "local function initial_effect(";
        int offset = lua.StartsWith(entry, StringComparison.Ordinal) ? 0 : lua.IndexOf("\n" + entry, StringComparison.Ordinal) + 1;
        if (offset == 0 && !lua.StartsWith(entry, StringComparison.Ordinal))
            throw new InvalidDataException("未生成有效的 initial_effect 入口。");
        lua = lua[..offset] + $"function {table}.initial_effect(" + lua[(offset + entry.Length)..];

        // 仅检查发射器生成的 Lua 标识符，避免误改字符串中的函数名。
        lua = LuaTokens().Replace(lua, match =>
        {
            string name = match.Value;
            if (name is "__era_str") return "tostring";
            if (name is "__era_panic") return "error";
            if (name.StartsWith("__era_", StringComparison.Ordinal) ||
                (EgoCardDsl.Commands.Contains(name) && lua.AsSpan(match.Index + match.Length).StartsWith("(")))
                throw new InvalidDataException($"纯 OCG Lua 无法使用宿主方法 {name}，请改用原生 Lua / OCG API。");
            return name;
        });
        return header + lua;
    }

    [GeneratedRegex(""" "(?:\\.|[^"\\])*" | '(?:\\.|[^'\\])*' | [a-zA-Z_]\w* """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex LuaTokens();

    private static string EmitDeclarativeCard(EraScriptFile file, uint code, EgoLuaApiTarget target, string? name)
    {
        EgoCardDsl dsl = new(code);
        bool hasFunctions = file.Declarations.Any(d => d is FunctionDecl);
        if (hasFunctions)
            dsl.Apply("card", name ?? $"Card {code}");
        foreach (var decl in file.Declarations)
        {
            try
            {
                switch (decl)
                {
                    case TopLevelStmtDecl { Statement: ExprStmt { Expression: CallExpr { Callee: IdentExpr command } call } }
                        when !hasFunctions && !call.IsOptional && call.Arguments.All(a => a.Name is null):
                        dsl.Apply(command.Name, call.Arguments.Select(a => Literal(a.Value)).ToArray());
                        break;
                    case FunctionDecl { Name: "setup", Attributes.Count: 0, Parameters: [var card] } setup:
                        foreach (var stmt in setup.Body.Statements)
                            LowerSetup(dsl, card.Name, stmt);
                        break;
                    case FunctionDecl { Attributes: [var hook], Parameters: [var ctx] } handler:
                        dsl.Apply("effect", hook.Name);
                        foreach (var argument in hook.Arguments)
                            ApplyOption(dsl, argument.Name, argument.Value);
                        LowerActions(dsl, ctx.Name, handler.Body.Statements);
                        dsl.Apply("effect_end");
                        break;
                    default:
                        throw new InvalidDataException("请使用卡片 DSL、效果钩子、setup 或原生 initial_effect。");
                }
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidDataException($"第 {decl.Span.Line} 行声明无法导出。{ex.Message}", ex);
            }
        }
        if (hasFunctions)
            dsl.Apply("card_end");
        var blueprint = dsl.Finish() ?? throw new InvalidDataException("没有找到卡片定义。");
        return EgoCardLuaGenerator.GenerateLua(blueprint, target);
    }

    private static void LowerSetup(EgoCardDsl dsl, string card, EraStmt stmt)
    {
        if (stmt is not ExprStmt { Expression: CallExpr { Callee: MemberExpr { Target: IdentExpr receiver } method } call }
            || receiver.Name != card || !method.MemberName.StartsWith("on_", StringComparison.Ordinal)
            || call.Arguments.Count != (method.MemberName == "on_trigger" ? 2 : 1)
            || call.Arguments[^1].Value is not ObjectLiteralExpr spec)
            throw new InvalidDataException($"第 {stmt.Span.Line} 行需要静态 card.on_* 声明。");
        dsl.Apply("effect", method.MemberName[3..]);
        if (call.Arguments.Count == 2)
            dsl.Apply("set_event", Literal(call.Arguments[0].Value));
        foreach (var entry in spec.Entries)
        {
            if (entry is { Key: "when", Value: ArrowFnExpr { Parameters: [var parameter],
                ExpressionBody: BinaryExpr { Operator: ">=", Left: MemberExpr { MemberName: "lp",
                    Target: MemberExpr { MemberName: "self", Target: IdentExpr actor } }, Right: IntLiteralExpr minimum } } }
                && actor.Name == parameter.Name)
                dsl.Apply("set_min_lp", minimum.Value);
            else if (entry is { Key: "resolve", Value: ArrowFnExpr { Parameters: [var ctx] } fn })
                LowerActions(dsl, ctx.Name, fn.BlockBody?.Statements ?? [new ExprStmt(fn.ExpressionBody!, fn.Span)]);
            else
                ApplyOption(dsl, entry.Key, entry.Value);
        }
        dsl.Apply("effect_end");
    }

    private static void ApplyOption(EgoCardDsl dsl, string? option, EraExpr value)
    {
        string command = option switch
        {
            "once" or "once_per_turn" => "set_once",
            "desc" => "set_description",
            "range" or "event" or "forced" or "count_limit" or "cost_lp" => "set_" + option,
            _ => throw new InvalidDataException($"无法静态转换效果选项 '{option}'。")
        };
        dsl.Apply(command, Literal(value));
    }

    private static void LowerActions(EgoCardDsl dsl, string context, IReadOnlyList<EraStmt> statements)
    {
        foreach (var stmt in statements)
        {
            if (stmt is ExprStmt { Expression: CallExpr
                {
                    Callee: MemberExpr { Target: IdentExpr actor, MemberName: "boost_atk" or "boost_def", IsOptional: false } boost,
                    Arguments: [{ Value: MemberExpr { Target: IdentExpr owner, MemberName: "card" } }, { Value: IntLiteralExpr delta }],
                    IsOptional: false
                } } && actor.Name == context && owner.Name == context)
            {
                dsl.Apply("add_component", boost.MemberName, delta.Value);
                continue;
            }
            if (stmt is not ExprStmt { Expression: CallExpr
                {
                    Callee: MemberExpr { Target: MemberExpr { Target: IdentExpr receiver, IsOptional: false } player, IsOptional: false } action,
                    Arguments: [{ Value: var amount }], IsOptional: false
                } } || receiver.Name != context)
                throw new InvalidDataException($"第 {stmt.Span.Line} 行包含无法静态转换的操作，请改用原生 initial_effect。");
            dsl.Apply("add_component", action.MemberName, Literal(amount), player.MemberName);
        }
    }

    private static object Literal(EraExpr expr) => expr switch
    {
        IntLiteralExpr n => n.Value,
        StringLiteralExpr s => s.Value,
        BoolLiteralExpr b => b.Value,
        UnaryExpr { Operator: "-", Operand: IntLiteralExpr n } => -n.Value,
        IdentExpr id when EgoComponentArgs.TryConstant(id.Name, out var value) => value,
        ObjectLiteralExpr obj => ComponentFields(obj),
        _ => throw new InvalidDataException($"第 {expr.Span.Line} 行的组件参数必须是字面量、OCG 常量或静态配置。")
    };

    private static Dictionary<string, object?> ComponentFields(ObjectLiteralExpr obj)
    {
        var fields = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var entry in obj.Entries)
        {
            if (entry.IsSpread || entry.Key is null || entry.Value is ObjectLiteralExpr ||
                !fields.TryAdd(entry.Key, Literal(entry.Value)))
                throw new InvalidDataException($"第 {entry.Span.Line} 行包含无效或重复的组件字段。");
        }
        return fields;
    }
#endif
}
