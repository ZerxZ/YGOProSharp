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
        List<int> costs = null;
        foreach (var step in Steps)
        {
            var prepared = step.Timing == BotEffectTiming.Cost
                ? PrepareDiscard(board, step, out costs)
                : step.PrepareSelection(board, costs);
            if (prepared == null)
                return null;
            result.Add(prepared);
        }
        return new(SourceCode, SourceLocation, action.Description, result.MoveToImmutable());
    }

    private BotEffectStep PrepareDiscard(BotObservation board, BotEffectStep step, out List<int> costs)
    {
        costs = new List<int>();
        var requirements = BotDiscardRequirements.Create(Steps, board.Graveyard);
        foreach (int code in step.Targets)
        {
            if (step.Count == 1 && requirements?.CanPayAlone(code) == false)
                continue;

            // 从手牌发动时必须给发动卡留出一张。
            int available = board.Hand.Count(id => id == code);
            if (SourceLocation == CardLocation.Hand && SourceCode == code)
                available--;
            int copies = Math.Min(available, step.DistinctCodes ? 1 : step.Count);
            for (int i = 0; i < copies; i++)
                costs.Add(code);
        }

        if (costs.Count < step.Count)
            return null;
        // 单张代价已逐张筛选，多张代价还要验证组合。真正选卡时用当次候选重新求解。
        if (step.Count == 1)
            requirements = null;
        else if (requirements != null && requirements.Choose(costs, step.Count) == null)
            return null;
        return step.WithTargets([.. costs.Distinct()], requirements);
    }

    private bool Matches(BotObservation board, BotAction action)
    {
        var zone = SourceLocation == CardLocation.Hand ? board.Hand : board.SpellsAndTraps;
        return board.IsMyTurn && board.Phase is DuelPhase.Main1 or DuelPhase.Main2
            && action is { Kind: BotActionKind.Activate, IsOpponent: false }
            && action.CardCode == SourceCode && action.Location == SourceLocation
            && (!Description.HasValue || Description == action.Description) && zone.Contains(SourceCode);
    }
}

/// <summary>本次发动可行的步骤。各客户端分别记录进度，不修改计划或意图。</summary>
public sealed record BotEffectIntent(int SourceCode, CardLocation SourceLocation, int? Description,
    ImmutableArray<BotEffectStep> Steps)
{
    internal BotSearchIntent AsSearch() => Steps is [{ Location: CardLocation.Deck, Count: 1, OptionalDescription: null } step]
        ? new(SourceCode, Description, step.Targets) : null;
}
