using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

/// <summary>
/// 标记在 partial bridge 类上，触发 Roslyn 增量源生成器自动生成无反射 API 目录与 TryInvoke 分发器。
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class GenerateEgoLuaBindingsAttribute : Attribute;

/// <summary>
/// 标记在 bridge 方法上，将其导出到指定 Lua 标准库（Card / Effect / Group / Duel / Debug）。
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
public sealed class EgoLuaMethodAttribute(string library, string luaName) : Attribute
{
    public string Library { get; } = library;
    public string LuaName { get; } = luaName;
    public string Summary { get; set; } = string.Empty;
    public EgoLuaApiCompat Compat { get; set; } = EgoLuaApiCompat.All;
    public bool IsInstanceMethod { get; set; }
}

/// <summary>
/// 标记在内置 <see cref="IEgoCardScript"/> 实现类上，由 Roslyn 源生成器自动汇总注册表。
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class EgoBuiltInCardScriptAttribute(uint cardCode, string displayName) : Attribute
{
    public uint CardCode { get; } = cardCode;
    public string DisplayName { get; } = displayName;
}

/// <summary>
/// 标记在 EgoOcg 枚举上，由 Roslyn 源生成器在编译期自动导出 Lua / EraScript 全局常量与位掩码格式化器。
/// </summary>
[AttributeUsage(AttributeTargets.Enum, Inherited = false, AllowMultiple = false)]
public sealed class EgoLuaConstantGroupAttribute(string groupName, string prefix) : Attribute
{
    public string GroupName { get; } = groupName;
    public string Prefix { get; } = prefix;
    public EgoLuaApiCompat Compat { get; set; } = EgoLuaApiCompat.All;
    public bool UseUpperSnakeCase { get; set; } = true;
}

/// <summary>
/// 覆盖单个枚举成员导出的 Lua 常量名或兼容目标集合。
/// </summary>
[AttributeUsage(AttributeTargets.Field, Inherited = false, AllowMultiple = false)]
public sealed class EgoLuaConstantAttribute(string? luaName = null) : Attribute
{
    public string? LuaName { get; } = luaName;
    public EgoLuaApiCompat Compat { get; set; } = EgoLuaApiCompat.All;
}

/// <summary>
/// 忽略指定枚举成员，不将其导出到 Lua / EraScript 全局常量表。
/// </summary>
[AttributeUsage(AttributeTargets.Field, Inherited = false, AllowMultiple = false)]
public sealed class EgoLuaIgnoreAttribute : Attribute;

/// <summary>
/// 标记在 <c>partial class EgoLuaConstantCatalog</c> 上，为跨程序集外部枚举（如 <c>YGOProSharp.Abstractions.Ocg.Enums</c>）自动生成 Lua 常量表。
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = true)]
public sealed class EgoLuaExternalEnumAttribute(Type enumType, string groupName, string prefix) : Attribute
{
    public Type EnumType { get; } = enumType;
    public string GroupName { get; } = groupName;
    public string Prefix { get; } = prefix;
    public EgoLuaApiCompat Compat { get; set; } = EgoLuaApiCompat.All;
    public bool UseUpperSnakeCase { get; set; } = true;
}

/// <summary>
/// 为外部枚举的个别历史缩写成员提供自定义 Lua 常量名映射（例如 <c>MonsterZone -&gt; LOCATION_MZONE</c>）。
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = true)]
public sealed class EgoLuaExternalEnumAliasAttribute(Type enumType, string memberName, string luaName) : Attribute
{
    public Type EnumType { get; } = enumType;
    public string MemberName { get; } = memberName;
    public string LuaName { get; } = luaName;
    public EgoLuaApiCompat Compat { get; set; } = EgoLuaApiCompat.All;
}

public sealed record EgoLuaParamSpec(string Name, string LuaType, bool IsOptional);

public sealed record EgoLuaMethodSpec(
    string Library,
    string LuaName,
    string CSharpMethodName,
    string Summary,
    string ReturnLuaType,
    EgoLuaApiCompat Compat,
    bool IsInstanceMethod,
    IReadOnlyList<EgoLuaParamSpec> Parameters);

public sealed record EgoLuaConstantSpec(
    string GroupName,
    string LuaName,
    ulong Value,
    EgoLuaApiCompat Compat,
    bool IsFlagsEnum);
