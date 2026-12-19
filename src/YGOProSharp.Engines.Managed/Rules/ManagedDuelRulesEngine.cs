using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Engines.Managed.State;

namespace YGOProSharp.Engines.Managed.Rules;

/// <summary>
/// 托管微内核唯一规则管线协调器（Layer 2: Rules）。
/// 组合 BoardZoneService、ChainPipeline、ActionAndBattlePipeline 与 ScriptPromptCoordinator，
/// 统一管控回合阶段推进、生命值胜负裁决、事件队列以及玩家应答分发。
/// </summary>
public sealed class ManagedDuelRulesEngine
{
    private readonly IDuelCardProvider _cards;
    private readonly List<ManagedDuelDomainEvent> _eventBuffer = [];
    private IManagedScriptRuntime? _scripts;
    private int _nextScriptPromptId = 1;

    internal ManagedDuelRulesEngine(ManagedDuelState state, IDuelCardProvider cards)
    {
        State = state;
        _cards = cards;
        Board = new ManagedBoardZoneService(this);
        ScriptPrompts = new ManagedScriptPromptCoordinator(this);
        Chains = new ManagedChainPipeline(this);
        Actions = new ManagedActionAndBattlePipeline(this);
    }

    public ManagedDuelState State { get; }
    internal ManagedBoardZoneService Board { get; }
    internal ManagedScriptPromptCoordinator ScriptPrompts { get; }
    internal ManagedChainPipeline Chains { get; }
    internal ManagedActionAndBattlePipeline Actions { get; }
    internal ManagedPendingPrompt? PendingPrompt { get; private set; }
    internal string? FaultDiagnostic { get; private set; }

    internal IManagedScriptRuntime ScriptRuntime =>
        _scripts ?? throw new InvalidOperationException("Script runtime has not been attached to ManagedDuelRulesEngine.");

    internal void AttachScriptRuntime(IManagedScriptRuntime runtime) => _scripts = runtime;
    internal int AllocateScriptPromptId() => _nextScriptPromptId++;
    internal void Emit(ManagedDuelDomainEvent domainEvent) => _eventBuffer.Add(domainEvent);
    internal void ClearPendingPrompt() => PendingPrompt = null;
    internal void MarkFault(string diagnostic) => FaultDiagnostic = diagnostic;

    internal void SetPendingPrompt(ManagedPendingPrompt prompt, ManagedDuelDomainEvent promptEvent)
    {
        PendingPrompt = prompt;
        Emit(promptEvent);
    }

    public IReadOnlyList<ManagedDuelDomainEvent> DrainEvents()
    {
        if (_eventBuffer.Count == 0) return [];
        ManagedDuelDomainEvent[] snapshot = [.. _eventBuffer];
        _eventBuffer.Clear();
        return snapshot;
    }

    public void AddCard(uint code, byte owner, byte player, byte location, byte sequence, byte position)
    {
        if (State.IsStarted)
        {
            throw new InvalidOperationException("Cannot AddCard directly after StartDuel has begun.");
        }

        byte logicalOwner = NormalizeSeatToTeam(owner, nameof(owner));
        byte logicalController = NormalizeSeatToTeam(player, nameof(player));
        CardDefinition def = _cards.TryGetCard(code) ?? new CardDefinition { Code = code, Name = $"Card #{code}" };
        var card = new ManagedCardInstance(State.AllocateInstanceId(), def, logicalOwner)
        {
            Controller = logicalController,
            Location = location,
            Position = position,
            FieldId = State.AllocateFieldId(),
        };

        State.CardsById[card.InstanceId] = card;
        Board.PlaceCardIntoZone(card, logicalController, location, sequence);
    }

    public void StartDuel()
    {
        if (State.IsStarted)
        {
            throw new InvalidOperationException("Duel has already started.");
        }

        State.IsStarted = true;
        foreach (ManagedCardInstance card in State.CardsById.Values)
        {
            if (FaultDiagnostic is not null)
            {
                break;
            }

            if (!card.ScriptInitialized)
            {
                card.ScriptInitialized = true;
                ScriptRuntime.InitializeCardScript(card);
            }
        }

        if (FaultDiagnostic is not null)
        {
            return;
        }

        if (State.Options.StartHand > 0)
        {
            Board.DrawCards(0, State.Options.StartHand, OcgConstants.ReasonRule);
            if (!State.IsCompleted)
            {
                Board.DrawCards(1, State.Options.StartHand, OcgConstants.ReasonRule);
            }
        }

        if (!State.IsCompleted)
        {
            BeginNextTurn(firstTurn: true);
        }
    }

