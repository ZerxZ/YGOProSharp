using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

/// <summary>
/// 连锁与效果发动裁决器：
/// - 严格校验 <c>EFFECT_CANNOT_ACTIVATE</c>、<c>EFFECT_CANNOT_TRIGGER</c>、伤害步骤发动限制、咒文速度（SS1/2/3）与 <c>ChainLimit</c>；
/// - 配合 <see cref="EgoEventBus"/> 完成 OCG 四桶 SEGOC 构建后再开启二速快速效果响应窗口；
/// - 精确维护 <c>CreateEffectRelation</c> / <c>IsRelateToEffect</c> 世代关联（离场或被盖放即断关联）；
/// - 结算每环前派发 <c>EVENT_CHAIN_SOLVING</c> 永续事件（支持墓指/剑指/泡影纵列无效），严格区分场地光环 <c>EFFECT_DISABLE</c>（技抽不拦离场代价）、<c>EFFECT_DISABLE_CHAIN</c>（<c>NegateRelatedChain</c>）与 <c>Duel.NegateEffect</c>；
/// - 结算完毕后先按 <c>STATUS_LEAVE_CONFIRMED</c> 与 <c>EFFECT_REMAIN_FIELD</c> 处理通常魔陷送墓（支持废铁稻草人 <c>CancelToGrave</c>），再发送 <c>MSG_CHAIN_END</c>。
/// </summary>
internal sealed class EgoChainResolver(EgoDuel duel)
{
    private readonly List<EgoChainLink> _currentChain = [];
    private readonly List<(int Player, EgoEffect Effect, EgoTriggerEventContext Context)> _attackResponses = [];
    private readonly List<EgoCard> _pendingSpellTrapToGrave = [];
    private readonly List<Func<EgoEffect, int, int, bool>> _chainLimits = [];
    private uint _nextChainId = 1;
    private int _consecutivePasses;
    private EgoChainContinuation _continuation;
    private enum Stage { None, AddLink, Cost, Target, Chained, Abort, Priority, Solving, Execute, Solved, RemoveSpells, End, Resume }
    private Stage _stage;
    private (EgoChainLink Link, bool DeferCallbacks)? _pendingLink;
    internal bool IsBusy => _stage != Stage.None || _currentChain.Count != 0 || CurrentBuildingLink is not null;

    public void AddChainLimit(Func<EgoEffect, int, int, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        _chainLimits.Add(predicate);
    }

    public IReadOnlyList<EgoChainLink> CurrentChain => _currentChain;
    internal int ReadyChainCount => CurrentBuildingLink is { } building && _currentChain.Count == building.ChainNumber
        ? _currentChain.Count - 1 : _currentChain.Count;
    // 原因效果和实际结算环独立。脚本改写仅在当前处理上下文有效。
    private EgoEffect? _reasonEffect;
    public EgoEffect? ReasonEffect
    {
        get => _reasonEffect ?? ActiveContextLink?.Effect;
        set => _reasonEffect = value;
    }

    public EgoChainLink? CurrentBuildingLink
    {
        get;
        private set { if (!ReferenceEquals(field, value)) _reasonEffect = null; field = value; }
    }

    public EgoChainLink? CurrentSolvingLink
    {
        get;
        private set { if (!ReferenceEquals(field, value)) _reasonEffect = null; field = value; }
    }
    public EgoChainLink? ActiveContextLink => CurrentSolvingLink ?? CurrentBuildingLink ?? (_currentChain.Count > 0 ? _currentChain[^1] : null);

    public EgoChainLink? GetChainLink(int chainNumber)
    {
        if (chainNumber <= 0)
            return ActiveContextLink;
        int idx = chainNumber - 1;
        if ((uint)idx < (uint)_currentChain.Count)
            return _currentChain[idx];
        if (CurrentBuildingLink is not null && CurrentBuildingLink.ChainNumber == chainNumber)
            return CurrentBuildingLink;
        return null;
    }

    public bool IsAlreadyOnChain(EgoEffect eff) => IsAlreadyOnCurrentChain(eff);

    public bool PassesCurrentChainLimits(EgoEffect eff, int respondingPlayer) =>
        PassesChainLimits(eff, respondingPlayer);

    public void CollectActivatableEffects(int player, bool quickOnly, List<EgoEffect> output)
    {
        EgoPlayerField self = duel.Players[player];

        foreach (EgoCard card in self.EnumerateActivatableZones())
        {
            for (int i = 0; i < card.Effects.Count; i++)
            {
                EgoEffect eff = card.Effects[i];
                if (!CanActivateEffect(player, card, eff, quickOnly))
                    continue;
                output.Add(eff);
            }
        }
    }

    internal void RegisterAttackResponse(int player, EgoEffect effect, EgoTriggerEventContext context) =>
        _attackResponses.Add((player, effect, context));

    private bool CanRespond(int player, EgoEffect eff) =>
        eff.IsSpellSpeed2OrHigher &&
        (_currentChain.Count == 0 || !_currentChain[^1].Effect.IsCounterTrap || eff.IsCounterTrap) &&
        PassesChainLimits(eff, player);

    public void CollectChainableResponses(int player, List<EgoEffect> output)
    {
        List<EgoEffect> temp = [];
        CollectActivatableEffects(player, quickOnly: true, temp);

        foreach (var eff in temp)
            if (CanRespond(player, eff))
                output.Add(eff);
    }

    private bool PassesChainLimits(EgoEffect eff, int respondingPlayer)
    {
        if (_chainLimits.Count == 0 || _currentChain.Count == 0)
            return true;
        int activator = _currentChain[^1].TriggerPlayer;
        for (int i = 0; i < _chainLimits.Count; i++)
        {
            if (!_chainLimits[i](eff, activator, respondingPlayer))
                return false;
        }
        return true;
    }

