using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

internal sealed record BotFollowUps
{
    internal ImmutableArray<BotEffectPlan> Effects { get; init; } = [];
    internal ImmutableArray<BotSummonPlan> Summons { get; init; } = [];
    internal bool PlanResources { get; init; }
    internal bool IsEmpty => Effects.IsEmpty && Summons.IsEmpty;
}

/// <summary>保留本次选卡应带来的己方增量，不保存候选列表、牌堆顺序或旧动作下标。</summary>
public sealed class BotContinuation
{
    private readonly int _turn;
    private readonly DuelPhase _phase;
    private readonly bool _toHand;
    private readonly Dictionary<int, int> _expected = new();
    private readonly BotFollowUps _plans;

    internal BotContinuation(BotObservation board, BotFollowUps plans)
    {
        _turn = board.Turn;
        _phase = board.Phase;
        _plans = plans;
    }

    internal BotContinuation(BotObservation board, CardLocation from, ReadOnlySpan<BotAction> cards,
        ImmutableArray<int> selected, BotFollowUps plans) : this(board, plans)
    {
        _toHand = from == CardLocation.Deck;
        foreach (int index in selected)
        {
            int code = cards[index].CardCode.Value;
            if (!_expected.TryGetValue(code, out int count))
                count = Count(board, code);
            _expected[code] = count + 1;
        }
    }

    /// <summary>检查当前回合、阶段和新增的己方手牌或表侧怪兽数量。独立宿主还需核实本次移动。</summary>
    public bool IsSatisfied(BotObservation board)
    {
        ArgumentNullException.ThrowIfNull(board);
        return board.IsMyTurn && board.Turn == _turn && board.Phase == _phase
            && board.Selection == null && board.Chain == null
            && _expected.All(item => Count(board, item.Key) >= item.Value);
    }

    internal BotFollowUps AvailablePlans(BotObservation board) =>
        IsSatisfied(board) ? _plans : null;

    private int Count(BotObservation board, int code) => _toHand
        ? board.Hand.Count(id => id == code)
        : board.Monsters.Count(monster => monster.Code == code && (monster.Position & CardPosition.FaceUp) != 0);
}
