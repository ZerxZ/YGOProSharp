using System.Collections.Immutable;

namespace WindBot;

/// <summary>只对单个候选评分。返回 null 表示这项战术不适用。</summary>
public delegate int? BotSkill(BotObservation board, BotAction action);

/// <summary>纯 C# 决策入口。由调用方提供可见局面和合法候选，不做 I/O 或提交操作。</summary>
public sealed class WindBotPlayer
{
    private readonly BotSkill[] _skills;
    private readonly ImmutableArray<BotEffectPlan> _plans = [];

    private readonly ImmutableArray<BotSummonPlan> _summons = [];

    private readonly BotBattlePlan _battle;

    private WindBotPlayer(BotSkill[] skills, ImmutableArray<BotEffectPlan> plans, ImmutableArray<BotSummonPlan> summons,
        BotBattlePlan battle)
    {
        _skills = skills;
        _plans = plans;
        _summons = summons;
        _battle = battle;
    }

    /// <summary>追加评分回调，保留已经声明的检索、召唤和战斗计划。</summary>
    public WindBotPlayer WithSkills(params BotSkill[] skills)
    {
        ArgumentNullException.ThrowIfNull(skills);
        if (skills.Any(skill => skill == null))
            throw new ArgumentException("战术不能为空。", nameof(skills));
        return new([.. _skills, .. skills], _plans, _summons, _battle);
    }

    /// <summary>启用按可见战斗数值规划的攻击策略。与其他战术按分数竞争。</summary>
    public WindBotPlayer WithBattlePlan(BotBattlePlan plan) =>
        new(_skills, _plans, _summons, plan ?? throw new ArgumentNullException(nameof(plan)));

    /// <summary>创建新策略。只共享无状态配置，计划进度由各自对局保存。</summary>
    public WindBotPlayer WithSearchPlans(params BotSearchPlan[] plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (plans.Any(plan => plan == null))
            throw new ArgumentException("检索计划不能为空。", nameof(plans));
        return new(_skills, _plans.AddRange(plans.Select(plan => plan.AsEffectPlan())), _summons, _battle);
    }

    /// <summary>按注册顺序加入可复用的多步效果。原策略保持不变。</summary>
    public WindBotPlayer WithEffectPlans(params BotEffectPlan[] plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (plans.Any(plan => plan == null))
            throw new ArgumentException("效果计划不能为空。", nameof(plans));
        return new(_skills, _plans.AddRange(plans), _summons, _battle);
    }

