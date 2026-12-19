using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>主要阶段的主动发动或召唤成功后的诱发效果。可依次指定弃牌、取对象、结算选卡，每种最多一步。</summary>
public sealed class BotEffectPlan
{
    public int SourceCode { get; }
    public CardLocation SourceLocation { get; }
    public int? Description { get; }
    public int Score { get; }
    public ImmutableArray<BotEffectStep> Steps { get; }
    public Func<BotObservation, bool> CanStart { get; init; }
    public BotInterruptionRisk Risk { get; init; }
    private BotFollowUps FollowUps { get; init; } = new();
    private BotFollowUps Alternatives { get; init; } = new();

    public BotEffectPlan(int sourceCode, CardLocation sourceLocation, int? description, int score,
        params BotEffectStep[] steps)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceCode);
        if (sourceLocation is not (CardLocation.Hand or CardLocation.SpellZone or CardLocation.MonsterZone))
            throw new ArgumentOutOfRangeException(nameof(sourceLocation));
        if (sourceLocation != CardLocation.Hand && description == null)
            throw new ArgumentException("场上发动必须指定效果描述。", nameof(description));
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

    /// <summary>返回新计划。检索或苏生成功后，下一次自由行动可在这些后续效果中重新选择。</summary>
    public BotEffectPlan Then(params BotEffectPlan[] plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (plans.Length == 0 || plans.Any(plan => plan == null))
            throw new ArgumentException("至少需要一个有效的后续效果。", nameof(plans));
        return WithFollowUps(FollowUps with { Effects = FollowUps.Effects.AddRange(plans) });
    }

    /// <summary>检索或苏生后，仅在下一次自由行动考虑这些召唤。</summary>
    public BotEffectPlan ThenSummon(params BotSummonPlan[] plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (plans.Length == 0 || plans.Any(plan => plan == null))
            throw new ArgumentException("至少需要一个有效的召唤计划。", nameof(plans));
        return WithFollowUps(FollowUps with { Summons = FollowUps.Summons.AddRange(plans) });
    }

    private BotEffectPlan WithFollowUps(BotFollowUps next)
    {
        if (Steps[^1].Timing != BotEffectTiming.Resolution || Steps[^1].Materials != null)
            throw new InvalidOperationException("后续效果需要可确认的检索或苏生结果。");

        return Copy(next, Alternatives);
    }

    /// <summary>从当前效果的有效选卡组合中，优先保留下一步所需的资源。</summary>
    public BotEffectPlan PlanAhead()
    {
        if (FollowUps.IsEmpty)
            throw new InvalidOperationException("请先用 Then 或 ThenSummon 指定要保留资源的后续计划。");
        return Copy(FollowUps with { PlanResources = true }, Alternatives);
    }

    /// <summary>仅在本环明确被无效且连锁结束后，下一次自由行动才考虑备用效果。</summary>
    public BotEffectPlan OnInterrupted(params BotEffectPlan[] plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (plans.Length == 0 || plans.Any(plan => plan == null))
            throw new ArgumentException("至少需要一个有效的备用效果。", nameof(plans));
        return Copy(FollowUps, Alternatives with { Effects = Alternatives.Effects.AddRange(plans) });
    }

    /// <summary>本环被无效后，下一次自由行动可改走召唤路线。</summary>
    public BotEffectPlan SummonOnInterrupted(params BotSummonPlan[] plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (plans.Length == 0 || plans.Any(plan => plan == null))
            throw new ArgumentException("至少需要一个有效的备用召唤。", nameof(plans));
        return Copy(FollowUps, Alternatives with { Summons = Alternatives.Summons.AddRange(plans) });
    }

    private BotEffectPlan Copy(BotFollowUps next, BotFollowUps alternatives) =>
        new(SourceCode, SourceLocation, Description, Score, [.. Steps])
        {
            CanStart = CanStart,
            Risk = Risk,
            FollowUps = next,
            Alternatives = alternatives
        };

    internal BotEffectIntent Propose(BotObservation board, BotAction action) =>
        Matches(board, action) ? Prepare(board, action.Description) : null;

    internal BotEffectIntent Prepare(BotObservation board, int? description)
    {
        if (CanStart?.Invoke(board) == false)
            return null;
        var steps = PrepareSteps(board);
        if (steps.IsDefault)
            return null;
        if (FollowUps.PlanResources)
        {
            var planner = new BotResourcePlanner(FollowUps, steps[^1], SourceLocation == CardLocation.Hand ? SourceCode : 0,
                board.Hand.Count(code => code == SourceCode));
            steps = [.. steps.Select(step => step.Timing == BotEffectTiming.Target ? step : step.WithPlanner(planner))];
        }
        return new(SourceCode, SourceLocation, description, steps)
        {
            FollowUps = FollowUps,
            Interrupted = Alternatives.IsEmpty ? null : new BotContinuation(board, Alternatives)
        };
    }

    // 预估只核对可见资源。用户条件和脚本在真实合法菜单中执行一次。
    internal bool HasResources(BotObservation board) => HasSource(board) && !PrepareSteps(board).IsDefault;

    private ImmutableArray<BotEffectStep> PrepareSteps(BotObservation board)
    {
        var result = ImmutableArray.CreateBuilder<BotEffectStep>(Steps.Length);
        List<int> costs = null;
        foreach (var step in Steps)
        {
            var prepared = step.Timing == BotEffectTiming.Cost
                ? PrepareDiscard(board, step, out costs)
                : step.PrepareSelection(board, costs);
            if (prepared == null)
                return default;
            result.Add(prepared);
        }
        return result.MoveToImmutable();
    }

    private BotEffectStep PrepareDiscard(BotObservation board, BotEffectStep step, out List<int> costs)
    {
        costs = new List<int>();
        var requirements = BotDiscardRequirements.Create(Steps, board.Graveyard);
        foreach (int code in step.Targets)
        {
            if (step.MaxCount == 1 && requirements?.CanPayAlone(code) == false)
                continue;

            // 从手牌发动时必须给发动卡留出一张。
            int available = board.Hand.Count(id => id == code);
            if (SourceLocation == CardLocation.Hand && SourceCode == code)
                available--;
            int copies = Math.Min(available, step.DistinctCodes ? 1 : step.MaxCount);
            for (int i = 0; i < copies; i++)
                costs.Add(code);
        }

        if (costs.Count < step.MinCount)
            return null;
        // 单张代价已逐张筛选，多张代价还要验证组合。真正选卡时用当次候选重新求解。
        if (step.MaxCount == 1)
            requirements = null;
        else if (requirements != null && requirements.Choose(costs, step.Size) == null)
            return null;
        return step.WithTargets([.. costs.Distinct()], requirements);
    }

    private bool Matches(BotObservation board, BotAction action)
    {
        return board.Chain == null && board.Selection == null && board.IsMyTurn && board.Phase is DuelPhase.Main1 or DuelPhase.Main2
            && action is { Kind: BotActionKind.Activate, IsOpponent: false }
            && action.CardCode == SourceCode && action.Location == SourceLocation
            && (!Description.HasValue || Description == action.Description)
            && HasSource(board);
    }

    private bool HasSource(BotObservation board) => SourceLocation switch
    {
        CardLocation.Hand => board.Hand.Contains(SourceCode),
        CardLocation.SpellZone => board.SpellsAndTraps.Contains(SourceCode),
        _ => board.Monsters.Any(m => m.Code == SourceCode && (m.Position & CardPosition.FaceUp) != 0)
    };
}

