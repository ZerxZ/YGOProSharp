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
/// - 严格遵循 OCG 伤害步骤时序：<c>EVENT_BATTLE_START</c> -> <c>EVENT_BATTLE_CONFIRM</c> -> 里侧守备翻开（暂缓反转诱发） ->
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
        _pendingAttacker = attacker;
        _pendingAttackTarget = target;
        _attackNegated = false;
        _oppMonsterCountAtDeclare = duel.Players[1 - attacker.Controller].GetMainMonsterCount();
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

    public void BeginAttackDeclaration(EgoCard attacker)
    {
        _pendingAttacker = attacker;
        _attackNegated = false;
        _flippedDefender = false;
        List<EgoCard> oppMonsters = GetAttackableTargets(attacker, out bool canDirect);
        _oppMonsterCountAtDeclare = duel.Players[1 - duel.TurnPlayer].GetMainMonsterCount();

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
                        duel.IssuePrompt(new EgoAttackTargetPrompt(attacker.Controller, attacker, oppMonsters));
                        return;
                    }
                    _pendingAttackTarget = null;
                    AnnounceAttackAndOpenChain();
                });
            if (suspended is not null)
                duel.IssuePrompt(suspended);
            return;
        }

        if (oppMonsters.Count == 1)
        {
            _pendingAttackTarget = oppMonsters[0];
            AnnounceAttackAndOpenChain();
            return;
        }

        duel.IssuePrompt(new EgoAttackTargetPrompt(duel.TurnPlayer, attacker, oppMonsters));
    }

    public void HandleAttackTargetResponse(EgoAttackTargetPrompt prompt, ReadOnlySpan<byte> responseBytes, int responseInt)
    {
        if (responseInt == -1)
        {
            ClearPendingAttack();
            return;
        }

        if (!EgoResponseDecoder.TrySelectCards(responseBytes, responseInt, prompt.Candidates, 1, 1, out List<EgoCard> selected))
        {
            duel.RejectAndRetry(prompt);
            return;
        }

        _pendingAttacker = prompt.Attacker;
        _pendingAttackTarget = selected[0];
        _oppMonsterCountAtDeclare = duel.Players[1 - duel.TurnPlayer].GetMainMonsterCount();
        AnnounceAttackAndOpenChain();
    }

    public void ResolvePendingBattle()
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
        duel.EventBus.Raise(EgoEffectCode.EventPreDamageCalculate, attacker.Controller, attacker, EgoReason.Battle);

        if (duel.IsEnded)
        {
            CompleteDamageStep();
            return;
        }

        // 若存在伤害步骤诱发（如灾亡兽）或可发动的攻守增减快速效果（如欧尼斯特/收缩/禁发圣枪），开启伤害计算前连锁窗口
        if (duel.EventBus.TryProcessPendingTriggers(EgoChainContinuation.DamagePreCalculate))
            return;

        duel.Chains.StartChainWindow(duel.TurnPlayer, EgoChainContinuation.DamagePreCalculate);
    }

    public void ContinueAfterPreDamageCalcChain()
    {
        EgoCard? attacker = _pendingAttacker;
        EgoCard? target = _pendingAttackTarget;
        if (duel.IsEnded || attacker is null || attacker.Location != CardLocation.MonsterZone ||
            (target is not null && target.Location != CardLocation.MonsterZone))
        {
            CompleteDamageStep();
            return;
        }

        // 进入伤害计算子阶段（Duel.IsDamageCalculated() == true）
        duel.SetPhaseSilent(DuelPhase.DamageCal);

        int atkA = attacker.Position == CardPosition.FaceUpDefence && attacker.HasActiveEffect(EgoEffectCode.DefenseAttack)
            ? attacker.GetDefense()
            : attacker.GetAttack();
        int defA = attacker.GetDefense();
        int atkD = target?.GetAttack() ?? 0;
        int defD = target?.GetDefense() ?? 0;

        EgoBattleOutcome outcome = EvaluateOutcome(attacker, target, atkA, atkD, defD);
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

        duel.EmitEvent(new EgoBattleCalculatedEvent(
            attacker, atkA, defA, outcome.AttackerDestroyed,
            target, atkD, defD, outcome.DefenderDestroyed));

        duel.EventBus.EnterCompoundAction();
        try
        {
            int defSide = 1 - attacker.Controller;
            int atkSide = attacker.Controller;
            if (_battleDamage[defSide] > 0 && !duel.IsEnded)
            {
                int inflicted = duel.Damage(defSide, _battleDamage[defSide], EgoReason.Battle);
                duel.EventBus.Raise(EgoEffectCode.EventBattleDamage, defSide, attacker, EgoReason.Battle, eventValue: inflicted);
            }
            if (_battleDamage[atkSide] > 0 && !duel.IsEnded)
            {
                int inflicted = duel.Damage(atkSide, _battleDamage[atkSide], EgoReason.Battle);
                duel.EventBus.Raise(EgoEffectCode.EventBattleDamage, atkSide, target ?? attacker, EgoReason.Battle, eventValue: inflicted);
            }
        }
        finally
        {
            duel.EventBus.ExitCompoundAction();
        }

        // 结束 PHASE_DAMAGE_CAL，清理伤害计算期效果并回到 PHASE_DAMAGE
        duel.ResetPhaseEffectsInternal(DuelPhase.DamageCal, duel.TurnPlayer);
        duel.SetPhaseSilent(DuelPhase.Damage);

        if (!duel.IsEnded)
        {
            duel.EventBus.EnterCompoundAction();
            try
            {
                // 伤害计算后触发里侧守备怪兽的反转诱发事件（EVENT_FLIP）
                if (_flippedDefender && target is not null)
                    duel.EventBus.Raise(EgoEffectCode.EventFlip, target.Controller, target, EgoReason.Battle | EgoReason.Flip);

                duel.EventBus.Raise(EgoEffectCode.EventBattled, attacker.Controller, attacker, EgoReason.Battle);
                if (target is not null)
                    duel.EventBus.Raise(EgoEffectCode.EventBattled, target.Controller, target, EgoReason.Battle);

                if (outcome.AttackerDestroyed && !duel.TryApplyDestroyReplace(attacker, EgoReason.Battle))
                {
                    attacker.Status |= EgoCardStatus.BattleDestroyed;
                    attacker.ReasonCard = target;
                    duel.SendToGrave(attacker, EgoReason.Battle | EgoReason.Destroy);
                    duel.EventBus.Raise(EgoEffectCode.EventBattleDestroyed, attacker.Owner, attacker, EgoReason.Battle | EgoReason.Destroy);
                    duel.EventBus.Raise(EgoEffectCode.EventDestroyed, attacker.Owner, attacker, EgoReason.Battle | EgoReason.Destroy);
                    if (target is not null)
                        duel.EventBus.Raise(EgoEffectCode.EventBattleDestroying, target.Controller, target, EgoReason.Battle);
                }

                if (outcome.DefenderDestroyed && target is not null && !duel.TryApplyDestroyReplace(target, EgoReason.Battle))
                {
                    target.Status |= EgoCardStatus.BattleDestroyed;
                    target.ReasonCard = attacker;
                    duel.SendToGrave(target, EgoReason.Battle | EgoReason.Destroy);
                    duel.EventBus.Raise(EgoEffectCode.EventBattleDestroyed, target.Owner, target, EgoReason.Battle | EgoReason.Destroy);
                    duel.EventBus.Raise(EgoEffectCode.EventDestroyed, target.Owner, target, EgoReason.Battle | EgoReason.Destroy);
                    duel.EventBus.Raise(EgoEffectCode.EventBattleDestroying, attacker.Controller, attacker, EgoReason.Battle);
                }

                duel.EventBus.Raise(EgoEffectCode.EventDamageStepEnd, duel.TurnPlayer, attacker, EgoReason.Battle);
            }
            finally
            {
                duel.EventBus.ExitCompoundAction();
            }
        }

        if (!duel.IsEnded && duel.EventBus.TryProcessPendingTriggers(EgoChainContinuation.DamageStepEnd))
            return;

        CompleteDamageStep();
    }

    public void CompleteDamageStep()
    {
        if (_pendingAttacker is not null)
            _pendingAttacker.BattleTarget = null;
        if (_pendingAttackTarget is not null)
            _pendingAttackTarget.BattleTarget = null;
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
        if (!duel.EventBus.TryProcessPendingTriggers(EgoChainContinuation.AttackDeclaration))
            duel.Chains.StartChainWindow(1 - duel.TurnPlayer, EgoChainContinuation.AttackDeclaration);
    }

    private EgoBattleOutcome EvaluateOutcome(EgoCard attacker, EgoCard? target, int atkA, int atkD, int defD)
    {
        if (target is null)
            return new EgoBattleOutcome(false, false, 0, atkA);

        bool IsBattleProtected(EgoCard card, int? reasonPlayer) =>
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
