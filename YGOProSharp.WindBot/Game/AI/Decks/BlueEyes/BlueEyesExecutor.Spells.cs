namespace WindBot.Game.AI.Decks;

internal partial class BlueEyesExecutor
{
    private bool DragonShrineEffect()
    {
        AI.SelectCard(
            CardId.DragonSpiritOfWhite,
            CardId.WhiteDragon,
            CardId.WhiteStoneOfAncients,
            CardId.WhiteStoneOfLegend
            );
        if (!Bot.HasInHand(CardId.WhiteDragon))
        {
            AI.SelectNextCard(CardId.WhiteStoneOfLegend);
        }
        else
        {
            AI.SelectNextCard(
                CardId.WhiteStoneOfAncients,
                CardId.DragonSpiritOfWhite,
                CardId.WhiteStoneOfLegend
                );
        }
        return true;
    }

    private bool MelodyOfAwakeningDragonEffect()
    {
        AI.SelectCard(
            CardId.WhiteStoneOfAncients,
            CardId.DragonSpiritOfWhite,
            CardId.WhiteStoneOfLegend,
            CardId.GalaxyCyclone,
            CardId.EffectVeiler,
            CardId.TradeIn,
            CardId.SageWithEyesOfBlue
            );
        return true;
    }

    private bool CardsOfConsonanceEffect()
    {
        bool needWhiteDragon = !Bot.HasInHand(CardId.WhiteDragon) || Bot.HasInHand(CardId.TradeIn);
        AI.SelectCard(needWhiteDragon ? CardId.WhiteStoneOfLegend : CardId.WhiteStoneOfAncients);
        return true;
    }

    private bool TradeInEffect()
    {
        if (Bot.HasInHand(CardId.DragonSpiritOfWhite))
            AI.SelectCard(CardId.DragonSpiritOfWhite);
        else if (HasTwoInHand(CardId.WhiteDragon))
            AI.SelectCard(CardId.WhiteDragon);
        else if (HasTwoInHand(CardId.AlternativeWhiteDragon))
            AI.SelectCard(CardId.AlternativeWhiteDragon);
        else if (!Bot.HasInHand(CardId.WhiteDragon) || !Bot.HasInHand(CardId.AlternativeWhiteDragon))
            AI.SelectCard(CardId.WhiteDragon, CardId.AlternativeWhiteDragon);
        else
            return false;
        return true;
    }
}
