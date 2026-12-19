using System.Buffers.Binary;
using YGOProSharp.Contracts.Decks;

namespace YGOProSharp.Data.Decks;

/// <summary>
/// 标准 ydke://&lt;mainBase64&gt;!&lt;extraBase64&gt;!&lt;sideBase64&gt;! 卡组 URI 编解码器（小端 uint32 紧凑数组）。
/// </summary>
public static class YdkeCodec
{
    private const string Prefix = "ydke://";

    public static DeckList Parse(string ydkeUri, string id = "ydke", string name = "YDKE Deck")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ydkeUri);
        string trimmed = ydkeUri.Trim();
        if (!trimmed.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException("YDKE URI must start with 'ydke://'.");
        }

        string[] parts = trimmed[Prefix.Length..].Split('!');
        if (parts.Length < 3)
        {
            throw new FormatException("YDKE URI must contain three '!' delimited sections (main!extra!side!).");
        }

        return new DeckList(
            id,
            name,
            DecodePasscodes(parts[0]),
            DecodePasscodes(parts[1]),
            DecodePasscodes(parts[2]));
    }

    public static string Encode(DeckList deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return string.Concat(
            Prefix,
            EncodePasscodes(deck.Main),
            "!",
            EncodePasscodes(deck.Extra),
            "!",
            EncodePasscodes(deck.Side),
            "!");
    }

    private static uint[] DecodePasscodes(string base64Segment)
    {
        if (string.IsNullOrEmpty(base64Segment))
        {
            return [];
        }

        byte[] bytes = Convert.FromBase64String(base64Segment);
        if ((bytes.Length & 3) != 0)
        {
            throw new FormatException($"YDKE section byte length ({bytes.Length}) is not a multiple of 4.");
        }

        int count = bytes.Length / 4;
        var codes = new uint[count];
        for (int i = 0; i < count; i++)
        {
            uint code = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i * 4, 4));
            if (code == 0)
            {
                throw new FormatException("YDKE payload cannot contain zero card passcode.");
            }

            codes[i] = code;
        }

        return codes;
    }

    private static string EncodePasscodes(IReadOnlyList<uint> codes)
    {
        if (codes.Count == 0)
        {
            return string.Empty;
        }

        byte[] bytes = new byte[codes.Count * 4];
        for (int i = 0; i < codes.Count; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4, 4), codes[i]);
        }

        return Convert.ToBase64String(bytes);
    }
}
