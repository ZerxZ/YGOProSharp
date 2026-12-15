using System.Collections.Immutable;

namespace WindBot.Game;

/// <summary>仅在真正执行时返回选择。预览和错误均交还旧执行器，绝不重试有副作用的回调。</summary>
internal sealed class StrategyEvaluator(WindBotPlayer player, Action<BotSuggestion> preview)
{
    internal EffectPlanTracker EffectPlans { get; } = new();

    internal BotDecision? Decide(BotObservation board, ReadOnlySpan<BotAction> actions,
        BotContinuation continuation = null, SummonTracker.Trigger trigger = null)
    {
        try
        {
            var decision = trigger == null ? player.Decide(board, actions, continuation)
                : player.DecideTrigger(board, actions, trigger.Plan, trigger.Slot);
            if (decision is not { } choice)
                return null;
            if (preview == null)
            {
                if (choice.Effect != null)
                    EffectPlans.Propose(choice.Effect, actions[choice.ActionIndex].MonsterSlot);
                return choice;
            }
            preview(new(board, [actions[choice.ActionIndex]])
                { Search = choice.Search, Effect = choice.Effect, Summon = choice.Summon, Attack = choice.Attack });
        }
        catch (Exception ex)
        {
            ReportError(ex);
        }
        return null;
    }

    // 单条必发可能跳过询问。只准备它的选卡，不重复调用连锁评分。
    internal void BindAutomatic(BotObservation board, SummonTracker.Trigger trigger)
    {
        try
        {
            var plan = trigger.Plan.Trigger;
            if (preview == null && plan.Prepare(board, plan.Description) is { } intent)
                EffectPlans.Propose(intent, trigger.Slot);
        }
        catch (Exception ex)
        {
            ReportError(ex);
        }
    }

    internal bool? DecideOptional(BotObservation board, BotEffectIntent intent, int description)
    {
        try
        {
            return player.DecideOptional(board, intent, description);
        }
        catch (Exception ex)
        {
            ReportError(ex);
            return null;
        }
    }

    internal ImmutableArray<int>? DecideCards(BotObservation board, BotAction[] cards)
    {
        try
        {
            if (player.DecideCards(board, cards) is not { } indices)
                return null;
            if (preview == null)
                return indices;
            preview(new(board, indices.IsEmpty
                ? [new BotAction(board.Selection.Value.StopKind.Value)]
                : [.. indices.Select(i => cards[i])]));
        }
        catch (Exception ex)
        {
            ReportError(ex);
        }
        return null;
    }

    private static void ReportError(Exception error) =>
        Logger.WriteErrorLine($"战术评分或预览失败，回退卡组执行器。{error.GetType().Name}");
}