    public bool IsActivationBlocked(int player, EgoCard card, EgoEffect eff)
    {
        if ((uint)player > 1U)
            return true;

        if (card.HasActiveEffect(EgoEffectCode.CannotTrigger))
            return true;

        foreach (EgoEffect lockEff in duel.EnumeratePlayerEffects(player, EgoEffectCode.CannotActivate))
        {
            if (duel.LuaBridge.HasScriptCallback(lockEff.RawValue))
            {
                if (duel.LuaBridge.EvaluateScriptPredicate(lockEff.RawValue!, [lockEff, eff, (long)player]))
                    return true;
            }
            else if (lockEff.EvaluateIntValue(card) != 0 || lockEff.RawValue is null)
            {
                return true;
            }
        }

        // 伤害步骤发动限制（对齐 ygopro-core effect::is_action_check）
        if (duel.CurrentPhase == DuelPhase.DamageCal)
        {
            bool allowedCal = eff.IsCounterTrap ||
                              eff.IsHasProperty(EgoEffectFlag.DamageCal) ||
                              eff.Code is EgoEffectCode.EventPreDamageCalculate or EgoEffectCode.EventBattleDamage;
            if (!allowedCal)
                return true;
        }
        else if (duel.CurrentPhase == DuelPhase.Damage)
        {
            bool isForcedTrigger = (eff.Type & (EgoEffectType.TriggerForced | EgoEffectType.QuickForced)) != 0 ||
                                   ((eff.Type & EgoEffectType.Flip) != 0 && (eff.Type & EgoEffectType.TriggerOptional) == 0);
            bool isBattleStepEvent = eff.Code is EgoEffectCode.EventBattleStart or EgoEffectCode.EventBattleConfirm or
                                     EgoEffectCode.EventPreDamageCalculate or EgoEffectCode.EventBattleDamage or
                                     EgoEffectCode.EventBattled or EgoEffectCode.EventBattleDestroyed or
                                     EgoEffectCode.EventBattleDestroying or EgoEffectCode.EventDamageStepEnd or
                                     EgoEffectCode.EventFlip;
            bool modifiesAtkDefOrNegates = eff.IsHasCategory((ulong)(EgoEffectCategory.AtkChange | EgoEffectCategory.DefChange | EgoEffectCategory.Negate));
            bool allowedDmg = eff.IsCounterTrap ||
                              isForcedTrigger ||
                              isBattleStepEvent ||
                              eff.IsHasProperty(EgoEffectFlag.DamageStep) ||
                              eff.IsHasProperty(EgoEffectFlag.DamageCal) ||
                              modifiesAtkDefOrNegates;
            if (!allowedDmg)
                return true;
        }

        return false;
    }

    public bool CanTriggerEffect(int player, EgoCard card, EgoEffect eff, EgoTriggerEventContext triggerCtx)
    {
        if (!eff.IsActive)
            return false;
        bool isEventBoundActivateOrQuick =
            (eff.Type & (EgoEffectType.Activate | EgoEffectType.QuickOptional | EgoEffectType.QuickForced)) != 0 &&
            eff.Code != EgoEffectCode.None &&
            eff.Code != EgoEffectCode.FreeChain;
        if (!eff.IsTriggerType && !isEventBoundActivateOrQuick)
            return false;
        if (!eff.IsInRange(card))
            return false;
        if (card.IsOnField && card.IsFaceDown && (eff.Type & (EgoEffectType.Flip | EgoEffectType.Activate)) == 0 && !eff.IsHasProperty(EgoEffectFlag.SetAvailable))
            return false;
        if (IsActivationBlocked(player, card, eff))
            return false;
        if ((eff.Type & EgoEffectType.Activate) != 0)
        {
            if (card.Location == CardLocation.SpellZone && card.IsFaceUp)
                return false;
            if (card.Location == CardLocation.SpellZone && card.IsFaceDown && (card.Status & EgoCardStatus.SetTurn) != 0)
            {
                if (card.IsTrap && !card.HasActiveEffect(EgoEffectCode.TrapActInSetTurn))
                    return false;
                if (card.IsType(CardType.QuickPlay) && !card.HasActiveEffect(EgoEffectCode.QpActInSetTurn))
                    return false;
            }
            if (card.Location == CardLocation.Hand)
            {
                if (card.IsType(CardType.Pendulum))
                {
                    if (player != duel.TurnPlayer || duel.CurrentPhase is not (DuelPhase.Main1 or DuelPhase.Main2))
                        return false;
                    if (duel.Zones.FindFirstFreePendulumZone(player) < 0)
                        return false;
                }
                else
                {
                    if (card.IsTrap && !card.HasActiveEffect(EgoEffectCode.TrapActInHand))
                        return false;
                    if (card.IsType(CardType.QuickPlay) && player != duel.TurnPlayer && !card.HasActiveEffect(EgoEffectCode.QpActInNtpHand))
                        return false;
                    if (duel.Zones.FindFirstFreeSpellZone(player, card.IsType(CardType.Field)) < 0)
                        return false;
                }
            }
        }
        if (IsAlreadyOnCurrentChain(eff))
            return false;
        if (!CanUseEffectCountLimit(player, eff))
            return false;
        return EvaluateActivationChecks(player, card, eff, triggerCtx);
    }

