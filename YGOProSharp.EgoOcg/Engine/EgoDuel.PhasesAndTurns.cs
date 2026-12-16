using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

public sealed partial class EgoDuel
{
    // ==================== 回合、阶段流转与协程挂起交互 ====================

    private enum DrawStage { Begin, PreDraw, Draw, AfterDraw, PhaseEvent, Done }
    private DrawStage _drawStage;
    private bool _drewThisPhase;
    private EgoChainContinuation? _phasePass;
    private bool _skipCurrentTurn;
    private bool _manualShuffleUsed;
    internal bool SummonCancelable { get; private set; }
    private bool _endAfterBattle;
    private readonly int[] _turnsByPlayer = new int[2];

    public int GetTurnCount(int player = -1) => player is 0 or 1 ? _turnsByPlayer[player] : TurnCount;

    /// <summary>KCG 只推进当前玩家的计数，不进入下一回合，也不重置阶段效果。</summary>
    public void MoveTurnCount()
    {
        ThrowIfDisposed();
        if (!_started || IsEnded)
            return;
        TurnCount++;
        _turnsByPlayer[TurnPlayer]++;
        if (Options.Profile == EgoApiProfile.Kcg)
            Messages.WriteMoveTurnCount(TurnPlayer);
    }

    internal void SetPhaseSilent(DuelPhase phase) => CurrentPhase = phase;

    private readonly int[] _completedSeats = new int[2];
    private bool _openingTeamFinished;
    private bool UsesTeamTurns => (Flags & EgoDuelFlags.TagNoSwap) != 0 && !Ruleset.IsRelayMode;

    // KCG 按同队所有席位连续行动，开局队第一轮结束后才开放战斗阶段。
    private void AdvanceTurn()
    {
        if (UsesTeamTurns)
        {
            _completedSeats[TurnPlayer] = (_completedSeats[TurnPlayer] + 1) % Players[TurnPlayer].PlayerCount;
            if (_completedSeats[TurnPlayer] != 0)
            {
                BeginNewTurn(TurnPlayer);
                return;
            }
            _openingTeamFinished = true;
        }
        BeginNewTurn(1 - TurnPlayer);
    }

    private void BeginNewTurn(int player)
    {
        // 跨回合只按刚结束的玩家结算一次 PHASE_END，之后进入抽卡阶段不再重复扣次数。
        if (TurnCount > 0)
        {
            ResetPhaseEffectsInternal(DuelPhase.End, TurnPlayer);
            Players[0].ClearTurnCounters();
            Players[1].ClearTurnCounters();
            _customActivityCounts.Clear();
            _spSummonedOnceThisTurn.Clear();
            AdjustFieldControl();
        }

        TurnCount++;
        _turnsByPlayer[player]++;
        TurnPlayer = player;
        Array.Clear(_pendulumSummonedThisTurn);
        _endAfterBattle = false;

        EmitEvent(new EgoTurnStartedEvent(TurnCount, player));

        // 双打按席位轮换，即使下一位已经无牌，也要交接后由抽卡规则决定胜负。
        if (TurnCount > 1 && !Ruleset.IsRelayMode &&
            ((Ruleset.Flags & EgoDuelFlags.ClassicTagMode) != 0 || Players[player].ReserveTeammates.Count > 0))
        {
            PerformTagSwap(player);
        }

        // 跳过的回合仍发出 MSG_NEW_TURN 并轮换队友。交回 Step 推进，避免连续跳过时递归。
        _skipCurrentTurn = IsPlayerAffectedByEffect(player, EgoEffectCode.SkipTurn);
        if (_skipCurrentTurn)
        {
            ResetPhaseEffectsInternal(DuelPhase.Draw, player);
            ResetPhaseEffectsInternal(DuelPhase.Standby, player);
            return;
        }

        _drawStage = DrawStage.Begin;
        if (Options.Profile == EgoApiProfile.Classic)
            BeginDrawPhase();
    }

    private void BeginDrawPhase()
    {
        _drawStage = DrawStage.PreDraw;
        EnterPhase(DuelPhase.Draw);
    }

    private void EnterPhase(DuelPhase phase)
    {
        if (phase != DuelPhase.Draw && CurrentPhase != phase)
        {
            ResetPhaseEffectsInternal(CurrentPhase, TurnPlayer);
            AdjustFieldControl();
        }

        CurrentPhase = phase;
        if (phase is DuelPhase.Main1 or DuelPhase.Main2)
            _hintTiming[TurnPlayer] = 0;
        _phaseEventRaised = false;
        _handLimitCheckedThisEndPhase = false;
        if (phase == DuelPhase.End && IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.SkipEp))
            return;

        if (phase == DuelPhase.BattleStart && (uint)TurnPlayer <= 1U)
            Players[TurnPlayer].BattlePhasesEnteredThisTurn++;
        HasPhaseActivity = false;
        _manualShuffleUsed = false;
        EmitEvent(new EgoPhaseChangedEvent(phase));

