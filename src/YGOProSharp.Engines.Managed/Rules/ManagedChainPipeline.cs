using System.Buffers.Binary;
using YGOProSharp.Engines.Managed.State;

namespace YGOProSharp.Engines.Managed.Rules;

/// <summary>
/// 托管微内核唯一连锁构建与逆序结算管线（Layer 2: Rules）。
/// 严格执行 OCG 入链四步时序：卡片就位 -> MSG_CHAINING -> PayCost -> SelectTarget -> MSG_CHAINED -> 逆序解连锁。
/// </summary>
internal sealed class ManagedChainPipeline(ManagedDuelRulesEngine rules)
{
    private readonly List<ManagedCardInstance> _resolvedChainHandlers = [];
    private ManagedChainLink? _buildingLink;
    private ManagedTriggeredEvent? _buildingTriggerEvent;
    private ChainActivationStage _stage;
    private int _resolvingIndex = -1;
    private bool _awaitingScriptCoroutineResume;
    private bool _hasChainResponseWindow;
    private byte _nextResponsePlayer;
    private int _consecutivePasses;

    public bool HasActiveChainWork =>
        _buildingLink is not null || _hasChainResponseWindow || _resolvingIndex >= 0 || rules.State.ChainStack.Count > 0;

    public ManagedChainLink? ActiveContextLink =>
        _buildingLink ?? (_resolvingIndex >= 0 && _resolvingIndex < rules.State.ChainStack.Count
            ? rules.State.ChainStack[_resolvingIndex]
            : null);

    public void AttachBuildingTarget(ManagedCardInstance card)
    {
        if (_buildingLink is not null)
        {
            _buildingLink.Targets.Add((card, card.FieldId));
        }
    }

    public bool CheckEffectActivatable(ManagedEffectInstance effect, byte player, ManagedTriggeredEvent? triggerEvent)
    {
        ManagedCardInstance handler = effect.HandlerCard;
        if (handler.Controller != player) return false;
        if (effect.Range != 0 && (effect.Range & handler.Location) == 0) return false;

        if (effect.CountLimit > 0)
        {
            if (effect.CountLimitCode != 0)
            {
                if (rules.State.SharedOncePerTurnUsage.TryGetValue((player, effect.CountLimitCode), out int sharedUsed) &&
                    sharedUsed >= effect.CountLimit)
                {
                    return false;
                }
            }
            else if (effect.UsedCountThisTurn >= effect.CountLimit)
            {
                return false;
            }
        }

        ManagedCallbackContext ctx = BuildContext(effect, player, triggerEvent, checkFlag: 0);
        if (effect.ConditionCallbackId != 0 && !rules.ScriptRuntime.EvaluateCondition(effect, ctx)) return false;
        if (effect.CostCallbackId != 0 && !rules.ScriptRuntime.EvaluateCheckCallback(effect.CostCallbackId, ctx)) return false;
        if (effect.TargetCallbackId != 0 && !rules.ScriptRuntime.EvaluateCheckCallback(effect.TargetCallbackId, ctx)) return false;
        return true;
    }

    public bool TryOpenTriggerWindow(ManagedTriggeredEvent ev)
    {
        byte[] order = [rules.State.TurnPlayer, (byte)(1 - rules.State.TurnPlayer)];
        foreach (byte p in order)
        {
            List<ManagedEffectInstance> options = CollectTriggeredEffects(p, ev);
            if (options.Count == 0) continue;

            bool forced = options.Any(e => e.IsForced);
            if (options.Count == 1 && !forced)
            {
                // 与原生 ocgcore 对齐：单一任意诱发效果发射 MSG_SELECT_EFFECTYN
                rules.SetPendingPrompt(
                    new PendingEffectYnPrompt(p, options[0], ev),
                    new SelectEffectYnPromptEvent(p, options[0]));
            }
            else
            {
                rules.SetPendingPrompt(
                    new PendingChainPrompt(p, options, forced, ev),
                    new SelectChainPromptEvent(p, options, forced));
            }

            return true;
        }

        return false;
    }