    public void BeginActivateEffect(
        EgoEffect effect,
        int triggerPlayer,
        EgoChainContinuation continuation,
        EgoPendingPrompt? fallbackPrompt,
        EgoTriggerEventContext? triggerCtx = null)
    {
        duel.MarkPhaseActivity();
        EgoCard handler = effect.Handler;

        // 若是响应连锁发动（EVENT_CHAINING），自动填充当前连锁顶层的 eg / ep / ev / re / r / rp
        if (triggerCtx is null && effect.Code == EgoEffectCode.EventChainActivated && _currentChain.Count > 0)
        {
            EgoChainLink top = _currentChain[^1];
            triggerCtx = new EgoTriggerEventContext(
                new EgoGroup([top.Handler]),
                top.TriggerPlayer,
                top.ChainNumber,
                top.Effect,
                EgoReason.Effect,
                top.TriggerPlayer);
        }

        // 快照发动瞬间的位置与状态（供 MSG_CHAINING 与 Duel.GetChainInfo 使用）
        int triggerController = handler.Controller;
        CardLocation triggerLocation = handler.Location;
        int triggerSequence = handler.Sequence;
        CardPosition triggerPosition = handler.Position;
        uint triggerCode = handler.Code;

        bool movedFromHand = false;
        bool flippedFaceUp = false;
        CardLocation rollbackLocation = handler.Location;
        int rollbackSequence = handler.Sequence;
        CardPosition rollbackPosition = handler.Position;
        EgoCardStatus rollbackStatus = handler.Status;
        bool addedPendingToGrave = false;

        bool isPendulumScaleActivation = (effect.Type & EgoEffectType.Activate) != 0 &&
            handler.IsType(CardType.Pendulum) &&
            handler.Location == CardLocation.Hand;

        bool isSpellTrapFromHand = !isPendulumScaleActivation &&
            (effect.Type & EgoEffectType.Activate) != 0 &&
            (handler.IsSpell || handler.IsTrap) &&
            handler.Location == CardLocation.Hand;

        bool isFieldSpellFromHand = isSpellTrapFromHand && handler.IsType(CardType.Field);

        uint? handPlaceDisabledMask = null;
        if ((isPendulumScaleActivation || (isSpellTrapFromHand && !isFieldSpellFromHand)) &&
            duel.ShouldPromptZoneSelection &&
            !duel.Interactions.HasActiveCoroutine)
        {
            uint mask = duel.BuildSpellPlaceDisabledMask(
                triggerPlayer,
                triggerPlayer,
                isFieldSpell: false,
                isPendulumZone: isPendulumScaleActivation);
            int avail = System.Numerics.BitOperations.PopCount(~mask & ~duel.GetStructuralInvalidPlaceMask());
            if (avail == 0)
            {
                duel.RejectAndRetry(fallbackPrompt);
                return;
            }
            if (avail > 1)
                handPlaceDisabledMask = mask;
        }

        if (isSpellTrapFromHand || isPendulumScaleActivation)
        {
            handler.Status &= ~EgoCardStatus.EffectEnabled;
            handler.Status |= EgoCardStatus.ActFromHand | EgoCardStatus.Chaining;
        }

        bool ApplyActivationPlacement(int? explicitSlot)
        {
            if (isPendulumScaleActivation)
            {
                int pSlot = explicitSlot is { } es && es >= 0 ? es : duel.Zones.FindFirstFreePendulumZone(triggerPlayer);
                if (pSlot < 0)
                    return false;

                duel.Zones.MoveCard(handler, triggerPlayer, CardLocation.PendulumZone, pSlot, CardPosition.FaceUp, handler.Reason, reasonPlayer: 2);
                handler.Status |= EgoCardStatus.ActFromHand;
                movedFromHand = true;
                triggerController = handler.Controller;
                triggerLocation = handler.Location;
                triggerSequence = handler.Sequence;
                triggerPosition = handler.Position;
            }
            else if ((effect.Type & EgoEffectType.Activate) != 0 && (handler.IsSpell || handler.IsTrap))
            {
                if (handler.Location == CardLocation.Hand)
                {
                    int slot = !isFieldSpellFromHand && explicitSlot is { } es && es >= 0
                        ? es
                        : duel.Zones.FindFirstFreeSpellZone(triggerPlayer, isFieldSpellFromHand);
                    if (slot < 0)
                        return false;

                    if (isFieldSpellFromHand)
                    {
                        if (duel.Players[triggerPlayer].SpellZones[slot] is { } existingField)
                            duel.SendToGrave(existingField, EgoReason.Rule);
                        if (duel.Ruleset.HasOneFaceupField &&
                            duel.Players[1 - triggerPlayer].SpellZones[slot] is { IsFaceUp: true } oppField)
                            duel.SendToGrave(oppField, EgoReason.Rule);
                    }

                    duel.Zones.MoveCard(handler, triggerPlayer, CardLocation.SpellZone, slot, CardPosition.FaceUp, handler.Reason, reasonPlayer: 2);
                    handler.Status |= EgoCardStatus.ActFromHand;
                    movedFromHand = true;
                    triggerController = handler.Controller;
                    triggerLocation = handler.Location;
                    triggerSequence = handler.Sequence;
                    triggerPosition = handler.Position;
                }
                else if (handler.Location == CardLocation.SpellZone && handler.IsFaceDown)
                {
                    if (handler.IsType(CardType.Field) && duel.Ruleset.HasOneFaceupField &&
                        duel.Players[1 - triggerPlayer].SpellZones[duel.Ruleset.FieldSpellSlot] is { IsFaceUp: true } oppField)
                    {
                        duel.SendToGrave(oppField, EgoReason.Rule);
                    }
                    CardPosition prev = handler.Position;
                    handler.PreviousPosition = prev;
                    handler.Position = CardPosition.FaceUp;
                    handler.Status &= ~EgoCardStatus.ActFromHand;
                    handler.Status |= EgoCardStatus.Chaining | EgoCardStatus.JustPos | EgoCardStatus.AttackCanceled;
                    flippedFaceUp = true;
                    duel.EmitEvent(new EgoPositionChangedEvent(handler, prev, handler.Position));
                    triggerPosition = handler.Position;
                }

                if (!handler.IsType(CardType.Continuous) && !handler.IsType(CardType.Field) && !handler.IsType(CardType.Equip) && !handler.IsType(CardType.Pendulum))
                {
                    if (!_pendingSpellTrapToGrave.Contains(handler))
                        _pendingSpellTrapToGrave.Add(handler);
                    addedPendingToGrave = true;
                }
            }
            return true;
        }

        EgoEffectContext ctx = new()
        {
            Duel = duel,
            Effect = effect,
            Handler = handler,
            TriggerPlayer = triggerPlayer,
            EventGroup = triggerCtx?.EventGroup,
            EventPlayer = triggerCtx?.EventPlayer ?? 0,
            EventValue = triggerCtx?.EventValue ?? 0,
            ReasonEffect = triggerCtx?.ReasonEffect,
            Reason = triggerCtx?.Reason ?? EgoReason.None,
            ReasonPlayer = triggerCtx?.ReasonPlayer ?? triggerCtx?.EventPlayer ?? 0,
            ChainLinkNumber = _currentChain.Count + 1
        };

        uint assignedChainId = _nextChainId++;
        EgoChainLink BuildPendingLink() => new()
        {
            ChainNumber = _currentChain.Count + 1,
            ChainId = assignedChainId,
            Effect = effect,
            Context = ctx,
            Handler = handler,
            TriggerPlayer = triggerPlayer,
            TriggerController = triggerController,
            TriggerLocation = triggerLocation,
            TriggerSequence = triggerSequence,
            TriggerPosition = triggerPosition,
            TriggerCode = triggerCode
        };

        void RollbackIfAborted()
        {
            CurrentBuildingLink = null;
            if (addedPendingToGrave)
            {
                _pendingSpellTrapToGrave.Remove(handler);
                handler.Status &= ~EgoCardStatus.LeaveConfirmed;
            }
            if (movedFromHand && handler.Location == CardLocation.SpellZone)
            {
                duel.Zones.MoveCard(handler, triggerPlayer, rollbackLocation, rollbackSequence, rollbackPosition, EgoReason.Rule);
                handler.Status &= ~EgoCardStatus.ActFromHand;
            }
            else if (flippedFaceUp && handler.Location == CardLocation.SpellZone)
            {
                CardPosition cur = handler.Position;
                handler.Position = rollbackPosition;
                duel.EmitEvent(new EgoPositionChangedEvent(handler, cur, handler.Position));
            }
            handler.Status = rollbackStatus;
        }

        // 已做过 chk=0 预检的 OCG 脚本等到入链后再支付和取对象。可拒绝发动的托管委托仍须先通过。
        bool deferCallbacks = HasCheckedScriptCallbacks(effect);
        if (handPlaceDisabledMask is not null || !deferCallbacks && (effect.AsyncCost is not null || effect.AsyncTarget is not null))
        {
            if (handPlaceDisabledMask is null)
            {
                if (!ApplyActivationPlacement(null))
                {
                    RollbackIfAborted();
                    duel.RejectAndRetry(fallbackPrompt);
                    return;
                }
                CurrentBuildingLink = BuildPendingLink();
            }

            bool activationPassed = true;
            EgoChainLink? builtLink = CurrentBuildingLink;
            EgoPendingPrompt? suspended = duel.Interactions.StartAndPump(
                async ct =>
                {
                    if (handPlaceDisabledMask is { } placeMask)
                    {
                        EgoPlaceSelectedAnswer placeAns = await duel.SelectPlaceAsync(
                            triggerPlayer,
                            count: 1,
                            placeMask,
                            isDisableField: false,
                            hintCardCode: handler.Data.Code,
                            ct);
                        if (placeAns.Canceled || placeAns.Zones.Count == 0 || !ApplyActivationPlacement(placeAns.Zones[0].Sequence))
                        {
                            activationPassed = false;
                            return;
                        }
                        builtLink = BuildPendingLink();
                        CurrentBuildingLink = builtLink;
                    }

                    if (deferCallbacks)
                        return;
                    if (effect.IsCostChecked)
                    {
                        if (effect.AsyncCost is not null && !await effect.AsyncCost(ctx, ct))
                        {
                            activationPassed = false;
                            return;
                        }
                        if (effect.Cost is not null && !effect.Cost(ctx))
                        {
                            activationPassed = false;
                            return;
                        }
                    }
                    if (effect.AsyncTarget is not null && !await effect.AsyncTarget(ctx, ct))
                    {
                        activationPassed = false;
                        return;
                    }
                    if (effect.Target is not null && !effect.Target(ctx))
                    {
                        activationPassed = false;
                    }
                },
                onCompleted: () =>
                {
                    CurrentBuildingLink = null;
                    if (activationPassed && builtLink is not null && !duel.IsEnded)
                        QueueChainLink(builtLink, continuation, deferCallbacks);
                    else if (!activationPassed && !duel.IsEnded)
                    {
                        RollbackIfAborted();
                        if (duel.EventBus.HasActiveSegoc)
                            duel.EventBus.AdvanceSegoc();
                    }
                });

            if (suspended is not null)
                duel.IssuePrompt(suspended);
            return;
        }

        if (!ApplyActivationPlacement(null))
        {
            RollbackIfAborted();
            duel.RejectAndRetry(fallbackPrompt);
            return;
        }

        EgoChainLink syncLink = BuildPendingLink();
        CurrentBuildingLink = syncLink;

        if ((effect.IsCostChecked && effect.Cost is not null && !effect.Cost(ctx)) ||
            (effect.Target is not null && !effect.Target(ctx)))
        {
            RollbackIfAborted();
            if (duel.EventBus.HasActiveSegoc)
                duel.EventBus.AdvanceSegoc();
            return;
        }

        CurrentBuildingLink = null;
        QueueChainLink(syncLink, continuation, deferCallbacks);
    }

