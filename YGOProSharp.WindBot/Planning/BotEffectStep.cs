using System.Collections.Immutable;
using WindBot.Game.AI;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>依次为支付代价、指定对象、效果结算。前两项发生在发动时。</summary>
public enum BotEffectTiming { Cost, Target, Resolution }

/// <summary>一次普通单选。只从引擎明示的己方合法候选中，按卡号优先级选取。</summary>
public sealed class BotEffectStep
{
    public BotEffectTiming Timing { get; }
    public CardLocation Location { get; }
    public int Hint { get; }
    public ImmutableArray<int> Targets { get; }

    private BotEffectStep(BotEffectTiming timing, CardLocation location, int hint, ImmutableArray<int> targets)
    {
        Timing = timing;
        Location = location;
        Hint = hint;
        Targets = targets;
    }

    public static BotEffectStep Discard(params int[] codes) =>
        new(BotEffectTiming.Cost, CardLocation.Hand, HintMsg.Discard, Priorities(codes));

    public static BotEffectStep TargetInGrave(params int[] codes) =>
        new(BotEffectTiming.Target, CardLocation.Grave, HintMsg.Target, Priorities(codes));

    public static BotEffectStep Search(params int[] codes) =>
        FromSearch(Priorities(codes));

    public static BotEffectStep Revive(params int[] codes) =>
        new(BotEffectTiming.Resolution, CardLocation.Grave, HintMsg.SpSummon, Priorities(codes));

    internal static ImmutableArray<int> Priorities(int[] codes)
    {
        ArgumentNullException.ThrowIfNull(codes);
        if (codes.Length == 0 || codes.Any(code => code <= 0))
            throw new ArgumentException("至少需要一个有效的卡号。", nameof(codes));
        return [.. codes.Distinct()];
    }

    internal BotEffectStep WithTargets(ImmutableArray<int> targets) => new(Timing, Location, Hint, targets);

    internal static BotEffectStep FromSearch(ImmutableArray<int> targets) =>
        new(BotEffectTiming.Resolution, CardLocation.Deck, HintMsg.AddToHand, targets);

    internal static bool AlreadyOwned(BotObservation board, int code) =>
        board.Hand.Contains(code) || board.SpellsAndTraps.Contains(code) || board.Monsters.Any(m => m.Code == code);

    /// <summary>返回原候选下标。询问不匹配或所有候选都已失效时返回 null，宿主应终止本次计划。</summary>
    public int? Pick(BotObservation board, ReadOnlySpan<BotAction> cards)
    {
        if (board.Selection is not { Stepwise: false, Min: 1, Max: 1 } prompt || prompt.Hint != Hint)
            return null;

        foreach (int target in Targets)
        {
            if (Location == CardLocation.Deck && AlreadyOwned(board, target))
                continue;
            for (int i = 0; i < cards.Length; ++i)
            {
                if (cards[i] is { Kind: BotActionKind.SelectCard, IsOpponent: false }
                    && cards[i].Location == Location && cards[i].CardCode == target)
                    return i;
            }
        }
        return null;
    }
}
