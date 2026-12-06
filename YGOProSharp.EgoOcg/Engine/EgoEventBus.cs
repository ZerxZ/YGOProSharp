using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

public readonly record struct EgoRuleEvent(
    EgoEffectCode Code,
    int TriggerPlayer,
    EgoCard? SubjectCard,
    EgoReason Reason,
    EgoEffect? ReasonEffect = null,
    int ReasonPlayer = 0);

/// <summary>
/// 规则级事件总线：收集召唤成功、反转、送墓、破坏、攻击宣言等规则事件，
/// 按回合玩家优先顺序扫描双方符合条件的 <c>TriggerOptional</c> / <c>TriggerForced</c> / <c>Flip</c> 诱发效果并开启诱发连锁窗口。
/// </summary>
internal sealed class EgoEventBus(EgoDuel duel)
{
    private readonly Queue<EgoRuleEvent> _pendingEvents = new();

    public bool HasPendingEvents => _pendingEvents.Count > 0;

    public void Raise(
        EgoEffectCode code,
        int triggerPlayer,
        EgoCard? subjectCard = null,
        EgoReason reason = EgoReason.None,
        EgoEffect? reasonEffect = null,
        int? reasonPlayer = null)
    {
        if (duel.IsEnded)
            return;
        EgoChainLink? activeLink = duel.Chains.ActiveContextLink;
        EgoEffect? resolvedEffect = reasonEffect ?? activeLink?.Effect ?? subjectCard?.ReasonEffect;
        int resolvedReasonPlayer = reasonPlayer ?? activeLink?.TriggerPlayer ?? subjectCard?.ReasonPlayer ?? triggerPlayer;
        _pendingEvents.Enqueue(new EgoRuleEvent(code, triggerPlayer, subjectCard, reason, resolvedEffect, resolvedReasonPlayer));
        duel.NotifyRelicEvent(code, triggerPlayer, subjectCard, reason);
    }

    public void Clear() => _pendingEvents.Clear();

    /// <summary>
    /// 消费挂起的规则事件队列，若检测到可诱发效果则自动发起连锁选择或强制发动，返回是否已进入诱发处理。
    /// </summary>
    public bool TryProcessPendingTriggers(EgoChainContinuation continuation)
    {
        if (duel.IsEnded || duel.CurrentChain.Count > 0 || _pendingEvents.Count == 0)
            return false;

        List<EgoRuleEvent> batch = [];
        while (_pendingEvents.Count > 0)
            batch.Add(_pendingEvents.Dequeue());

        // 回合玩家优先（SEGOC 基本顺序）
        int[] playerOrder = [duel.TurnPlayer, 1 - duel.TurnPlayer];
        List<(int Player, EgoEffect Effect, bool IsForced, EgoTriggerEventContext TriggerCtx)> candidates = [];

        foreach (int player in playerOrder)
        {
            EgoPlayerField field = duel.Players[player];
            foreach (EgoCard card in field.EnumerateActivatableZones())
            {
                for (int i = 0; i < card.Effects.Count; i++)
                {
                    EgoEffect eff = card.Effects[i];
                    if (!eff.IsActive)
                        continue;

                    bool isForced = (eff.Type & (EgoEffectType.TriggerForced | EgoEffectType.QuickForced)) != 0 ||
                                    ((eff.Type & EgoEffectType.Flip) != 0 && (eff.Type & EgoEffectType.TriggerOptional) == 0);
                    bool isEventBoundManual =
                        (eff.Type & (EgoEffectType.Activate | EgoEffectType.QuickOptional)) != 0 &&
                        eff.Code != EgoEffectCode.None &&
                        eff.Code != EgoEffectCode.FreeChain;
                    bool isOptional = (eff.Type & EgoEffectType.TriggerOptional) != 0 || isEventBoundManual;
                    if (!isForced && !isOptional)
                        continue;

                    EgoGroup matchedGroup = new();
                    int matchedEventPlayer = player;
                    EgoReason matchedReason = EgoReason.None;
                    EgoEffect? matchedReasonEffect = null;
                    int matchedReasonPlayer = player;
                    bool matched = false;

                    foreach (EgoRuleEvent ev in batch)
                    {
                        bool codeMatches = eff.Code == ev.Code ||
                            ((eff.Type & EgoEffectType.Flip) != 0 && ev.Code == EgoEffectCode.EventFlip);
                        if (!codeMatches)
                            continue;
                        // 单卡自身诱发（Single / Flip）仅匹配事件主卡自身；场地诱发（Field）匹配全局事件
                        if ((eff.Type & (EgoEffectType.Single | EgoEffectType.Flip)) != 0 && !ReferenceEquals(ev.SubjectCard, card))
                            continue;
                        if (ev.SubjectCard is not null)
                            matchedGroup.AddCard(ev.SubjectCard);
                        matchedEventPlayer = ev.TriggerPlayer;
                        matchedReason = ev.Reason;
                        if (ev.ReasonEffect is not null)
                            matchedReasonEffect = ev.ReasonEffect;
                        matchedReasonPlayer = ev.ReasonPlayer;
                        matched = true;
                    }

                    if (!matched)
                        continue;

                    EgoTriggerEventContext triggerCtx = new(matchedGroup, matchedEventPlayer, 0, matchedReasonEffect, matchedReason, matchedReasonPlayer);
                    if (!duel.Chains.CanTriggerEffect(player, card, eff, triggerCtx))
                        continue;

                    candidates.Add((player, eff, isForced, triggerCtx));
                }
            }
        }

        if (candidates.Count == 0)
            return false;

        // 优先强制诱发；否则向第一个拥有可选诱发的玩家发出 SelectChain 提示
        var forced = candidates.FirstOrDefault(static c => c.IsForced);
        if (forced.Effect is not null)
        {
            duel.Chains.BeginActivateEffect(forced.Effect, forced.Player, continuation, fallbackPrompt: null, forced.TriggerCtx);
            return true;
        }

        int promptPlayer = candidates[0].Player;
        List<EgoEffect> playerEffects = [];
        List<EgoTriggerEventContext> playerTriggerCtxs = [];
        for (int i = 0; i < candidates.Count; i++)
        {
            if (candidates[i].Player == promptPlayer)
            {
                playerEffects.Add(candidates[i].Effect);
                playerTriggerCtxs.Add(candidates[i].TriggerCtx);
            }
        }
        duel.IssuePrompt(new EgoChainPrompt(promptPlayer, playerEffects, continuation, playerTriggerCtxs));
        return true;
    }
}
