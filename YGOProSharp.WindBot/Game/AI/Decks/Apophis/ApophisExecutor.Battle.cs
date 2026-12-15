namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    public bool MonsterRepos()
    {
        int selfAttack = Card.Attack + 1;

        if (selfAttack <= 1)
            return !Card.IsDefense();

        int bestAttack = 0;
        foreach (ClientCard card in Bot.GetMonsters())
        {
            int attack = card.Attack;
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

    public bool MonstetReposForImportantMonsters()
    {
        if (!Card.IsFacedown())
        {
            return false;
        }
        return Card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz);
    }
}