        // 派发 EVENT_PHASE_START + PHASE_*（对齐 ygopro-core processor.cpp）
        EventBus.BeginActionStep();
        EventBus.Raise((EgoEffectCode)((uint)EgoEffectCode.EventPhaseStart | (uint)phase), TurnPlayer, null, EgoReason.Rule);
    }

    internal void ResetPhaseEffectsInternal(DuelPhase endedPhase, int turnPlayer)
    {
        uint phaseMask = (uint)endedPhase;
        for (int i = _fieldEffects.Count - 1; i >= 0; i--)
        {
            EgoEffect eff = _fieldEffects[i];
            if (!EgoCard.MatchesPhaseReset(eff.Reset, phaseMask, eff.FieldPlayer, turnPlayer))
                continue;
            eff.ResetCount--;
            if (eff.ResetCount <= 0)
            {
                eff.IsActive = false;
                _fieldEffects.RemoveAt(i);
            }
        }

        for (int p = 0; p < 2; p++)
            Players[p].RemoveResetEffectsOnPhase(endedPhase, turnPlayer);
    }

    private readonly Queue<Action> _reservedActions = [];
    private bool _executingAction;

    // 脚本要求的额外发动、规则特召必须等当前操作跑完，不能覆盖挂起的连锁或召唤。
    private bool AdvanceAction()
    {
        _executingAction = true;
        try
        {
            if (Chains.Advance() || AdvanceBattle())
                return true;
            if (_summonStage != SummonStage.None)
            {
                AdvanceSummon();
                return true;
            }
            if (!_reservedActions.TryDequeue(out var action))
                return false;
            action();
            return true;
        }
        finally
        {
            _executingAction = false;
        }
    }

    private bool MustReserveAction =>
        _executingAction || Chains.IsBusy || Interactions.HasActiveCoroutine || _summonStage != SummonStage.None;

    private bool RunOrReserveAction(Action action)
    {
        if (IsEnded || _hasResponse || _promptAfterHint is not null ||
            _pendingPrompt is not (null or EgoIdlePrompt or EgoBattlePrompt))
            return false;
        _reservedActions.Enqueue(action);
        if (MustReserveAction)
            return true;

        // 同步调用时先收起空闲菜单，在新的交互点停下，或根据变更后的场面重建菜单。
        EgoPendingPrompt? menu = _pendingPrompt;
        _pendingPrompt = null;
        for (int guard = 0; guard < 64 && !IsEnded && _pendingPrompt is null && _promptAfterHint is null; guard++)
        {
            if (AdvanceAction())
                continue;
            if (menu is EgoIdlePrompt)
                PromptIdleCommands();
            else if (menu is EgoBattlePrompt)
                PromptBattleCommands();
            break;
        }
        return true;
    }

    private void AdvanceStateMachine()
    {
        if (_skipCurrentTurn)
        {
            AdvanceTurn();
            return;
        }

        if (AdvanceAction())
            return;

        if (_phasePass is { } pass)
        {
            _phasePass = null;
            if (!OfferPhaseResponse(1 - TurnPlayer, pass))
                FinishPhasePass();
            return;
        }

        if (_drawStage == DrawStage.Begin)
            BeginDrawPhase();

        if (!IsEnded && _pendingPrompt is null)
        {
            AdjustSelfDestroy();
            if (IsEnded)
                return;

            if (_forceTurnEndAfterRelay)
            {
                _forceTurnEndAfterRelay = false;
                EnterPhase(DuelPhase.End);
            }

            EgoChainContinuation phaseCont = CurrentPhase is DuelPhase.BattleStart or DuelPhase.BattleStep or DuelPhase.Battle
                ? EgoChainContinuation.BattlePhase
                : EgoChainContinuation.IdleMainPhase;

            if (EventBus.TryProcessPendingTriggers(phaseCont))
                return;

            switch (CurrentPhase)
            {
                case DuelPhase.Draw:
                    if (IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.SkipDp))
                    {
                        EnterPhase(Ruleset.GetPhaseAfterDraw());
                        break;
                    }
                    switch (_drawStage)
                    {
                        case DrawStage.PreDraw:
                            _drawStage = DrawStage.Draw;
                            EventBus.BeginActionStep();
                            EventBus.Raise(EgoEffectCode.EventPreDraw, TurnPlayer, null, EgoReason.Rule);
                            Hint(1, TurnPlayer, 27);
                            if (!IsEnded)
                                EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase);
                            return;
                        case DrawStage.Draw:
                            _drawStage = DrawStage.AfterDraw;
                            _drewThisPhase = Draw(TurnPlayer, GetEffectiveTurnDrawCount(TurnPlayer), EgoReason.Rule) > 0;
                            return;
                        case DrawStage.AfterDraw:
                            _drawStage = DrawStage.PhaseEvent;
                            if (_drewThisPhase && OfferPhaseResponse(TurnPlayer, EgoChainContinuation.AfterDraw))
                                return;
                            goto case DrawStage.PhaseEvent;
                        case DrawStage.PhaseEvent:
                            _drawStage = DrawStage.Done;
                            if (ProcessOpeningPhaseEvent(EgoTiming.DrawPhase))
                                return;
                            break;
                    }
                    if (!IsEnded)
                        EnterPhase(Ruleset.GetPhaseAfterDraw());
                    break;

                case DuelPhase.Standby:
                    if (IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.SkipSp))
                    {
                        EnterPhase(DuelPhase.Main1);
                        break;
                    }
                    if (!_phaseEventRaised)
                    {
                        _phaseEventRaised = true;
                        if (ProcessOpeningPhaseEvent(EgoTiming.StandbyPhase))
                            return;
                    }
                    EnterPhase(DuelPhase.Main1);
                    break;

                case DuelPhase.Main1:
                    if (IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.SkipM1))
                    {
                        bool canBp = CanPlayerEnterBattlePhase(TurnPlayer);
                        EnterPhase(canBp ? DuelPhase.BattleStart : DuelPhase.End);
                        break;
                    }
                    PromptIdleCommands();
                    return;

                case DuelPhase.BattleStart:
                    if (IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.SkipBp) ||
                        IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.CannotBp))
                    {
                        EnterPhase(Ruleset.GetPhaseAfterBattleEnd());
                        break;
                    }
                    if (!_phaseEventRaised)
                    {
                        _phaseEventRaised = true;
                        EventBus.BeginActionStep();
                        EventBus.Raise((EgoEffectCode)((uint)EgoEffectCode.EventPhase | (uint)DuelPhase.BattleStart), TurnPlayer, null, EgoReason.Rule);
                        if (!IsEnded && EventBus.TryProcessPendingTriggers(EgoChainContinuation.BattlePhase))
                            return;
                    }
                    EnterPhase(DuelPhase.BattleStep);
                    break;

                case DuelPhase.BattleStep:
                    if (IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.SkipBp))
                    {
                        EnterPhase(Ruleset.GetPhaseAfterBattleEnd());
                        break;
                    }
                    PromptBattleCommands();
                    return;

                case DuelPhase.Battle:
                    if (!_phaseEventRaised)
                    {
                        _phaseEventRaised = true;
                        EventBus.BeginActionStep();
                        EventBus.Raise((EgoEffectCode)((uint)EgoEffectCode.EventPhase | (uint)DuelPhase.Battle), TurnPlayer, null, EgoReason.Rule);
                        if (!IsEnded && EventBus.TryProcessPendingTriggers(EgoChainContinuation.BattlePhase))
                            return;
                    }
                    EnterPhase(_endAfterBattle ? DuelPhase.End : Ruleset.GetPhaseAfterBattleEnd());
                    break;

                case DuelPhase.Main2:
                    if (IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.SkipM2) ||
                        IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.CannotM2))
                    {
                        EnterPhase(DuelPhase.End);
                        break;
                    }
                    PromptIdleCommands();
                    return;

                case DuelPhase.End:
                    if (IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.SkipEp) ||
                        IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.CannotEp))
                    {
                        AdvanceTurn();
                        return;
                    }
                    if (!_phaseEventRaised)
                    {
                        _phaseEventRaised = true;
                        EventBus.BeginActionStep();
                        EventBus.EnterCompoundAction();
                        try
                        {
                            EventBus.Raise((EgoEffectCode)((uint)EgoEffectCode.EventPhase | (uint)DuelPhase.End), TurnPlayer, null, EgoReason.Rule);
                            EventBus.Raise(EgoEffectCode.EventTurnEnd, TurnPlayer, null, EgoReason.Rule);
                        }
                        finally
                        {
                            EventBus.ExitCompoundAction();
                        }
                        if (!IsEnded && EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase))
                            return;
                    }
                    if (!_handLimitCheckedThisEndPhase)
                    {
                        _handLimitCheckedThisEndPhase = true;
                        if (TryEnforceHandLimitInteractive(TurnPlayer))
                            return;
                        if (!IsEnded && EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase))
                            return;
                    }
                    if (!IsEnded)
                        AdvanceTurn();
                    return;

                default:
                    EnterPhase(DuelPhase.End);
                    break;
            }
        }
    }

    internal bool CanPlayerEnterBattlePhase(int player)
    {
        if ((UsesTeamTurns && !_openingTeamFinished && TurnCount > 1) ||
            IsPlayerAffectedByEffect(player, EgoEffectCode.SkipBp) ||
            IsPlayerAffectedByEffect(player, EgoEffectCode.CannotBp))
            return false;
        return Ruleset.CanEnterBattlePhase(TurnCount, CurrentPhase) ||
               (CurrentPhase == DuelPhase.Main1 && IsPlayerAffectedByEffect(player, EgoEffectCode.BpFirstTurn));
    }

    private int GetEffectiveTurnDrawCount(int player)
    {
        int baseCount = Ruleset.GetTurnDrawCount(TurnCount, Players[player]);
        if (TurnCount == 1 && !Ruleset.AllowsFirstTurnDraw)
            return 0;
        foreach (EgoEffect eff in EnumeratePlayerEffects(player, EgoEffectCode.DrawCount))
            baseCount = Math.Max(0, eff.EvaluateIntValue());
        return baseCount;
    }

    private int? GetEffectiveHandLimit(int player)
    {
        int? limit = Ruleset.EndPhaseHandLimit;
        foreach (EgoEffect eff in EnumeratePlayerEffects(player, EgoEffectCode.HandLimit))
            limit = Math.Max(0, eff.EvaluateIntValue());
        return limit;
    }

    /// <summary>
    /// 结束阶段手牌上限调整：当手牌超过上限（默认 6 张，受 <c>EFFECT_HAND_LIMIT</c> 修正）时，
    /// 令回合玩家自行选择要丢弃的手牌（不再硬编码盲切末尾手牌），并正常触发丢弃送墓诱发。
    /// </summary>
    private bool TryEnforceHandLimitInteractive(int player)
    {
        if (GetEffectiveHandLimit(player) is not int limit)
            return false;

        EgoPlayerField field = Players[player];
        int discardCount = field.Hand.Count - limit;
        if (discardCount <= 0)
            return false;

        if (discardCount >= field.Hand.Count)
        {
            EventBus.EnterCompoundAction();
            try
            {
                foreach (EgoCard card in field.Hand.ToList())
                    SendToGrave(card, EgoReason.Rule | EgoReason.Discard);
            }
            finally
            {
                EventBus.ExitCompoundAction();
            }
            return false;
        }

        List<EgoCard> handPool = [.. field.Hand];
        EgoPendingPrompt? suspended = Interactions.StartAndPump(
            async ct =>
            {
                IReadOnlyList<EgoCard> chosen = await SelectCardsAsync(
                    player,
                    handPool,
                    discardCount,
                    discardCount,
                    cancelable: false,
                    message: "hand_limit_discard",
                    ct);
                EventBus.EnterCompoundAction();
                try
                {
                    foreach (EgoCard card in chosen)
                        SendToGrave(card, EgoReason.Rule | EgoReason.Discard);
                }
                finally
                {
                    EventBus.ExitCompoundAction();
                }
            });

        if (suspended is not null)
        {
            IssuePrompt(suspended);
            return true;
        }
        return false;
    }

    private void PromptIdleCommands()
    {
        SummonCancelable = false;
        EgoPlayerField self = Players[TurnPlayer];

        List<EgoCard> summonable = [];
        List<EgoCard> spSummonable = [];
        List<EgoCard> reposable = [];
        List<EgoCard> mSetable = [];
        List<EgoCard> sSetable = [];
        List<EgoEffect> activatable = [];

        foreach (EgoCard card in self.Hand)
        {
            if (card.IsMonster)
            {
                if (CanNormalSummonOrSet(TurnPlayer, card, isSet: false))
                {
                    summonable.Add(card);
                }
                if (CanNormalSummonOrSet(TurnPlayer, card, isSet: true))
                {
                    mSetable.Add(card);
                }
            }
            else if (card.IsSpell || card.IsTrap)
            {
                if (!IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.CannotSSet) &&
                    !card.HasActiveEffect(EgoEffectCode.CannotSSet) &&
                    Zones.FindFirstFreeSpellZone(TurnPlayer, card.IsType(CardType.Field)) >= 0)
                {
                    sSetable.Add(card);
                }
            }
        }

        // 扫描可通过规则特召（EFFECT_SPSUMMON_PROC）上场的怪兽（手牌/墓地/除外/额外）及灵摆召唤刻度入口
        foreach (EgoCard candidate in self.Hand.Concat(self.Grave).Concat(self.Removed).Concat(self.Extra))
        {
            if (!candidate.IsMonster)
                continue;
            if (FindUsableSpSummonProcs(TurnPlayer, candidate).Count > 0)
                spSummonable.Add(candidate);
        }

        if (TryGetPendulumScaleEntry(TurnPlayer, out EgoCard? pScaleCard) && pScaleCard is not null && !spSummonable.Contains(pScaleCard))
            spSummonable.Add(pScaleCard);

        foreach (EgoCard monster in self.EnumerateMonsters())
        {
            bool allowedThisTurn = monster.TurnId < TurnCount ||
                                   (Ruleset.CanRepositionIfNonSummonPlayer && monster.SummonPlayer != TurnPlayer);
            bool blockedByFormStatus = monster.IsStatus(EgoCardStatus.CannotChangeForm) &&
                                       !(Ruleset.CanRepositionIfNonSummonPlayer && monster.SummonPlayer != TurnPlayer);
            bool flipSummonBlocked = monster.IsFaceDown &&
                                     (IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.CannotFlipSummon) ||
                                      monster.HasActiveEffect(EgoEffectCode.CannotFlipSummon));
            if (allowedThisTurn &&
                !monster.PositionChangedThisTurn &&
                !monster.AnnouncedAttackThisTurn &&
                !blockedByFormStatus &&
                !flipSummonBlocked &&
                !monster.IsType(CardType.Link) &&
                !monster.HasActiveEffect(EgoEffectCode.CannotChangePosition))
            {
                reposable.Add(monster);
            }
        }

        Chains.CollectActivatableEffects(TurnPlayer, quickOnly: false, activatable);
        List<EgoSkillInstance> activatableSkills = CollectActivatableSkills(TurnPlayer);

        bool canEnterBattle = CanPlayerEnterBattlePhase(TurnPlayer);
        bool canEnterEnd = !IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.CannotEp);

        EgoIdlePrompt prompt = new(
            TurnPlayer,
            summonable,
            spSummonable,
            reposable,
            mSetable,
            sSetable,
            activatable,
            CanEnterBattle: canEnterBattle,
            CanEnterEnd: canEnterEnd,
            ActivatableSkills: activatableSkills,
            CanShuffle: !_manualShuffleUsed && Players[TurnPlayer].Hand.Count > 1);

        IssuePrompt(prompt);
    }

    private void PromptBattleCommands()
    {
        EgoPlayerField self = Players[TurnPlayer];

        List<EgoEffect> activatable = [];
        List<EgoAttackCandidate> attackable = [];

        Chains.CollectActivatableEffects(TurnPlayer, quickOnly: true, activatable);

        foreach (EgoCard monster in self.EnumerateMonsters())
        {
            bool canPosAttack = monster.Position == CardPosition.FaceUpAttack ||
                (monster.Position == CardPosition.FaceUpDefence && monster.HasActiveEffect(EgoEffectCode.DefenseAttack));

            if (canPosAttack &&
                !monster.HasActiveEffect(EgoEffectCode.CannotAttack) &&
                !monster.HasActiveEffect(EgoEffectCode.CannotAttackAnnounce))
            {
                List<EgoCard> targets = Battle.GetAttackableTargets(monster, out bool direct);
                if (targets.Count > 0 || direct)
                    attackable.Add(new EgoAttackCandidate(monster, direct));
            }
        }

        bool canEnterMain2 = Ruleset.HasMainPhase2 &&
                             !IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.SkipM2) &&
                             !IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.CannotM2);

        IssuePrompt(new EgoBattlePrompt(
            TurnPlayer,
            activatable,
            attackable,
            CanEnterMain2: canEnterMain2,
            CanEnterEnd: !IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.CannotEp)));
    }

    // ==================== 协程交互原语与响应分发 ====================

    public async ValueTask<IReadOnlyList<EgoCard>> SelectCardsAsync(
        int player,
        IReadOnlyList<EgoCard> candidates,
        int min,
        int max,
        bool cancelable = false,
        string? message = null,
        CancellationToken ct = default) =>
        (await SelectCardsWithResultAsync(player, candidates, min, max, cancelable, message, ct)).Cards;

    public async ValueTask<EgoCardsSelectedAnswer> SelectCardsWithResultAsync(
        int player,
        IReadOnlyList<EgoCard> candidates,
        int min,
        int max,
        bool cancelable = false,
        string? message = null,
        CancellationToken ct = default)
    {
        if (candidates.Count == 0 || max <= 0)
            return new EgoCardsSelectedAnswer([]);

        if (Options.Profile == EgoApiProfile.Classic)
            candidates = EgoClassicSelection.Order(candidates, player, TurnPlayer);
        int effectiveMin = Math.Clamp(min, 0, candidates.Count);
        int effectiveMax = Math.Clamp(max, effectiveMin, candidates.Count);

        EgoCardSelectPrompt prompt = new(player, candidates, effectiveMin, effectiveMax, cancelable, message);
        EgoInteractionAnswer answer = await Interactions.SuspendAsync(prompt, ct);
        return answer as EgoCardsSelectedAnswer ?? new EgoCardsSelectedAnswer([], Canceled: true);
    }

    public async ValueTask<EgoCard?> SelectUnselectCardAsync(
        int player,
        IReadOnlyList<EgoCard> selectCards,
        IReadOnlyList<EgoCard> unselectCards,
        bool finishable,
        bool cancelable,
        int min = 1,
        int max = 1,
        CancellationToken ct = default)
    {
        if ((selectCards.Count == 0 && unselectCards.Count == 0) || min > max)
            return null;

        if (Options.Profile == EgoApiProfile.Classic)
            selectCards = EgoClassicSelection.Order(selectCards, player, TurnPlayer);
        int limit = Options.Profile == EgoApiProfile.Classic ? byte.MaxValue : int.MaxValue;
        int c1 = Math.Min(limit, selectCards.Count);
        int c2 = Math.Min(limit, unselectCards.Count);
        List<EgoCard> combined = new(c1 + c2);
        for (int i = 0; i < c1; i++)
            combined.Add(selectCards[i]);
        List<EgoCard> unselectBounded = new(c2);
        for (int i = 0; i < c2; i++)
        {
            combined.Add(unselectCards[i]);
            unselectBounded.Add(unselectCards[i]);
        }

        EgoCardSelectPrompt prompt = new(
            player,
            combined,
            MinCount: 1,
            MaxCount: 1,
            Cancelable: cancelable,
            Message: null,
            UnselectCandidates: unselectBounded,
            Finishable: finishable,
            DisplayMin: Math.Clamp(min, 0, limit),
            DisplayMax: Math.Clamp(max, 0, limit));

        EgoInteractionAnswer answer = await Interactions.SuspendAsync(prompt, ct);
        return answer is EgoCardsSelectedAnswer { Cards.Count: > 0 } res ? res.Cards[0] : null;
    }

    public async ValueTask<bool> SelectYesNoAsync(int player, string message, ulong description = 0, CancellationToken ct = default, EgoCard? effectCard = null)
    {
        EgoYesNoPrompt prompt = new(player, message, description, effectCard);
        EgoInteractionAnswer answer = await Interactions.SuspendAsync(prompt, ct);
        return answer is EgoYesNoAnswer yn && yn.Accepted;
    }

    public async ValueTask<int> SelectOptionAsync(int player, IReadOnlyList<string> options, string? message = null, CancellationToken ct = default)
    {
        if (options.Count == 0)
            return -1;
        EgoOptionPrompt prompt = new(player, options, message);
        EgoInteractionAnswer answer = await Interactions.SuspendAsync(prompt, ct);
        return answer is EgoOptionSelectedAnswer opt ? opt.SelectedIndex : 0;
    }

    public async ValueTask<CardPosition> SelectPositionAsync(int player, EgoCard card, CardPosition allowedPositions, CancellationToken ct = default)
    {
        CardPosition masked = allowedPositions & (CardPosition.FaceUpAttack | CardPosition.FaceDownAttack | CardPosition.FaceUpDefence | CardPosition.FaceDownDefence);
        if (masked == 0)
            return CardPosition.FaceUpAttack;
        if (System.Numerics.BitOperations.PopCount((uint)masked) == 1)
            return masked;

        EgoPositionPrompt prompt = new(player, card, masked);
        EgoInteractionAnswer answer = await Interactions.SuspendAsync(prompt, ct);
        return answer is EgoPositionSelectedAnswer pos ? pos.Position : CardPosition.FaceUpAttack;
    }

    public async ValueTask<EgoPlaceSelectedAnswer> SelectPlaceAsync(
        int player,
        byte count,
        uint disabledZoneMask,
        bool isDisableField = false,
        uint hintCardCode = 0,
        CancellationToken ct = default)
    {
        disabledZoneMask |= GetStructuralInvalidPlaceMask();
        uint selectable = ~disabledZoneMask;
        int availCount = System.Numerics.BitOperations.PopCount(selectable);
        if (availCount == 0)
            return new EgoPlaceSelectedAnswer([], 0U, Canceled: count == 0);

        if ((count == 1 && availCount == 1) || (player == 1 && (Flags & EgoDuelFlags.SimpleAi) != 0))
        {
            List<EgoSelectedZone> autoZones = [];
            uint autoMask = 0U;
            int required = Math.Max(1, (int)count);
            ReadOnlySpan<int> pref = [6, 5, 2, 1, 3, 0, 4];
            foreach (int side in (ReadOnlySpan<int>)[0, 16])
            {
                foreach (int locOff in (ReadOnlySpan<int>)[0, 8])
                {
                    foreach (int s in pref)
                    {
                        if (autoZones.Count >= required)
                            break;
                        int bitIdx = side + locOff + s;
                        uint bit = 1U << bitIdx;
                        if ((selectable & bit) == 0U)
                            continue;
                        int p = side == 0 ? player : (1 - player);
                        CardLocation loc = locOff == 0 ? CardLocation.MonsterZone : CardLocation.SpellZone;
                        autoZones.Add(new EgoSelectedZone(p, loc, s));
                        autoMask |= bit;
                    }
                }
            }
            if (autoZones.Count > 0)
                return new EgoPlaceSelectedAnswer(autoZones, autoMask);
        }

        if (hintCardCode != 0)
            Hint(3, player, hintCardCode);

        EgoPlacePrompt prompt = new(player, count, disabledZoneMask, isDisableField);
        EgoInteractionAnswer answer = await Interactions.SuspendAsync(prompt, ct);
        return answer as EgoPlaceSelectedAnswer ?? new EgoPlaceSelectedAnswer([], 0U, Canceled: count == 0);
    }

    public async ValueTask<uint> SelectFieldZoneMaskAsync(
        int player,
        int count,
        CardLocation selfLoc,
        CardLocation oppLoc,
        uint filterMask,
        bool requireEmpty,
        bool isDisableField,
        uint hintCode = 0,
        CancellationToken ct = default)
    {
        if ((uint)player > 1U || count <= 0)
            return 0U;

        uint selectable = 0U;
        void CollectSide(int p, CardLocation loc, int sideShift)
        {
            if ((uint)p > 1U || loc == 0)
                return;
            EgoPlayerField pf = Players[p];
            uint dis = GetDisabledPlayerZoneMask(p);
            if ((loc & CardLocation.MonsterZone) != 0)
            {
                int maxM = (Flags & EgoDuelFlags.EmZone) != 0 ? 7 : 5;
                for (int s = 0; s < maxM; s++)
                {
                    if ((s is 0 or 4) && Ruleset.MainMonsterSlots.Length == 3)
                        continue;
                    if (requireEmpty && (pf.MonsterZones[s] is not null || (dis & (1U << s)) != 0U))
                        continue;
                    selectable |= 1U << (sideShift + s);
                }
            }
            if ((loc & CardLocation.SpellZone) != 0)
            {
                foreach (int s in Ruleset.MainSpellSlots)
                {
                    if (requireEmpty && (pf.SpellZones[s] is not null || (dis & (1U << (8 + s))) != 0U))
                        continue;
                    selectable |= 1U << (sideShift + 8 + s);
                }
            }
            if ((loc & CardLocation.FieldZone) != 0)
            {
                int fs = Ruleset.FieldSpellSlot;
                if (!requireEmpty || pf.SpellZones[fs] is null)
                    selectable |= 1U << (sideShift + 8 + fs);
            }
            if ((loc & CardLocation.PendulumZone) != 0)
            {
                (int pL, int pR) = Zones.GetPendulumZoneSlots();
                if (!requireEmpty || pf.SpellZones[pL] is null)
                    selectable |= 1U << (sideShift + 8 + pL);
                if (!requireEmpty || pf.SpellZones[pR] is null)
                    selectable |= 1U << (sideShift + 8 + pR);
            }
        }

        CollectSide(player, selfLoc, 0);
        CollectSide(1 - player, oppLoc, 16);
        selectable &= ~filterMask;
        uint disabled = ~selectable | GetStructuralInvalidPlaceMask();
        EgoPlaceSelectedAnswer ans = await SelectPlaceAsync(
            player,
            (byte)Math.Clamp(count, 1, 21),
            disabled,
            isDisableField,
            hintCode,
            ct);
        return ans.SelectedMask;
    }

    private void HandlePendingResponse()
    {
        EgoPendingPrompt? prompt = _pendingPrompt;
        bool modern = Options.Profile != EgoApiProfile.Classic;
        if (_responseBytes is { Length: 0 } ||
            (modern && _responseBytes is not null && prompt is not (EgoPlacePrompt or EgoTributePrompt or EgoCardSelectPrompt or EgoAttackTargetPrompt or EgoSortCardPrompt)
             && _responseBytes.Length != sizeof(int)))
        {
            RejectAndRetry(prompt);
            return;
        }
        _pendingPrompt = null;

        switch (prompt)
        {
            case EgoIdlePrompt idle:
                HandleIdlePromptResponse(idle);
                break;
            case EgoBattlePrompt battle:
                HandleBattlePromptResponse(battle);
                break;
            case EgoChainPrompt chain:
                if (!TryHandlePhasePass(chain, _responseInt))
                    Chains.HandleChainResponse(chain, _responseInt);
                break;
            case EgoTributePrompt tribute:
                HandleTributePromptResponse(tribute);
                break;
            case EgoAttackTargetPrompt attackTarget:
                Battle.HandleAttackTargetResponse(attackTarget, _responseBytes, _responseInt);
                break;
            case EgoAnnounceCardPrompt declaration:
                HandleDeclarationResponse(declaration);
                break;
            case EgoSortCardPrompt sort:
                HandleSortResponse(sort);
                break;
            case EgoCardSelectPrompt selectCard:
                HandleCoroutineCardSelectResponse(selectCard);
                break;
            case EgoYesNoPrompt yesNo:
                HandleCoroutineYesNoResponse(yesNo);
                break;
            case EgoOptionPrompt option:
                HandleCoroutineOptionResponse(option);
                break;
            case EgoPositionPrompt pos:
                HandleCoroutinePositionResponse(pos);
                break;
            case EgoPlacePrompt place:
                HandleCoroutinePlaceResponse(place);
                break;
        }
    }

    private void HandleCoroutineCardSelectResponse(EgoCardSelectPrompt prompt)
    {
        if ((prompt.Cancelable || prompt.Finishable || (Options.Profile != EgoApiProfile.Classic && prompt.MinCount == 0)) && _responseInt == -1)
        {
            ResumeCoroutine(new EgoCardsSelectedAnswer([], Canceled: true));
            return;
        }

        if (!EgoResponseDecoder.TrySelectCards(_responseBytes, _responseInt, prompt.Candidates, prompt.MinCount, prompt.MaxCount, out List<EgoCard> selected,
                Options.Profile != EgoApiProfile.Classic, prompt.UnselectCandidates is not null) ||
            prompt.ValidateSelection?.Invoke(selected) == false)
        {
            RejectAndRetry(prompt);
            return;
        }

        ResumeCoroutine(new EgoCardsSelectedAnswer(selected));
    }

    private void HandleCoroutineYesNoResponse(EgoYesNoPrompt prompt)
    {
        if (_responseInt is not (0 or 1))
        {
            RejectAndRetry(prompt);
            return;
        }
        ResumeCoroutine(new EgoYesNoAnswer(_responseInt == 1));
    }

    private void HandleCoroutineOptionResponse(EgoOptionPrompt prompt)
    {
        if ((uint)_responseInt >= (uint)prompt.Options.Count)
        {
            RejectAndRetry(prompt);
            return;
        }
        ResumeCoroutine(new EgoOptionSelectedAnswer(_responseInt));
    }

    private void HandleCoroutinePositionResponse(EgoPositionPrompt prompt)
    {
        CardPosition chosen = (CardPosition)_responseInt;
        if (!System.Numerics.BitOperations.IsPow2((uint)chosen) || (chosen & prompt.AllowedPositions) == 0)
        {
            RejectAndRetry(prompt);
            return;
        }
        ResumeCoroutine(new EgoPositionSelectedAnswer(chosen));
    }

    private void HandleCoroutinePlaceResponse(EgoPlacePrompt prompt)
    {
        if (!EgoResponseDecoder.TryDecodePlaceSelection(
            _responseBytes,
            _responseInt,
            prompt.Player,
            prompt.Count,
            prompt.DisabledZoneMask,
            out List<EgoSelectedZone> selectedZones,
            out uint selectedMask,
            out bool canceled))
        {
            RejectAndRetry(prompt);
            return;
        }

        ResumeCoroutine(new EgoPlaceSelectedAnswer(selectedZones, selectedMask, canceled));
    }

    private void ResumeCoroutine(EgoInteractionAnswer answer)
    {
        EgoPendingPrompt? nextPrompt = Interactions.ResumeAndPump(answer);
        if (nextPrompt is not null && !IsEnded)
            IssuePrompt(nextPrompt);
    }

    private void HandleIdlePromptResponse(EgoIdlePrompt prompt)
    {
        (ushort rawCmd, int idx) = EgoResponseDecoder.DecodeActionResponse(_responseInt);
        switch ((EgoIdleCommand)rawCmd)
        {
            case EgoIdleCommand.Summon when (uint)idx < (uint)prompt.Summonable.Count:
                SummonCancelable = true;
                BeginNormalSummonOrSet(prompt.Summonable[idx], isSet: false, prompt);
                break;
            case EgoIdleCommand.SpecialSummon when (uint)idx < (uint)prompt.SpSummonable.Count:
                SummonCancelable = true;
                ExecuteSpecialSummonProc(prompt.SpSummonable[idx], prompt);
                break;
            case EgoIdleCommand.Reposition when (uint)idx < (uint)prompt.Reposable.Count:
                ExecuteReposition(prompt.Reposable[idx]);
                break;
            case EgoIdleCommand.MonsterSet when (uint)idx < (uint)prompt.MonsterSetable.Count:
                SummonCancelable = true;
                BeginNormalSummonOrSet(prompt.MonsterSetable[idx], isSet: true, prompt);
                break;
            case EgoIdleCommand.SpellTrapSet when (uint)idx < (uint)prompt.SpellTrapSetable.Count:
                ExecuteSpellTrapSet(prompt.SpellTrapSetable[idx]);
                break;
            case EgoIdleCommand.Activate when (uint)idx < (uint)prompt.Activatable.Count:
                Chains.BeginActivateEffect(prompt.Activatable[idx], TurnPlayer, EgoChainContinuation.IdleMainPhase, prompt);
                break;
            case EgoIdleCommand.ShuffleHand when prompt.CanShuffle:
                ShuffleHand(TurnPlayer);
                _manualShuffleUsed = true;
                break;
            case EgoIdleCommand.ToBattlePhase when prompt.CanEnterBattle:
            case EgoIdleCommand.ToEndPhase when prompt.CanEnterEnd:
                Hint(1, 1 - TurnPlayer, 23);
                _phaseAfterPass = (EgoIdleCommand)rawCmd == EgoIdleCommand.ToBattlePhase ? DuelPhase.BattleStart : DuelPhase.End;
                _hintTiming[TurnPlayer] = EgoTiming.MainEnd;
                _phasePass = EgoChainContinuation.MainEnd;
                break;
            case EgoIdleCommand.ActivateSkill when prompt.ActivatableSkills is not null && (uint)idx < (uint)prompt.ActivatableSkills.Count:
                ActivateSkill(TurnPlayer, prompt.ActivatableSkills[idx], prompt);
                break;
            default:
                RejectAndRetry(prompt);
                break;
        }
    }

    private void HandleBattlePromptResponse(EgoBattlePrompt prompt)
    {
        (ushort rawCmd, int idx) = EgoResponseDecoder.DecodeActionResponse(_responseInt);
        switch ((EgoBattleCommand)rawCmd)
        {
            case EgoBattleCommand.Activate when (uint)idx < (uint)prompt.Activatable.Count:
                Chains.BeginActivateEffect(prompt.Activatable[idx], TurnPlayer, EgoChainContinuation.BattlePhase, prompt);
                break;
            case EgoBattleCommand.Attack when (uint)idx < (uint)prompt.Attackable.Count:
                Battle.BeginAttackDeclaration(prompt.Attackable[idx].Card);
                break;
            case EgoBattleCommand.ToMainPhase2 when prompt.CanEnterMain2:
            case EgoBattleCommand.ToEndPhase when prompt.CanEnterEnd:
                _endAfterBattle = (EgoBattleCommand)rawCmd == EgoBattleCommand.ToEndPhase;
                Hint(1, 1 - TurnPlayer, 29);
                Array.Clear(_hintTiming);
                _hintTiming[TurnPlayer] = EgoTiming.BattleStepEnd;
                _phaseAfterPass = DuelPhase.Battle;
                _phasePass = EgoChainContinuation.BattleStepEnd;
                break;
            default:
                RejectAndRetry(prompt);
                break;
        }
    }
}
