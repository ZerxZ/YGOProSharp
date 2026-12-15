using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>主要阶段的一次主动发动。可依次指定弃牌、取对象、结算选卡，每种最多一步。</summary>
public sealed class BotEffectPlan
{
    public int SourceCode { get; }
    public CardLocation SourceLocation { get; }
    public int? Description { get; }
    public int Score { get; }
    public ImmutableArray<BotEffectStep> Steps { get; }
    public Func<BotObservation, bool> CanStart { get; init; }

    public BotEffectPlan(int sourceCode, CardLocation sourceLocation, int? description, int score,
        params BotEffectStep[] steps)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceCode);
        if (sourceLocation is not (CardLocation.Hand or CardLocation.SpellZone))
            throw new ArgumentOutOfRangeException(nameof(sourceLocation));
        if (sourceLocation == CardLocation.SpellZone && description == null)
            throw new ArgumentException("魔陷区发动必须指定效果描述。", nameof(description));
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Length == 0 || steps.Any(step => step == null))
            throw new ArgumentException("效果步骤不能为空。", nameof(steps));
        for (int i = 1; i < steps.Length; i++)
        {
            if (steps[i - 1].Timing >= steps[i].Timing)
                throw new ArgumentException("请依次指定弃牌、取对象和结算选卡，每种最多一步。", nameof(steps));
        }

        SourceCode = sourceCode;
        SourceLocation = sourceLocation;
        Description = description;
        Score = score;
        Steps = [.. steps];
    }

    internal BotEffectIntent Propose(BotObservation board, BotAction action)
    {
        if (!Matches(board, action) || CanStart?.Invoke(board) == false)
            return null;

        var result = ImmutableArray.CreateBuilder<BotEffectStep>(Steps.Length);
        ImmutableArray<int> costs = [];
        foreach (var step in Steps)
        {
            ImmutableArray<int> targets;
            if (step.Timing == BotEffectTiming.Cost)
            {
                costs = [.. step.Targets.Where(code => CanDiscard(board, code))];
                targets = costs;
            }
            else if (step.Location == CardLocation.Deck)
            {
                targets = [.. step.Targets.Where(code => board.RemainingDeck.GetValueOrDefault(code) > 0
                    && !BotEffectStep.AlreadyOwned(board, code))];
            }
            else
            {
                targets = [.. step.Targets.Where(code => board.Graveyard.Contains(code) || costs.Contains(code))];
            }

            if (targets.IsEmpty)
                return null;
            result.Add(step.WithTargets(targets));
        }
        return new(SourceCode, SourceLocation, action.Description, result.MoveToImmutable());
    }

    private bool Matches(BotObservation board, BotAction action)
    {
        var zone = SourceLocation == CardLocation.Hand ? board.Hand : board.SpellsAndTraps;
        return board.IsMyTurn && board.Phase is DuelPhase.Main1 or DuelPhase.Main2
            && action is { Kind: BotActionKind.Activate, IsOpponent: false }
            && action.CardCode == SourceCode && action.Location == SourceLocation
            && (!Description.HasValue || Description == action.Description) && zone.Contains(SourceCode);
    }

    private bool CanDiscard(BotObservation board, int code)
    {
        // 从手牌发动时必须给发动卡留出一张。
        int reserved = SourceLocation == CardLocation.Hand && SourceCode == code ? 1 : 0;
        if (board.Hand.Count(id => id == code) <= reserved)
            return false;

        // 若墓地缺少目标，这张代价本身必须能补上目标。
        foreach (var step in Steps)
        {
            if (step.Location == CardLocation.Grave && !step.Targets.Contains(code)
                && !step.Targets.Any(board.Graveyard.Contains))
                return false;
        }
        return true;
    }
}

/// <summary>本次发动可行的步骤。各客户端分别记录进度，不修改计划或意图。</summary>
public sealed record BotEffectIntent(int SourceCode, CardLocation SourceLocation, int? Description,
    ImmutableArray<BotEffectStep> Steps)
{
    internal BotSearchIntent AsSearch() => Steps is [{ Location: CardLocation.Deck } step]
        ? new(SourceCode, Description, step.Targets) : null;
}
