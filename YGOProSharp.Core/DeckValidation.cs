using System.Runtime.InteropServices;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;

namespace YGOProSharp.Core;

/// <summary>
/// 扩展卡片发行/赛制范围位掩码（对应数据库 <c>datas.ot</c> 扩展标志）。
/// </summary>
[Flags]
public enum CardScope : int
{
    None = 0,
    Ocg = 0x1,
    Tcg = 0x2,
    OcgTcg = Ocg | Tcg,
    Anime = 0x4,
    Illegal = 0x8,
    VideoGame = 0x10,
    Custom = 0x20,
    Speed = 0x40,
    Prerelease = 0x100,
    Rush = 0x200,
    Legend = 0x400,
    Hidden = 0x1000
}

/// <summary>
/// 房间允许投入的卡片发行范围。
/// </summary>
public enum DeckAllowedScope
{
    OcgOnly = 0,
    TcgOnly = 1,
    OcgTcg = 2,
    WithPrerelease = 3,
    Any = 4
}

/// <summary>
/// 结构化卡组校验错误分类（替代经典 4-bit 打包错误码）。
/// </summary>
public enum DeckErrorKind
{
    None = 0,
    BanlistLimit = 1,
    OcgOnly = 2,
    TcgOnly = 3,
    UnknownCard = 4,
    CardCount = 5,
    MainCount = 6,
    ExtraCount = 7,
    SideCount = 8,
    ForbiddenType = 9,
    UnofficialCard = 10,
    InvalidSize = 11,
    TooManyLegends = 12,
    TooManySkills = 13,
    SideMismatch = 14
}

public sealed record DeckValidationError(
    DeckErrorKind Kind,
    int CardId = 0,
    int Current = 0,
    int Minimum = 0,
    int Maximum = 0);

public sealed record DeckValidationResult(bool IsValid, IReadOnlyList<DeckValidationError> Errors)
{
    public static DeckValidationResult Valid { get; } = new(true, []);
    public DeckValidationError? FirstError => Errors.Count > 0 ? Errors[0] : null;
}

public sealed record DeckSizeLimits(
    int MainMin = 40,
    int MainMax = 60,
    int ExtraMin = 0,
    int ExtraMax = 15,
    int SideMin = 0,
    int SideMax = 15)
{
    public static DeckSizeLimits Standard { get; } = new(40, 60, 0, 15, 0, 15);
    public static DeckSizeLimits Speed { get; } = new(20, 30, 0, 6, 0, 6);
    public static DeckSizeLimits Rush { get; } = new(40, 60, 0, 15, 0, 15);
    public static DeckSizeLimits Goat { get; } = new(40, 60, 0, 999, 0, 15);
}

public sealed record DeckValidationOptions
{
    public DeckSizeLimits Sizes { get; init; } = DeckSizeLimits.Standard;
    public DeckAllowedScope AllowedScope { get; init; } = DeckAllowedScope.OcgTcg;
    public int ForbiddenTypes { get; init; }
    public bool CheckContent { get; init; } = true;
    public bool ExtraDeckRituals { get; init; }
    public bool EnforceRushLegends { get; init; }
    public int MaxSkills { get; init; } = 1;
    public bool ExcludeSkillsFromMainCount { get; init; } = true;
}

/// <summary>
/// 结构化卡组校验器：将张数校验与内容校验解耦，支持 Speed/Rush/GOAT/自定义尺寸、
/// Skill 排除主卡组计数、Rush Legend 三类各限 1、Extra Deck 仪式怪兽、禁卡类型位掩码、
/// <c>$whitelist</c> 异画安全判定及防软锁换副卡组校验。
/// </summary>
public static class DeckValidator
{
    /// <summary>Speed Duel 技能卡类型位（<c>TYPE_SKILL = 0x08000000</c>）。</summary>
    public const int CardTypeSkill = 0x08000000;

