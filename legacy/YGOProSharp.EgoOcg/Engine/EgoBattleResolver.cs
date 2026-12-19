using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

internal readonly record struct EgoBattleOutcome(
    bool AttackerDestroyed,
    bool DefenderDestroyed,
    int DamageToAttacker,
    int DamageToDefender);

/// <summary>
/// 战斗阶段与伤害步骤裁决器：
/// - 完整建模伤害步骤子阶段（<c>PHASE_DAMAGE</c> / <c>PHASE_DAMAGE_CAL</c>，使 <c>Duel.IsDamageStep()</c> 与伤害步骤发动限制精确生效）；
/// - 伤害步骤时序：<c>EVENT_BATTLE_START</c> -> 里侧守备翻开（暂缓反转诱发） -> <c>EVENT_BATTLE_CONFIRM</c> ->
///   <c>EVENT_PRE_DAMAGE_CALCULATE</c>（诚实/禁发圣枪窗口） -> 伤害计算与 <c>EVENT_BATTLE_DAMAGE(ev=damage)</c> ->
///   <c>EVENT_FLIP</c> -> <c>EVENT_BATTLED</c> -> 战破送墓（含次数代破 <c>IndestructableCount</c> 与 <c>DestroyReplace</c>） -> <c>EVENT_DAMAGE_STEP_END</c>；
/// - 完整支持攻击卷回（Battle Replay：询问是否继续攻击且绝不重复触发 <c>EVENT_ATTACK_ANNOUNCE</c>）与连续追击（<c>Duel.ChainAttack</c>）。
/// </summary>
internal sealed class EgoBattleResolver(EgoDuel duel)
{
    private EgoCard? _pendingAttacker;
    private EgoCard? _pendingAttackTarget;
    private int _oppMonsterCountAtDeclare;
    private bool _attackNegated;
    private bool _flippedDefender;
    private uint _attackerGeneration;
    private uint _targetGeneration;
    private enum DamageStage { None, ApplyDamage, AfterDamage, MoveDestroyed, End }
    private DamageStage _damageStage;
    private readonly List<(EgoCard Card, EgoCard? Opponent, EgoCardStatus Previous)> _battleDestroyed = [];
    private int _destroyIndex;
    private readonly int[] _battleDamage = new int[2];
    private bool _chainAttack;
    private EgoCard? _chainAttacker;
    private EgoCard? _chainAttackTarget;

    public EgoCard? CurrentAttacker => _pendingAttacker;
    public EgoCard? CurrentAttackTarget => _pendingAttackTarget;
    public bool IsChainAttackPending => _chainAttack;
    public EgoCard? ChainAttacker => _chainAttacker;
    public EgoCard? ChainAttackTarget => _chainAttackTarget;
    public int AttackCostPaid { get; set; }

    public void ForceAttack(EgoCard attacker, EgoCard? target)
    {
        if (attacker is null || attacker.Location != CardLocation.MonsterZone)
            return;
        StartDeclaration(attacker, target);
        AnnounceAttackAndOpenChain();
    }

    public int GetBattleDamage(int player) => (uint)player <= 1U ? _battleDamage[player] : 0;

    public void ChangeBattleDamage(int player, int amount, bool check = true)
    {
        if ((uint)player > 1U)
            return;
        if (check && _battleDamage[player] == 0)
            return;
        _battleDamage[player] = Math.Max(0, amount);
    }

    public void ChangeAttacker(EgoCard attacker, bool ignoreCount = false)
    {
        if (attacker is null || ReferenceEquals(_pendingAttacker, attacker))
            return;
        if (_pendingAttacker is not null && _pendingAttackTarget is not null && !_pendingAttacker.AttackedCards.Contains(_pendingAttackTarget))
            _pendingAttacker.AttackedCards.Add(_pendingAttackTarget);
        _pendingAttacker = attacker;
        if (!ignoreCount)
            attacker.AnnouncedAttackThisTurn = true;
    }

    public bool ChangeAttackTarget(EgoCard? target)
    {
        if (_pendingAttacker is null || _attackNegated)
            return false;
        if (target is null && _pendingAttacker.HasActiveEffect(EgoEffectCode.CannotDirectAttack))
            return false;
        if (target is not null && (target.Location != CardLocation.MonsterZone || target.Controller == _pendingAttacker.Controller || target.HasActiveEffect(EgoEffectCode.CannotBeBattleTarget)))
            return false;

        _pendingAttackTarget = target;
        if (target is not null)
            duel.EventBus.Raise(EgoEffectCode.EventBeBattleTarget, target.Controller, target, EgoReason.Battle);
        return true;
    }

    public void ChainAttack(EgoCard? target = null)
    {
        if (_pendingAttacker is null)
            return;
        _chainAttack = true;
        _chainAttacker = _pendingAttacker;
        _chainAttackTarget = target;
        if (_pendingAttacker.AttackedCount > 0)
            _pendingAttacker.AttackedCount--;
    }

