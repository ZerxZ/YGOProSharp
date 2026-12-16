using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

public readonly record struct EgoRuleEvent(
    EgoEffectCode Code,
    int TriggerPlayer,
    EgoCard? SubjectCard,
    EgoReason Reason,
    EgoEffect? ReasonEffect = null,
    int ReasonPlayer = 0,
    EgoGroup? EventGroup = null,
    int EventValue = 0,
    uint StepStamp = 0);

/// <summary>
/// 规则级事件总线：
/// 1) 同步结算永续事件型效果（<c>EFFECT_TYPE_CONTINUOUS</c>，如墓穴的指名者/无限泡影 <c>EVENT_CHAIN_SOLVING</c>、魔力指示物、延迟合并事件）；
/// 2) 维护动作步戳（<see cref="BeginActionStep"/>），精确判定选发「时（When）」诱发错过时点与「场合（If / EFFECT_FLAG_DELAY）」不卡时点；
/// 3) 完整实现 OCG 四桶 SEGOC（回合玩家必发 -> 非回合玩家必发 -> 回合玩家选发 -> 非回合玩家选发 -> 快速效果响应窗口）。
/// </summary>
internal sealed class EgoEventBus(EgoDuel duel)
{
    private readonly record struct SegocEntry(
        int Player,
        EgoEffect Effect,
        bool IsForced,
        EgoTriggerEventContext TriggerCtx);

    private readonly Queue<EgoRuleEvent> _pendingEvents = new();
    private readonly List<EgoRuleEvent> _recentEvents = [];
    private readonly List<SegocEntry>[] _segocBuckets = [[], [], [], []];
    private readonly HashSet<EgoEffect> _solvingContinuous = new(ReferenceEqualityComparer.Instance);

    private uint _currentStepStamp = 1;
    private int _compoundOpDepth;
    private bool _suppressStampAdvance;
    private bool _segocActive;
    private int _segocBucketIndex;
    private EgoChainContinuation _segocContinuation;

    public event Action<EgoRuleEvent>? EventRaised;

    public bool HasPendingEvents => _pendingEvents.Count > 0;
    public bool HasActiveSegoc => _segocActive;
    public uint CurrentStepStamp => _currentStepStamp;

    /// <summary>标记一个新的独立规则动作步骤开始（用于选发「时」诱发的最后一步时点判定）。</summary>
    public void BeginActionStep()
    {
        if (_compoundOpDepth == 0 && !_suppressStampAdvance)
            unchecked { _currentStepStamp++; }
    }

    /// <summary>进入复合动作（如 <c>Destroy</c> 内部调用 <c>SendToGrave</c>），保持同一动作步戳。</summary>
    public void EnterCompoundAction()
    {
        if (_compoundOpDepth == 0 && !_suppressStampAdvance)
            unchecked { _currentStepStamp++; }
        _compoundOpDepth++;
    }

    public void ExitCompoundAction()
    {
        if (_compoundOpDepth > 0)
            _compoundOpDepth--;
    }

    public void SetSuppressStampAdvance(bool suppress) => _suppressStampAdvance = suppress;

    public void Raise(
        EgoEffectCode code,
        int triggerPlayer,
        EgoCard? subjectCard = null,
        EgoReason reason = EgoReason.None,
        EgoEffect? reasonEffect = null,
        int? reasonPlayer = null,
        int eventValue = 0,
        bool continuousOnly = false)
    {
        EgoGroup? group = subjectCard is not null ? new EgoGroup([subjectCard]) : null;
        RaiseCore(code, triggerPlayer, subjectCard, group, reason, reasonEffect, reasonPlayer, eventValue, continuousOnly);
    }

    public void RaiseGroup(
        EgoEffectCode code,
        int triggerPlayer,
        EgoGroup? eventGroup,
        EgoReason reason = EgoReason.None,
        EgoEffect? reasonEffect = null,
        int? reasonPlayer = null,
        int eventValue = 0,
        bool continuousOnly = false)
    {
        EgoCard? first = eventGroup?.GetFirst();
        RaiseCore(code, triggerPlayer, first, eventGroup?.Clone(), reason, reasonEffect, reasonPlayer, eventValue, continuousOnly);
    }