    public void BeginActivation(ManagedEffectInstance effect, byte activatingPlayer, ManagedTriggeredEvent? triggerEvent)
    {
        RecordOncePerTurnUsage(effect, activatingPlayer);

        ManagedCardInstance handler = effect.HandlerCard;
        if ((effect.EffectType & OcgConstants.EffectTypeActivate) != 0 && handler.Location == OcgConstants.LocationHand)
        {
            int freeSlot = rules.State.Players[activatingPlayer].FindFirstFreeSpellZone();
            if (freeSlot >= 0)
            {
                rules.MoveCard(handler, activatingPlayer, OcgConstants.LocationSpellZone, freeSlot, OcgConstants.PosFaceUpAttack, OcgConstants.ReasonEffect);
            }
        }
        else if (handler.Location == OcgConstants.LocationSpellZone && handler.IsFaceDown)
        {
            rules.ChangePosition(handler, OcgConstants.PosFaceUpAttack);
        }

        int chainNumber = rules.State.ChainStack.Count + 1;
        ManagedCardLocation loc = handler.SnapshotLocation();
        var link = new ManagedChainLink(chainNumber, effect, activatingPlayer, loc);
        rules.State.ChainStack.Add(link);

        _buildingLink = link;
        _buildingTriggerEvent = triggerEvent;
        _stage = ChainActivationStage.PayCost;
        _hasChainResponseWindow = false;
        _consecutivePasses = 0;

        rules.Emit(new EffectChainingDomainEvent(
            handler.PrintedCode, loc, activatingPlayer, loc.Location, loc.Sequence, effect.Description, chainNumber));

        Advance();
    }

    public void Advance()
    {
        while (rules.PendingPrompt is null && !rules.State.IsCompleted && rules.FaultDiagnostic is null)
        {
            if (_buildingLink is not null)
            {
                if (!StepBuildingLink()) return;
                continue;
            }

            if (_hasChainResponseWindow)
            {
                if (!StepChainResponseWindow()) return;
                continue;
            }

            if (_resolvingIndex >= 0)
            {
                if (!StepResolvingLink()) return;
                continue;
            }

            if (rules.State.ChainStack.Count > 0)
            {
                _resolvingIndex = rules.State.ChainStack.Count - 1;
                continue;
            }

            return;
        }
    }

    public bool TryHandleEffectYnPromptResponse(PendingEffectYnPrompt prompt, ReadOnlySpan<byte> response)
    {
        if (response.Length < 4) return false;
        int answer = BinaryPrimitives.ReadInt32LittleEndian(response[..4]);
        if (answer is not (0 or 1)) return false;

        rules.ClearPendingPrompt();
        if (answer == 1)
        {
            BeginActivation(prompt.Effect, prompt.WaitingPlayer, prompt.TriggerEvent);
        }

        return true;
    }

    public bool TryHandleChainPromptResponse(PendingChainPrompt prompt, ReadOnlySpan<byte> response)
    {
        if (response.Length < 4) return false;

        int chosen = BinaryPrimitives.ReadInt32LittleEndian(response[..4]);
        if (chosen == -1)
        {
            if (prompt.Forced) return false;
            rules.ClearPendingPrompt();
            if (_hasChainResponseWindow)
            {
                _consecutivePasses++;
                _nextResponsePlayer = (byte)(1 - _nextResponsePlayer);
                if (_consecutivePasses >= 2)
                {
                    _hasChainResponseWindow = false;
                    _resolvingIndex = rules.State.ChainStack.Count - 1;
                }
            }

            return true;
        }

        if ((uint)chosen >= (uint)prompt.Options.Count) return false;

        rules.ClearPendingPrompt();
        BeginActivation(prompt.Options[chosen], prompt.WaitingPlayer, prompt.TriggerEvent);
        return true;
    }

    public void ResumeActiveScriptCoroutine(object? answerPayload)
    {
        _awaitingScriptCoroutineResume = false;
        ManagedCoroutineStepResult step = rules.ScriptRuntime.ResumeActiveCoroutine(answerPayload);
        if (!HandleCoroutineStepResult(step)) return;

        if (_buildingLink is null && _resolvingIndex >= 0 && _resolvingIndex < rules.State.ChainStack.Count)
        {
            FinishResolvedLink(rules.State.ChainStack[_resolvingIndex]);
        }
    }

