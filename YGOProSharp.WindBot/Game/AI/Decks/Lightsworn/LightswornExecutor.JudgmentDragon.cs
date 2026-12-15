namespace WindBot.Game.AI.Decks;

public partial class LightswornExecutor
{
    private bool JudgmentDragonSummon()
    {
        int possibleDamage = 3000 + Bot.GetMonsters()
            .Where(card => card.IsFaceup() && card.IsAttack())
            .Sum(card => card.Attack);
        int endPhaseMills = 4 + Bot.GetMonsters().Sum(card =>
            card.IsCode(CardId.JudgmentDragon) ? 4 :
            card.IsCode(CardId.Lumina, CardId.Lyla, CardId.Michael) ? 3 :
            card.IsCode(CardId.Raiden, CardId.Minerva) ? 2 : 0);
        return Bot.Deck.Count > endPhaseMills || possibleDamage >= Enemy.LifePoints;
    }

    private bool JudgmentDragonEffect()
    {
        if (ActivateDescription == Util.GetStringId(CardId.JudgmentDragon, 2))
            return true;
        if (ActivateDescription != Util.GetStringId(CardId.JudgmentDragon, 1))
            return false;
        if (Bot.LifePoints <= 1000 || DefaultCheckWhetherCardIsNegated(Card))
            return false;

        int enemyCards = Enemy.GetFieldCount();
        if (enemyCards == 0)
            return false;

        int ownCards = Bot.GetFieldCount() - 1;
        ClientCard problem = Util.GetProblematicEnemyCard(3000);
        bool canAttackForGame = Enemy.GetMonsterCount() > 0 &&
            Enemy.LifePoints <= Card.Attack;
        return problem != null ||
            canAttackForGame ||
            enemyCards >= 2 && enemyCards > ownCards;
    }
}
