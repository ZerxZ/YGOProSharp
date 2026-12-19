using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using YGOProSharp.Core.Cards;

namespace YGOProSharp.Core;

/// <summary>
/// 现代卡组分享码编解码器（支持 <c>ydke://</c> URL 与 Omega Base64+DEFLATE 格式，参考 EDOPro 设计规范 clean-room 实现）。
/// </summary>
public static class DeckCodecs
{
    public const string YdkePrefix = "ydke://";
    private const int MaxSectionCards = 256;
    private const int MaxOmegaMainAndExtra = 75;
    private const int MaxOmegaSide = 15;
    private const int MaxOmegaDecompressedBytes = 2 + (MaxOmegaMainAndExtra + MaxOmegaSide) * sizeof(uint);

    /// <summary>将卡组编码为标准 <c>ydke://main!extra!side!</c> 字符串。</summary>
    public static string EncodeYdke(YdkDeckData deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return EncodeYdke(deck.Main, deck.Extra, deck.Side);
    }

    public static string EncodeYdke(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return EncodeYdke(deck.Main, deck.Extra, deck.Side);
    }

    public static string EncodeYdke(IList<int> main, IList<int> extra, IList<int> side)
    {
        ArgumentNullException.ThrowIfNull(main);
        ArgumentNullException.ThrowIfNull(extra);
        ArgumentNullException.ThrowIfNull(side);
        return EncodeYdke((IReadOnlyList<int>)[.. main], (IReadOnlyList<int>)[.. extra], (IReadOnlyList<int>)[.. side]);
    }

    public static string EncodeYdke(IReadOnlyList<int> main, IReadOnlyList<int> extra, IReadOnlyList<int> side)
    {
        ArgumentNullException.ThrowIfNull(main);
        ArgumentNullException.ThrowIfNull(extra);
        ArgumentNullException.ThrowIfNull(side);

        return string.Concat(
            YdkePrefix,
            EncodeInt32SectionBase64(main),
            "!",
            EncodeInt32SectionBase64(extra),
            "!",
            EncodeInt32SectionBase64(side),
            "!");
    }

    public static YdkDeckData DecodeYdke(string ydkeUrl, string name = "")
    {
        if (!TryDecodeYdke(ydkeUrl, out YdkDeckData? deck, out string? error, name) || deck is null)
            throw new FormatException(error ?? "Invalid ydke:// URL.");
        return deck;
    }

    public static bool TryDecodeYdke(string? ydkeUrl, out YdkDeckData? deck, out string? error, string name = "")
    {
        deck = null;
        error = null;

        if (string.IsNullOrWhiteSpace(ydkeUrl))
        {
            error = "ydke:// URL is empty.";
            return false;
        }

        string trimmed = ydkeUrl.Trim();
        if (!trimmed.StartsWith(YdkePrefix, StringComparison.OrdinalIgnoreCase))
        {
            error = "Missing ydke:// prefix.";
            return false;
        }

        string body = trimmed[YdkePrefix.Length..];
        string[] parts = body.Split('!');
        if (parts.Length < 3 || parts.Length > 4 || (parts.Length == 4 && parts[3].Length > 0))
        {
            error = "ydke:// URL must contain exactly three '!'-delimited sections (main!extra!side!).";
            return false;
        }

        if (!TryDecodeInt32SectionBase64(parts[0], "main", out List<int>? main, out error) ||
            !TryDecodeInt32SectionBase64(parts[1], "extra", out List<int>? extra, out error) ||
            !TryDecodeInt32SectionBase64(parts[2], "side", out List<int>? side, out error))
        {
            return false;
        }

        deck = new YdkDeckData(name.Trim(), main!, extra!, side!, []);
        return true;
    }

