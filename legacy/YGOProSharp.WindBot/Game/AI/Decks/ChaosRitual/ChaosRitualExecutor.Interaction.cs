namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private bool MaxxCActivate()
    {
        return !ShouldWaitForGallantThief() && DefaultMaxxC();
    }

    private bool PuruliaActivate()
    {
        return !ShouldWaitForGallantThief() && DefaultMaxxC();
    }

    private bool AshBlossomActivate()
    {
        return !ShouldWaitForGallantThief() && DefaultAshBlossomAndJoyousSpring();
    }

    private bool TheFallenTheVirtuousActivate()
    {
        if (ShouldWaitForGallantThief() || DefaultCheckWhetherCardIsNegated(Card) ||
            !HasFallenExtraDeckCost())
            return false;

        return HasFreshOpponentTarget(GetOrderedFallenTargets(
            Enemy.GetMonsters().Concat(Enemy.GetSpells())));
    }

    private bool SpatialTrunadeActivate()
    {
        if (ShouldWaitForGallantThief() || DefaultCheckWhetherCardIsNegated(Card))
            return false;

        return CanUseSpatialTrunadeOnEnemyField();
    }

    private bool DrollLockBirdActivate()
    {
        if (ShouldWaitForGallantThief() || DefaultCheckWhetherCardIsNegated(Card) ||
            Duel.Player != 1 || Duel.LastChainPlayer != 1)
            return false;

        return true;
    }

    private bool ChaosSpellSet()
    {
        if (!(Card.IsTrap() || Card.HasType(CardType.QuickPlay) ||
            DefaultSpellMustSetFirst()))
            return false;

        int reservedZones = 1;
        bool albionMaySetFallen = Bot.HasInGraveyard(
            CardId.AlbionTheBrandedDragon) &&
            Bot.HasInDeck(CardId.TheFallenTheVirtuous);
        bool handEngineMaySetSupport =
            Bot.HasInHand(CardId.Griffoh) && CanSetGriffohSupportCard() ||
            Bot.HasInHand(CardId.BlackChaos) &&
                CanSearchBlackChaosSupportCard();
        if (albionMaySetFallen || handEngineMaySetSupport)
            reservedZones = 2;

        return Bot.GetSpellCountWithoutField() < 5 - reservedZones;
    }
}
