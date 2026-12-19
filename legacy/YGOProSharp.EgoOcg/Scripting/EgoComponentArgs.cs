using System.Collections.Frozen;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

/// <summary>Lua 表和 EraScript 静态对象共用一份校验。每个字段必须由对应的模板读取。</summary>
internal sealed class EgoComponentArgs
{
    private static readonly FrozenDictionary<string, ulong> Constants = EgoLuaConstantCatalog.All
        .GroupBy(c => c.LuaName, StringComparer.Ordinal)
        .ToFrozenDictionary(g => g.Key, g => g.First().Value, StringComparer.Ordinal);

    private readonly Dictionary<string, object?> _fields;

    public EgoComponentArgs(object?[] args)
    {
        if (args.Length == 2 && args[1] is Dictionary<string, object?> options)
            _fields = new(options, StringComparer.Ordinal);
        else
        {
            _fields = new(StringComparer.Ordinal);
            if (args.Length > 1)
                _fields.Add("amount", args[1]);
            if (args.Length > 2)
                _fields.Add("player", args[2]);
        }
    }

    public static bool TryConstant(string name, out long value)
    {
        bool ok = Constants.TryGetValue(name, out ulong raw);
        value = unchecked((long)raw);
        return ok;
    }

    public static long Integer(object? raw, string key, long min = 1, long max = int.MaxValue)
    {
        long value = raw switch
        {
            int n => n,
            uint n => n,
            long n => n,
            double n when double.IsFinite(n) && n == Math.Truncate(n) && n >= min && n <= max => (long)n,
            _ => throw new InvalidDataException($"组件字段 {key} 需要整数。")
        };
        return value >= min && value <= max
            ? value : throw new InvalidDataException($"组件字段 {key} 超出范围 [{min}, {max}]。");
    }

    public bool Has(string key) => _fields.ContainsKey(key);
    public void RequireTarget()
    {
        if (Has("target") && !Flag("target"))
            throw new InvalidDataException("add_target 不能同时声明 target=false。");
        _fields["target"] = true;
    }
    public object? Take(string key) => _fields.Remove(key, out var value) ? value : null;

    public string Text(string key, string? fallback = null) =>
        (Take(key) ?? fallback) is string s && !string.IsNullOrWhiteSpace(s)
            ? s : throw new InvalidDataException($"组件字段 {key} 需要非空字符串。");

    public bool Flag(string key, bool fallback = false) =>
        (Take(key) ?? fallback) is bool value ? value : throw new InvalidDataException($"组件字段 {key} 需要布尔值。");

    public int Amount(int? fallback = null, int min = 1, int max = int.MaxValue) =>
        (int)Integer(Take(Has("count") ? "count" : "amount") ?? fallback, "amount", min, max);

    public ushort Counter() => (ushort)Integer(Take("counter"), "counter", 1, ushort.MaxValue);

    public EgoTargetPlayer Player(EgoTargetPlayer fallback = EgoTargetPlayer.Self, bool allowBoth = true) =>
        Text("player", fallback.ToString().ToLowerInvariant()) switch
        {
            "self" => EgoTargetPlayer.Self,
            "opponent" => EgoTargetPlayer.Opponent,
            "both" when allowBoth => EgoTargetPlayer.Both,
            _ => throw new InvalidDataException("组件不支持该 player。")
        };

    public string PlayerExpr() => Player(allowBoth: false) == EgoTargetPlayer.Self ? "tp" : "1-tp";

    public static ulong Constant(object? raw, string prefix)
    {
        if (raw is string name)
        {
            string key = name.ToUpperInvariant();
            if (!key.StartsWith(prefix, StringComparison.Ordinal))
                key = prefix + key;
            if (Constants.TryGetValue(key, out ulong value))
                return value;
        }
        else if (raw is not null)
        {
            ulong value = (ulong)Integer(raw, prefix, 1, long.MaxValue);
            // 经典、EDO 的 ATTRIBUTE_ALL 不含 KCG 的第八种属性。还原符号后由目标环境给值。
            if (prefix == "ATTRIBUTE_" && value == 0x7f)
                return (ulong)EgoKcgAttribute.All;
            if (Constants.Any(kv => kv.Value == value && kv.Key.StartsWith(prefix, StringComparison.Ordinal)))
                return value;
        }
        throw new InvalidDataException($"未知的 {prefix} 常量 '{raw}'。");
    }

    // 导出时保留标准 OCG 名称。始终由目录反查，输入文本不会拼入 Lua。
    public string Symbol(string field, string prefix)
    {
        ulong value = Constant(Take(field), prefix);
        return EgoLuaConstantCatalog.All.First(c => c.Value == value && c.LuaName.StartsWith(prefix, StringComparison.Ordinal)).LuaName;
    }

    public static CardLocation Zone(object? value)
    {
        value = value is string name ? name.ToLowerInvariant() switch
        {
            "monster" => "mzone", "spell" => "szone", "gy" => "grave",
            "banished" => "removed", "field" => "onfield", _ => name
        } : value;
        CardLocation zone = (CardLocation)Constant(value, "LOCATION_");
        // DECKBOT 等是目的位置标记，并非可查询区域，不能让格式化器退回到场上。
        return Enum.IsDefined(zone) ? zone : throw new InvalidDataException($"不支持的卡片区域 '{value}'。");
    }

    public CardLocation Location(CardLocation fallback) => Has("zone") ? Zone(Take("zone")) : fallback;

    public void Finish(string component)
    {
        if (_fields.Count > 0)
            throw new InvalidDataException($"组件 {component} 不支持字段 {string.Join(", ", _fields.Keys)}。");
    }
}