    public List<EgoCard> GetAttackableTargets(EgoCard attacker, out bool canDirect)
    {
        canDirect = false;
        if (attacker is null || attacker.Location != CardLocation.MonsterZone || (uint)attacker.Controller > 1U)
            return [];

        // 对怪兽的额外攻击次数不能转为直接攻击，直接攻击后也不能靠它追加攻击。
        bool monsterOnly = attacker.AttackedCount > ExtraAttacks(EgoEffectCode.ExtraAttack);
        if (monsterOnly && (attacker.DirectAttackedThisTurn || attacker.AttackedCount > ExtraAttacks(EgoEffectCode.ExtraAttackMonster)))
            return [];

        // 只有 IGNORE_BATTLE_TARGET 才能视为不在场。不能成为攻击对象的怪兽仍阻挡直接攻击。
        bool blocked = false;
        List<EgoCard> targets = [];
        foreach (EgoCard defender in duel.Players[1 - attacker.Controller].EnumerateMonsters())
        {
            if (defender.HasActiveEffect(EgoEffectCode.IgnoreBattleTarget))
                continue;
            blocked = true;
            if (!defender.HasActiveEffect(EgoEffectCode.CannotBeBattleTarget))
                targets.Add(defender);
        }
        canDirect = !monsterOnly && (!blocked || attacker.HasActiveEffect(EgoEffectCode.DirectAttack))
                    && !attacker.HasActiveEffect(EgoEffectCode.CannotDirectAttack);
        return targets;

        int ExtraAttacks(EgoEffectCode code)
        {
            int count = 0;
            foreach (var effect in attacker.EnumerateAppliedEffects(exactCode: code))
                count = Math.Max(count, effect.EvaluateIntValue(attacker));
            return count;
        }
    }

    public void CalculateDamage(EgoCard attacker, EgoCard? target, bool newAttack = false)
    {
        if (attacker is null || attacker.Location != CardLocation.MonsterZone)
            return;
        _ = newAttack;
        _pendingAttacker = attacker;
        _pendingAttackTarget = target;
        _attackNegated = false;
        _oppMonsterCountAtDeclare = duel.Players[1 - attacker.Controller].GetMainMonsterCount();
        EnterDamageStep();
    }

    public bool NegateAttack()
    {
        if (_pendingAttacker is null || _attackNegated || _pendingAttacker.HasActiveEffect(EgoEffectCode.UnstoppableAttack))
            return false;
        _attackNegated = true;
        _pendingAttacker.Status |= EgoCardStatus.AttackCanceled;
        duel.EmitEvent(new EgoAttackDisabledEvent());
        duel.EventBus.Raise(EgoEffectCode.EventAttackDisabled, duel.TurnPlayer, _pendingAttacker);
        return true;
    }

    private void StartDeclaration(EgoCard attacker, EgoCard? target)
    {
        // 无效标记只属于上一次攻击宣言，与内核是否询问空连锁无关。
        attacker.Status &= ~EgoCardStatus.AttackCanceled;
        _pendingAttacker = attacker;
        _pendingAttackTarget = target;
        _attackNegated = false;
        _flippedDefender = false;
        _oppMonsterCountAtDeclare = duel.Players[1 - attacker.Controller].GetMainMonsterCount();
    }

    public void BeginAttackDeclaration(EgoCard attacker)
    {
        StartDeclaration(attacker, null);
        List<EgoCard> oppMonsters = GetAttackableTargets(attacker, out bool canDirect);
        if (oppMonsters.Count == 0)
        {
            if (!canDirect)
            {
                ClearPendingAttack();
                return;
            }
            _pendingAttackTarget = null;
            AnnounceAttackAndOpenChain();
            return;
        }

        if (canDirect)
        {
            bool direct = false;
            EgoPendingPrompt? suspended = duel.Interactions.StartAndPump(
                async ct => { direct = await duel.SelectYesNoAsync(attacker.Controller, "direct_attack", 31, ct); },
                onCompleted: () =>
                {
                    if (duel.IsEnded) return;
                    if (!direct)
                    {
                        AskAttackTarget(attacker, oppMonsters);
                        return;
                    }
                    _pendingAttackTarget = null;
                    AnnounceAttackAndOpenChain();
                });
            if (suspended is not null)
                duel.IssuePrompt(suspended);
            return;
        }

        if (oppMonsters.Count == 1 && duel.Options.Profile == EgoApiProfile.Classic && !duel.UsesClassicProcessor)
        {
            _pendingAttackTarget = oppMonsters[0];
            AnnounceAttackAndOpenChain();
            return;
        }

        AskAttackTarget(attacker, oppMonsters);
    }

    private void AskAttackTarget(EgoCard attacker, IReadOnlyList<EgoCard> targets)
    {
        duel.Hint((byte)EgoScriptHint.SelectMsg, attacker.Controller, (ulong)EgoSelectHint.AttackTarget);
        duel.IssuePrompt(new EgoAttackTargetPrompt(attacker.Controller, attacker, targets));
    }