    /// <summary>
    /// 将卡组编码为 Omega 紧凑分享码（URL-safe Base64 + raw DEFLATE：<c>[u8 main+extra][u8 side][u32_le codes...]</c>）。
    /// </summary>
    public static string EncodeOmega(YdkDeckData deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        int mainAndExtra = deck.Main.Count + deck.Extra.Count;
        if (mainAndExtra > MaxOmegaMainAndExtra)
            throw new ArgumentOutOfRangeException(nameof(deck), $"Omega format supports at most {MaxOmegaMainAndExtra} main+extra cards.");
        if (deck.Side.Count > MaxOmegaSide)
            throw new ArgumentOutOfRangeException(nameof(deck), $"Omega format supports at most {MaxOmegaSide} side cards.");

        byte[] raw = new byte[2 + (mainAndExtra + deck.Side.Count) * sizeof(uint)];
        raw[0] = (byte)mainAndExtra;
        raw[1] = (byte)deck.Side.Count;

        int offset = 2;
        WriteCardCodes(raw.AsSpan(), ref offset, deck.Main);
        WriteCardCodes(raw.AsSpan(), ref offset, deck.Extra);
        WriteCardCodes(raw.AsSpan(), ref offset, deck.Side);

        using MemoryStream compressed = new();
        using (DeflateStream deflate = new(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
            deflate.Write(raw, 0, raw.Length);

        return Convert.ToBase64String(compressed.ToArray())
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public static YdkDeckData DecodeOmega(string omegaCode, ICardRepository? cardRepository = null, string name = "")
    {
        if (!TryDecodeOmega(omegaCode, cardRepository, out YdkDeckData? deck, out string? error, name) || deck is null)
            throw new FormatException(error ?? "Invalid Omega deck code.");
        return deck;
    }

    public static bool TryDecodeOmega(
        string? omegaCode,
        ICardRepository? cardRepository,
        out YdkDeckData? deck,
        out string? error,
        string name = "")
    {
        deck = null;
        error = null;

        if (string.IsNullOrWhiteSpace(omegaCode))
        {
            error = "Omega deck code is empty.";
            return false;
        }

        string normalized = omegaCode.Trim().Replace('-', '+').Replace('_', '/');
        int pad = normalized.Length % 4;
        if (pad == 1)
        {
            error = "Invalid Base64 length in Omega deck code.";
            return false;
        }
        if (pad > 0)
            normalized = normalized.PadRight(normalized.Length + (4 - pad), '=');

        byte[] compressed;
        try
        {
            compressed = Convert.FromBase64String(normalized);
        }
        catch (FormatException)
        {
            error = "Invalid Base64 payload in Omega deck code.";
            return false;
        }

        byte[] raw;
        try
        {
            using MemoryStream input = new(compressed);
            using DeflateStream inflate = new(input, CompressionMode.Decompress);
            using MemoryStream output = new();
            byte[] buffer = new byte[512];
            int total = 0;
            int read;
            while ((read = inflate.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > MaxOmegaDecompressedBytes)
                {
                    error = "Omega deck payload exceeds maximum allowed decompressed size.";
                    return false;
                }
                output.Write(buffer, 0, read);
            }
            raw = output.ToArray();
        }
        catch (InvalidDataException)
        {
            error = "Invalid DEFLATE stream in Omega deck code.";
            return false;
        }

        if (raw.Length < 2)
        {
            error = "Omega deck payload truncated before header.";
            return false;
        }

        int mainAndExtraCount = raw[0];
        int sideCount = raw[1];
        if (mainAndExtraCount > MaxOmegaMainAndExtra || sideCount > MaxOmegaSide)
        {
            error = $"Omega deck counts out of range (main+extra={mainAndExtraCount}, side={sideCount}).";
            return false;
        }

        int expectedLen = 2 + (mainAndExtraCount + sideCount) * sizeof(uint);
        if (raw.Length != expectedLen)
        {
            error = $"Omega deck byte length mismatch (expected {expectedLen}, got {raw.Length}).";
            return false;
        }

        List<int> main = new(mainAndExtraCount);
        List<int> extra = new();
        List<int> side = new(sideCount);

        int offset = 2;
        for (int i = 0; i < mainAndExtraCount; i++)
        {
            uint code = BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(offset, 4));
            offset += 4;
            if (code == 0 || code > int.MaxValue)
            {
                error = $"Invalid card passcode {code} in Omega main/extra section.";
                return false;
            }

            int id = (int)code;
            if (cardRepository is not null && cardRepository.TryGetCard(id, out Card card) && card.IsExtraCard())
                extra.Add(id);
            else
                main.Add(id);
        }

        for (int i = 0; i < sideCount; i++)
        {
            uint code = BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(offset, 4));
            offset += 4;
            if (code == 0 || code > int.MaxValue)
            {
                error = $"Invalid card passcode {code} in Omega side section.";
                return false;
            }
            side.Add((int)code);
        }

        deck = new YdkDeckData(name.Trim(), main, extra, side, []);
        return true;
    }

    private static string EncodeInt32SectionBase64(IReadOnlyList<int> cards)
    {
        if (cards.Count == 0)
            return string.Empty;

        byte[] bytes = new byte[cards.Count * sizeof(uint)];
        int offset = 0;
        WriteCardCodes(bytes.AsSpan(), ref offset, cards);
        return Convert.ToBase64String(bytes);
    }

    private static void WriteCardCodes(Span<byte> dst, ref int offset, IReadOnlyList<int> cards)
    {
        for (int i = 0; i < cards.Count; i++)
        {
            int id = cards[i];
            if (id <= 0)
                throw new ArgumentOutOfRangeException(nameof(cards), $"Card passcode must be positive, got {id}.");
            BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(offset, 4), (uint)id);
            offset += 4;
        }
    }