    public void StartChainWindow(int firstResponder, EgoChainContinuation continuation)
    {
        _continuation = continuation;
        _consecutivePasses = 0;
        OfferChainResponse(firstResponder);
    }

    public void HandleChainResponse(EgoChainPrompt prompt, int responseInt)
    {
        if (prompt.IsSegocPrompt)
        {
            duel.EventBus.HandleSegocPromptResponse(prompt, responseInt);
            // 全部选发诱发均放弃时，仍须完成该时点的快速响应询问。
            if (responseInt == -1 && !duel.EventBus.HasActiveSegoc && _currentChain.Count == 0 &&
                duel.CurrentPrompt is null && !duel.IsEnded)
                duel.ResumeAfterSkippedTriggers(prompt.Continuation);
            return;
        }

        _continuation = prompt.Continuation;
        if (responseInt == -1)
        {
            _consecutivePasses++;
            if (_consecutivePasses >= 2 || (_currentChain.Count == 0 &&
                _continuation != EgoChainContinuation.AttackDeclaration && !duel.IsBattleResponseWindow(_continuation)))
            {
                ResolveCurrentChain();
                return;
            }
            OfferChainResponse(1 - prompt.Player);
            return;
        }

        if ((uint)responseInt >= (uint)prompt.Candidates.Count)
        {
            duel.RejectAndRetry(prompt);
            return;
        }

        EgoEffect chosen = prompt.Candidates[responseInt];
        EgoTriggerEventContext? triggerCtx = prompt.TriggerContexts is not null && (uint)responseInt < (uint)prompt.TriggerContexts.Count
            ? prompt.TriggerContexts[responseInt]
            : null;
        BeginActivateEffect(chosen, prompt.Player, prompt.Continuation, prompt, triggerCtx);
    }

    public bool NegateActivation(int chainNumber)
    {
        int idx = chainNumber - 1;
        if ((uint)idx >= (uint)_currentChain.Count)
            return false;
        EgoChainLink link = _currentChain[idx];
        if (link.Effect.IsHasProperty(EgoEffectFlag.CannotInactivate) ||
            link.Handler.HasActiveEffect(EgoEffectCode.CannotInactivate) ||
            duel.IsPlayerAffectedByEffect(link.TriggerPlayer, EgoEffectCode.CannotInactivate))
            return false;

        CancelActivation(link);
        return true;
    }

    private void CancelActivation(EgoChainLink link)
    {
        if (link.IsNegated) return;
        link.IsNegated = true;
        link.DisableReason = CurrentSolvingLink?.Effect;
        link.DisablePlayer = CurrentSolvingLink?.TriggerPlayer ?? duel.TurnPlayer;
        if ((uint)link.TriggerPlayer <= 1U)
        {
            if (duel.Players[link.TriggerPlayer].ChainsActivatedThisTurn > 0)
                duel.Players[link.TriggerPlayer].ChainsActivatedThisTurn--;
            duel.RecordChainActivity(link.TriggerPlayer, link.Effect, link.ChainNumber, cancel: true);
        }
        // 对齐 OCG/EDOPro Oath 规则：仅带 EFFECT_COUNT_CODE_OATH（“1回合只能发动1次”）在发动无效时返还次数
        if ((link.Effect.EffectiveCountFlag & EgoEffectCountFlag.Oath) != 0)
            RestoreEffectCountLimit(link.TriggerPlayer, link.Effect, 1);

        // 发动被无效的场上通常/永续/场地/装备魔陷在发动无效时立即失去在场留存资格并送墓（对齐 processor.cpp）
        if ((link.Effect.Type & EgoEffectType.Activate) != 0 &&
            (link.Handler.IsSpell || link.Handler.IsTrap) &&
            link.Handler.Location == CardLocation.SpellZone)
        {
            _pendingSpellTrapToGrave.Remove(link.Handler);
            link.Handler.Status &= ~(EgoCardStatus.LeaveConfirmed | EgoCardStatus.ActFromHand);
            duel.SendToGrave(link.Handler, EgoReason.Rule);
        }

        duel.EmitEvent(new EgoChainStepEvent(GameMessage.ChainNegated, link.ChainNumber));
        duel.EventBus.Raise(EgoEffectCode.EventChainNegated, link.TriggerPlayer, link.Handler, EgoReason.Effect,
            link.DisableReason, link.DisablePlayer, link.ChainNumber);
    }

    public bool NegateEffect(int chainNumber)
    {
        int idx = chainNumber - 1;
        if ((uint)idx >= (uint)_currentChain.Count)
            return false;
        EgoChainLink link = _currentChain[idx];
        if (link.Effect.IsHasProperty(EgoEffectFlag.CannotDisable) ||
            link.Handler.HasActiveEffect(EgoEffectCode.CannotDiseffect) ||
            duel.IsPlayerAffectedByEffect(link.TriggerPlayer, EgoEffectCode.CannotDiseffect))
            return false;

        link.IsDisabled = true;
        link.DisableReason = CurrentSolvingLink?.Effect;
        link.DisablePlayer = CurrentSolvingLink?.TriggerPlayer ?? duel.TurnPlayer;
        duel.EmitEvent(new EgoChainStepEvent(GameMessage.ChainDisabled, chainNumber));
        duel.EventBus.Raise(EgoEffectCode.EventChainDisabled, link.TriggerPlayer, link.Handler, EgoReason.Effect, link.DisableReason, link.DisablePlayer, chainNumber);
        return true;
    }