/// <summary>本次发动可行的步骤。各客户端分别记录进度，不修改计划或意图。</summary>
public sealed record BotEffectIntent(int SourceCode, CardLocation SourceLocation, int? Description,
    ImmutableArray<BotEffectStep> Steps)
{
    internal BotFollowUps FollowUps { get; init; } = new();

    /// <summary>独立宿主仅在确认本环被无效、连锁结束后传给下一次 Decide。</summary>
    public BotContinuation Interrupted { get; internal init; }

    /// <summary>仅在结算选卡时调用。后续计划须等本环正常结算且连锁结束后，交给下一次主要阶段行动。</summary>
    public ImmutableArray<int>? PickResolution(BotObservation board, ReadOnlySpan<BotAction> cards,
        out BotContinuation continuation)
    {
        continuation = null;
        if (Steps.IsDefaultOrEmpty || Steps[^1].Timing != BotEffectTiming.Resolution)
            return null;
        var step = Steps[^1];
        var indices = step.PickMany(board, cards);
        if (!FollowUps.IsEmpty && indices is { } selected)
            continuation = new BotContinuation(board, step.Location, cards, selected, FollowUps);
        return indices;
    }

    internal BotSearchIntent AsSearch() => Steps is [{ Location: CardLocation.Deck, MaxCount: 1, OptionalDescription: null } step]
        ? new BotSearchIntent(SourceCode, Description, step.Targets) { Prepared = FollowUps.PlanResources ? step : null }
        : null;
}