    private void RaiseCore(
        EgoEffectCode code,
        int triggerPlayer,
        EgoCard? subjectCard,
        EgoGroup? eventGroup,
        EgoReason reason,
        EgoEffect? reasonEffect,
        int? reasonPlayer,
        int eventValue,
        bool continuousOnly)
    {
        if (duel.IsEnded)
            return;

        duel.RecordTiming(code, triggerPlayer);
        EgoChainLink? activeLink = duel.Chains.ActiveContextLink;
        EgoEffect? resolvedEffect = reasonEffect ?? duel.Chains.ReasonEffect ?? subjectCard?.ReasonEffect;
        int resolvedReasonPlayer = reasonPlayer ?? activeLink?.TriggerPlayer ?? subjectCard?.ReasonPlayer ?? triggerPlayer;

        EgoRuleEvent ev = new(
            code,
            triggerPlayer,
            subjectCard,
            reason,
            resolvedEffect,
            resolvedReasonPlayer,
            eventGroup,
            eventValue,
            _currentStepStamp);

        RememberRecentEvent(ev);
        EventRaised?.Invoke(ev);

        // 1. 立即同步执行匹配的永续事件型效果（EFFECT_TYPE_CONTINUOUS）
        SolveContinuousEvent(ev);

        if (duel.IsEnded)
            return;

        // 2. 非仅限永续的规则事件入队等待连锁结算后/自由时点触发诱发效果（SEGOC）
        bool isChainInternalOnly = continuousOnly ||
            code is EgoEffectCode.EventChainSolving or EgoEffectCode.EventChainSolved or
                    EgoEffectCode.EventChainActivating or EgoEffectCode.EventChainActivated or
                    EgoEffectCode.EventAdjust or EgoEffectCode.EventBreakEffect;
        if (!isChainInternalOnly)
            _pendingEvents.Enqueue(ev);
    }

    public bool TryGetMatchingEventInfo(EgoEffectCode code, EgoChainLink? activeLink, out EgoEffectContext? infoCtx)
    {
        if (activeLink is not null && activeLink.Effect.Code == code)
        {
            infoCtx = activeLink.Context;
            return true;
        }

        for (int i = _recentEvents.Count - 1; i >= 0; i--)
        {
            EgoRuleEvent ev = _recentEvents[i];
            if (ev.Code != code)
                continue;
            infoCtx = new EgoEffectContext
            {
                Duel = duel,
                Effect = ev.ReasonEffect ?? activeLink?.Effect ?? duel.CreateGlobalEffect(),
                Handler = ev.SubjectCard ?? activeLink?.Handler ?? duel.CreateGlobalEffect().Handler,
                TriggerPlayer = ev.TriggerPlayer,
                EventGroup = ev.EventGroup ?? (ev.SubjectCard is not null ? new EgoGroup([ev.SubjectCard]) : new EgoGroup()),
                EventPlayer = ev.TriggerPlayer,
                EventValue = ev.EventValue,
                ReasonEffect = ev.ReasonEffect,
                Reason = ev.Reason,
                ReasonPlayer = ev.ReasonPlayer
            };
            return true;
        }

        infoCtx = null;
        return false;
    }

    public void Clear()
    {
        _pendingEvents.Clear();
        _recentEvents.Clear();
        ResetSegocState();
    }

    private void ResetSegocState()
    {
        _segocActive = false;
        _segocBucketIndex = 0;
        for (int i = 0; i < _segocBuckets.Length; i++)
            _segocBuckets[i].Clear();
    }

    private void RememberRecentEvent(EgoRuleEvent ev)
    {
        if (_recentEvents.Count >= 32)
            _recentEvents.RemoveAt(0);
        _recentEvents.Add(ev);
    }