    private bool StepBuildingLink()
    {
        ManagedChainLink link = _buildingLink!;
        if (_awaitingScriptCoroutineResume) return false;

        if (_stage == ChainActivationStage.PayCost)
        {
            _stage = ChainActivationStage.SelectTargets;
            if (link.Effect.CostCallbackId != 0)
            {
                rules.ScriptRuntime.SetActiveChainLink(link);
                ManagedCallbackContext ctx = BuildContext(link.Effect, link.TriggeringPlayer, _buildingTriggerEvent, checkFlag: 1);
                if (!HandleCoroutineStepResult(rules.ScriptRuntime.StartCallbackCoroutine(link.Effect.CostCallbackId, ctx)))
                    return false;
            }

            return true;
        }

        if (_stage == ChainActivationStage.SelectTargets)
        {
            _stage = ChainActivationStage.EmitChained;
            if (link.Effect.TargetCallbackId != 0)
            {
                rules.ScriptRuntime.SetActiveChainLink(link);
                ManagedCallbackContext ctx = BuildContext(link.Effect, link.TriggeringPlayer, _buildingTriggerEvent, checkFlag: 1);
                if (!HandleCoroutineStepResult(rules.ScriptRuntime.StartCallbackCoroutine(link.Effect.TargetCallbackId, ctx)))
                    return false;
            }

            return true;
        }

        link.IsChainedCommitted = true;
        rules.Emit(new EffectChainedDomainEvent(link.ChainNumber));
        _nextResponsePlayer = (byte)(1 - link.TriggeringPlayer);
        _buildingLink = null;
        _buildingTriggerEvent = null;
        _hasChainResponseWindow = true;
        _consecutivePasses = 0;
        return true;
    }

    private bool StepChainResponseWindow()
    {
        for (int checks = 0; checks < 2; checks++)
        {
            List<ManagedEffectInstance> quickOptions = CollectQuickChainEffects(_nextResponsePlayer);
            if (quickOptions.Count > 0)
            {
                rules.SetPendingPrompt(
                    new PendingChainPrompt(_nextResponsePlayer, quickOptions, Forced: false, TriggerEvent: null),
                    new SelectChainPromptEvent(_nextResponsePlayer, quickOptions, Forced: false));
                return false;
            }

            _consecutivePasses++;
            _nextResponsePlayer = (byte)(1 - _nextResponsePlayer);
            if (_consecutivePasses >= 2)
            {
                _hasChainResponseWindow = false;
                _resolvingIndex = rules.State.ChainStack.Count - 1;
                return true;
            }
        }

        _hasChainResponseWindow = false;
        _resolvingIndex = rules.State.ChainStack.Count - 1;
        return true;
    }

    private bool StepResolvingLink()
    {
        if (_awaitingScriptCoroutineResume) return false;

        ManagedChainLink link = rules.State.ChainStack[_resolvingIndex];
        rules.Emit(new ChainSolvingDomainEvent(link.ChainNumber));

        if (link.IsNegated || link.IsDisabled)
        {
            rules.Emit(new ChainNegatedDomainEvent(link.ChainNumber));
            FinishResolvedLink(link);
            return true;
        }

        if (link.Effect.OperationCallbackId != 0)
        {
            rules.ScriptRuntime.SetActiveChainLink(link);
            ManagedCallbackContext ctx = BuildContext(link.Effect, link.TriggeringPlayer, triggerEvent: null, checkFlag: 1);
            if (!HandleCoroutineStepResult(rules.ScriptRuntime.StartCallbackCoroutine(link.Effect.OperationCallbackId, ctx)))
                return false;
        }

        FinishResolvedLink(link);
        return true;
    }

    private void FinishResolvedLink(ManagedChainLink link)
    {
        rules.ScriptRuntime.SetActiveChainLink(null);
        if (!link.IsNegated && !link.IsDisabled && string.Equals(link.Effect.EgoPostResolveHookId, "charge", StringComparison.Ordinal))
        {
            rules.AddSkillEnergy(link.TriggeringPlayer, 1);
        }

        _resolvedChainHandlers.Add(link.Effect.HandlerCard);
        rules.Emit(new ChainSolvedDomainEvent(link.ChainNumber));

        if (_resolvingIndex >= 0 && _resolvingIndex < rules.State.ChainStack.Count)
        {
            rules.State.ChainStack.RemoveAt(_resolvingIndex);
        }

        _resolvingIndex = rules.State.ChainStack.Count - 1;
        if (_resolvingIndex < 0)
        {
            FinishEntireChain();
        }
    }