    public void HandleAttackTargetResponse(EgoAttackTargetPrompt prompt, ReadOnlySpan<byte> responseBytes, int responseInt)
    {
        if (responseInt == -1)
        {
            ClearPendingAttack();
            return;
        }

        if (!EgoResponseDecoder.TrySelectCards(responseBytes, responseInt, prompt.Candidates, 1, 1, out List<EgoCard> selected, duel.Options.Profile != EgoApiProfile.Classic))
        {
            duel.RejectAndRetry(prompt);
            return;
        }

        _pendingAttacker = prompt.Attacker;
        _pendingAttackTarget = selected[0];
        _oppMonsterCountAtDeclare = duel.Players[1 - duel.TurnPlayer].GetMainMonsterCount();
        AnnounceAttackAndOpenChain();
    }

    public void ResumeBattleWindow(EgoChainContinuation window)
    {
        switch (window)
        {
            case EgoChainContinuation.AttackDeclaration:
                ResolvePendingBattle(offerBeforeDamageStep: true);
                break;
            case EgoChainContinuation.BeforeDamageStep:
                ResolvePendingBattle();
                break;
            case EgoChainContinuation.DamageStepStart:
                ConfirmBattle();
                break;
            case EgoChainContinuation.BattleConfirm:
                BeginDamageCalculation();
                break;
            case EgoChainContinuation.DamagePreCalculate:
                ContinueAfterPreDamageCalcChain();
                break;
            case EgoChainContinuation.AfterDamageCalculation:
                FinishBattleDestruction();
                break;
            case EgoChainContinuation.DamageStepEnd:
                CompleteDamageStep();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(window));
        }
    }

    public bool AdvanceDamageStep()
    {
        DamageStage stage = _damageStage;
        _damageStage = DamageStage.None;
        switch (stage)
        {
            case DamageStage.ApplyDamage:
                ApplyBattleDamage();
                return true;
            case DamageStage.AfterDamage:
                AfterBattleDamage();
                return true;
            case DamageStage.MoveDestroyed:
                MoveDestroyedCards();
                return true;
            case DamageStage.End:
                RaiseDamageStepEnd();
                return true;
            default:
                return false;
        }
    }

    public void ResolvePendingBattle(bool offerBeforeDamageStep = false)
    {
        EgoCard? attacker = _pendingAttacker;
        EgoCard? target = _pendingAttackTarget;
        bool negated = _attackNegated;

        if (attacker is null)
        {
            ClearPendingAttack();
            return;
        }

        bool canStillAttack = !negated &&
            attacker.Location == CardLocation.MonsterZone &&
            (attacker.Position == CardPosition.FaceUpAttack ||
             (attacker.Position == CardPosition.FaceUpDefence && attacker.HasActiveEffect(EgoEffectCode.DefenseAttack))) &&
            !attacker.IsStatus(EgoCardStatus.AttackCanceled) &&
            !attacker.HasActiveEffect(EgoEffectCode.CannotAttack);

        if (!canStillAttack)
        {
            attacker.AttackedCount++;
            ClearPendingAttack();
            return;
        }

        // 攻击卷回（Battle Replay）：若攻击宣言连锁期间对手怪兽数量改变或原攻击对象离场/不可成为攻击目标
        int currentOppCount = duel.Players[1 - attacker.Controller].GetMainMonsterCount();
        List<EgoCard> newTargets = GetAttackableTargets(attacker, out bool canDirect);
        bool targetMissing = target is null ? !canDirect : !newTargets.Contains(target);

        if (targetMissing || currentOppCount != _oppMonsterCountAtDeclare)
        {
            _oppMonsterCountAtDeclare = currentOppCount;
            if (newTargets.Count == 0 && !canDirect)
            {
                attacker.AttackedCount++;
                ClearPendingAttack();
                return;
            }

            bool continueAttack = false;
            EgoCard? reselectedTarget = null;
            bool aborted = false;

            EgoPendingPrompt? suspended = duel.Interactions.StartAndPump(
                async ct =>
                {
                    // 两个独立问题：30 为攻击卷回，31 为是否直接攻击。
                    continueAttack = await duel.SelectYesNoAsync(attacker.Controller, "battle_replay", 30, ct);
                    if (!continueAttack)
                        return;

                    if (canDirect && (newTargets.Count == 0 || await duel.SelectYesNoAsync(attacker.Controller, "direct_attack", 31, ct)))
                    {
                        reselectedTarget = null;
                    }
                    else if (newTargets.Count == 1 && !canDirect)
                    {
                        reselectedTarget = newTargets[0];
                    }
                    else
                    {
                        duel.Hint((byte)EgoScriptHint.SelectMsg, attacker.Controller, (ulong)EgoSelectHint.AttackTarget);
                        IReadOnlyList<EgoCard> picked = await duel.SelectCardsAsync(
                            attacker.Controller,
                            newTargets,
                            min: 1,
                            max: 1,
                            cancelable: true,
                            message: "replay_target",
                            ct);
                        reselectedTarget = picked.Count > 0 ? picked[0] : null;
                        if (reselectedTarget is null)
                            aborted = true;
                    }
                },
                onCompleted: () =>
                {
                    if (duel.IsEnded)
                        return;
                    if (!continueAttack || aborted)
                    {
                        attacker.AttackedCount++;
                        ClearPendingAttack();
                        return;
                    }
                    _pendingAttackTarget = reselectedTarget;
                    if (reselectedTarget is not null)
                        duel.EventBus.Raise(EgoEffectCode.EventBeBattleTarget, reselectedTarget.Controller, reselectedTarget, EgoReason.Battle);
                    EnterDamageStep();
                });

            if (suspended is not null)
                duel.IssuePrompt(suspended);
            return;
        }

        if (offerBeforeDamageStep)
            duel.OpenBattleResponseWindow(EgoChainContinuation.BeforeDamageStep);
        else
            EnterDamageStep();
    }

    private void EnterDamageStep()
    {
        EgoCard? attacker = _pendingAttacker;
        EgoCard? target = _pendingAttackTarget;
        if (attacker is null || attacker.Location != CardLocation.MonsterZone)
        {
            ClearPendingAttack();
            return;
        }

        _attackerGeneration = attacker.RelationGeneration;
        _targetGeneration = target?.RelationGeneration ?? 0;
        Array.Clear(_battleDamage);
        attacker.AttackedCount++;
        attacker.BattleTarget = target;
        if (target is not null)
        {
            target.BattleTarget = attacker;
            if (!attacker.AttackedCards.Contains(target))
                attacker.AttackedCards.Add(target);
            if (!attacker.BattledCards.Contains(target))
                attacker.BattledCards.Add(target);
            if (!target.BattledCards.Contains(attacker))
                target.BattledCards.Add(attacker);
            duel.Players[target.Controller].BattledCountThisTurn++;
        }
        else
        {
            attacker.DirectAttackedThisTurn = true;
        }
        duel.Players[attacker.Controller].BattledCountThisTurn++;

        // 进入伤害步骤（Duel.IsDamageStep() == true）
        duel.SetPhaseSilent(DuelPhase.Damage);
        duel.EmitEvent(new EgoDamageStepEvent(IsStart: true));

        duel.EventBus.BeginActionStep();
        duel.EventBus.Raise(EgoEffectCode.EventBattleStart, attacker.Controller, attacker, EgoReason.Battle);
        if (target is not null)
            duel.EventBus.Raise(EgoEffectCode.EventBattleStart, target.Controller, target, EgoReason.Battle);

        ContinueDamageStep(EgoChainContinuation.DamageStepStart);
    }

    // 简化询问的宿主只省略空窗口，仍须在进入下一时点前处理本次诱发。
    private void ContinueDamageStep(EgoChainContinuation window)
    {
        if (duel.PromptEmptyChains && !duel.IsEnded)
            duel.OpenBattleResponseWindow(window);
        else if (!duel.EventBus.TryProcessPendingTriggers(window))
            ResumeBattleWindow(window);
    }

    // 离场后再回场的卡已不是原来的战斗对象，不能继续用旧攻击判定伤害。
    private bool CanContinueDamageStep()
    {
        if (!duel.IsEnded && _pendingAttacker is { Location: CardLocation.MonsterZone } attacker &&
            attacker.RelationGeneration == _attackerGeneration &&
            (_pendingAttackTarget is null || (_pendingAttackTarget.Location == CardLocation.MonsterZone &&
                _pendingAttackTarget.RelationGeneration == _targetGeneration)) &&
            (!duel.PromptEmptyChains || (!_attackNegated && !attacker.IsStatus(EgoCardStatus.AttackCanceled))))
            return true;

        if (!duel.IsEnded && duel.PromptEmptyChains && _pendingAttacker is not null)
        {
            if (duel.CurrentPhase == DuelPhase.DamageCal)
            {
                duel.ResetPhaseEffectsInternal(DuelPhase.DamageCal, duel.TurnPlayer);
                duel.SetPhaseSilent(DuelPhase.Damage);
            }
            _pendingAttacker.Status |= EgoCardStatus.AttackCanceled;
            RaiseDamageStepEnd();
        }
        else
            CompleteDamageStep();
        return false;
    }

    private void ConfirmBattle()
    {
        if (!CanContinueDamageStep()) return;
        EgoCard attacker = _pendingAttacker!;
        EgoCard? target = _pendingAttackTarget;
        // 伤害计算前翻开里侧怪兽，但暂不触发 EVENT_FLIP（OCG 规则在伤害计算后触发反转诱发）
        _flippedDefender = false;
        if (target is not null && target.Location == CardLocation.MonsterZone && target.IsFaceDown)
        {
            CardPosition prev = target.Position;
            target.Position = CardPosition.FaceUpDefence;
            _flippedDefender = true;
            duel.EmitEvent(new EgoPositionChangedEvent(target, prev, target.Position));
        }

        duel.EventBus.Raise(EgoEffectCode.EventBattleConfirm, attacker.Controller, attacker, EgoReason.Battle);
        if (target is not null)
            duel.EventBus.Raise(EgoEffectCode.EventBattleConfirm, target.Controller, target, EgoReason.Battle, eventValue: 1);
        ContinueDamageStep(EgoChainContinuation.BattleConfirm);
    }

    private void BeginDamageCalculation()
    {
        if (!CanContinueDamageStep()) return;
        EgoCard attacker = _pendingAttacker!;
        EgoCard? target = _pendingAttackTarget;
        if (duel.PromptEmptyChains)
        {
            duel.SetPhaseSilent(DuelPhase.DamageCal);
            // 计算前可读预估伤害；查询时不消耗次数型战破保护，连锁后以实时攻守重新判定。
            CalculateBattleDamage(attacker, target, BattleAttack(attacker), target?.GetAttack() ?? 0,
                target?.GetDefense() ?? 0, preview: true);
        }
        duel.EventBus.Raise(EgoEffectCode.EventPreDamageCalculate, attacker.Controller, attacker, EgoReason.Battle);

        if (duel.IsEnded)
        {
            CompleteDamageStep();
            return;
        }

        if (target is not null)
            duel.EventBus.Raise(EgoEffectCode.EventPreDamageCalculate, target.Controller, target, EgoReason.Battle, eventValue: 1);
        if (duel.PromptEmptyChains)
        {
            duel.OpenBattleResponseWindow(EgoChainContinuation.DamagePreCalculate);
            return;
        }

        if (duel.EventBus.TryProcessPendingTriggers(EgoChainContinuation.DamagePreCalculate))
            return;

        duel.Chains.StartChainWindow(duel.TurnPlayer, EgoChainContinuation.DamagePreCalculate);
    }

    private static int BattleAttack(EgoCard attacker) =>
        attacker.Position == CardPosition.FaceUpDefence && attacker.HasActiveEffect(EgoEffectCode.DefenseAttack)
            ? attacker.GetDefense()
            : attacker.GetAttack();

    private EgoBattleOutcome CalculateBattleDamage(EgoCard attacker, EgoCard? target, int atkA, int atkD, int defD, bool preview)
    {
        EgoBattleOutcome outcome = EvaluateOutcome(attacker, target, atkA, atkD, defD, preview);
        _battleDamage[0] = 0;
        _battleDamage[1] = 0;

        if (outcome.DamageToDefender > 0)
        {
            int defSide0 = 1 - attacker.Controller;
            bool reflect = attacker.HasActiveEffect(EgoEffectCode.ReflectBattleDamage) ||
                           (target?.HasActiveEffect(EgoEffectCode.ReflectBattleDamage) ?? false) ||
                           duel.IsPlayerAffectedByEffect(defSide0, EgoEffectCode.ReflectBattleDamage);
            int dmgPlayer = reflect ? attacker.Controller : defSide0;
            if (!attacker.HasActiveEffect(EgoEffectCode.NoBattleDamage) &&
                !duel.IsPlayerAffectedByEffect(attacker.Controller, EgoEffectCode.NoBattleDamage) &&
                (target is null || !target.HasActiveEffect(EgoEffectCode.AvoidBattleDamage)) &&
                !duel.IsPlayerAffectedByEffect(dmgPlayer, EgoEffectCode.AvoidBattleDamage))
            {
                _battleDamage[dmgPlayer] = ApplyBattleDamageModifiers(dmgPlayer, attacker, outcome.DamageToDefender);
            }
        }
        if (outcome.DamageToAttacker > 0)
        {
            int atkSide0 = attacker.Controller;
            bool reflect = (target?.HasActiveEffect(EgoEffectCode.ReflectBattleDamage) ?? false) ||
                           attacker.HasActiveEffect(EgoEffectCode.ReflectBattleDamage) ||
                           duel.IsPlayerAffectedByEffect(atkSide0, EgoEffectCode.ReflectBattleDamage);
            int dmgPlayer = reflect ? 1 - atkSide0 : atkSide0;
            if (!(target?.HasActiveEffect(EgoEffectCode.NoBattleDamage) ?? false) &&
                !duel.IsPlayerAffectedByEffect(1 - atkSide0, EgoEffectCode.NoBattleDamage) &&
                !attacker.HasActiveEffect(EgoEffectCode.AvoidBattleDamage) &&
                !duel.IsPlayerAffectedByEffect(dmgPlayer, EgoEffectCode.AvoidBattleDamage))
            {
                _battleDamage[dmgPlayer] = ApplyBattleDamageModifiers(dmgPlayer, target, outcome.DamageToAttacker);
            }
        }

        return outcome;
    }

    public void ContinueAfterPreDamageCalcChain()
    {
        if (!CanContinueDamageStep()) return;
        EgoCard attacker = _pendingAttacker!;
        EgoCard? target = _pendingAttackTarget;
        duel.SetPhaseSilent(DuelPhase.DamageCal);
        int atkA = BattleAttack(attacker);
        int defA = attacker.GetDefense();
        int atkD = target?.GetAttack() ?? 0;
        int defD = target?.GetDefense() ?? 0;
        if (duel.PromptEmptyChains && target is not null && attacker.Controller != target.Controller)
        {
            attacker.Status |= EgoCardStatus.OppoBattle;
            target.Status |= EgoCardStatus.OppoBattle;
        }
        EgoBattleOutcome outcome = CalculateBattleDamage(attacker, target, atkA, atkD, defD, preview: false);
        if (outcome.AttackerDestroyed)
            attacker.Status |= EgoCardStatus.BattleResult;
        if (outcome.DefenderDestroyed && target is not null)
            target.Status |= EgoCardStatus.BattleResult;
        duel.EmitEvent(new EgoBattleCalculatedEvent(
            attacker, atkA, defA, outcome.AttackerDestroyed,
            target, atkD, defD, outcome.DefenderDestroyed));

        if (duel.PromptEmptyChains)
            _damageStage = DamageStage.ApplyDamage;
        else
            ApplyBattleDamage();
    }

    private void ApplyBattleDamage()
    {
        EgoCard attacker = _pendingAttacker!;
        EgoCard? target = _pendingAttackTarget;
        if (duel.PromptEmptyChains)
            duel.SetPhaseSilent(DuelPhase.Damage);

        duel.EventBus.EnterCompoundAction();
        try
        {
            int atkSide = attacker.Controller;
            ApplyToPlayer(1 - atkSide, attacker);
            ApplyToPlayer(atkSide, target ?? attacker);
        }
        finally
        {
            duel.EventBus.ExitCompoundAction();
        }

        // 结束 PHASE_DAMAGE_CAL，清理伤害计算期效果并回到 PHASE_DAMAGE
        duel.ResetPhaseEffectsInternal(DuelPhase.DamageCal, duel.TurnPlayer);
        duel.SetPhaseSilent(DuelPhase.Damage);

        if (duel.PromptEmptyChains && !duel.IsEnded)
            _damageStage = DamageStage.AfterDamage;
        else
            AfterBattleDamage();

        void ApplyToPlayer(int player, EgoCard source)
        {
            if (_battleDamage[player] <= 0 || duel.IsEnded)
                return;
            int inflicted = duel.InflictBattleDamage(player, _battleDamage[player]);
            if (inflicted > 0)
                duel.EventBus.Raise(EgoEffectCode.EventBattleDamage, player, source, EgoReason.Battle, eventValue: inflicted);
        }
    }

    private void AfterBattleDamage()
    {
        EgoCard attacker = _pendingAttacker!;
        EgoCard? target = _pendingAttackTarget;
        if (duel.IsEnded)
        {
            ContinueDamageStep(EgoChainContinuation.AfterDamageCalculation);
            return;
        }

        // 战破代替也可以询问玩家，双方处理完毕后再开放战斗后的连锁窗口。
        var prompt = duel.Interactions.StartAndPump(async ct =>
        {
            duel.EventBus.EnterCompoundAction();
            try
            {
                if (attacker.IsStatus(EgoCardStatus.BattleResult) && target is not null)
                    await MarkBattleDestructionAsync(attacker, target, _attackerGeneration, ct);
                if (target is not null && target.IsStatus(EgoCardStatus.BattleResult))
                    await MarkBattleDestructionAsync(target, attacker, _targetGeneration, ct);

                // 伤害计算后触发里侧守备怪兽的反转诱发事件（EVENT_FLIP）
                if (_flippedDefender && target is not null)
                    duel.EventBus.Raise(EgoEffectCode.EventFlip, target.Controller, target, EgoReason.Battle | EgoReason.Flip);

                duel.EventBus.Raise(EgoEffectCode.EventBattled, attacker.Controller, attacker, EgoReason.Battle);
                if (target is not null)
                    duel.EventBus.Raise(EgoEffectCode.EventBattled, target.Controller, target, EgoReason.Battle);
            }
            finally
            {
                duel.EventBus.ExitCompoundAction();
            }
        }, () => ContinueDamageStep(EgoChainContinuation.AfterDamageCalculation));
        if (prompt is not null)
            duel.IssuePrompt(prompt);
    }

    // 在 EVENT_BATTLED 前确定战破结果，送墓则需等到双方处理完反转及战斗后的连锁。
    private async ValueTask MarkBattleDestructionAsync(EgoCard card, EgoCard opponent, uint generation, CancellationToken ct)
    {
        card.Status &= ~EgoCardStatus.BattleResult;
        if (card.Location != CardLocation.MonsterZone || card.RelationGeneration != generation ||
            await duel.TryApplyDestroyReplaceAsync(card, EgoReason.Battle, ct))
            return;
        card.Status |= EgoCardStatus.BattleDestroyed;
        card.ReasonCard = opponent;
        card.ReasonEffect = null;
        card.Reason = EgoReason.Battle;
        card.ReasonPlayer = opponent.Controller;
    }

    private void FinishBattleDestruction()
    {
        if (duel.IsEnded || _pendingAttacker is not { } attacker)
        {
            CompleteDamageStep();
            return;
        }

        if (attacker.IsStatus(EgoCardStatus.BattleDestroyed) && attacker.RelationGeneration == _attackerGeneration)
            _battleDestroyed.Add((attacker, attacker.ReasonCard, attacker.Status));
        if (_pendingAttackTarget is { } target && target.IsStatus(EgoCardStatus.BattleDestroyed) &&
            target.RelationGeneration == _targetGeneration)
            _battleDestroyed.Add((target, target.ReasonCard, target.Status));
        if (duel.PromptEmptyChains)
        {
            foreach (var (card, _, _) in _battleDestroyed)
            {
                card.Status &= ~EgoCardStatus.EffectEnabled;
                card.Reason |= EgoReason.Destroy;
            }
        }
        _destroyIndex = 0;
        MoveDestroyedCards();
    }

    // 同归于尽时先移动攻击者。两张卡共用一个批次标记，现代宿主可在每次移动后查询状态。
    private void MoveDestroyedCards()
    {
        // 仅消息分批，规则上仍是同一动作。第二张卡不能使第一张卡的选发效果错过时点。
        bool sameStep = _destroyIndex > 0;
        if (sameStep)
            duel.EventBus.SetSuppressStampAdvance(true);
        duel.EventBus.EnterCompoundAction();
        try
        {
            while (_destroyIndex < _battleDestroyed.Count)
            {
                var (card, _, previous) = _battleDestroyed[_destroyIndex];
                if (duel.PromptEmptyChains)
                    duel.EventBus.Raise(EgoEffectCode.EventDestroy, card.Controller, card, EgoReason.Battle | EgoReason.Destroy);
                if (duel.MoveBattleDestroyedCard(card, _destroyIndex == 0) == 0)
                {
                    card.Status |= previous & EgoCardStatus.EffectEnabled;
                    _battleDestroyed.RemoveAt(_destroyIndex);
                    continue;
                }
                _destroyIndex++;
                if (duel.PromptEmptyChains)
                {
                    const EgoCardStatus retained = EgoCardStatus.SummonTurn | EgoCardStatus.FlipSummonTurn |
                        EgoCardStatus.SpSummonTurn | EgoCardStatus.BattleDestroyed;
                    card.Status |= previous & retained;
                    _damageStage = _destroyIndex < _battleDestroyed.Count ? DamageStage.MoveDestroyed : DamageStage.End;
                    return;
                }
            }
        }
        finally
        {
            duel.EventBus.ExitCompoundAction();
            if (sameStep)
                duel.EventBus.SetSuppressStampAdvance(false);
        }
        RaiseDamageStepEnd();
    }

    private void RaiseDamageStepEnd()
    {
        if (!duel.IsEnded && _pendingAttacker is { } attacker)
        {
            foreach (var (card, opponent, previous) in _battleDestroyed)
            {
                card.Status &= ~EgoCardStatus.BattleDestroyed;
                card.Status |= previous & EgoCardStatus.EffectEnabled;
                const EgoReason reason = EgoReason.Battle | EgoReason.Destroy;
                duel.EventBus.Raise(EgoEffectCode.EventBattleDestroyed, card.Owner, card, reason);
                duel.EventBus.Raise(EgoEffectCode.EventDestroyed, card.Owner, card, reason);
                if (opponent is not null)
                    duel.EventBus.Raise(EgoEffectCode.EventBattleDestroying, opponent.Controller, opponent, EgoReason.Battle);
            }
            _battleDestroyed.Clear();
            if (duel.PromptEmptyChains && (attacker.RelationGeneration != _attackerGeneration ||
                (_pendingAttackTarget is { } defender && defender.RelationGeneration != _targetGeneration)))
                attacker.Status |= EgoCardStatus.AttackCanceled;
            duel.EventBus.Raise(EgoEffectCode.EventDamageStepEnd, duel.TurnPlayer, attacker, EgoReason.Battle);
            if (_pendingAttackTarget is { } target)
                duel.EventBus.Raise(EgoEffectCode.EventDamageStepEnd, target.Controller, target, EgoReason.Battle, eventValue: 1);
            ContinueDamageStep(EgoChainContinuation.DamageStepEnd);
            return;
        }
        CompleteDamageStep();
    }

    public void CompleteDamageStep()
    {
        if (_pendingAttacker is not null)
        {
            _pendingAttacker.BattleTarget = null;
            _pendingAttacker.Status &= ~(EgoCardStatus.BattleResult | EgoCardStatus.BattleDestroyed | EgoCardStatus.OppoBattle);
        }
        if (_pendingAttackTarget is not null)
        {
            _pendingAttackTarget.BattleTarget = null;
            _pendingAttackTarget.Status &= ~(EgoCardStatus.BattleResult | EgoCardStatus.BattleDestroyed | EgoCardStatus.OppoBattle);
        }
        _flippedDefender = false;

        ClearPendingAttack();

        if (!duel.IsEnded)
        {
            duel.ResetPhaseEffectsInternal(DuelPhase.Damage, duel.TurnPlayer);
            duel.SetPhaseSilent(DuelPhase.BattleStep);
            duel.EmitEvent(new EgoDamageStepEvent(IsStart: false));

            if (_chainAttack)
            {
                EgoCard? nextAttacker = _chainAttacker;
                EgoCard? nextTarget = _chainAttackTarget;
                _chainAttack = false;
                _chainAttacker = null;
                _chainAttackTarget = null;

                if (nextAttacker is not null &&
                    nextAttacker.Location == CardLocation.MonsterZone &&
                    nextAttacker.Controller == duel.TurnPlayer &&
                    !nextAttacker.HasActiveEffect(EgoEffectCode.CannotAttack))
                {
                    if (nextTarget is not null && nextTarget.Location == CardLocation.MonsterZone)
                        ForceAttack(nextAttacker, nextTarget);
                    else
                        BeginAttackDeclaration(nextAttacker);
                }
            }
        }
    }

    public void ClearPendingAttack()
    {
        if (_pendingAttacker is not null && duel.PromptEmptyChains)
            duel.CloseBattleResponseWindow();
        _damageStage = DamageStage.None;
        _battleDestroyed.Clear();
        _pendingAttacker = null;
        _pendingAttackTarget = null;
        _attackNegated = false;
        _flippedDefender = false;
    }

    private void AnnounceAttackAndOpenChain()
    {
        if (_pendingAttacker is null)
            return;

        _pendingAttacker.AnnouncedAttackThisTurn = true;
        if ((uint)duel.TurnPlayer <= 1U)
        {
            duel.Players[duel.TurnPlayer].AttacksDeclaredThisTurn++;
            duel.RecordCardActivity(duel.TurnPlayer, (int)EgoActivityType.Attack, _pendingAttacker);
        }
        duel.EmitEvent(new EgoAttackAnnouncedEvent(_pendingAttacker, _pendingAttackTarget));
        duel.EventBus.BeginActionStep();
        duel.EventBus.EnterCompoundAction();
        try
        {
            duel.EventBus.Raise(EgoEffectCode.EventAttackAnnounce, duel.TurnPlayer, _pendingAttacker, EgoReason.Battle);
            if (_pendingAttackTarget is not null)
                duel.EventBus.Raise(EgoEffectCode.EventBeBattleTarget, _pendingAttackTarget.Controller, _pendingAttackTarget, EgoReason.Battle);
        }
        finally
        {
            duel.EventBus.ExitCompoundAction();
        }
        if (duel.PromptEmptyChains)
            duel.OpenBattleResponseWindow(EgoChainContinuation.AttackDeclaration);
        else if (!duel.EventBus.TryProcessPendingTriggers(EgoChainContinuation.AttackDeclaration))
            duel.Chains.StartChainWindow(1 - duel.TurnPlayer, EgoChainContinuation.AttackDeclaration);
    }

    private EgoBattleOutcome EvaluateOutcome(EgoCard attacker, EgoCard? target, int atkA, int atkD, int defD, bool preview)
    {
        if (target is null)
            return new EgoBattleOutcome(false, false, 0, atkA);

        bool IsBattleProtected(EgoCard card, int? reasonPlayer) =>
            preview ||
            card.HasActiveEffect(EgoEffectCode.IndestructibleBattle) ||
            card.HasActiveEffect(EgoEffectCode.Indestructable) ||
            card.TryConsumeIndestructableCount(EgoReason.Battle, reasonEffect: null, reasonPlayer: reasonPlayer);

        if (target.IsAttackPosition)
        {
            if (atkA > atkD)
                return new EgoBattleOutcome(false, !IsBattleProtected(target, attacker.Controller), 0, atkA - atkD);
            if (atkA < atkD)
                return new EgoBattleOutcome(!IsBattleProtected(attacker, target.Controller), false, atkD - atkA, 0);
            if (atkA > 0 || duel.Ruleset.DestroysZeroAtkInBattle)
                return new EgoBattleOutcome(!IsBattleProtected(attacker, target.Controller), !IsBattleProtected(target, attacker.Controller), 0, 0);
            return default;
        }

        if (atkA > defD)
        {
            int pierceDmg = attacker.HasActiveEffect(EgoEffectCode.Pierce) ? atkA - defD : 0;
            return new EgoBattleOutcome(false, !IsBattleProtected(target, attacker.Controller), 0, pierceDmg);
        }
        if (atkA < defD)
            return new EgoBattleOutcome(false, false, defD - atkA, 0);
        return default;
    }

    private int ApplyBattleDamageModifiers(int damagedPlayer, EgoCard? inflicter, int baseDamage)
    {
        if (baseDamage <= 0)
            return 0;

        const int DoubleDamageSentinel = unchecked((int)0x80000001U);
        const int HalfDamageSentinel = unchecked((int)0x80000000U);

        bool doubleDam = false;
        bool halfDam = false;
        int fixedDam = -1;

        void InspectEffect(EgoEffect eff)
        {
            int val = eff.EvaluateIntValue(inflicter);
            if (val == 0)
                fixedDam = 0;
            else if (val > 0 && fixedDam != 0)
                fixedDam = val;
            else if (val == DoubleDamageSentinel || val == int.MinValue)
                doubleDam = true;
            else if (val == HalfDamageSentinel || val == int.MinValue + 1)
                halfDam = true;
        }

        if (inflicter is not null)
        {
            foreach (EgoEffect eff in inflicter.GetActiveEffects(EgoEffectCode.ChangeBattleDamage))
                InspectEffect(eff);
        }

        foreach (EgoEffect eff in duel.EnumeratePlayerEffects(damagedPlayer, EgoEffectCode.ChangeBattleDamage))
            InspectEffect(eff);

        if (fixedDam == 0)
            return 0;

        int result = baseDamage;
        if (doubleDam && !halfDam)
            result *= 2;
        else if (halfDam && !doubleDam)
            result /= 2;

        if (fixedDam > 0 && result > 0)
            result = fixedDam;

        return result;
    }
}