    /// <summary>注册可重复参与主要阶段评分的召唤计划。</summary>
    public WindBotPlayer WithSummonPlans(params BotSummonPlan[] plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (plans.Any(plan => plan == null))
            throw new ArgumentException("召唤计划不能为空。", nameof(plans));
        return new(_skills, _plans, _summons.AddRange(plans), _battle);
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
    public BotDecision? Decide(BotObservation board, ReadOnlySpan<BotAction> candidates, BotContinuation continuation) =>
        Choose(board, candidates, continuation, null, -1);

    /// <summary>宿主确认召唤成功后，仅在该次诱发询问传入召唤计划和实际格位。与其他连锁战术一起评分。</summary>
    public BotDecision? DecideTrigger(BotObservation board, ReadOnlySpan<BotAction> candidates,
        BotSummonPlan summoned, int slot)
    {
        ArgumentNullException.ThrowIfNull(summoned);
        if (slot is < 0 or > 6)
            throw new ArgumentOutOfRangeException(nameof(slot));
        if (board?.Chain == null)
            throw new ArgumentException("诱发询问需要提供 Chain。", nameof(board));
        foreach (var action in candidates)
        {
            if (action.Kind != BotActionKind.Chain
                && !(action.Kind == BotActionKind.PassChain && board.Chain.Value.CanPass))
                throw new ArgumentException("只能传入当前窗口允许的连锁或放弃动作。", nameof(candidates));
        }
        return Choose(board, candidates, null, summoned, slot);
    }

    private BotDecision? Choose(BotObservation board, ReadOnlySpan<BotAction> candidates,
        BotContinuation continuation, BotSummonPlan summoned, int slot)
    {
        ArgumentNullException.ThrowIfNull(board);
        var next = continuation?.AvailablePlans(board);
        var effects = Combine(next?.Effects ?? [], _plans);
        var summons = Combine(next?.Summons ?? [], _summons);
        var battle = _battle?.Decide(board, candidates);
        BotDecision? best = null;
        for (int index = 0; index < candidates.Length; ++index)
        {
            var action = candidates[index];
            if (Score(board, action) is int score && (best is null || score > best.Value.Score))
                best = new BotDecision(index, score);
            if (battle is { } choice && choice.ActionIndex == index && (best == null || choice.Score > best.Value.Score))
                best = choice;

            if (action.Kind is BotActionKind.Summon or BotActionKind.SpecialSummon)
            {
                foreach (var plan in summons)
                {
                    if (action.CardCode != plan.Code || action.Kind != plan.Kind)
                        continue;
                    int adjusted = plan.Risk?.Adjust(board, plan.Score) ?? plan.Score;
                    if ((best == null || adjusted > best.Value.Score) && plan.Matches(board, action))
                        best = new BotDecision(index, adjusted) { Summon = plan };
                }
            }
            else if (action.Kind == BotActionKind.Activate)
            {
                foreach (var plan in effects)
                {
                    if (action.CardCode == plan.SourceCode)
                        ConsiderEffect(plan, action, index);
                }
            }
            else if (summoned?.MatchesTrigger(board, action, slot) == true)
                ConsiderEffect(summoned.Trigger, action, index);
        }
        return best;

        void ConsiderEffect(BotEffectPlan plan, BotAction action, int index)
        {
            int adjusted = plan.Risk?.Adjust(board, plan.Score) ?? plan.Score;
            if (best.HasValue && best.Value.Score >= adjusted)
                return;
            var intent = summoned == null ? plan.Propose(board, action) : plan.Prepare(board, plan.Description);
            if (intent != null)
                best = new BotDecision(index, adjusted) { Effect = intent, Search = intent.AsSearch() };
        }
    }

    private static ImmutableArray<T> Combine<T>(ImmutableArray<T> next, ImmutableArray<T> registered) =>
        next.IsEmpty ? registered : [.. next.Concat(registered).Distinct()];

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

        int take = selection.Stepwise ? 1 : Math.Max(1, selection.Min);
        // 单选只跟踪最高分。多选只排索引和分数，不为每张卡携带效果、召唤和战斗计划。
        int capacity = take == 1 ? 0 : candidates.Length;
        Span<RankedCard> ranked = capacity <= 128 ? stackalloc RankedCard[capacity] : new RankedCard[capacity];
        int count = 0;
        RankedCard best = default;
        for (int i = 0; i < candidates.Length; ++i)
        {
            if (candidates[i].Kind != BotActionKind.SelectCard)
                throw new ArgumentException("只能传入选卡候选。", nameof(candidates));
            if (Score(board, candidates[i]) is not int score)
                continue;
            if (take > 1)
                ranked[count] = new(i, score);
            else if (count == 0 || score > best.Score)
                best = new(i, score);
            count++;
        }

        int? stopScore = selection.StopKind is { } stop ? Score(board, new(stop)) : null;
        if (count < take || (!selection.Stepwise && take > selection.Max))
            return stopScore.HasValue ? ImmutableArray<int>.Empty : null;
        if (take == 1)
            return stopScore > best.Score ? ImmutableArray<int>.Empty : [best.Index];

        ranked[..count].Sort();
        if (stopScore > ranked[0].Score)
            return ImmutableArray<int>.Empty;
        var result = ImmutableArray.CreateBuilder<int>(take);
        for (int i = 0; i < take; i++)
            result.Add(ranked[i].Index);
        return result.MoveToImmutable();
    }

    private readonly record struct RankedCard(int Index, int Score) : IComparable<RankedCard>
    {
        public int CompareTo(RankedCard other) =>
            Score != other.Score ? other.Score.CompareTo(Score) : Index.CompareTo(other.Index);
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
