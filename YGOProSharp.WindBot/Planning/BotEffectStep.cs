using System.Collections.Immutable;
using WindBot.Game.AI;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>依次为支付代价、指定对象、效果结算。前两项发生在发动时。</summary>
public enum BotEffectTiming { Cost, Target, Resolution }

/// <summary>一次普通选卡。只从引擎明示的己方合法候选中，按卡号优先级选取。</summary>
public sealed class BotEffectStep
{
    public BotEffectTiming Timing { get; }
    public CardLocation Location { get; }
    public int Hint { get; }
    public ImmutableArray<int> Targets { get; }

    /// <summary>偏好张数。定量计划的上下限均等于此值。</summary>
    public int Count => Size.Preferred;
    public int MinCount => Size.Min;
    public int MaxCount => Size.Max;
    internal BotSelectionSize Size { get; }
    public bool DistinctCodes { get; }
    public int? OptionalDescription { get; }
    public BotMaterialPlan Materials { get; private init; }
    private readonly BotDiscardRequirements _requirements;
    private BotResourcePlanner Planner { get; init; }

    internal BotEffectStep WithPlanner(BotResourcePlanner planner) =>
        new(Timing, Location, Hint, Targets, Size, DistinctCodes, OptionalDescription, _requirements) { Planner = planner };

    private BotEffectStep(BotEffectTiming timing, CardLocation location, int hint, ImmutableArray<int> targets,
        BotSelectionSize? size = null, bool distinctCodes = false, int? optionalDescription = null,
        BotDiscardRequirements requirements = null)
    {
        Timing = timing;
        Location = location;
        Hint = hint;
        Targets = targets;
        Size = size ?? new BotSelectionSize(1, 1, 1);
        DistinctCodes = distinctCodes;
        OptionalDescription = optionalDescription;
        _requirements = requirements;
    }

    /// <summary>指定一次询问必须选满的张数。可要求每个卡号至多选一张。</summary>
    public BotEffectStep Take(int count, bool distinctCodes = false) =>
        TakeBetween(count, count, count, distinctCodes);

    /// <summary>在计划与询问共同允许的范围内，尽量接近偏好张数。默认少付代价，多选目标。</summary>
    public BotEffectStep TakeBetween(int min, int max, int? preferred = null, bool distinctCodes = false)
    {
        if (Materials != null)
            throw new InvalidOperationException("融合目标固定一张，选材偏好请在素材计划中设置。");
        var size = new BotSelectionSize(min, max, preferred ?? (Timing == BotEffectTiming.Cost ? min : max));
        return new(Timing, Location, Hint, Targets, size, distinctCodes, OptionalDescription, _requirements);
    }

    /// <summary>结算时必须先收到对应的普通是否询问，选择同意后才执行选卡。</summary>
    public BotEffectStep Optional(int description)
    {
        if (Timing != BotEffectTiming.Resolution)
            throw new InvalidOperationException("只有结算步骤可绑定是否询问。");
        if (description is 30 or 31)
            throw new ArgumentOutOfRangeException(nameof(description), "战斗回卷和直接攻击由战斗逻辑处理。");
        return new(Timing, Location, Hint, Targets, Size, DistinctCodes, description, _requirements) { Materials = Materials };
    }

    public static BotEffectStep Discard(params int[] codes) =>
        new(BotEffectTiming.Cost, CardLocation.Hand, HintMsg.Discard, Priorities(codes));

    public static BotEffectStep TargetInGrave(params int[] codes) =>
        new(BotEffectTiming.Target, CardLocation.Grave, HintMsg.Target, Priorities(codes));

    public static BotEffectStep Search(params int[] codes) =>
        FromSearch(Priorities(codes));

    /// <summary>融合魔法结算。指定目标时先从额外卡组选择一张，省略目标时直接等待融合素材询问。</summary>
    public static BotEffectStep Fusion(BotMaterialPlan materials, params int[] monsters)
    {
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(monsters);
        if (materials.Kind != BotMaterialKind.Fusion)
            throw new ArgumentException("需要融合素材计划。", nameof(materials));
        return new(BotEffectTiming.Resolution, CardLocation.Extra, HintMsg.SpSummon,
            monsters.Length == 0 ? [] : Priorities(monsters)) { Materials = materials };
    }

