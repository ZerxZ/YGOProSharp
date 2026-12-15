namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
    {
        ClientCard blackLusterSoldier = attackers.FirstOrDefault(c =>
            c != null && c.IsCode(CardId.BlackLusterSoldierSoldierOfLightAndDarkness));
        if (blackLusterSoldier != null)
            return blackLusterSoldier;

        return base.OnSelectAttacker(attackers, defenders);
    }

    public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
    {
        // GameAI normally attacks with the lowest-power monster first when
        // the opponent has no monsters. Keep the Light and Darkness Soldier
        // as the first attacker for direct attacks as well.
        if (defenders.Count == 0)
        {
            ClientCard blackLusterSoldier = attackers.FirstOrDefault(c =>
                c != null && c.IsCode(CardId.BlackLusterSoldierSoldierOfLightAndDarkness));
            if (blackLusterSoldier != null && blackLusterSoldier.CanDirectAttack)
                return AI.Attack(blackLusterSoldier, null);
        }

        return base.OnBattle(attackers, defenders);
    }

    public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker,
        IList<ClientCard> defenders)
    {
        if (attacker != null &&
            attacker.IsCode(CardId.BlackLusterSoldierSoldierOfLightAndDarkness))
        {
            foreach (ClientCard defender in defenders)
            {
                attacker.RealPower = attacker.GetAttackPower();
                defender.RealPower = defender.GetDefensePower();
                if (!OnPreBattleBetween(attacker, defender))
                    continue;

                // The Soldier is allowed to attack an attack-position
                // monster with equal ATK. Strictly stronger attacks keep
                // the normal behaviour for face-down/defence-position cards.
                if (attacker.RealPower > defender.RealPower ||
                    attacker.RealPower == defender.RealPower && defender.IsAttack())
                {
                    return AI.Attack(attacker, defender);
                }
            }

            if (attacker.CanDirectAttack)
                return AI.Attack(attacker, null);
            return null;
        }

        return base.OnSelectAttackTarget(attacker, defenders);
    }
}