    /// <summary>
    /// 对齐 <c>ygopro-core/libduel.cpp:duel_negate_related_chain</c>：
    /// 为当前连锁栈上与 <paramref name="card"/> 仍保持效果关联的连锁项注册 <c>EFFECT_DISABLE_CHAIN</c>
    /// （带 <c>RESET_CHAIN | RESET_EVENT | reset</c>，若结算前被月之书盖放触发 <c>RESET_TURN_SET</c> 则自动解除无效）。
    /// </summary>
    public void NegateRelatedChain(EgoCard card, EgoResetFlags reset)
    {
        if (card is null || _currentChain.Count == 0)
            return;
        EgoEffect? reasonEff = ReasonEffect;
        if (reasonEff is not null && card.IsImmuneToEffect(reasonEff))
            return;

        EgoCard owner = reasonEff?.Handler ?? card;
        for (int i = _currentChain.Count - 1; i >= 0; i--)
        {
            EgoChainLink link = _currentChain[i];
            if (!ReferenceEquals(link.Handler, card) || !card.IsRelateToEffect(link.Effect))
                continue;

            EgoEffect disEff = duel.CreateEffect(owner);
            disEff.Type = EgoEffectType.Single;
            disEff.Code = EgoEffectCode.DisableChain;
            disEff.IntValue = unchecked((int)link.ChainId);
            disEff.Reset = EgoResetFlags.Chain | EgoResetFlags.Event | reset;
            card.RegisterEffect(disEff);
        }
    }

    public bool IsChainDisabled(int chainNumber)
    {
        EgoChainLink? link = GetChainLink(chainNumber);
        return link is not null && (link.IsNegated || IsLinkEffectDisabled(link));
    }

    private bool IsLinkEffectDisabled(EgoChainLink link)
    {
        if (link.Effect.IsHasProperty(EgoEffectFlag.CannotDisable) ||
            link.Handler.HasActiveEffect(EgoEffectCode.CannotDiseffect) ||
            duel.IsPlayerAffectedByEffect(link.TriggerPlayer, EgoEffectCode.CannotDiseffect))
            return false;

        if (link.IsDisabled)
            return true;

        // 检查 NegateRelatedChain 注册的精确 ChainId 级 EFFECT_DISABLE_CHAIN
        foreach (EgoEffect disChain in link.Handler.EnumerateAppliedEffects(ignoreDisableCheck: true, exactCode: EgoEffectCode.DisableChain))
        {
            if (unchecked((uint)disChain.EvaluateIntValue(link.Handler)) == link.ChainId)
                return true;
        }

        // 卡片自身的 EFFECT_DISABLE / STATUS_DISABLED（如技能抽取）：仅当发动卡仍在原位表侧受该效果影响时才无效该连锁项；
        // 若怪兽发动时已解放自身离场（如孤火花 / 星尘龙），场地上的技能抽取不再影响墓地中的它！
        if (link.Handler.IsRelateToEffect(link.Effect) && link.Handler.IsDisabled)
            return true;

        return false;
    }

    public void ChangeTargetCard(int chainNumber, EgoGroup targets)
    {
        EgoChainLink? link = GetChainLink(chainNumber);
        if (link is null || targets is null)
            return;
        foreach (EgoCard oldTarget in link.Context.Targets)
            oldTarget.ReleaseEffectRelation(link.Effect);
        link.Context.Targets.Clear();
        link.Context.Targets.Merge(targets);
        foreach (EgoCard newTarget in targets)
            newTarget.CreateEffectRelation(link.Effect);
    }

    public void ChangeTargetPlayer(int chainNumber, int player)
    {
        EgoChainLink? link = GetChainLink(chainNumber);
        if (link is not null && (uint)player <= 1U)
            link.Context.TargetPlayer = player;
    }

    public void ChangeTargetParam(int chainNumber, int param)
    {
        EgoChainLink? link = GetChainLink(chainNumber);
        if (link is not null)
            link.Context.TargetParam = param;
    }

    public void ChangeChainOperation(
        int chainNumber,
        Action<EgoEffectContext>? syncOp,
        Func<EgoEffectContext, CancellationToken, ValueTask>? asyncOp,
        object? rawOp)
    {
        EgoChainLink? link = GetChainLink(chainNumber);
        if (link is null)
            return;
        link.Effect.RawOperation = rawOp;
        link.Effect.Operation = syncOp;
        link.Effect.AsyncOperation = asyncOp;
    }

    public bool CheckChainTarget(int chainNumber, EgoCard card)
    {
        EgoChainLink? link = GetChainLink(chainNumber);
        if (link is null || card is null)
            return false;
        if (!card.CanBeTargetedByEffect(link.Effect, link.TriggerPlayer) || card.IsImmuneToEffect(link.Effect))
            return false;
        return true;
    }

    public bool CheckChainUniqueness()
    {
        if (_currentChain.Count <= 1)
            return true;
        HashSet<uint> codes = [];
        for (int i = 0; i < _currentChain.Count; i++)
        {
            if (!codes.Add(_currentChain[i].Handler.GetCode()))
                return false;
        }
        return true;
    }

    public bool IsEffectActivatable(EgoEffect eff, int player, bool neglectLoc = false, bool neglectTarget = false)
    {
        if (eff is null || !eff.IsActive || (uint)player > 1U)
            return false;
        EgoCard card = eff.Handler;
        if (!neglectLoc && !eff.IsInRange(card))
            return false;
        if (IsActivationBlocked(player, card, eff))
            return false;
        if (!CanUseEffectCountLimit(player, eff))
            return false;
        EgoEffectContext checkCtx = new()
        {
            Duel = duel,
            Effect = eff,
            Handler = card,
            TriggerPlayer = player,
            ChainLinkNumber = _currentChain.Count + 1
        };
        if (eff.Condition is not null && !eff.Condition(checkCtx))
            return false;
        if (eff.IsCostChecked && eff.CostCheck is not null && !eff.CostCheck(checkCtx))
            return false;
        if (!neglectTarget && eff.TargetCheck is not null && !eff.TargetCheck(checkCtx))
            return false;
        return true;
    }