    private static bool TryDecodeInt32SectionBase64(string section, string sectionName, out List<int>? cards, out string? error)
    {
        cards = new List<int>();
        error = null;

        string clean = section.Trim();
        if (clean.Length == 0)
            return true;

        byte[] raw;
        try
        {
            raw = Convert.FromBase64String(clean);
        }
        catch (FormatException)
        {
            error = $"Invalid Base64 in ydke:// {sectionName} section.";
            return false;
        }

        if ((raw.Length & 3) != 0)
        {
            error = $"ydke:// {sectionName} section byte length ({raw.Length}) is not divisible by 4.";
            return false;
        }

        int count = raw.Length / 4;
        if (count > MaxSectionCards)
        {
            error = $"ydke:// {sectionName} section exceeds limit ({count} > {MaxSectionCards}).";
            return false;
        }

        cards = new List<int>(count);
        for (int i = 0; i < raw.Length; i += 4)
        {
            uint code = BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(i, 4));
            if (code == 0 || code > int.MaxValue)
            {
                error = $"Invalid card passcode {code} in ydke:// {sectionName} section.";
                return false;
            }
            cards.Add((int)code);
        }

        return true;
    }
}

/// <summary>
/// 先行卡 / 临时卡密向正式卡密迁移的映射表（支持 EDOPro <c>mappings.json</c> <c>[[oldCode, newCode], ...]</c> 格式）。
/// </summary>
public sealed class CardIdMigrationMap
{
    private readonly Dictionary<int, int> _map;

    public CardIdMigrationMap(IDictionary<int, int>? mappings = null)
    {
        _map = mappings is null ? new Dictionary<int, int>() : new Dictionary<int, int>(mappings);
    }

    public int Count => _map.Count;

    public static CardIdMigrationMap FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        Dictionary<int, int> map = new();
        using JsonDocument doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            throw new FormatException("Card ID mappings JSON root must be an array of [oldId, newId] pairs.");

        foreach (JsonElement pair in doc.RootElement.EnumerateArray())
        {
            if (pair.ValueKind != JsonValueKind.Array || pair.GetArrayLength() < 2)
                continue;
            if (pair[0].TryGetInt32(out int oldId) && pair[1].TryGetInt32(out int newId) && oldId > 0 && newId > 0)
                map[oldId] = newId;
        }
        return new CardIdMigrationMap(map);
    }

    /// <summary>解析映射后的正式卡密，内置环路保护防止死循环。</summary>
    public int Resolve(int cardId)
    {
        int current = cardId;
        for (int hops = 0; hops < 16 && _map.TryGetValue(current, out int next) && next != current; hops++)
            current = next;
        return current;
    }

    public YdkDeckData Migrate(YdkDeckData deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return new YdkDeckData(
            deck.Name,
            deck.Main.Select(Resolve).ToArray(),
            deck.Extra.Select(Resolve).ToArray(),
            deck.Side.Select(Resolve).ToArray(),
            deck.Tags);
    }
}
