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

    public EgoCard? CurrentAttacker => _pendingAttacker;
    public EgoCard? CurrentAttackTarget => _pendingAttackTarget;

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
            target.BattleTarget = attacker;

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
        duel.EmitEvent(new EgoBattleCalculatedEvent(
            attacker, atkA, defA, outcome.AttackerDestroyed,
            target, atkD, defD, outcome.DefenderDestroyed));

        if (outcome.DamageToDefender > 0)
        {
            int dmgPlayer = attacker.HasActiveEffect(EgoEffectCode.ReflectBattleDamage)
                ? attacker.Controller
                : 1 - attacker.Controller;
            if (!attacker.HasActiveEffect(EgoEffectCode.NoBattleDamage) &&
                (target is null || !target.HasActiveEffect(EgoEffectCode.AvoidBattleDamage)))
            {
                duel.Damage(dmgPlayer, outcome.DamageToDefender, EgoReason.Battle);
                duel.EventBus.Raise(EgoEffectCode.EventBattleDamage, dmgPlayer, attacker, EgoReason.Battle);
            }
        }
        if (outcome.DamageToAttacker > 0 && !duel.IsEnded)
        {
            int dmgPlayer = (target?.HasActiveEffect(EgoEffectCode.ReflectBattleDamage) ?? false)
                ? 1 - attacker.Controller
                : attacker.Controller;
            if (!attacker.HasActiveEffect(EgoEffectCode.AvoidBattleDamage))
            {
                duel.Damage(dmgPlayer, outcome.DamageToAttacker, EgoReason.Battle);
                duel.EventBus.Raise(EgoEffectCode.EventBattleDamage, dmgPlayer, target ?? attacker, EgoReason.Battle);
            }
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
}