    public void Clear()
    {
        _reasonEffect = null;
        _stage = Stage.None;
        _pendingLink = null;
        for (int i = 0; i < _currentChain.Count; i++)
        {
            EgoChainLink link = _currentChain[i];
            link.Handler.Status &= ~EgoCardStatus.Chaining;
            link.Handler.ReleaseEffectRelation(link.Effect);
            foreach (EgoCard t in link.Context.Targets)
                t.ReleaseEffectRelation(link.Effect);
        }
        _currentChain.Clear();
        _attackResponses.Clear();
        _pendingSpellTrapToGrave.Clear();
        _chainLimits.Clear();
        duel.Players[0].EffectUsageThisChain.Clear();
        duel.Players[1].EffectUsageThisChain.Clear();
        CurrentBuildingLink = null;
        CurrentSolvingLink = null;
    }

    private void QueueChainLink(EgoChainLink link, EgoChainContinuation continuation, bool deferCallbacks)
    {
        _continuation = continuation;
        _pendingLink = (link, deferCallbacks);
        _stage = Stage.AddLink;
    }

    private static bool HasCheckedScriptCallbacks(EgoEffect effect) =>
        effect.Cost is null && effect.Target is null &&
        (effect.AsyncCost is not null || effect.AsyncTarget is not null) &&
        (effect.AsyncCost is null || effect.RawCost is not null && effect.CostCheck is not null) &&
        (effect.AsyncTarget is null || effect.RawTarget is not null && effect.TargetCheck is not null);

    private void AddLink(EgoChainLink link, bool deferCallbacks)
    {
        if (_currentChain.Count == 0)
            duel.BeginChainTiming();
        RecordEffectUsage(link.TriggerPlayer, link.Effect);
        if ((uint)link.TriggerPlayer <= 1U)
        {
            duel.Players[link.TriggerPlayer].ChainsActivatedThisTurn++;
            duel.RecordChainActivity(link.TriggerPlayer, link.Effect, link.ChainNumber, cancel: false);
        }

        // 建立发动卡自身与本次效果的世代关联（若结算前离场或变里侧则自动失效）
        if (link.Handler.Location == link.TriggerLocation)
            link.Handler.CreateEffectRelation(link.Effect);

        link.Handler.Status |= EgoCardStatus.Chaining;
        _currentChain.Add(link);
        _stage = deferCallbacks ? Stage.Cost : Stage.Chained;
        if (deferCallbacks)
            CurrentBuildingLink = link;
        duel.EmitEvent(new EgoChainLinkAddedEvent(link));
        if (!deferCallbacks)
            PublishTargets(link);
    }

    private void PublishTargets(EgoChainLink link)
    {
        if (link.Context.Targets.Count > 0 && link.Effect.IsHasProperty(EgoEffectFlag.CardTarget))
            duel.EmitEvent(new EgoBecomeTargetEvent(link.Context.Targets.ToArray()));
    }

    // MSG_CHAINING 必须保留支付前的卡位。代价与取对象可分别挂起，恢复时不能再次扣费。
    private void RunActivationCallback(EgoChainLink link, bool cost)
    {
        var effect = link.Effect;
        var callback = cost ? effect.AsyncCost : effect.AsyncTarget;
        _stage = cost ? Stage.Target : Stage.Chained;
        if (callback is null || cost && !effect.IsCostChecked)
        {
            Complete(true);
            return;
        }

        bool accepted = false;
        var prompt = duel.Interactions.StartAndPump(
            async ct => { accepted = await callback(link.Context, ct); },
            () => Complete(accepted));
        if (prompt is not null)
            duel.IssuePrompt(prompt);

        void Complete(bool success)
        {
            if (success && cost && !duel.IsEnded) return;
            CurrentBuildingLink = null;
            if (duel.IsEnded) return;
            if (success)
                PublishTargets(link);
            else
            {
                // 已向客户端公布的环不能直接删掉。脚本执行失败时保留环号，跳过操作并正常收尾。
                _stage = Stage.Abort;
                duel.EmitEvent(new EgoChainStepEvent(GameMessage.Chained, link.ChainNumber));
            }
        }
    }

    private void ConfirmLink(EgoChainLink link)
    {
        // 发动代价可以登记留场效果。结算脚本会在装备前读取此状态，不能推迟到送墓阶段再判断。
        if (_pendingSpellTrapToGrave.Contains(link.Handler) && !link.Handler.HasActiveEffect(EgoEffectCode.RemainField))
            link.Handler.Status |= EgoCardStatus.LeaveConfirmed;
        duel.EmitEvent(new EgoChainStepEvent(GameMessage.Chained, link.ChainNumber));
        duel.EventBus.Raise(
            EgoEffectCode.EventChainActivated,
            link.TriggerPlayer,
            link.Handler,
            EgoReason.Effect,
            link.Effect,
            link.TriggerPlayer,
            eventValue: link.ChainNumber,
            continuousOnly: true);

        _consecutivePasses = 0;
    }

    private void OfferPriority(EgoChainLink link)
    {
        // 若仍处于 OCG 四桶 SEGOC 诱发入链阶段，继续处理剩余同时诱发，全部入链后再开启快速效果响应窗口
        if (duel.EventBus.HasActiveSegoc)
        {
            duel.EventBus.AdvanceSegoc();
            return;
        }

        int firstResponder = (duel.Flags & EgoDuelFlags.InvertedQuickPriority) != 0
            ? link.TriggerPlayer
            : 1 - link.TriggerPlayer;
        OfferChainResponse(firstResponder);
    }

    private List<EgoTriggerEventContext>? CollectAttackResponses(int player, List<EgoEffect> candidates)
    {
        if (_continuation != EgoChainContinuation.AttackDeclaration)
            return null;

        // 保留宣言时的事件参数，每次取得优先权时重查可发动性。后续自由连锁没有对应的事件参数。
        List<EgoTriggerEventContext>? contexts = null;
        foreach (var (owner, effect, context) in _attackResponses)
        {
            if (owner != player || effect.Handler.Controller != player || !CanRespond(player, effect) ||
                !CanTriggerEffect(player, effect.Handler, effect, context))
                continue;
            candidates.Add(effect);
            (contexts ??= []).Add(context);
        }
        return contexts;
    }

    private void OfferChainResponse(int player)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            List<EgoEffect> candidates = [];
            var contexts = CollectAttackResponses(player, candidates);
            CollectChainableResponses(player, candidates);
            if (candidates.Count > 0 || duel.PromptEmptyChains)
            {
                duel.IssuePrompt(new EgoChainPrompt(player, candidates, _continuation, contexts));
                return;
            }

