namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
    {
        List<ClientCard> Meluseek_list = [];
        for (int i = 0; i < attackers.Count; ++i)
        {
            ClientCard attacker = attackers[i];
            if (attacker.IsCode(CardId.Meluseek) && !attacker.IsDisabled())
            {
                if (Enemy.GetMonsterCount() > 0) return attacker;
                // Meluseek attack first even in direct attack
                else Meluseek_list.Add(attacker);
            }
            if (attacker.IsCode(CardId.Borrelsword) && !attacker.IsDisabled()) return attacker;
        }
        if (Meluseek_list.Count > 0)
        {
            foreach (ClientCard card in Meluseek_list)
            {
                attackers.Remove(card);
                attackers.Add(card);
            }
        }
        return null;
    }

    public bool MonsterRepos()
    {
        if (Card.Attack == 0) return (Card.IsAttack());

        if (Card.IsCode(CardId.Meluseek) || Bot.HasInMonstersZone(CardId.Meluseek))
        {
            return Card.HasPosition(CardPosition.Defence);
        }

        if (isAltergeist(Card) && Bot.HasInHandOrInSpellZone(CardId.Protocol) && Card.IsFacedown())
            return true;

        bool enemyBetter = Util.IsAllEnemyBetter(true);
        if (Card.IsAttack() && enemyBetter)
            return true;
        if (Card.IsDefense() && !enemyBetter)
            return true;
        return false;
    }

    public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
    {
        if (EvenlyMatched_ready() && attacker.IsCode(CardId.Iblee))
        {
            ClientCard target = GetEvenlyMatchedCrashTarget(attacker);
            if (target != null)
                return AI.Attack(attacker, target);
        }
        for (int i = 0; i < defenders.Count; ++i)
        {
            ClientCard defender = defenders[i];
            attacker.RealPower = attacker.GetAttackPower();
            defender.RealPower = defender.GetDefensePower();
            if (attacker.IsCode(CardId.Borrelsword) && !attacker.IsDisabled())
                return AI.Attack(attacker, defender);
            if (!OnPreBattleBetween(attacker, defender))
                continue;
            if (attacker.RealPower == defender.RealPower && Bot.GetMonsterCount() < Enemy.GetMonsterCount())
                continue;
            if (attacker.RealPower > defender.RealPower || (attacker.RealPower >= defender.RealPower && attacker.IsLastAttacker && defender.IsAttack()))
                return AI.Attack(attacker, defender);
        }

        if (attacker.CanDirectAttack && (Enemy.GetMonsterCount() == 0 || !attacker.IsDisabled()))
            return AI.Attack(attacker, null);

        return null;
    }
}
