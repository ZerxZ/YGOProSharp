using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

internal readonly record struct EgoBattleOutcome(
    bool AttackerDestroyed,
    bool DefenderDestroyed,
    int DamageToAttacker,
    int DamageToDefender);

/// <summary>
/// 战斗阶段裁决器：封装攻击宣言、攻击对象选择、攻击卷回（Replay）、贯穿/反射/免伤、攻防数值对比、
/// 反转触发、战伤计算与战破送墓（通过领域事件驱动线协议投影）。
/// </summary>
internal sealed class EgoBattleResolver(EgoDuel duel)
{
    private EgoCard? _pendingAttacker;
    private EgoCard? _pendingAttackTarget;
    private int _oppMonsterCountAtDeclare;
    private bool _attackNegated;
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

        List<EgoCard> targets = [.. duel.Players[1 - attacker.Controller].EnumerateMonsters()
            .Where(static m => !m.HasActiveEffect(EgoEffectCode.CannotBeBattleTarget))];
        canDirect = (targets.Count == 0 || attacker.HasActiveEffect(EgoEffectCode.DirectAttack)) &&
                    !attacker.HasActiveEffect(EgoEffectCode.CannotDirectAttack);
        return targets;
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
        ResolvePendingBattle();
    }

    public bool NegateAttack()
    {
        if (_pendingAttacker is null || _attackNegated)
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
        List<EgoCard> oppMonsters = [.. duel.Players[1 - duel.TurnPlayer].EnumerateMonsters()
            .Where(static m => !m.HasActiveEffect(EgoEffectCode.CannotBeBattleTarget))];
        _oppMonsterCountAtDeclare = duel.Players[1 - duel.TurnPlayer].GetMainMonsterCount();

        bool canDirect = oppMonsters.Count == 0 ||
            (attacker.HasActiveEffect(EgoEffectCode.DirectAttack) && !attacker.HasActiveEffect(EgoEffectCode.CannotDirectAttack));

        if (oppMonsters.Count == 0)
        {
            _pendingAttackTarget = null;
            AnnounceAttackAndOpenChain();
            return;
        }

        if (oppMonsters.Count == 1 && !canDirect)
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
            !attacker.IsStatus(EgoCardStatus.AttackCanceled);

        if (!canStillAttack)
        {
            attacker.AttackedCount++;
            ClearPendingAttack();
            return;
        }

        // 攻击卷回（Battle Replay）：若攻击宣言连锁期间对手怪兽数量改变或原攻击对象离场
        int currentOppCount = duel.Players[1 - attacker.Controller].GetMainMonsterCount();
        bool targetMissing = target is not null && (target.Location != CardLocation.MonsterZone || target.Controller == attacker.Controller);
        if (targetMissing || currentOppCount != _oppMonsterCountAtDeclare)
        {
            List<EgoCard> newTargets = [.. duel.Players[1 - attacker.Controller].EnumerateMonsters()
                .Where(static m => !m.HasActiveEffect(EgoEffectCode.CannotBeBattleTarget))];
            _oppMonsterCountAtDeclare = currentOppCount;
            if (newTargets.Count == 0)
            {
                target = null;
                _pendingAttackTarget = null;
            }
            else if (newTargets.Count == 1)
            {
                target = newTargets[0];
                _pendingAttackTarget = target;
            }
            else
            {
                duel.IssuePrompt(new EgoAttackTargetPrompt(attacker.Controller, attacker, newTargets));
                return;
            }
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

        duel.EmitEvent(new EgoDamageStepEvent(IsStart: true));

        bool flippedDefender = false;
        if (target is not null && target.IsFaceDown)
        {
            CardPosition prev = target.Position;
            target.Position = CardPosition.FaceUpDefence;
            flippedDefender = true;
            duel.EmitEvent(new EgoPositionChangedEvent(target, prev, target.Position));
            duel.EventBus.Raise(EgoEffectCode.EventFlip, target.Controller, target, EgoReason.Battle | EgoReason.Flip);
        }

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

        int defSide = 1 - attacker.Controller;
        int atkSide = attacker.Controller;
        if (_battleDamage[defSide] > 0 && !duel.IsEnded)
        {
            duel.Damage(defSide, _battleDamage[defSide], EgoReason.Battle);
            duel.EventBus.Raise(EgoEffectCode.EventBattleDamage, defSide, attacker, EgoReason.Battle);
        }
        if (_battleDamage[atkSide] > 0 && !duel.IsEnded)
        {
            duel.Damage(atkSide, _battleDamage[atkSide], EgoReason.Battle);
            duel.EventBus.Raise(EgoEffectCode.EventBattleDamage, atkSide, target ?? attacker, EgoReason.Battle);
        }

        if (!duel.IsEnded)
        {
            duel.EventBus.Raise(EgoEffectCode.EventBattled, attacker.Controller, attacker, EgoReason.Battle);
            if (target is not null)
                duel.EventBus.Raise(EgoEffectCode.EventBattled, target.Controller, target, EgoReason.Battle);

            if (outcome.AttackerDestroyed)
            {
                attacker.Status |= EgoCardStatus.BattleDestroyed;
                attacker.ReasonCard = target;
                duel.SendToGrave(attacker, EgoReason.Battle | EgoReason.Destroy);
                duel.EventBus.Raise(EgoEffectCode.EventBattleDestroyed, attacker.Owner, attacker, EgoReason.Battle | EgoReason.Destroy);
                duel.EventBus.Raise(EgoEffectCode.EventDestroyed, attacker.Owner, attacker, EgoReason.Battle | EgoReason.Destroy);
                if (target is not null)
                    duel.EventBus.Raise(EgoEffectCode.EventBattleDestroying, target.Controller, target, EgoReason.Battle);
            }
            if (outcome.DefenderDestroyed && target is not null)
            {
                target.Status |= EgoCardStatus.BattleDestroyed;
                target.ReasonCard = attacker;
                duel.SendToGrave(target, EgoReason.Battle | EgoReason.Destroy);
                duel.EventBus.Raise(EgoEffectCode.EventBattleDestroyed, target.Owner, target, EgoReason.Battle | EgoReason.Destroy);
                duel.EventBus.Raise(EgoEffectCode.EventDestroyed, target.Owner, target, EgoReason.Battle | EgoReason.Destroy);
                duel.EventBus.Raise(EgoEffectCode.EventBattleDestroying, attacker.Controller, attacker, EgoReason.Battle);
            }
        }

        attacker.BattleTarget = null;
        if (target is not null)
            target.BattleTarget = null;
        _ = flippedDefender;

        ClearPendingAttack();

        if (!duel.IsEnded)
            duel.EmitEvent(new EgoDamageStepEvent(IsStart: false));
    }

    public void ClearPendingAttack()
    {
        _pendingAttacker = null;
        _pendingAttackTarget = null;
        _attackNegated = false;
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
        duel.EventBus.Raise(EgoEffectCode.EventAttackAnnounce, duel.TurnPlayer, _pendingAttacker);
        if (_pendingAttackTarget is not null)
            duel.EventBus.Raise(EgoEffectCode.EventBeBattleTarget, _pendingAttackTarget.Controller, _pendingAttackTarget);
        if (!duel.EventBus.TryProcessPendingTriggers(EgoChainContinuation.AttackDeclaration))
            duel.Chains.StartChainWindow(1 - duel.TurnPlayer, EgoChainContinuation.AttackDeclaration);
    }

    private EgoBattleOutcome EvaluateOutcome(EgoCard attacker, EgoCard? target, int atkA, int atkD, int defD)
    {
        if (target is null)
            return new EgoBattleOutcome(false, false, 0, atkA);

        bool attackerProtected = attacker.HasActiveEffect(EgoEffectCode.IndestructibleBattle) ||
                                 attacker.HasActiveEffect(EgoEffectCode.Indestructable);
        bool defenderProtected = target.HasActiveEffect(EgoEffectCode.IndestructibleBattle) ||
                                 target.HasActiveEffect(EgoEffectCode.Indestructable);

        if (target.IsAttackPosition)
        {
            if (atkA > atkD)
                return new EgoBattleOutcome(false, !defenderProtected, 0, atkA - atkD);
            if (atkA < atkD)
                return new EgoBattleOutcome(!attackerProtected, false, atkD - atkA, 0);
            if (atkA > 0 || duel.Ruleset.DestroysZeroAtkInBattle)
                return new EgoBattleOutcome(!attackerProtected, !defenderProtected, 0, 0);
            return default;
        }

        if (atkA > defD)
        {
            int pierceDmg = attacker.HasActiveEffect(EgoEffectCode.Pierce) ? atkA - defD : 0;
            return new EgoBattleOutcome(false, !defenderProtected, 0, pierceDmg);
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
            else if (val == DoubleDamageSentinel)
                doubleDam = true;
            else if (val == HalfDamageSentinel)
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