    private void SolveContinuousEvent(EgoRuleEvent ev)
    {
        int[] playerOrder = [duel.TurnPlayer, 1 - duel.TurnPlayer];
        List<(int Player, EgoCard Handler, EgoEffect Effect)> matches = [];

        // 1. 全局注册的 Continuous 效果（Duel.RegisterEffect，例如墓穴的指名者 EVENT_CHAIN_SOLVING）
        foreach (int player in playerOrder)
        {
            IReadOnlyList<EgoEffect> globals = duel.FieldEffects;
            for (int i = 0; i < globals.Count; i++)
            {
                EgoEffect eff = globals[i];
                if (!eff.IsActive || eff.FieldPlayer != player || (eff.Type & EgoEffectType.Continuous) == 0 || eff.IsProcedureCode)
                    continue;
                if (eff.Code != ev.Code)
                    continue;
                matches.Add((player, eff.Handler, eff));
            }
        }

        // 2. 卡片自身的 Single/Field Continuous 效果（如无限泡影纵列无效、魔力指示物、永续场地）
        foreach (int player in playerOrder)
        {
            foreach (EgoCard card in duel.Players[player].EnumerateActivatableZones())
            {
                for (int i = 0; i < card.Effects.Count; i++)
                {
                    EgoEffect eff = card.Effects[i];
                    if (!eff.IsActive || (eff.Type & EgoEffectType.Continuous) == 0 || eff.IsProcedureCode)
                        continue;
                    if (eff.Code != ev.Code)
                        continue;
                    if (!eff.IsInRange(card))
                        continue;
                    if (card.IsOnField && card.IsFaceDown && !eff.IsHasProperty(EgoEffectFlag.SetAvailable))
                        continue;
                    if (card.IsDisabled && !eff.IsHasProperty(EgoEffectFlag.CannotDisable))
                        continue;

                    bool isSingleOnly = (eff.Type & EgoEffectType.Single) != 0 && (eff.Type & EgoEffectType.Field) == 0;
                    if (isSingleOnly)
                    {
                        bool inSubject = ReferenceEquals(ev.SubjectCard, card) ||
                                         (ev.EventGroup is not null && ev.EventGroup.Contains(card));
                        if (!inSubject)
                            continue;
                    }

                    matches.Add((player, card, eff));
                }
            }
        }

        if (matches.Count == 0)
            return;

        EgoGroup sharedGroup = ev.EventGroup ?? (ev.SubjectCard is not null ? new EgoGroup([ev.SubjectCard]) : new EgoGroup());
        for (int i = 0; i < matches.Count && !duel.IsEnded; i++)
        {
            (int player, EgoCard handler, EgoEffect eff) = matches[i];
            if (!eff.IsActive || _solvingContinuous.Contains(eff))
                continue;
            if (!duel.Chains.CanUseEffectCountLimit(player, eff))
                continue;

            EgoEffectContext ctx = new()
            {
                Duel = duel,
                Effect = eff,
                Handler = handler,
                TriggerPlayer = player,
                EventGroup = sharedGroup.Clone(),
                EventPlayer = ev.TriggerPlayer,
                EventValue = ev.EventValue,
                ReasonEffect = ev.ReasonEffect,
                Reason = ev.Reason,
                ReasonPlayer = ev.ReasonPlayer,
                ChainLinkNumber = duel.CurrentChain.Count
            };

            _solvingContinuous.Add(eff);
            try
            {
                if (eff.Condition is not null && !eff.Condition(ctx))
                    continue;
                duel.Chains.RecordEffectUsage(player, eff);
                if (eff.Operation is not null)
                    eff.Operation(ctx);
                else if (eff.AsyncOperation is not null)
                {
                    // 连续效果在当前事件内同步执行，不能挂起正在等待它返回的连锁或战斗协程。
                    using var scope = new EgoInteractionGate.ImmediateScope(duel.Interactions);
                    ValueTask vt = eff.AsyncOperation(ctx, CancellationToken.None);
                    if (vt.IsCompleted)
                        vt.GetAwaiter().GetResult();
                    else
                        vt.AsTask().GetAwaiter().GetResult();
                }
            }
            finally
            {
                _solvingContinuous.Remove(eff);
            }
        }
    }

