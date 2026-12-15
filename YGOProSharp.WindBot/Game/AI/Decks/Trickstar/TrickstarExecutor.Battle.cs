namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public bool IsAllEnemyBetter()
    {
        int bestPower = -1;
        for (int i = 0; i < 7; ++i)
        {
            ClientCard card = Bot.MonsterZone[i];
            if (card == null || card.Data == null) continue;
            int newPower = card.Attack;
            if (IsTrickstar(card) && Bot.HasInHand(CardId.White) && !white_eff_used) newPower += card.RealPower;
            if (newPower > bestPower)
                bestPower = newPower;
        }
        return Util.IsAllEnemyBetterThanValue(bestPower, true);
    }

    public bool MonsterRepos()
    {
        if (Card.IsCode(CardId.Eater)) return (!Card.HasPosition(CardPosition.Attack));

        if (IsTrickstar(Card) && !white_eff_used && Bot.HasInHand(CardId.White) && Card.IsAttack() && Duel.Phase == DuelPhase.Main1) return false;

        if (Card.IsFaceup() && Card.IsDefense() && Card.Attack == 0)
            return false;

        if (Card.IsCode(CardId.Pink))
        {
            if ((Bot.HasInSpellZone(CardId.Stage, true) && Enemy.LifePoints <= 1000) || (!Bot.HasInSpellZone(CardId.Stage, true) && Enemy.LifePoints <= 800))
            {
                return !Card.HasPosition(CardPosition.Attack);
            }
        }

        bool enemyBetter = IsAllEnemyBetter();

        if (Card.IsAttack() && enemyBetter)
            return true;
        if (Card.IsDefense() && !enemyBetter && Card.Attack >= Card.Defense)
            return true;
        return false;
    }

    public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
    {
        ClientCard lowestattack = null;
        for (int i = defenders.Count - 1; i >= 0; --i)
        {
            ClientCard defender = defenders[i];
            if (defender.HasPosition(CardPosition.Attack) && !defender.IsMonsterDangerous() && (lowestattack == null || defender.Attack < lowestattack.Attack)) lowestattack = defender;
        }
        if (lowestattack != null && attacker.GetAttackPower() - lowestattack.Attack >= Enemy.LifePoints) return AI.Attack(attacker, lowestattack);
        for (int i = 0; i < defenders.Count; ++i)
        {
            ClientCard defender = defenders[i];

            attacker.RealPower = attacker.GetAttackPower();
            defender.RealPower = defender.GetDefensePower();

            if (!defender.IsMonsterHasPreventActivationEffectInBattle() && !attacker.IsDisabled())
            {
                if ((attacker.IsCode(CardId.Eater) && !defender.HasType(CardType.Token)) || attacker.IsCode(CardId.Borrel)) return AI.Attack(attacker, defender);
                if ((attacker.IsCode(CardId.Ultimate, CardId.Cardian)) && attacker.RealPower > defender.RealPower) return AI.Attack(attacker, defender);
            }

            if (!OnPreBattleBetween(attacker, defender))
                continue;

            if (attacker.RealPower > defender.RealPower || (attacker.RealPower >= defender.RealPower && attacker.IsLastAttacker && defender.IsAttack()))
                return AI.Attack(attacker, defender);
        }

        if (attacker.CanDirectAttack)
            return AI.Attack(attacker, null);

        return null;
    }

    public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
    {
        for (int i = 0; i < attackers.Count; ++i)
        {
            ClientCard attacker = attackers[i];
            if (attacker.IsCode(CardId.Borrel, CardId.Eater)) return attacker;
        }
        return null;
    }

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (!defender.IsMonsterHasPreventActivationEffectInBattle())
        {
            if (IsTrickstar(attacker) && Bot.HasInHand(CardId.White) && !white_eff_used && !CheckWhetherNegated(CardId.White))
                attacker.RealPower += attacker.Attack;
        }
        return base.OnPreBattleBetween(attacker, defender);
    }
}
