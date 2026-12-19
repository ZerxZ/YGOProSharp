using System.Globalization;
using System.Text;
using YGOProSharp.Contracts.Decks;

namespace YGOProSharp.Data.Decks;

/// <summary>.ydk 文本卡组格式解析与序列化。</summary>
public static class YdkCodec
{
    private enum Section { Main, Extra, Side }

    public static DeckList Parse(string ydkText, string id = "deck", string name = "Deck")
    {
        ArgumentNullException.ThrowIfNull(ydkText);
        var main = new List<uint>();
        var extra = new List<uint>();
        var side = new List<uint>();
        Section current = Section.Main;

        foreach (ReadOnlySpan<char> rawLine in ydkText.AsSpan().EnumerateLines())
        {
            ReadOnlySpan<char> line = rawLine.Trim();
            if (line.IsEmpty)
            {
                continue;
            }

            if (line.Equals("#main", StringComparison.OrdinalIgnoreCase))
            {
                current = Section.Main;
                continue;
            }

            if (line.Equals("#extra", StringComparison.OrdinalIgnoreCase))
            {
                current = Section.Extra;
                continue;
            }

            if (line.Equals("!side", StringComparison.OrdinalIgnoreCase))
            {
                current = Section.Side;
                continue;
            }

            if (line[0] is '#' or '!')
            {
                continue;
            }

            if (uint.TryParse(line, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint code) && code > 0)
            {
                switch (current)
                {
                    case Section.Main:
                        main.Add(code);
                        break;
                    case Section.Extra:
                        extra.Add(code);
                        break;
                    case Section.Side:
                        side.Add(code);
                        break;
                }
            }
        }

        return new DeckList(id, name, main, extra, side);
    }

    public static string Format(DeckList deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var sb = new StringBuilder();
        sb.AppendLine("#created by YGOProSharp");
        sb.AppendLine("#main");
        AppendCodes(sb, deck.Main);
        sb.AppendLine("#extra");
        AppendCodes(sb, deck.Extra);
        sb.AppendLine("!side");
        AppendCodes(sb, deck.Side);
        return sb.ToString();
    }

    private static void AppendCodes(StringBuilder sb, IReadOnlyList<uint> codes)
    {
        for (int i = 0; i < codes.Count; i++)
        {
            sb.AppendLine(codes[i].ToString(CultureInfo.InvariantCulture));
        }
    }
}