    public static DeckValidationResult Validate(
        YdkDeckData deckData,
        ICardRepository repository,
        Banlist? banlist = null,
        DeckValidationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(deckData);
        ArgumentNullException.ThrowIfNull(repository);
        options ??= new DeckValidationOptions();

        List<DeckValidationError> errors = [];
        Dictionary<int, (int Count, int SampleId, int Alias)> cardCounts = new();

        int effectiveMainCount = 0;
        int skillCount = 0;
        int legendMonsters = 0;
        int legendSpells = 0;
        int legendTraps = 0;

        void InspectSection(IReadOnlyList<int> section, bool isExtra, bool isMain)
        {
            for (int i = 0; i < section.Count; i++)
            {
                int id = section[i];
                if (!repository.TryGetCard(id, out Card card))
                {
                    if (isMain)
                        effectiveMainCount++;
                    if (options.CheckContent)
                        errors.Add(new DeckValidationError(DeckErrorKind.UnknownCard, id));
                    continue;
                }

                bool isSkill = (card.Type & CardTypeSkill) != 0;
                if (isSkill)
                {
                    skillCount++;
                    if (isMain && !options.ExcludeSkillsFromMainCount)
                        effectiveMainCount++;
                }
                else if (isMain)
                {
                    effectiveMainCount++;
                }

                if (!options.CheckContent)
                    continue;

                if (card.HasType(CardType.Token))
                {
                    errors.Add(new DeckValidationError(DeckErrorKind.ForbiddenType, id));
                    continue;
                }

                bool expectsExtra = card.IsExtraCard() || (options.ExtraDeckRituals && card.HasType(CardType.Ritual) && card.HasType(CardType.Monster));
                if (isMain && expectsExtra)
                    errors.Add(new DeckValidationError(DeckErrorKind.ForbiddenType, id));
                if (isExtra && !expectsExtra)
                    errors.Add(new DeckValidationError(DeckErrorKind.ForbiddenType, id));

                if (options.ForbiddenTypes != 0 && (card.Type & options.ForbiddenTypes) != 0)
                    errors.Add(new DeckValidationError(DeckErrorKind.ForbiddenType, id));

                CheckScope(card, options.AllowedScope, errors);

                if (options.EnforceRushLegends && (card.Ot & (int)CardScope.Legend) != 0)
                {
                    if (card.HasType(CardType.Monster))
                        legendMonsters++;
                    else if (card.HasType(CardType.Spell))
                        legendSpells++;
                    else if (card.HasType(CardType.Trap))
                        legendTraps++;
                }

                // 统计同名卡总数（当使用 $whitelist 且非真异画时按各自卡密独立计数）
                int countKey = (banlist is { WhitelistOnly: true } && !Banlist.IsArtworkVariant(card.Id, card.Alias))
                    ? card.Id
                    : (card.Alias > 0 ? card.Alias : card.Id);

                if (cardCounts.TryGetValue(countKey, out (int Count, int SampleId, int Alias) existing))
                    cardCounts[countKey] = (existing.Count + 1, existing.SampleId, existing.Alias);
                else
                    cardCounts[countKey] = (1, card.Id, card.Alias);
            }
        }

        InspectSection(deckData.Main, isExtra: false, isMain: true);
        InspectSection(deckData.Extra, isExtra: true, isMain: false);
        InspectSection(deckData.Side, isExtra: false, isMain: false);

        // 1. 尺寸检查（独立于 CheckContent）
        DeckSizeLimits sizes = options.Sizes;
        if (effectiveMainCount < sizes.MainMin || effectiveMainCount > sizes.MainMax)
            errors.Add(new DeckValidationError(DeckErrorKind.MainCount, 0, effectiveMainCount, sizes.MainMin, sizes.MainMax));
        if (deckData.Extra.Count < sizes.ExtraMin || deckData.Extra.Count > sizes.ExtraMax)
            errors.Add(new DeckValidationError(DeckErrorKind.ExtraCount, 0, deckData.Extra.Count, sizes.ExtraMin, sizes.ExtraMax));
        if (deckData.Side.Count < sizes.SideMin || deckData.Side.Count > sizes.SideMax)
            errors.Add(new DeckValidationError(DeckErrorKind.SideCount, 0, deckData.Side.Count, sizes.SideMin, sizes.SideMax));

        if (options.CheckContent)
        {
            if (options.MaxSkills >= 0 && skillCount > options.MaxSkills)
                errors.Add(new DeckValidationError(DeckErrorKind.TooManySkills, 0, skillCount, 0, options.MaxSkills));

            if (options.EnforceRushLegends)
            {
                if (legendMonsters > 1)
                    errors.Add(new DeckValidationError(DeckErrorKind.TooManyLegends, 0, legendMonsters, 0, 1));
                if (legendSpells > 1)
                    errors.Add(new DeckValidationError(DeckErrorKind.TooManyLegends, 0, legendSpells, 0, 1));
                if (legendTraps > 1)
                    errors.Add(new DeckValidationError(DeckErrorKind.TooManyLegends, 0, legendTraps, 0, 1));
            }

            foreach (KeyValuePair<int, (int Count, int SampleId, int Alias)> kv in cardCounts)
            {
                int maxAllowed = banlist is not null
                    ? banlist.GetQuantity(kv.Value.SampleId, kv.Value.Alias)
                    : 3;

                if (kv.Value.Count > maxAllowed)
                {
                    DeckErrorKind kind = banlist is not null ? DeckErrorKind.BanlistLimit : DeckErrorKind.CardCount;
                    errors.Add(new DeckValidationError(kind, kv.Value.SampleId, kv.Value.Count, 0, maxAllowed));
                }
            }
        }

        return errors.Count == 0 ? DeckValidationResult.Valid : new DeckValidationResult(false, errors);
    }