    public DuelStepStatus Step()
    {
        if (FaultDiagnostic is not null) return DuelStepStatus.Faulted;
        if (State.IsCompleted) return DuelStepStatus.Completed;
        if (PendingPrompt is not null) return DuelStepStatus.AwaitingPrompt;

        for (int guard = 0; guard < 128; guard++)
        {
            if (FaultDiagnostic is not null) return DuelStepStatus.Faulted;
            if (State.IsCompleted) return DuelStepStatus.Completed;

            if (Chains.HasActiveChainWork)
            {
                Chains.Advance();
                if (FaultDiagnostic is not null) return DuelStepStatus.Faulted;
                if (State.IsCompleted) return DuelStepStatus.Completed;
                if (PendingPrompt is not null) return DuelStepStatus.AwaitingPrompt;
                continue;
            }

            if (State.PendingTriggeredEvents.Count > 0)
            {
                ManagedTriggeredEvent ev = State.PendingTriggeredEvents.Dequeue();
                if (Chains.TryOpenTriggerWindow(ev))
                {
                    if (PendingPrompt is not null) return DuelStepStatus.AwaitingPrompt;
                    continue;
                }
            }

            AdvanceCurrentPhase();
            if (FaultDiagnostic is not null) return DuelStepStatus.Faulted;
            if (State.IsCompleted) return DuelStepStatus.Completed;
            if (PendingPrompt is not null) return DuelStepStatus.AwaitingPrompt;
        }

        MarkFault("Managed duel rules exceeded 128 consecutive step transitions without yielding.");
        return DuelStepStatus.Faulted;
    }

    public void ApplyResponse(ReadOnlySpan<byte> response, DuelWireFormat wireFormat)
    {
        if (PendingPrompt is null || State.IsCompleted || FaultDiagnostic is not null) return;

        ManagedPendingPrompt active = PendingPrompt;
        bool accepted = active switch
        {
            PendingIdleCmdPrompt idle => Actions.TryHandleIdleResponse(idle, response),
            PendingBattleCmdPrompt battle => Actions.TryHandleBattleResponse(battle, response),
            PendingPlaceSelectionPrompt place => Actions.TryHandlePlaceResponse(place, response),
            PendingTributeSelectionPrompt tribute => Actions.TryHandleTributeResponse(tribute, response, wireFormat),
            PendingAttackTargetPrompt atkTarget => Actions.TryHandleAttackTargetResponse(atkTarget, response, wireFormat),
            PendingChainPrompt chain => Chains.TryHandleChainPromptResponse(chain, response),
            PendingEffectYnPrompt eyn => Chains.TryHandleEffectYnPromptResponse(eyn, response),
            PendingScriptCardSelectPrompt cardSel => ScriptPrompts.TryHandleCardSelectResponse(cardSel, response, wireFormat),
            PendingScriptYesNoPrompt yn => ScriptPrompts.TryHandleYesNoResponse(yn, response),
            PendingScriptOptionPrompt opt => ScriptPrompts.TryHandleOptionResponse(opt, response),
            _ => false,
        };

        if (!accepted)
        {
            Emit(new RetryRequestedDomainEvent(active.WaitingPlayer));
            ScriptPrompts.ReemitPrompt(active);
        }
    }

    // 供 Rules 子组件与 Layer 3 Bridge 调用的统一规则原语
    public void MoveCard(ManagedCardInstance card, byte targetController, byte targetLocation, int targetSequence, byte targetPosition, uint reason) =>
        Board.MoveCard(card, targetController, targetLocation, targetSequence, targetPosition, reason);

    public void OverlayCard(ManagedCardInstance host, ManagedCardInstance material, uint reason) =>
        Board.OverlayCard(host, material, reason);

    public int DrawCards(byte team, int count, uint reason) => Board.DrawCards(team, count, reason);
    public void ShuffleDeck(byte team) => Board.ShuffleDeck(team);
    public int DestroyCards(IReadOnlyList<ManagedCardInstance> cards, uint reason) => Board.DestroyCards(cards, reason);
    public int SendToGrave(IReadOnlyList<ManagedCardInstance> cards, uint reason) => Board.SendToGrave(cards, reason);
    public int SpecialSummonCards(IReadOnlyList<ManagedCardInstance> cards, byte targetController, byte targetPosition, uint reason) =>
        Board.SpecialSummonCards(cards, targetController, targetPosition, reason);
    public bool CheckLpCost(byte team, int amount) => amount >= 0 && State.Players[team].LifePoints >= amount;

    public void PayLpCost(byte team, int amount)
    {
        if (amount <= 0) return;
        State.Players[team].LifePoints = Math.Max(0, State.Players[team].LifePoints - amount);
        Emit(new LifeCostPaidDomainEvent(team, amount));
        CheckWinCondition();
    }

    public int InflictDamage(byte team, int amount, uint reason)
    {
        if (amount <= 0 || State.IsCompleted) return 0;
        State.Players[team].LifePoints = Math.Max(0, State.Players[team].LifePoints - amount);
        Emit(new DamageInflictedDomainEvent(team, amount));
        CheckWinCondition();
        return amount;
    }

    public int RecoverLp(byte team, int amount, uint reason)
    {
        if (amount <= 0 || State.IsCompleted) return 0;
        State.Players[team].LifePoints += amount;
        Emit(new LifeRecoveredDomainEvent(team, amount));
        return amount;
    }

    public void ChangePosition(ManagedCardInstance card, byte newPosition)
    {
        byte oldPos = card.Position;
        if (oldPos == newPosition) return;
        card.Position = newPosition;
        Emit(new PositionChangedDomainEvent(card.PrintedCode, card.Controller, card.Location, card.Sequence, oldPos, newPosition));
    }

