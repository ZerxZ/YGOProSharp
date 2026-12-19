namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
    {
        if (attackers.Count() == 1 && defenders.Count() == 1)
        {
            if (defenders[0].IsCode(CardId.KnightmareCorruptorIblee) && !confirmLink2) return new BattlePhaseAction(BattlePhaseAction.BattleAction.ToMainPhaseTwo);
        }
        if (attackers.Count() > 0 && defenders.Count() > 0)
        {
            List<ClientCard> sortedAttacker = attackers.OrderBy(card => card.GetAttackPower()).ToList();
            for (int k = 0; k < sortedAttacker.Count; ++k)
            {
                ClientCard attacker = sortedAttacker[k];
                attacker.IsLastAttacker = k == sortedAttacker.Count - 1;
                BattlePhaseAction result = OnSelectAttackTarget(attacker, defenders);
                if (result != null)
                    return result;
            }
        }

        return base.OnBattle(attackers, defenders);
    }

    public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
    {
        foreach (ClientCard defender in defenders)
        {
            attacker.RealPower = attacker.GetAttackPower();
            defender.RealPower = defender.GetDefensePower();
            if (!OnPreBattleBetween(attacker, defender))
                continue;

            if (attacker.RealPower > defender.RealPower)
                return AI.Attack(attacker, defender);

            if (attacker.RealPower == defender.RealPower && defender.IsAttack() && Bot.GetMonsterCount() >= Enemy.GetMonsterCount())
                return AI.Attack(attacker, defender);
        }

        if (attacker.CanDirectAttack)
            return AI.Attack(attacker, null);

        return null;
    }

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (!defender.IsMonsterHasPreventActivationEffectInBattle())
        {
            if (!activatedCardIdList.Contains(CardId.DogmatikaFleurdelis + 1) && Bot.HasInMonstersZone(CardId.DogmatikaFleurdelis, true, false, true)
                && attacker.HasSetcode(SetcodeDogmatika))
            {
                attacker.RealPower += 500;
            }
        }
        return base.OnPreBattleBetween(attacker, defender);
    }

    public bool MonsterRepos()
    {
        int selfAttack = Card.Attack + 1;
        int extraAttackForDogmatika = 0;
        if (!activatedCardIdList.Contains(CardId.DogmatikaFleurdelis + 1) && Bot.HasInMonstersZone(CardId.DogmatikaFleurdelis, true, false, true)) extraAttackForDogmatika += 500;
        if (Card.HasSetcode(SetcodeDogmatika))
        {
            selfAttack += extraAttackForDogmatika;
        }

        if (Card.IsFaceup() && Card.IsDefense() && selfAttack <= 1)
            return false;

        int bestAttack = 0;
        foreach (ClientCard card in Bot.GetMonsters())
        {
            int attack = card.Attack;
            if (card.HasSetcode(SetcodeDogmatika))
            {
                attack += extraAttackForDogmatika;
            }
            if (attack >= bestAttack)
            {
                bestAttack = attack;
            }
        }

        bool enemyBetter = Util.IsAllEnemyBetterThanValue(bestAttack, true);

        if (Card.IsAttack() && enemyBetter)
            return true;
        if (Card.IsDefense() && !enemyBetter)
            return true;
        return false;
    }
}
