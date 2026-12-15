namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    /// <summary>
    /// Summon when we don't have monster attack higher than enemy's.
    /// </summary>
    protected bool DefaultNumberS39UtopiaTheLightningSummon()
    {
        int bestBotAttack = Util.GetBestAttack(Bot);
        return Util.IsOneEnemyBetterThanValue(bestBotAttack, false);
    }

    /// <summary>
    /// Activate if the card is attack pos, and its attack is below 5000, when the enemy monster is attack pos or not useless faceup defense pos
    /// </summary>
    protected bool DefaultNumberS39UtopiaTheLightningEffect()
    {
        return Card.IsAttack() && Card.Attack < 5000 && (Enemy.BattlingMonster.IsAttack() || Enemy.BattlingMonster.IsFacedown() || Enemy.BattlingMonster.GetDefensePower() >= Card.Attack);
    }

    /// <summary>
    /// Summon when it can and should use effect.
    /// </summary>
    protected bool DefaultEvilswarmExcitonKnightSummon()
    {
        int selfCount = Bot.GetMonsterCount() + Bot.GetSpellCount() + Bot.GetHandCount();
        int oppoCount = Enemy.GetMonsterCount() + Enemy.GetSpellCount() + Enemy.GetHandCount();
        return (selfCount - 1 < oppoCount) && DefaultEvilswarmExcitonKnightEffect();
    }

    /// <summary>
    /// Activate when we have less cards than enemy's, or the atk sum of we is lower than enemy's.
    /// </summary>
    protected bool DefaultEvilswarmExcitonKnightEffect()
    {
        int selfCount = Bot.GetMonsterCount() + Bot.GetSpellCount();
        int oppoCount = Enemy.GetMonsterCount() + Enemy.GetSpellCount();

        if (selfCount < oppoCount)
            return true;

        int selfAttack = Bot.GetMonsters().Sum(monster => (int?)monster.GetDefensePower()) ?? 0;
        int oppoAttack = Enemy.GetMonsters().Sum(monster => (int?)monster.GetDefensePower()) ?? 0;

        return selfAttack < oppoAttack;
    }

    /// <summary>
    /// Summon in main2, or when the attack of we is lower than enemy's, but not when enemy have monster higher than 2500.
    /// </summary>
    protected bool DefaultStardustDragonSummon()
    {
        int selfBestAttack = Util.GetBestAttack(Bot);
        int oppoBestAttack = Util.GetBestPower(Enemy);
        return (selfBestAttack <= oppoBestAttack && oppoBestAttack <= 2500) || Util.IsTurn1OrMain2();
    }

    /// <summary>
    /// Negate enemy's destroy effect, and revive from grave.
    /// </summary>
    protected bool DefaultStardustDragonEffect()
    {
        return (Card.Location == CardLocation.Grave) || Duel.LastChainPlayer == 1;
    }

    /// <summary>
    /// Summon when enemy have card which we must solve.
    /// </summary>
    protected bool DefaultCastelTheSkyblasterMusketeerSummon()
    {
        return Util.GetProblematicEnemyCard() != null;
    }

    /// <summary>
    /// Bounce the problematic enemy card. Ignore the 1st effect.
    /// </summary>
    protected bool DefaultCastelTheSkyblasterMusketeerEffect()
    {
        if (ActivateDescription == Util.GetStringId(_CardId.CastelTheSkyblasterMusketeer, 0))
            return false;
        ClientCard target = Util.GetProblematicEnemyCard();
        if (target != null)
        {
            AI.SelectCard(0);
            AI.SelectNextCard(target);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Summon when it should use effect, or when the attack of we is lower than enemy's, but not when enemy have monster higher than 3000.
    /// </summary>
    protected bool DefaultScarlightRedDragonArchfiendSummon()
    {
        int selfBestAttack = Util.GetBestAttack(Bot);
        int oppoBestAttack = Util.GetBestPower(Enemy);
        return (selfBestAttack <= oppoBestAttack && oppoBestAttack <= 3000) || DefaultScarlightRedDragonArchfiendEffect();
    }

    protected bool DefaultTimelordSummon()
    {
        return Bot.GetMonsterCount() == 0;
    }

    /// <summary>
    /// Activate when we have less monsters than enemy, or when enemy have more than 3 monsters.
    /// </summary>
    protected bool DefaultScarlightRedDragonArchfiendEffect()
    {
        int selfCount = Bot.GetMonsters().Count(monster => !monster.Equals(Card) && monster.IsSpecialSummoned && monster.HasType(CardType.Effect) && monster.Attack <= Card.Attack);
        int oppoCount = Enemy.GetMonsters().Count(monster => monster.IsSpecialSummoned && monster.HasType(CardType.Effect) && monster.Attack <= Card.Attack);
        return selfCount <= oppoCount && oppoCount > 0 || oppoCount >= 3;
    }

    /// <summary>
    /// Clever enough.
    /// </summary>
    protected bool DefaultHonestEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            return Bot.BattlingMonster.IsAttack() &&
                ((Bot.BattlingMonster.Attack < Enemy.BattlingMonster.Attack) || Bot.BattlingMonster.Attack >= Enemy.LifePoints
                || ((Bot.BattlingMonster.Attack < Enemy.BattlingMonster.Defense) && (Bot.BattlingMonster.Attack + Enemy.BattlingMonster.Attack > Enemy.BattlingMonster.Defense)));
        }

        return Util.IsTurn1OrMain2();
    }
}