    /// <summary>
    /// Match 局间换副卡组校验：保证 Main+Extra+Side 总卡池多重集严格不变，
    /// 同时校验尺寸与 Skill/Legend 上限（在忽略内容校验的房间中采用 <c>max(origCount, 1)</c> 防止换备后软锁）。
    /// </summary>
    public static DeckValidationResult ValidateSideChange(
        YdkDeckData originalDeck,
        YdkDeckData sidedDeck,
        ICardRepository repository,
        DeckValidationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(originalDeck);
        ArgumentNullException.ThrowIfNull(sidedDeck);
        ArgumentNullException.ThrowIfNull(repository);
        options ??= new DeckValidationOptions();

        List<DeckValidationError> errors = [];

        Dictionary<int, int> origPool = BuildMultiset(originalDeck);
        Dictionary<int, int> sidedPool = BuildMultiset(sidedDeck);
        if (!AreMultisetsEqual(origPool, sidedPool))
        {
            errors.Add(new DeckValidationError(DeckErrorKind.SideMismatch));
            return new DeckValidationResult(false, errors);
        }

        int origSkills = CountSkills(originalDeck.Main, repository);
        int sidedSkills = CountSkills(sidedDeck.Main, repository);
        int allowedSkills = options.CheckContent ? options.MaxSkills : Math.Max(origSkills, options.MaxSkills);
        if (allowedSkills >= 0 && sidedSkills > allowedSkills)
            errors.Add(new DeckValidationError(DeckErrorKind.TooManySkills, 0, sidedSkills, 0, allowedSkills));

        int mainCount = options.ExcludeSkillsFromMainCount ? sidedDeck.Main.Count - sidedSkills : sidedDeck.Main.Count;
        DeckSizeLimits sizes = options.Sizes;
        if (mainCount < sizes.MainMin || mainCount > sizes.MainMax)
            errors.Add(new DeckValidationError(DeckErrorKind.MainCount, 0, mainCount, sizes.MainMin, sizes.MainMax));
        if (sidedDeck.Extra.Count < sizes.ExtraMin || sidedDeck.Extra.Count > sizes.ExtraMax)
            errors.Add(new DeckValidationError(DeckErrorKind.ExtraCount, 0, sidedDeck.Extra.Count, sizes.ExtraMin, sizes.ExtraMax));
        if (sidedDeck.Side.Count < sizes.SideMin || sidedDeck.Side.Count > sizes.SideMax)
            errors.Add(new DeckValidationError(DeckErrorKind.SideCount, 0, sidedDeck.Side.Count, sizes.SideMin, sizes.SideMax));

        return errors.Count == 0 ? DeckValidationResult.Valid : new DeckValidationResult(false, errors);
    }

    private static void CheckScope(Card card, DeckAllowedScope allowed, List<DeckValidationError> errors)
    {
        if (allowed == DeckAllowedScope.Any)
            return;

        CardScope scope = (CardScope)card.Ot;
        bool isUnofficial = (scope & (CardScope.Anime | CardScope.Illegal | CardScope.VideoGame | CardScope.Custom)) != 0;
        if (isUnofficial)
        {
            errors.Add(new DeckValidationError(DeckErrorKind.UnofficialCard, card.Id));
            return;
        }

        bool isPrerelease = (scope & CardScope.Prerelease) != 0;
        if (isPrerelease && allowed != DeckAllowedScope.WithPrerelease)
        {
            errors.Add(new DeckValidationError(DeckErrorKind.UnofficialCard, card.Id));
            return;
        }

        bool isOcgOnly = (scope & CardScope.Ocg) != 0 && (scope & CardScope.Tcg) == 0;
        bool isTcgOnly = (scope & CardScope.Tcg) != 0 && (scope & CardScope.Ocg) == 0;

        if (allowed == DeckAllowedScope.OcgOnly && isTcgOnly)
            errors.Add(new DeckValidationError(DeckErrorKind.TcgOnly, card.Id));
        else if (allowed == DeckAllowedScope.TcgOnly && isOcgOnly)
            errors.Add(new DeckValidationError(DeckErrorKind.OcgOnly, card.Id));
    }

    private static Dictionary<int, int> BuildMultiset(YdkDeckData deck)
    {
        Dictionary<int, int> counts = new(deck.Main.Count + deck.Extra.Count + deck.Side.Count);
        AddAll(deck.Main, counts);
        AddAll(deck.Extra, counts);
        AddAll(deck.Side, counts);
        return counts;

        static void AddAll(IReadOnlyList<int> list, Dictionary<int, int> map)
        {
            for (int i = 0; i < list.Count; i++)
                CollectionsMarshal.GetValueRefOrAddDefault(map, list[i], out _)++;
        }
    }

    private static bool AreMultisetsEqual(Dictionary<int, int> a, Dictionary<int, int> b)
    {
        if (a.Count != b.Count)
            return false;
        foreach (KeyValuePair<int, int> kv in a)
        {
            if (!b.TryGetValue(kv.Key, out int otherCount) || otherCount != kv.Value)
                return false;
        }
        return true;
    }

    private static int CountSkills(IReadOnlyList<int> cards, ICardRepository repository)
    {
        int count = 0;
        for (int i = 0; i < cards.Count; i++)
        {
            if (repository.TryGetCard(cards[i], out Card card) && (card.Type & CardTypeSkill) != 0)
                count++;
        }
        return count;
    }
}