    private void FinishEntireChain()
    {
        for (int i = 0; i < _resolvedChainHandlers.Count; i++)
        {
            ManagedCardInstance handler = _resolvedChainHandlers[i];
            bool isSingleUseSpellTrap = (handler.IsSpell || handler.IsTrap)
                && (handler.Data.Type & (OcgConstants.TypeContinuous | OcgConstants.TypeEquip | OcgConstants.TypeField)) == 0
                && handler.Location == OcgConstants.LocationSpellZone;
            if (isSingleUseSpellTrap)
            {
                rules.MoveCard(handler, handler.Owner, OcgConstants.LocationGrave, 0, OcgConstants.PosFaceUp, OcgConstants.ReasonRule);
            }
        }

        _resolvedChainHandlers.Clear();
        rules.State.ChainStack.Clear();
        rules.Emit(new ChainEndedDomainEvent());
        rules.CheckWinCondition();
    }

    private bool HandleCoroutineStepResult(ManagedCoroutineStepResult step)
    {
        if (step.FaultError is not null)
        {
            rules.ScriptRuntime.AbortActiveCoroutine();
            rules.MarkFault(step.FaultError);
            return false;
        }

        if (step.IsYielded)
        {
            _awaitingScriptCoroutineResume = true;
            return false;
        }

        return true;
    }

    private List<ManagedEffectInstance> CollectTriggeredEffects(byte player, ManagedTriggeredEvent ev)
    {
        var result = new List<ManagedEffectInstance>();
        foreach (ManagedCardInstance card in EnumeratePlayerCandidateCards(player))
        {
            foreach (ManagedEffectInstance eff in card.Effects)
            {
                bool isTrigger = (eff.EffectType & (OcgConstants.EffectTypeTriggerO | OcgConstants.EffectTypeTriggerF)) != 0;
                if (!isTrigger || eff.EffectCode != ev.EventCode) continue;
                if ((eff.EffectType & OcgConstants.EffectTypeSingle) != 0 && !ev.Cards.Contains(card)) continue;
                if (CheckEffectActivatable(eff, player, ev)) result.Add(eff);
            }
        }

        return result;
    }

    private List<ManagedEffectInstance> CollectQuickChainEffects(byte player)
    {
        var result = new List<ManagedEffectInstance>();
        foreach (ManagedCardInstance card in EnumeratePlayerCandidateCards(player))
        {
            foreach (ManagedEffectInstance eff in card.Effects)
            {
                bool isQuick = (eff.EffectType & (OcgConstants.EffectTypeQuickO | OcgConstants.EffectTypeQuickF)) != 0
                    || ((eff.EffectType & OcgConstants.EffectTypeActivate) != 0
                        && ((card.Data.Type & OcgConstants.TypeQuickPlay) != 0 || card.IsTrap)
                        && card.Location == OcgConstants.LocationSpellZone);
                if (isQuick && CheckEffectActivatable(eff, player, triggerEvent: null)) result.Add(eff);
            }
        }

        return result;
    }

    private IEnumerable<ManagedCardInstance> EnumeratePlayerCandidateCards(byte player) =>
        rules.State.Players[player].EnumerateLocation(
            OcgConstants.LocationMonsterZone | OcgConstants.LocationSpellZone | OcgConstants.LocationHand | OcgConstants.LocationGrave);

    private void RecordOncePerTurnUsage(ManagedEffectInstance effect, byte player)
    {
        effect.UsedCountThisTurn++;
        if (effect.CountLimitCode != 0)
        {
            var key = (player, effect.CountLimitCode);
            rules.State.SharedOncePerTurnUsage[key] = rules.State.SharedOncePerTurnUsage.GetValueOrDefault(key) + 1;
        }
    }

    private static ManagedCallbackContext BuildContext(
        ManagedEffectInstance effect,
        byte player,
        ManagedTriggeredEvent? triggerEvent,
        int checkFlag) =>
        new(
            effect, player, triggerEvent?.Cards ?? [], triggerEvent?.EventPlayer ?? player, 0,
            null, triggerEvent?.Reason ?? OcgConstants.ReasonEffect, triggerEvent?.ReasonPlayer ?? player, checkFlag);
}
