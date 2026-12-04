using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

internal readonly record struct EgoBattleOutcome(
    bool AttackerDestroyed,
    bool DefenderDestroyed,
    int DamageToAttacker,
    int DamageToDefender);

/// <summary>
/// 战斗阶段裁决器：封装攻击宣言、攻击对象选择、攻防数值对比、战伤计算与战破送墓（通过领域事件驱动线协议投影）。
/// </summary>
internal sealed class EgoBattleResolver(EgoDuel duel)
{
    private EgoCard? _pendingAttacker;
    private EgoCard? _pendingAttackTarget;

    public void BeginAttackDeclaration(EgoCard attacker)
    {
        _pendingAttacker = attacker;
        List<EgoCard> oppMonsters = [.. duel.Players[1 - duel.TurnPlayer].EnumerateMonsters()];

        switch (oppMonsters.Count)
        {
            case 0:
                _pendingAttackTarget = null;
                AnnounceAttackAndOpenChain();
                break;
            case 1:
                _pendingAttackTarget = oppMonsters[0];
                AnnounceAttackAndOpenChain();
                break;
            default:
                duel.IssuePrompt(new EgoAttackTargetPrompt(duel.TurnPlayer, attacker, oppMonsters));
                break;
        }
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
        AnnounceAttackAndOpenChain();
    }

    public void ResolvePendingBattle()
    {
        EgoCard? attacker = _pendingAttacker;
        EgoCard? target = _pendingAttackTarget;
        ClearPendingAttack();

        if (attacker is null || attacker.Location != CardLocation.MonsterZone || attacker.Position != CardPosition.FaceUpAttack)
            return;

        attacker.AttackedCount++;
        duel.EmitEvent(new EgoDamageStepEvent(IsStart: true));

        if (target is not null && target.Location != CardLocation.MonsterZone)
            target = null;

        if (target is not null && target.IsFaceDown)
        {
            CardPosition prev = target.Position;
            target.Position = CardPosition.FaceUpDefence;
            duel.EmitEvent(new EgoPositionChangedEvent(target, prev, target.Position));
        }

        int atkA = attacker.GetAttack();
        int defA = attacker.GetDefense();
        int atkD = target?.GetAttack() ?? 0;
        int defD = target?.GetDefense() ?? 0;

        EgoBattleOutcome outcome = EvaluateOutcome(attacker, target, atkA, atkD, defD);
        duel.EmitEvent(new EgoBattleCalculatedEvent(
            attacker, atkA, defA, outcome.AttackerDestroyed,
            target, atkD, defD, outcome.DefenderDestroyed));

        if (outcome.DamageToDefender > 0)
            duel.Damage(1 - attacker.Controller, outcome.DamageToDefender, EgoReason.Battle);
        if (outcome.DamageToAttacker > 0 && !duel.IsEnded)
            duel.Damage(attacker.Controller, outcome.DamageToAttacker, EgoReason.Battle);

        if (!duel.IsEnded)
        {
            if (outcome.AttackerDestroyed)
                duel.SendToGrave(attacker, EgoReason.Battle | EgoReason.Destroy);
            if (outcome.DefenderDestroyed && target is not null)
                duel.SendToGrave(target, EgoReason.Battle | EgoReason.Destroy);
        }

        if (!duel.IsEnded)
            duel.EmitEvent(new EgoDamageStepEvent(IsStart: false));
    }

    public void ClearPendingAttack()
    {
        _pendingAttacker = null;
        _pendingAttackTarget = null;
    }

    private void AnnounceAttackAndOpenChain()
    {
        if (_pendingAttacker is null)
            return;

        _pendingAttacker.AnnouncedAttackThisTurn = true;
        duel.EmitEvent(new EgoAttackAnnouncedEvent(_pendingAttacker, _pendingAttackTarget));
        duel.EventBus.Raise(EgoEffectCode.EventAttackAnnounce, duel.TurnPlayer, _pendingAttacker);
        if (!duel.EventBus.TryProcessPendingTriggers(EgoChainContinuation.AttackDeclaration))
            duel.Chains.StartChainWindow(1 - duel.TurnPlayer, EgoChainContinuation.AttackDeclaration);
    }

    private EgoBattleOutcome EvaluateOutcome(EgoCard attacker, EgoCard? target, int atkA, int atkD, int defD)
    {
        if (target is null)
            return new EgoBattleOutcome(false, false, 0, atkA);

        bool attackerProtected = EgoDuel.HasEffectCode(attacker, EgoEffectCode.IndestructibleBattle);
        bool defenderProtected = EgoDuel.HasEffectCode(target, EgoEffectCode.IndestructibleBattle);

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
            return new EgoBattleOutcome(false, !defenderProtected, 0, 0);
        if (atkA < defD)
            return new EgoBattleOutcome(false, false, defD - atkA, 0);
        return default;
    }
}