    /// <summary>
    /// 消费挂起的规则事件队列，按 OCG 四桶 SEGOC 顺序收集并逐桶构建诱发连锁。
    /// </summary>
    public bool TryProcessPendingTriggers(EgoChainContinuation continuation)
    {
        if (duel.IsEnded)
            return false;

        if (_segocActive)
            return AdvanceSegoc();

        if (duel.CurrentChain.Count > 0 || _pendingEvents.Count == 0)
            return false;

        List<EgoRuleEvent> batch = [];
        // 召唤无效窗口只处理宣言本身。上级召唤解放、手续素材等诱发要留到窗口结束。
        int pending = _pendingEvents.Count;
        for (int i = 0; i < pending; i++)
        {
            EgoRuleEvent next = _pendingEvents.Dequeue();
            if (continuation == EgoChainContinuation.NormalSummoning &&
                next.Code is not (EgoEffectCode.EventSummon or EgoEffectCode.EventSpSummon or EgoEffectCode.EventFlipSummon))
                _pendingEvents.Enqueue(next);
            else
                batch.Add(next);
        }
        if (batch.Count == 0)
            return false;

        uint latestStamp = _currentStepStamp;
        for (int i = 0; i < _segocBuckets.Length; i++)
            _segocBuckets[i].Clear();

        int tp = duel.TurnPlayer;
        int[] playerOrder = [tp, 1 - tp];

        for (int pIdx = 0; pIdx < 2; pIdx++)
        {
            int player = playerOrder[pIdx];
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

                    // 「时（When ... you can）」选发效果无 EFFECT_FLAG_DELAY 时，若事件并非最后一步发生则卡时点（Missed Timing）
                    bool canMissTiming = isOptional &&
                                         !isForced &&
                                         !eff.IsHasProperty(EgoEffectFlag.Delay) &&
                                         (eff.Type & EgoEffectType.Flip) == 0;

                    EgoGroup matchedGroup = new();
                    int matchedEventPlayer = player;
                    int matchedEventValue = 0;
                    EgoReason matchedReason = EgoReason.None;
                    EgoEffect? matchedReasonEffect = null;
                    int matchedReasonPlayer = player;
                    bool matched = false;
                    // Bucket 0: TP 必发 | Bucket 1: NTP 必发 | Bucket 2: TP 选发 | Bucket 3: NTP 选发
                    var bucket = _segocBuckets[isForced ? pIdx : 2 + pIdx];

                    foreach (EgoRuleEvent ev in batch)
                    {
                        bool codeMatches = eff.Code == ev.Code ||
                            ((eff.Type & EgoEffectType.Flip) != 0 && ev.Code == EgoEffectCode.EventFlip);
                        if (!codeMatches)
                            continue;

                        bool singleSelfOnly = (eff.Type & (EgoEffectType.Single | EgoEffectType.Flip)) != 0 &&
                                              (eff.Type & EgoEffectType.Field) == 0;
                        if (singleSelfOnly)
                        {
                            bool inSelf = ReferenceEquals(ev.SubjectCard, card) ||
                                          (ev.EventGroup is not null && ev.EventGroup.Contains(card));
                            if (!inSelf)
                                continue;
                        }

                        if (canMissTiming && ev.StepStamp < latestStamp)
                            continue;

                        // RDComplete 可在同一步让双方分别变动 LP。按每条事件的 ep/ev/re 判断，
                        // 不让最后一位玩家的数值覆盖前一位。每个效果仍只进入本次诱发队列一次。
                        if (ev.Code is EgoEffectCode.EventDamage or EgoEffectCode.EventRecover)
                        {
                            EgoTriggerEventContext change = new(ev.EventGroup?.Clone() ?? matchedGroup, ev.TriggerPlayer,
                                ev.EventValue, ev.ReasonEffect, ev.Reason, ev.ReasonPlayer);
                            if (!duel.Chains.CanTriggerEffect(player, card, eff, change))
                                continue;
                            bucket.Add(new SegocEntry(player, eff, isForced, change));
                            break;
                        }

                        if (ev.EventGroup is not null)
                            matchedGroup.Merge(ev.EventGroup);
                        else if (ev.SubjectCard is not null)
                            matchedGroup.AddCard(ev.SubjectCard);

                        matchedEventPlayer = ev.TriggerPlayer;
                        matchedEventValue = ev.EventValue;
                        matchedReason = ev.Reason;
                        if (ev.ReasonEffect is not null)
                            matchedReasonEffect = ev.ReasonEffect;
                        matchedReasonPlayer = ev.ReasonPlayer;
                        matched = true;
                    }

                    if (!matched)
                        continue;

                    EgoTriggerEventContext triggerCtx = new(
                        matchedGroup,
                        matchedEventPlayer,
                        matchedEventValue,
                        matchedReasonEffect,
                        matchedReason,
                        matchedReasonPlayer);

                    // 攻击宣言时能发动的陷阱和选发快速效果须轮流响应，不与同时诱发效果一起排连锁。
                    if (continuation == EgoChainContinuation.AttackDeclaration &&
                        eff.Code == EgoEffectCode.EventAttackAnnounce && isEventBoundManual &&
                        !isForced && !eff.IsTriggerType && eff.IsSpellSpeed2OrHigher)
                    {
                        duel.Chains.RegisterAttackResponse(player, eff, triggerCtx);
                        continue;
                    }

                    if (!duel.Chains.CanTriggerEffect(player, card, eff, triggerCtx))
                        continue;

                    bucket.Add(new SegocEntry(player, eff, isForced, triggerCtx));
                }
            }
        }

        if (_segocBuckets[0].Count == 0 && _segocBuckets[1].Count == 0 &&
            _segocBuckets[2].Count == 0 && _segocBuckets[3].Count == 0)
        {
            return false;
        }

        _segocActive = true;
        _segocBucketIndex = 0;
        _segocContinuation = continuation;
        return AdvanceSegoc();
    }

    public bool AdvanceSegoc()
    {
        if (!_segocActive || duel.IsEnded)
        {
            ResetSegocState();
            return false;
        }

        while (_segocBucketIndex < 4)
        {
            List<SegocEntry> bucket = _segocBuckets[_segocBucketIndex];

            // 剔除已入当前连锁、失效或次数已耗尽的候选项
            for (int i = bucket.Count - 1; i >= 0; i--)
            {
                SegocEntry entry = bucket[i];
                if (!entry.Effect.IsActive ||
                    duel.Chains.IsAlreadyOnChain(entry.Effect) ||
                    !duel.Chains.CanUseEffectCountLimit(entry.Player, entry.Effect) ||
                    !duel.Chains.PassesCurrentChainLimits(entry.Effect, entry.Player))
                {
                    bucket.RemoveAt(i);
                }
            }

            if (bucket.Count == 0)
            {
                _segocBucketIndex++;
                continue;
            }

            int promptPlayer = bucket[0].Player;
            bool isForcedBucket = _segocBucketIndex < 2;

            // 单条必发诱发直接自动入连锁，无需多余询问
            if (isForcedBucket && bucket.Count == 1)
            {
                SegocEntry singleForced = bucket[0];
                bucket.RemoveAt(0);
                duel.Chains.BeginActivateEffect(singleForced.Effect, singleForced.Player, _segocContinuation, fallbackPrompt: null, singleForced.TriggerCtx);
                return true;
            }

            List<EgoEffect> effects = new(bucket.Count);
            List<EgoTriggerEventContext> ctxs = new(bucket.Count);
            for (int i = 0; i < bucket.Count; i++)
            {
                effects.Add(bucket[i].Effect);
                ctxs.Add(bucket[i].TriggerCtx);
            }

            duel.IssuePrompt(new EgoChainPrompt(
                promptPlayer,
                effects,
                _segocContinuation,
                ctxs,
                IsSegocPrompt: true,
                IsForcedSegoc: isForcedBucket));
            return true;
        }

        // 四个 SEGOC 桶全部处理完毕：若已建起连锁则开启标准二速快速效果响应窗口，否则回到主状态机
        EgoChainContinuation finishedCont = _segocContinuation;
        ResetSegocState();
        if (duel.CurrentChain.Count > 0)
        {
            int lastActivator = duel.CurrentChain[^1].TriggerPlayer;
            int firstResponder = (duel.Flags & EgoDuelFlags.InvertedQuickPriority) != 0 ? lastActivator : (1 - lastActivator);
            duel.Chains.StartChainWindow(firstResponder, finishedCont);
            return true;
        }
        return false;
    }

    public void HandleSegocPromptResponse(EgoChainPrompt prompt, int responseInt)
    {
        if (!_segocActive || (uint)_segocBucketIndex >= 4U)
        {
            duel.Chains.HandleChainResponse(prompt with { IsSegocPrompt = false }, responseInt);
            return;
        }

        List<SegocEntry> bucket = _segocBuckets[_segocBucketIndex];
        if (responseInt == -1)
        {
            if (prompt.IsForcedSegoc)
            {
                // 必发诱发不可放弃：若客户端发来 -1，拒绝并要求重选
                duel.RejectAndRetry(prompt);
                return;
            }

            // 放弃本桶剩余全部选发诱发，推进至下一桶
            bucket.Clear();
            _segocBucketIndex++;
            AdvanceSegoc();
            return;
        }

        if ((uint)responseInt >= (uint)prompt.Candidates.Count)
        {
            duel.RejectAndRetry(prompt);
            return;
        }

        EgoEffect chosen = prompt.Candidates[responseInt];
        EgoTriggerEventContext? chosenCtx = prompt.TriggerContexts is not null && (uint)responseInt < (uint)prompt.TriggerContexts.Count
            ? prompt.TriggerContexts[responseInt]
            : null;

        int removeIdx = bucket.FindIndex(e => ReferenceEquals(e.Effect, chosen));
        if (removeIdx >= 0)
            bucket.RemoveAt(removeIdx);

        duel.Chains.BeginActivateEffect(chosen, prompt.Player, prompt.Continuation, prompt, chosenCtx);
    }
}
