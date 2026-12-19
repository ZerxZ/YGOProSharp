using YGOProSharp.Engines.Managed.State;

namespace YGOProSharp.Engines.Managed.Rules;

/// <summary>
/// 托管微内核战斗伤害步骤结算器（Layer 2: Rules）。
/// 负责直接攻击、怪兽对攻/攻守判定、里侧翻开、战破送墓与战斗伤害结算。
/// </summary>
internal sealed class ManagedBattleResolver(ManagedDuelRulesEngine rules)
{
    public void BeginAttackDeclaration(byte player, ManagedCardInstance attacker)
    {
        ManagedPlayerState opp = rules.State.Players[1 - player];
        var targets = new List<ManagedCardInstance>();
        for (int i = 0; i < opp.MonsterZones.Length; i++)
        {
            if (opp.MonsterZones[i] is ManagedCardInstance m)
            {
                targets.Add(m);
            }
        }

        if (targets.Count == 0)
        {
            ResolveAttack(attacker, defender: null);
            return;
        }

        rules.SetPendingPrompt(
            new PendingAttackTargetPrompt(player, attacker, targets),
            new SelectCardPromptEvent(player, Cancelable: true, MinCount: 1, MaxCount: 1, targets));
    }

    public void ResolveAttack(ManagedCardInstance attacker, ManagedCardInstance? defender)
    {
        attacker.AttackedThisTurn = true;
        rules.Emit(new AttackDeclaredDomainEvent(attacker.SnapshotLocation(), defender?.SnapshotLocation()));
        rules.Emit(new DamageStepStartedDomainEvent());

        if (defender is not null && defender.IsFaceDown)
        {
            rules.ChangePosition(defender, OcgConstants.PosFaceUpDefense);
        }

        int atkA = attacker.CurrentAttack;
        int defA = attacker.CurrentDefense;
        bool attackerDestroyed = false;
        bool defenderDestroyed = false;
        int damageToAttacker = 0;
        int damageToDefender = 0;

        if (defender is null)
        {
            damageToDefender = atkA;
        }
        else if ((defender.Position & OcgConstants.PosAttack) != 0)
        {
            int atkD = defender.CurrentAttack;
            if (atkA > atkD)
            {
                defenderDestroyed = true;
                damageToDefender = atkA - atkD;
            }
            else if (atkA < atkD)
            {
                attackerDestroyed = true;
                damageToAttacker = atkD - atkA;
            }
            else if (atkA > 0)
            {
                attackerDestroyed = true;
                defenderDestroyed = true;
            }
        }
        else
        {
            int defD = defender.CurrentDefense;
            if (atkA > defD)
            {
                defenderDestroyed = true;
            }
            else if (atkA < defD)
            {
                damageToAttacker = defD - atkA;
            }
        }

        rules.Emit(new BattleOccurredDomainEvent(
            attacker.SnapshotLocation(),
            atkA,
            defA,
            attackerDestroyed,
            defender?.SnapshotLocation(),
            defender?.CurrentAttack ?? 0,
            defender?.CurrentDefense ?? 0,
            defenderDestroyed));

        byte defendingPlayer = defender?.Controller ?? (byte)(1 - attacker.Controller);
        if (damageToDefender > 0)
        {
            rules.InflictDamage(defendingPlayer, damageToDefender, OcgConstants.ReasonBattle);
        }

        if (damageToAttacker > 0)
        {
            rules.InflictDamage(attacker.Controller, damageToAttacker, OcgConstants.ReasonBattle);
        }

        if (!rules.State.IsCompleted)
        {
            var battleDestroyed = new List<ManagedCardInstance>(2);
            if (attackerDestroyed) battleDestroyed.Add(attacker);
            if (defenderDestroyed && defender is not null) battleDestroyed.Add(defender);
            if (battleDestroyed.Count > 0)
            {
                rules.DestroyCards(battleDestroyed, OcgConstants.ReasonBattle);
            }

            rules.Emit(new DamageStepEndedDomainEvent());
        }
    }
}
