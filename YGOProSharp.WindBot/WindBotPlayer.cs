namespace WindBot;

/// <summary>只对单个候选评分。返回 null 表示这项战术不适用。</summary>
public delegate int? BotSkill(BotObservation board, BotAction action);

/// <summary>纯 C# 决策入口。由调用方提供可见局面和合法候选，不做 I/O 或提交操作。</summary>
public sealed class WindBotPlayer
{
    private readonly BotSkill[] _skills;

    public WindBotPlayer(params BotSkill[] skills)
    {
        ArgumentNullException.ThrowIfNull(skills);
        if (skills.Any(skill => skill is null))
            throw new ArgumentException("战术不能为空。", nameof(skills));
        _skills = [.. skills];
    }

    /// <summary>采用最高分，平分保留候选顺序。没有建议时返回 null，由宿主决定回退策略。</summary>
    public BotDecision? Decide(BotObservation board, ReadOnlySpan<BotAction> candidates)
    {
        ArgumentNullException.ThrowIfNull(board);
        BotDecision? best = null;
        for (int index = 0; index < candidates.Length; ++index)
        {
            foreach (var skill in _skills)
            {
                if (skill(board, candidates[index]) is not int score)
                    continue;
                if (best is null || score > best.Value.Score)
                    best = new BotDecision(index, score);
            }
        }
        return best;
    }
}