            _consecutivePasses++;
            if (_consecutivePasses >= 2)
                break;
            player = 1 - player;
        }

        ResolveCurrentChain();
    }

    private void ResolveCurrentChain()
    {
        _attackResponses.Clear();
        if (_currentChain.Count == 0)
        {
            ResumeContinuation();
            return;
        }
        foreach (var link in _currentChain)
            link.Handler.Status &= ~EgoCardStatus.Chaining;
        _stage = Stage.Solving;
    }

    // 每次只推进一个步骤，使脚本挂起和宿主在批次之间的查询都能看到正确的当前连锁。
    internal bool Advance()
    {
        Stage stage = _stage;
        _stage = Stage.None;
        switch (stage)
        {
            case Stage.None:
                return false;
            case Stage.AddLink:
                var (link, deferred) = _pendingLink!.Value;
                _pendingLink = null;
                AddLink(link, deferred);
                break;
            case Stage.Cost:
            case Stage.Target:
                RunActivationCallback(_currentChain[^1], cost: stage == Stage.Cost);
                break;
            case Stage.Chained:
                _stage = Stage.Priority;
                ConfirmLink(_currentChain[^1]);
                break;
            case Stage.Abort:
                _stage = Stage.Priority;
                _consecutivePasses = 0;
                CancelActivation(_currentChain[^1]);
                break;
            case Stage.Priority:
                OfferPriority(_currentChain[^1]);
                break;
            case Stage.Solving:
                CurrentSolvingLink = _currentChain[^1];
                _stage = Stage.Execute;
                duel.EventBus.BeginActionStep();
                RaiseChainStep(CurrentSolvingLink, GameMessage.ChainSolving, EgoEffectCode.EventChainSolving);
                break;
            case Stage.Execute:
                ExecuteLink(CurrentSolvingLink!);
                break;
            case Stage.Solved:
                EgoChainLink solved = CurrentSolvingLink!;
                RaiseChainStep(solved, GameMessage.ChainSolved, EgoEffectCode.EventChainSolved);
                solved.Handler.ReleaseEffectRelation(solved.Effect);
                foreach (EgoCard target in solved.Context.Targets)
                    target.ReleaseEffectRelation(solved.Effect);
                _currentChain.RemoveAt(_currentChain.Count - 1);
                CurrentSolvingLink = null;
                _stage = _currentChain.Count == 0 ? Stage.RemoveSpells : Stage.Solving;
                break;
            case Stage.RemoveSpells:
                _stage = Stage.End;
                SendResolvedSpellsToGrave();
                break;
            case Stage.End:
                _stage = Stage.Resume;
                foreach (EgoCard spell in _pendingSpellTrapToGrave)
                    if (spell.Location == CardLocation.Grave)
                        spell.Status |= EgoCardStatus.EffectEnabled;
                _pendingSpellTrapToGrave.Clear();
                _chainLimits.Clear();
                duel.Players[0].EffectUsageThisChain.Clear();
                duel.Players[1].EffectUsageThisChain.Clear();
                duel.ResetChainEffects();
                duel.EmitEvent(new EgoChainEndedEvent());
                break;
            case Stage.Resume:
                duel.AdjustSelfDestroy();
                duel.EventBus.Raise(EgoEffectCode.EventChainEnd, duel.TurnPlayer, continuousOnly: true);
                // 是否省略空询问由 OfferPhaseResponse 决定。连锁结束后可能刚有合法的快速效果。
                if (!duel.IsEnded && _continuation is
                    EgoChainContinuation.IdleMainPhase or EgoChainContinuation.MainEnd or
                    EgoChainContinuation.BattlePhase or EgoChainContinuation.BattleStepEnd or
                    EgoChainContinuation.AfterChain or EgoChainContinuation.AfterSummon or EgoChainContinuation.AfterDraw or
                    EgoChainContinuation.PhaseEvent)
                    duel.OfferChainEndResponse();
                else
                    ResumeContinuation();
                break;
        }
        return true;
    }

    private void RaiseChainStep(EgoChainLink link, GameMessage message, EgoEffectCode code)
    {
        duel.EmitEvent(new EgoChainStepEvent(message, link.ChainNumber));
        duel.EventBus.Raise(code, link.TriggerPlayer, link.Handler, EgoReason.Effect,
            link.Effect, link.TriggerPlayer, eventValue: link.ChainNumber, continuousOnly: true);
    }

    private void ExecuteLink(EgoChainLink link)
    {
        _stage = Stage.Solved;
        bool activating = (link.Effect.Type & EgoEffectType.Activate) != 0;
        EgoCard handler = link.Handler;
        if (activating && !link.IsNegated && handler.IsOnField && handler.IsFaceUp)
            handler.Status |= EgoCardStatus.EffectEnabled;
        bool requiresField = activating
            ? handler.IsType(CardType.Continuous) || handler.IsType(CardType.Field) || handler.IsType(CardType.Equip) || handler.IsInPendulumZone
            : (link.Effect.Type & EgoEffectType.Field) != 0 && handler.IsSpellOrTrapOnFieldType();
        if (link.IsNegated || IsLinkEffectDisabled(link) || (requiresField && !handler.IsRelateToEffect(link.Effect)))
            return;

        if (link.Effect.AsyncOperation is { } operation)
        {
            var prompt = duel.Interactions.StartAndPump(async ct => await operation(link.Context, ct));
            if (prompt is not null)
                duel.IssuePrompt(prompt);
        }
        else
            link.Effect.Operation?.Invoke(link.Context);
        if (duel.IsEnded)
            Clear();
    }

    private void SendResolvedSpellsToGrave()
    {
        // 连锁清理不推进事件步戳，避免最后一环的选发效果错过时点。
        duel.EventBus.SetSuppressStampAdvance(true);
        try
        {
            foreach (EgoCard spell in _pendingSpellTrapToGrave)
            {
                bool shouldSend = spell.IsStatus(EgoCardStatus.LeaveConfirmed) &&
                                  !spell.HasActiveEffect(EgoEffectCode.RemainField);
                spell.Status &= ~EgoCardStatus.LeaveConfirmed;
                if (shouldSend && spell.Location == CardLocation.SpellZone)
                {
                    spell.Status &= ~EgoCardStatus.EffectEnabled;
                    duel.SendToGrave(spell, EgoReason.Rule, 2);
                }
            }
        }
        finally
        {
            duel.EventBus.SetSuppressStampAdvance(false);
        }
    }

    private void ResumeContinuation()
    {
        if (duel.IsBattleResponseWindow(_continuation))
        {
            if (duel.CurrentPrompt is null && !duel.EventBus.TryProcessPendingTriggers(_continuation))
            {
                duel.CloseBattleResponseWindow();
                duel.Battle.ResumeBattleWindow(_continuation);
            }
            return;
        }

        if (_continuation == EgoChainContinuation.AttackDeclaration)
        {
            duel.Battle.ResolvePendingBattle();
            return;
        }

        if (!duel.IsEnded && duel.CurrentPrompt is null)
            duel.EventBus.TryProcessPendingTriggers(_continuation);
    }

    private bool CanActivateEffect(int player, EgoCard card, EgoEffect eff, bool quickOnly)
    {
        if (!eff.IsActive || !eff.IsManualActivatableType)
            return false;

        // 绑定特定事件的 Activate / Quick 效果（如 EVENT_ATTACK_ANNOUNCE 的魔法筒）只能由对应事件触发，不可在空闲时点手动发动
        if ((eff.Type & (EgoEffectType.Activate | EgoEffectType.QuickOptional | EgoEffectType.QuickForced)) != 0 &&
            eff.Code != EgoEffectCode.None &&
            eff.Code != EgoEffectCode.FreeChain)
        {
            if (eff.Code != EgoEffectCode.EventChainActivated || _currentChain.Count == 0)
                return false;
        }

        if (quickOnly && !eff.IsQuickEffect)
            return false;
        if (!eff.IsInRange(card))
            return false;
        if (IsAlreadyOnCurrentChain(eff))
            return false;
        if (IsActivationBlocked(player, card, eff))
            return false;

        if ((eff.Type & EgoEffectType.Activate) != 0 &&
            card.Location == CardLocation.SpellZone &&
            card.IsFaceUp)
            return false;

        if (card.IsOnField &&
            card.IsFaceDown &&
            (eff.Type & EgoEffectType.Activate) == 0 &&
            !eff.IsHasProperty(EgoEffectFlag.SetAvailable))
            return false;

        if (card.Location == CardLocation.SpellZone &&
            card.IsFaceDown &&
            (card.Status & EgoCardStatus.SetTurn) != 0)
        {
            if (card.IsTrap && !card.HasActiveEffect(EgoEffectCode.TrapActInSetTurn))
                return false;
            if (card.IsType(CardType.QuickPlay) && !card.HasActiveEffect(EgoEffectCode.QpActInSetTurn))
                return false;
        }

        if (card.Location == CardLocation.Hand && (eff.Type & EgoEffectType.Activate) != 0)
        {
            if (card.IsType(CardType.Pendulum))
            {
                if (player != duel.TurnPlayer || duel.CurrentPhase is not (DuelPhase.Main1 or DuelPhase.Main2))
                    return false;
                if (duel.Zones.FindFirstFreePendulumZone(player) < 0)
                    return false;
            }
            else
            {
                if (card.IsSpell && !card.IsType(CardType.QuickPlay) &&
                    (player != duel.TurnPlayer || duel.CurrentPhase is not (DuelPhase.Main1 or DuelPhase.Main2)))
                    return false;
                if (card.IsTrap && !card.HasActiveEffect(EgoEffectCode.TrapActInHand))
                    return false;
                if (card.IsType(CardType.QuickPlay) && player != duel.TurnPlayer && !card.HasActiveEffect(EgoEffectCode.QpActInNtpHand))
                    return false;
                if (duel.Zones.FindFirstFreeSpellZone(player, card.IsType(CardType.Field)) < 0)
                    return false;
            }
        }
        else if ((eff.Type & EgoEffectType.Activate) != 0 && card.IsType(CardType.Pendulum))
        {
            return false;
        }

        if (!CanUseEffectCountLimit(player, eff))
            return false;

        EgoTriggerEventContext? chainCtx = null;
        if (eff.Code == EgoEffectCode.EventChainActivated && _currentChain.Count > 0)
        {
            EgoChainLink top = _currentChain[^1];
            chainCtx = new EgoTriggerEventContext(
                new EgoGroup([top.Handler]),
                top.TriggerPlayer,
                top.ChainNumber,
                top.Effect,
                EgoReason.Effect,
                top.TriggerPlayer);
        }

        return EvaluateActivationChecks(player, card, eff, chainCtx);
    }

    private bool IsAlreadyOnCurrentChain(EgoEffect eff)
    {
        for (int i = 0; i < _currentChain.Count; i++)
        {
            if (ReferenceEquals(_currentChain[i].Effect, eff))
                return true;
        }
        return false;
    }

    private bool EvaluateActivationChecks(
        int player,
        EgoCard card,
        EgoEffect eff,
        EgoTriggerEventContext? triggerCtx = null)
    {
        EgoEffectContext checkCtx = new()
        {
            Duel = duel,
            Effect = eff,
            Handler = card,
            TriggerPlayer = player,
            EventGroup = triggerCtx?.EventGroup,
            EventPlayer = triggerCtx?.EventPlayer ?? 0,
            EventValue = triggerCtx?.EventValue ?? 0,
            ReasonEffect = triggerCtx?.ReasonEffect,
            Reason = triggerCtx?.Reason ?? EgoReason.None,
            ReasonPlayer = triggerCtx?.ReasonPlayer ?? triggerCtx?.EventPlayer ?? 0,
            ChainLinkNumber = _currentChain.Count + 1
        };

        if (eff.Condition is not null && !eff.Condition(checkCtx))
            return false;
        if (eff.IsCostChecked && eff.CostCheck is not null && !eff.CostCheck(checkCtx))
            return false;
        if (eff.TargetCheck is not null && !eff.TargetCheck(checkCtx))
            return false;
        return true;
    }

    public bool CanUseEffectCountLimit(int player, EgoEffect effect)
    {
        if (effect.CountLimit <= 0)
            return true;
        ulong key = effect.GenerateCountMapKey();
        Dictionary<ulong, int> usageMap = ResolveCountUsageMap(player, effect);
        usageMap.TryGetValue(key, out int used);
        return used < effect.CountLimit;
    }

    public int GetRemainingCountLimit(int player, EgoEffect effect)
    {
        if (effect.CountLimit <= 0)
            return 0;
        if ((uint)player > 1U)
            return effect.CountLimit;
        ulong key = effect.GenerateCountMapKey();
        Dictionary<ulong, int> usageMap = ResolveCountUsageMap(player, effect);
        usageMap.TryGetValue(key, out int used);
        return Math.Max(0, effect.CountLimit - used);
    }

    public void RecordEffectUsage(int player, EgoEffect effect)
    {
        if (effect.CountLimit <= 0)
            return;
        ulong key = effect.GenerateCountMapKey();
        Dictionary<ulong, int> usageMap = ResolveCountUsageMap(player, effect);
        usageMap.TryGetValue(key, out int used);
        usageMap[key] = used + 1;
    }

    public void RestoreEffectCountLimit(int player, EgoEffect effect, int count = 1)
    {
        if (effect.CountLimit <= 0 || count <= 0)
            return;
        ulong key = effect.GenerateCountMapKey();
        Dictionary<ulong, int> usageMap = ResolveCountUsageMap(player, effect);
        if (!usageMap.TryGetValue(key, out int used) || used <= 0)
            return;
        int next = used - count;
        if (next <= 0)
            usageMap.Remove(key);
        else
            usageMap[key] = next;
    }

    private Dictionary<ulong, int> ResolveCountUsageMap(int player, EgoEffect effect)
    {
        EgoPlayerField field = duel.Players[player];
        EgoEffectCountFlag flag = effect.EffectiveCountFlag;
        if ((flag & EgoEffectCountFlag.Duel) != 0)
            return field.EffectUsageThisDuel;
        if ((flag & EgoEffectCountFlag.Chain) != 0)
            return field.EffectUsageThisChain;
        return field.EffectUsageThisTurn;
    }
}

internal static class EgoChainCardExtensions
{
    public static bool IsSpellOrTrapOnFieldType(this EgoCard card) =>
        (card.IsSpell || card.IsTrap) &&
        (card.IsType(CardType.Continuous) || card.IsType(CardType.Field) || card.IsType(CardType.Equip) || card.IsInPendulumZone);
}
