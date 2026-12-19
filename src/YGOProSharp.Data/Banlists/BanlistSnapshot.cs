using System.Collections.Frozen;
using System.Globalization;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Decks;
using YGOProSharp.Data.Catalog;

namespace YGOProSharp.Data.Banlists;

public sealed record DeckValidationError(string Code, string Message, uint? CardCode = null);

/// <summary>
/// 不可变禁限卡表定义（lflist.conf 单表模型）与卡组合法性校验器。
/// </summary>
public sealed class BanlistDefinition
{
    private const uint ExtraDeckTypeMask = 0x40u | 0x2000u | 0x800000u | 0x4000000u; // Fusion | Synchro | Xyz | Link
    private const uint TokenTypeFlag = 0x4000u;

    private readonly FrozenDictionary<uint, int> _limits;

    public BanlistDefinition(string title, bool whitelistOnly, IDictionary<uint, int> limits)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(limits);
        Title = title.Trim();
        WhitelistOnly = whitelistOnly;
        _limits = limits.ToFrozenDictionary();
    }

    public static BanlistDefinition Unlimited { get; } = new("Unlimited", whitelistOnly: false, new Dictionary<uint, int>());

    public string Title { get; }
    public bool WhitelistOnly { get; }

    public int GetAllowedCopies(uint canonicalCode)
    {
        if (_limits.TryGetValue(canonicalCode, out int limit))
        {
            return limit;
        }

        return WhitelistOnly ? 0 : DeckList.StandardMaxCopiesPerCard;
    }

    public IReadOnlyList<DeckValidationError> ValidateDeck(
        DeckList deck,
        CardCatalogSnapshot catalog,
        bool checkStandardSizes = true)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(catalog);

        var errors = new List<DeckValidationError>();
        if (checkStandardSizes && !deck.IsStandardDuelSize())
        {
            errors.Add(new DeckValidationError(
                "invalid_deck_size",
                $"主卡组需 40–60 张（当前 {deck.Main.Count}），额外/副卡组各不超过 15 张（当前 {deck.Extra.Count}/{deck.Side.Count}）。"));
        }

        var canonicalCounts = new Dictionary<uint, int>();
        ValidateSection(deck.Main, expectedExtraSection: false, allowBothInSide: false, catalog, canonicalCounts, errors);
        ValidateSection(deck.Extra, expectedExtraSection: true, allowBothInSide: false, catalog, canonicalCounts, errors);
        ValidateSection(deck.Side, expectedExtraSection: false, allowBothInSide: true, catalog, canonicalCounts, errors);

        foreach (var (canonicalCode, totalCopies) in canonicalCounts)
        {
            int allowed = GetAllowedCopies(canonicalCode);
            if (totalCopies > allowed)
            {
                errors.Add(new DeckValidationError(
                    "banlist_limit_exceeded",
                    $"卡号 #{canonicalCode} 投入 {totalCopies} 张，超出禁限表「{Title}」上限 {allowed} 张。",
                    canonicalCode));
            }
        }

        return errors;
    }

    private static void ValidateSection(
        IReadOnlyList<uint> codes,
        bool expectedExtraSection,
        bool allowBothInSide,
        CardCatalogSnapshot catalog,
        Dictionary<uint, int> canonicalCounts,
        List<DeckValidationError> errors)
    {
        for (int i = 0; i < codes.Count; i++)
        {
            uint code = codes[i];
            CardDefinition? card = catalog.TryGetCard(code);
            if (card is null)
            {
                errors.Add(new DeckValidationError("unknown_card", $"未知卡号 #{code}。", code));
                continue;
            }

            if ((card.Type & TokenTypeFlag) != 0)
            {
                errors.Add(new DeckValidationError("token_forbidden", $"衍生物 #{code} 不可投入构筑卡组。", code));
                continue;
            }

            bool isExtraCard = (card.Type & ExtraDeckTypeMask) != 0;
            if (!allowBothInSide && isExtraCard != expectedExtraSection)
            {
                errors.Add(new DeckValidationError(
                    "wrong_deck_section",
                    isExtraCard
                        ? $"额外卡组怪兽 #{code} 不能投入主卡组。"
                        : $"主卡组卡片 #{code} 不能投入额外卡组。",
                    code));
            }

            uint canonical = card.CanonicalCode;
            canonicalCounts[canonical] = canonicalCounts.TryGetValue(canonical, out int count) ? count + 1 : 1;
        }
    }
}

public static class LflistParser
{
    public static IReadOnlyList<BanlistDefinition> Parse(string lflistText)
    {
        ArgumentNullException.ThrowIfNull(lflistText);
        var results = new List<BanlistDefinition>();
        string? currentTitle = null;
        bool currentWhitelist = false;
        var currentLimits = new Dictionary<uint, int>();

        void FlushCurrent()
        {
            if (!string.IsNullOrWhiteSpace(currentTitle))
            {
                results.Add(new BanlistDefinition(currentTitle, currentWhitelist, currentLimits));
            }
        }

        foreach (ReadOnlySpan<char> rawLine in lflistText.AsSpan().EnumerateLines())
        {
            ReadOnlySpan<char> line = rawLine.Trim();
            if (line.IsEmpty || line[0] == '#')
            {
                continue;
            }

            if (line[0] == '!')
            {
                FlushCurrent();
                currentTitle = line[1..].Trim().ToString();
                currentWhitelist = false;
                currentLimits = new Dictionary<uint, int>();
                continue;
            }

            if (currentTitle is null)
            {
                continue;
            }

            if (line.StartsWith("$whitelist", StringComparison.OrdinalIgnoreCase))
            {
                currentWhitelist = true;
                continue;
            }

            int commentIdx = line.IndexOf("--", StringComparison.Ordinal);
            if (commentIdx >= 0)
            {
                line = line[..commentIdx].Trim();
            }

            int sep = line.IndexOfAny(' ', '\t');
            if (sep <= 0)
            {
                continue;
            }

            ReadOnlySpan<char> codePart = line[..sep].Trim();
            ReadOnlySpan<char> rest = line[(sep + 1)..].TrimStart();
            int nextSep = rest.IndexOfAny(' ', '\t');
            ReadOnlySpan<char> countPart = nextSep >= 0 ? rest[..nextSep] : rest;

            if (uint.TryParse(codePart, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint code) &&
                int.TryParse(countPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out int limit) &&
                code > 0 && limit >= 0)
            {
                currentLimits[code] = Math.Min(limit, DeckList.StandardMaxCopiesPerCard);
            }
        }

        FlushCurrent();
        return results;
    }
}