    public static BotEffectStep Revive(params int[] codes) =>
        new(BotEffectTiming.Resolution, CardLocation.Grave, HintMsg.SpSummon, Priorities(codes));

    internal static ImmutableArray<int> Priorities(int[] codes)
    {
        ArgumentNullException.ThrowIfNull(codes);
        if (codes.Length == 0 || codes.Any(code => code <= 0))
            throw new ArgumentException("至少需要一个有效的卡号。", nameof(codes));
        return [.. codes.Distinct()];
    }

    internal BotEffectStep WithTargets(ImmutableArray<int> targets, BotDiscardRequirements requirements = null) =>
        new(Timing, Location, Hint, targets, Size, DistinctCodes, OptionalDescription, requirements);

    internal static BotEffectStep FromSearch(ImmutableArray<int> targets) =>
        new(BotEffectTiming.Resolution, CardLocation.Deck, HintMsg.AddToHand, targets);

    private static bool AlreadyOwned(BotObservation board, int code) =>
        board.Hand.Contains(code) || board.SpellsAndTraps.Contains(code) || board.Monsters.Any(m => m.Code == code);

    // 发动前考虑可能送墓的代价。结算时再按当前局面检查，不把预期的弃牌当作已入墓。
    internal BotEffectStep PrepareSelection(BotObservation board, IReadOnlyList<int> costs = null)
    {
        // 融合目标是否可出场取决于结算时的合法候选，不能从手牌或墓地推断。
        if (Materials != null)
            return this;
        int total = 0;
        var available = ImmutableArray.CreateBuilder<int>();
        foreach (int code in Targets)
        {
            if (Location == CardLocation.Deck && AlreadyOwned(board, code))
                continue;
            int copies = Location == CardLocation.Deck
                ? board.RemainingDeck.GetValueOrDefault(code)
                : board.Graveyard.Count(id => id == code) + (costs?.Count(id => id == code) ?? 0);
            if (copies <= 0)
                continue;
            total += DistinctCodes ? 1 : Math.Min(MinCount, copies);
            available.Add(code);
        }
        return total >= MinCount ? WithTargets(available.ToImmutable()) : null;
    }

    /// <summary>兼容单张计划。多张计划请调用 PickMany。</summary>
    public int? Pick(BotObservation board, ReadOnlySpan<BotAction> cards) =>
        MaxCount == 1 && PickMany(board, cards) is { } indices ? indices[0] : null;

    /// <summary>返回原询问中的不重复下标。不能满足整个步骤时返回 null，不部分提交。</summary>
    public ImmutableArray<int>? PickMany(BotObservation board, ReadOnlySpan<BotAction> cards)
    {
        if (board.Selection is not { Stepwise: false } prompt || prompt.Hint != Hint
            || Size.Match(prompt) is not { } size)
            return null;

        var indices = new List<int>(size.Preferred);
        foreach (int target in Targets)
        {
            if (Location == CardLocation.Deck && AlreadyOwned(board, target))
                continue;
            for (int i = 0; i < cards.Length; ++i)
            {
                if (cards[i] is not { Kind: BotActionKind.SelectCard, IsOpponent: false }
                    || cards[i].Location != Location || cards[i].CardCode != target)
                    continue;
                indices.Add(i);
                if (indices.Count == size.Preferred && _requirements == null && Planner == null)
                    return [.. indices];
                if (DistinctCodes)
                    break;
            }
        }

        if (indices.Count < size.Min)
            return null;
        if (_requirements == null && Planner == null)
            return [.. indices];
        var codes = new int[indices.Count];
        for (int i = 0; i < indices.Count; i++)
            codes[i] = cards[indices[i]].CardCode.Value;
        ImmutableArray<int>? chosen = _requirements == null
            ? [.. Enumerable.Range(0, Math.Min(size.Preferred, codes.Length))]
            : _requirements.Choose(codes, size);
        if (chosen is not { } picks)
            return null;
        if (Planner != null && picks.Length < codes.Length)
            picks = Planner.Choose(board, Timing, codes, picks, _requirements);
        return [.. picks.Select(i => indices[i])];
    }
}
