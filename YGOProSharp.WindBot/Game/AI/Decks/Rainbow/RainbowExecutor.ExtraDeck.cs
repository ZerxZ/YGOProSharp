namespace WindBot.Game.AI.Decks;

internal partial class RainbowExecutor
{
    private bool GagagaCowboySummon()
    {
        if (Enemy.LifePoints <= 800)
        {
            AI.SelectPosition(CardPosition.FaceUpDefence);
            return true;
        }
        return false;
    }

    private bool IgnisterProminenceTheBlastingDracoslayerSummon()
    {
        return Util.GetProblematicEnemyCard() != null;
    }

    private bool IgnisterProminenceTheBlastingDracoslayerEffect()
    {
        if (ActivateDescription == Util.GetStringId(CardId.IgnisterProminenceTheBlastingDracoslayer, 1))
            return true;
        var toDeck = Util.GetProblematicEnemyCard();
        var enemies = Enemy.GetMonsters().Concat(Enemy.GetSpells()).ToList();
        var destroy = enemies.FirstOrDefault(card => card.HasType(CardType.Pendulum) && card != toDeck);
        if (toDeck == null && destroy != null)
            toDeck = enemies.FirstOrDefault(card => card != destroy);
        if (toDeck == null) return false;

        // 没有对方灵摆卡可破坏时，首个询问交由候选列表补足。
        AI.SelectCard(destroy);
        AI.SelectNextCard(toDeck);
        return true;
    }

    private bool Number37HopeWovenDragonSpiderSharkSummon()
    {
        return Util.IsAllEnemyBetterThanValue(1700, false) && !Util.IsOneEnemyBetterThanValue(3600, true);
    }

    private bool LightningChidoriSummon() =>
        Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(card => card.IsFacedown())
        || Util.GetProblematicEnemyCard() != null;

    private bool LightningChidoriEffect()
    {
        if (ActivateDescription ==
            Util.GetStringId(CardId.LightningChidori, 1))
            AI.SelectCard(0);
        return true;
    }

    private bool EvolzarLaggiaSummon()
    {
        return (Util.IsAllEnemyBetterThanValue(2000, false) && !Util.IsOneEnemyBetterThanValue(2400, true)) || Util.IsTurn1OrMain2();
    }

    private bool EvilswarmNightmareSummon()
    {
        if (Util.IsTurn1OrMain2())
        {
            AI.SelectPosition(CardPosition.FaceUpDefence);
            return true;
        }
        return false;
    }

    private bool TraptrixRafflesiaSummon()
    {
        if (Util.IsTurn1OrMain2() && Bot.HasInDeck(CardId.BottomlessTrapHole, CardId.TraptrixTrapHoleNightmare))
        {
            AI.SelectPosition(CardPosition.FaceUpDefence);
            return true;
        }
        return false;
    }

    private bool Number59CrookedCookSummon()
    {
        return ((Bot.GetMonsterCount() + Bot.GetSpellCount() - 2) <= 1) &&
            ((Util.IsOneEnemyBetter() && !Util.IsOneEnemyBetterThanValue(2300, true)) || Util.IsTurn1OrMain2());
    }

    private bool Number59CrookedCookEffect() =>
        Duel.Player == 0 ? Util.IsChainTarget(Card) : Bot.GetFieldCount() <= 2;

    private bool EvolzarLaggiaEffect()
    {
        return DefaultTrap();
    }

    private bool StarliegePaladynamoSummon() => Util.GetOneEnemyBetterThanValue(2000, true) != null;

    private bool StarliegePaladynamoEffect()
    {
        ClientCard result = Util.GetOneEnemyBetterThanValue(2000, true);
        if (result != null)
        {
            AI.SelectCard(0);
            AI.SelectNextCard(result);
            return true;
        }
        return false;
    }
}
