using System.Collections.Immutable;

namespace WindBot;

/// <summary>只对单个候选评分。返回 null 表示这项战术不适用。</summary>
public delegate int? BotSkill(BotObservation board, BotAction action);

/// <summary>纯 C# 决策入口。由调用方提供可见局面和合法候选，不做 I/O 或提交操作。</summary>
public sealed class WindBotPlayer
{
    private readonly BotSkill[] _skills;
    private readonly ImmutableArray<BotEffectPlan> _plans = [];

    private WindBotPlayer(BotSkill[] skills, ImmutableArray<BotEffectPlan> plans)
    {
        _skills = skills;
        _plans = plans;
    }

    /// <summary>创建新策略。只共享无状态配置，计划进度由各自对局保存。</summary>
    public WindBotPlayer WithSearchPlans(params BotSearchPlan[] plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (plans.Any(plan => plan == null))
            throw new ArgumentException("检索计划不能为空。", nameof(plans));
        return new(_skills, _plans.AddRange(plans.Select(plan => plan.AsEffectPlan())));
    }

    /// <summary>按注册顺序加入可复用的多步效果。原策略保持不变。</summary>
    public WindBotPlayer WithEffectPlans(params BotEffectPlan[] plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (plans.Any(plan => plan == null))
            throw new ArgumentException("效果计划不能为空。", nameof(plans));
        return new(_skills, _plans.AddRange(plans));
    }

    public WindBotPlayer(params BotSkill[] skills)
    {
        ArgumentNullException.ThrowIfNull(skills);
        if (skills.Any(skill => skill is null))
            throw new ArgumentException("战术不能为空。", nameof(skills));
        _skills = [.. skills];
    }

    /// <summary>采用最高分，平分保留候选顺序。没有建议时返回 null，由宿主决定回退策略。</summary>
    public BotDecision? Decide(BotObservation board, ReadOnlySpan<BotAction> candidates) =>
        Decide(board, candidates, null);

    /// <summary>仅在本次自由行动加入已满足的后续效果。所有动作重新评分，不缓存旧局面的选择。</summary>
    public BotDecision? Decide(BotObservation board, ReadOnlySpan<BotAction> candidates, BotContinuation continuation)
    {
        ArgumentNullException.ThrowIfNull(board);
        var plans = _plans;
        if (continuation?.AvailablePlans(board) is { IsEmpty: false } next)
            plans = [.. next.Concat(_plans).Distinct()];

        BotDecision? best = null;
        for (int index = 0; index < candidates.Length; ++index)
        {
            var action = candidates[index];
            if (Score(board, action) is int score && (best is null || score > best.Value.Score))
                best = new BotDecision(index, score);

            if (action.Kind != BotActionKind.Activate)
                continue;
            foreach (var plan in plans)
            {
                if (best.HasValue && best.Value.Score >= plan.Score)
                    continue;
                if (plan.Propose(board, action) is { } effect)
                    best = new BotDecision(index, plan.Score) { Effect = effect, Search = effect.AsSearch() };
            }
        }
        return best;
    }

    /// <summary>
    /// 仅在对应连锁环结算时调用。问题不匹配返回 null，目标不足返回 false。
    /// 没有评分或同分时按计划继续。调用方自行记录本次回答，不能反复执行评分。
    /// </summary>
    public bool? DecideOptional(BotObservation board, BotEffectIntent intent, int description)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(intent);
        if (intent.Steps.IsDefaultOrEmpty || intent.Steps[^1].OptionalDescription != description)
            return null;
        if (intent.Steps[^1].PrepareSelection(board) == null)
            return false;

        var accept = new BotAction(BotActionKind.AcceptEffect, intent.SourceCode, Description: description)
            { Location = intent.SourceLocation, IsOpponent = false };
        int? yes = Score(board, accept);
        int? no = Score(board, accept with { Kind = BotActionKind.DeclineEffect });
        return no == null || yes >= no;
    }

    /// <summary>
    /// 仅传入 SelectCard 候选。按分数降序选择满足下限的最少张数，平分保留输入顺序。
    /// null 表示交给原执行器，空数组表示明确取消或完成。不会为凑数选中未评分的卡。
    /// </summary>
    public ImmutableArray<int>? DecideCards(BotObservation board, ReadOnlySpan<BotAction> candidates)
    {
        ArgumentNullException.ThrowIfNull(board);
        if (board.Selection is not { } selection)
            throw new ArgumentException("选卡需要提供 Selection。", nameof(board));
        if (selection.Min < 0 || selection.Max < selection.Min)
            throw new ArgumentOutOfRangeException(nameof(board), "选卡数量范围无效。");

        var ranked = new List<BotDecision>();
        for (int i = 0; i < candidates.Length; ++i)
        {
            if (candidates[i].Kind != BotActionKind.SelectCard)
                throw new ArgumentException("只能传入选卡候选。", nameof(candidates));
            if (Score(board, candidates[i]) is int score)
                ranked.Add(new(i, score));
        }
        int? stopScore = selection.StopKind is { } stop ? Score(board, new(stop)) : null;
        int take = selection.Stepwise ? 1 : Math.Max(1, selection.Min);
        if (ranked.Count < take || (!selection.Stepwise && take > selection.Max))
            return stopScore.HasValue ? ImmutableArray<int>.Empty : null;

        ranked.Sort(static (a, b) => a.Score != b.Score
            ? b.Score.CompareTo(a.Score) : a.ActionIndex.CompareTo(b.ActionIndex));
        if (stopScore > ranked[0].Score)
            return ImmutableArray<int>.Empty;
        return [.. ranked.Take(take).Select(choice => choice.ActionIndex)];
    }

    private int? Score(BotObservation board, BotAction action)
    {
        int? best = null;
        foreach (var skill in _skills)
        {
            if (skill(board, action) is int score && (best is null || score > best.Value))
                best = score;
        }
        return best;
    }
}
