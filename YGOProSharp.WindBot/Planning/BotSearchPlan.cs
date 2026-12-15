using System.Collections.Immutable;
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
    public BotInterruptionRisk Risk { get; init; }

    public BotSearchPlan(int sourceCode, int score, params int[] targets)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceCode);
        Targets = BotEffectStep.Priorities(targets);
        SourceCode = sourceCode;
        Score = score;
    }

    /// <summary>将检索与下一次主要阶段可发动的效果组合为新计划。</summary>
    public BotEffectPlan Then(params BotEffectPlan[] plans) => AsEffectPlan().Then(plans);

    public BotEffectPlan ThenSummon(params BotSummonPlan[] plans) => AsEffectPlan().ThenSummon(plans);

    internal BotEffectPlan AsEffectPlan() =>
        new(SourceCode, CardLocation.Hand, Description, Score, BotEffectStep.FromSearch(Targets))
        {
            CanStart = CanStart,
            Risk = Risk
        };
}

/// <summary>一次发动对应的检索意图。独立宿主应只在这次效果实际结算时调用 Pick。</summary>
public sealed record BotSearchIntent(int SourceCode, int? Description, ImmutableArray<int> Targets)
{
    /// <summary>返回合法候选的下标，目标已消失或询问不匹配时返回 null。</summary>
    public int? Pick(BotObservation board, ReadOnlySpan<BotAction> cards) =>
        BotEffectStep.FromSearch(Targets).Pick(board, cards);
}
