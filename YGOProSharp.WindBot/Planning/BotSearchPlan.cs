using System.Collections.Immutable;
using WindBot.Game.AI;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>从手牌发动的单卡检索。目标按优先级排列，跳过已在手牌或场上的卡。</summary>
public sealed class BotSearchPlan
{
    public int SourceCode { get; }
    public int Score { get; }
    public ImmutableArray<int> Targets { get; }
    public int? Description { get; init; }
    public Func<BotObservation, bool> CanStart { get; init; }

    public BotSearchPlan(int sourceCode, int score, params int[] targets)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceCode);
        ArgumentNullException.ThrowIfNull(targets);
        if (targets.Length == 0 || targets.Any(code => code <= 0))
            throw new ArgumentException("至少需要一个有效的检索目标。", nameof(targets));
        SourceCode = sourceCode;
        Score = score;
        Targets = [.. targets.Distinct()];
    }

    internal BotSearchIntent Propose(BotObservation board, BotAction action)
    {
        if (action.Kind != BotActionKind.Activate || action.CardCode != SourceCode
            || action.IsOpponent != false || action.Location != CardLocation.Hand
            || Description.HasValue && Description != action.Description
            || !board.IsMyTurn || board.Phase is not (DuelPhase.Main1 or DuelPhase.Main2)
            || !board.Hand.Contains(SourceCode) || CanStart?.Invoke(board) == false)
            return null;

        var available = Targets.Where(code => board.RemainingDeck.GetValueOrDefault(code) > 0
            && !BotSearchIntent.AlreadyOwned(board, code)).ToImmutableArray();
        return available.IsEmpty ? null : new(SourceCode, action.Description, available);
    }
}

/// <summary>一次发动对应的检索意图。独立宿主应只在这次效果实际结算时调用 Pick。</summary>
public sealed record BotSearchIntent(int SourceCode, int? Description, ImmutableArray<int> Targets)
{
    internal static bool AlreadyOwned(BotObservation board, int code) =>
        board.Hand.Contains(code) || board.SpellsAndTraps.Contains(code) || board.Monsters.Any(m => m.Code == code);

    /// <summary>返回合法候选的下标，目标已消失或询问不匹配时返回 null。</summary>
    public int? Pick(BotObservation board, ReadOnlySpan<BotAction> cards)
    {
        if (board.Selection is not { Hint: HintMsg.AddToHand, Stepwise: false, Min: 1, Max: 1 })
            return null;

        foreach (int target in Targets)
        {
            if (AlreadyOwned(board, target))
                continue;
            for (int i = 0; i < cards.Length; ++i)
            {
                if (cards[i] is { Kind: BotActionKind.SelectCard, Location: CardLocation.Deck, IsOpponent: false }
                    && cards[i].CardCode == target)
                    return i;
            }
        }
        return null;
    }
}