    public void RegisterEffect(ManagedCardInstance target, ManagedEffectInstance effect)
    {
        effect.HandlerCard = target;
        target.Effects.Add(effect);
    }

    public void AddSkillEnergy(byte team, int delta) =>
        State.Players[team].SkillEnergy = Math.Max(0, State.Players[team].SkillEnergy + delta);

    public void RaiseEvent(uint eventCode, IReadOnlyList<ManagedCardInstance> cards, byte eventPlayer, uint reason, byte reasonPlayer) =>
        State.PendingTriggeredEvents.Enqueue(new ManagedTriggeredEvent(eventCode, cards, eventPlayer, reason, reasonPlayer));

    public void CheckWinCondition()
    {
        if (State.IsCompleted) return;
        bool team0Dead = State.Players[0].LifePoints <= 0;
        bool team1Dead = State.Players[1].LifePoints <= 0;
        if (team0Dead && team1Dead) DeclareWinner(2, OcgConstants.WinReasonLpZero);
        else if (team0Dead) DeclareWinner(1, OcgConstants.WinReasonLpZero);
        else if (team1Dead) DeclareWinner(0, OcgConstants.WinReasonLpZero);
    }

    internal void DeclareWinner(byte winner, byte reason)
    {
        if (State.IsCompleted) return;
        State.IsCompleted = true;
        State.Winner = winner;
        State.WinReason = reason;
        PendingPrompt = null;
        Emit(new DuelWonDomainEvent(winner, reason));
    }

    internal void TransitionPhase(ushort nextPhase)
    {
        State.CurrentPhase = nextPhase;
        Emit(new PhaseChangedDomainEvent(nextPhase));
    }

    internal void EndTurnAndStartNext()
    {
        TransitionPhase(OcgConstants.PhaseEnd);
        ResetTurnScopedEffectsAndLimits();
        if (!State.IsCompleted)
        {
            BeginNextTurn(firstTurn: false);
        }
    }

    private void BeginNextTurn(bool firstTurn)
    {
        State.TurnNumber++;
        State.TurnPlayer = firstTurn ? (byte)0 : (byte)(1 - State.TurnPlayer);

        ManagedPlayerState active = State.Players[State.TurnPlayer];
        active.NormalSummonsRemaining = 1;
        for (int i = 0; i < active.MonsterZones.Length; i++)
        {
            if (active.MonsterZones[i] is ManagedCardInstance m)
            {
                m.AttackedThisTurn = false;
                m.PositionChangedThisTurn = false;
            }
        }

        Emit(new TurnStartedDomainEvent(State.TurnNumber, State.TurnPlayer));
        TransitionPhase(OcgConstants.PhaseDraw);

        bool skipFirstTurnDraw = State.TurnNumber == 1 && State.Options.MasterRule >= 3;
        if (!skipFirstTurnDraw && State.Options.DrawCount > 0)
        {
            Board.DrawCards(State.TurnPlayer, State.Options.DrawCount, OcgConstants.ReasonRule);
        }
    }

    private void AdvanceCurrentPhase()
    {
        switch (State.CurrentPhase)
        {
            case OcgConstants.PhaseDraw: TransitionPhase(OcgConstants.PhaseStandby); break;
            case OcgConstants.PhaseStandby: TransitionPhase(OcgConstants.PhaseMain1); break;
            case OcgConstants.PhaseMain1:
            case OcgConstants.PhaseMain2: Actions.OpenIdlePrompt(); break;
            case OcgConstants.PhaseBattleStart: TransitionPhase(OcgConstants.PhaseBattleStep); break;
            case OcgConstants.PhaseBattleStep: Actions.OpenBattlePrompt(); break;
            case OcgConstants.PhaseEnd: EndTurnAndStartNext(); break;
        }
    }

    private byte NormalizeSeatToTeam(byte seat, string paramName)
    {
        if (State.Options.IsTagDuel)
        {
            if (seat >= 4)
            {
                throw new ArgumentOutOfRangeException(paramName, seat, "Tag duel seat index must be in range 0..3.");
            }

            return (byte)(seat / 2);
        }

        if (seat >= 2)
        {
            throw new ArgumentOutOfRangeException(paramName, seat, "1v1 duel seat index must be 0 or 1.");
        }

        return seat;
    }

    private void ResetTurnScopedEffectsAndLimits()
    {
        State.SharedOncePerTurnUsage.Clear();
        foreach (ManagedEffectInstance eff in State.EffectsById.Values)
        {
            eff.UsedCountThisTurn = 0;
        }

        foreach (ManagedCardInstance card in State.CardsById.Values)
        {
            for (int i = card.Effects.Count - 1; i >= 0; i--)
            {
                ManagedEffectInstance eff = card.Effects[i];
                if ((eff.ResetFlags & OcgConstants.ResetPhase) != 0)
                {
                    eff.ResetPhaseRemaining--;
                    if (eff.ResetPhaseRemaining <= 0)
                    {
                        card.Effects.RemoveAt(i);
                    }
                }
            }
        }
    }
}
