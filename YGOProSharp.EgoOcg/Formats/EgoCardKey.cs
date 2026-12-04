using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace YGOProSharp.EgoOcg.Formats;

/// <summary>
/// 新一代无包袱卡片标识键（命名空间字符串，如 <c>ego:flame_burst</c>），
/// 同时支持无损映射旧版数字卡密（<c>legacy:55144522</c>）。
/// </summary>
[JsonConverter(typeof(EgoCardKeyJsonConverter))]
public readonly record struct EgoCardKey : IComparable<EgoCardKey>, ISpanParsable<EgoCardKey>
{
    public const string LegacyPrefix = "legacy:";

    public string Value { get; }

    public bool IsEmpty => string.IsNullOrEmpty(Value);

    public EgoCardKey(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = Normalize(value);
    }

    public static EgoCardKey FromLegacyCode(uint code) => new($"{LegacyPrefix}{code}");

    public bool TryGetLegacyCode(out uint code)
    {
        if (!string.IsNullOrEmpty(Value) &&
            Value.StartsWith(LegacyPrefix, StringComparison.Ordinal) &&
            uint.TryParse(Value.AsSpan(LegacyPrefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out code))
        {
            return true;
        }

        code = 0;
        return false;
    }

    /// <summary>
    /// 为无历史数字卡密的新一代卡片生成稳定确定性的私有区代号（<c>0x70000000..0x7FFFFFFF</c>），
    /// 供旧 YGOPro/EDOPro 客户端线协议透传而不污染新核心模型。
    /// </summary>
    public uint ComputeSyntheticWireCode()
    {
        if (TryGetLegacyCode(out uint legacy))
            return legacy;

        // 确定性 FNV-1a 32-bit 哈希，映射到私有高位段避免与官方 8 位卡密冲突
        uint hash = 2166136261U;
        string s = Value ?? string.Empty;
        for (int i = 0; i < s.Length; i++)
        {
            hash ^= s[i];
            hash *= 16777619U;
        }
        return 0x70000000U | (hash & 0x0FFFFFFFU);
    }

    public int CompareTo(EgoCardKey other) => StringComparer.Ordinal.Compare(Value ?? string.Empty, other.Value ?? string.Empty);

    public override string ToString() => Value ?? string.Empty;

    public static implicit operator EgoCardKey(string value) => new(value);

    public static EgoCardKey Parse(string s, IFormatProvider? provider = null) => new(s);

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out EgoCardKey result)
    {
        if (string.IsNullOrWhiteSpace(s))
        {
            result = default;
            return false;
        }
        result = new EgoCardKey(s);
        return true;
    }

    public static EgoCardKey Parse(ReadOnlySpan<char> s, IFormatProvider? provider = null) => new(s.ToString());

    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out EgoCardKey result) =>
        TryParse(s.IsWhiteSpace() ? null : s.ToString(), provider, out result);

    private static string Normalize(string raw)
    {
        string trimmed = raw.Trim();
        if (uint.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint numericCode))
            return $"{LegacyPrefix}{numericCode}";
        return trimmed.ToLowerInvariant();
    }
}

public sealed class EgoCardKeyJsonConverter : JsonConverter<EgoCardKey>
{
    public override EgoCardKey Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetUInt32(out uint numeric))
            return EgoCardKey.FromLegacyCode(numeric);
        string? raw = reader.GetString();
        return string.IsNullOrWhiteSpace(raw) ? default : new EgoCardKey(raw);
    }

    public override void Write(Utf8JsonWriter writer, EgoCardKey value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Value ?? string.Empty);
}
