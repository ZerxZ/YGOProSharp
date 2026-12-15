namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    /// <summary>
    /// Activate when we have no field.
    /// </summary>
    protected bool DefaultField()
    {
        return Bot.SpellZone[5] == null;
    }

    /// <summary>
    /// Draw when we have lower LP, or destroy it. Can be overrided.
    /// </summary>
    protected bool DefaultChickenGame()
    {
        if (Executors.Count(exec => exec.Type == Type && Card.IsOriginalCode(exec.CardId)) > 1)
            return false;
        if (Card.IsFacedown())
            return true;
        if (Bot.LifePoints <= 1000)
            return false;
        if (Bot.LifePoints <= Enemy.LifePoints && ActivateDescription == Util.GetStringId(_CardId.ChickenGame, 0))
            return true;
        if (Bot.LifePoints > Enemy.LifePoints && ActivateDescription == Util.GetStringId(_CardId.ChickenGame, 1))
            return true;
        return false;
    }

    /// <summary>
    /// Always activate
    /// </summary>
    protected bool DefaultVaylantzWorld_ShinraBansho()
    {
        if (DefaultSpellWillBeNegated()) {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Select enemy's best monster
    /// </summary>
    protected bool DefaultVaylantzWorld_KonigWissen()
    {
        if (DefaultSpellWillBeNegated()) {
            return false;
        }

        List<ClientCard> monsters = Enemy.GetMonsters();
        if (monsters.Count == 0) {
            return false;
        }

        List<ClientCard> targetList = new List<ClientCard>();
        List<ClientCard> floodgateCards = monsters
            .Where(card => card?.Data != null && card.IsFloodgate() && card.IsFaceup() && !card.IsShouldNotBeTarget())
            .OrderByDescending(card => card.Attack).ToList();
        List<ClientCard> dangerousCards = monsters
            .Where(card => card?.Data != null && card.IsMonsterDangerous() && card.IsFaceup() && !card.IsShouldNotBeTarget())
            .OrderByDescending(card => card.Attack).ToList();
        List<ClientCard> attackOrderedCards = monsters
            .Where(card => card?.Data != null && card.HasType(CardType.Monster) && card.IsFaceup() && !card.IsShouldNotBeTarget())
            .OrderByDescending(card => card.Attack).ToList();

        targetList.AddRange(floodgateCards);
        targetList.AddRange(dangerousCards);
        targetList.AddRange(attackOrderedCards);

        if (targetList?.Count > 0)
        {
            AI.SelectCard(targetList);
            return true;
        }

        return false;
    }
}
