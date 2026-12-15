namespace WindBot.Game.AI.Decks;

internal partial class BlueEyesExecutor
{
    private bool SageWithEyesOfBlueSummon()
    {
        return !Bot.HasInHand(new[]
            {
                CardId.WhiteStoneOfAncients,
                CardId.WhiteStoneOfLegend
            });
    }

    private bool SageWithEyesOfBlueEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            return false;
        }
        AI.SelectCard(
            CardId.WhiteStoneOfAncients,
            CardId.EffectVeiler,
            CardId.WhiteStoneOfLegend
            );
        return true;
    }

    private bool WhiteStoneSummonForSage()
    {
        return Bot.HasInHand(CardId.SageWithEyesOfBlue);
    }

    private bool SageWithEyesOfBlueEffectInHand()
    {
        if (Card.Location != CardLocation.Hand || HasBlueEyesOnField()) return false;
        if (!Bot.HasInMonstersZone(new[] { CardId.WhiteStoneOfLegend, CardId.WhiteStoneOfAncients })) return false;
        AI.SelectCard(CardId.WhiteStoneOfLegend, CardId.WhiteStoneOfAncients);
        AI.SelectNextCard(PreferredBlueEyes());
        return true;
    }

    private bool HasBlueEyesOnField() => Bot.HasInMonstersZone(new[]
    {
        CardId.AlternativeWhiteDragon, CardId.WhiteDragon, CardId.DragonSpiritOfWhite
    });

    private bool WhiteStoneOfAncientsEffect()
    {
        if (ActivateDescription != Util.GetStringId(CardId.WhiteStoneOfAncients, 0))
        {
            AI.SelectCard(PreferredBlueEyes());
            return true;
        }
        bool white = Bot.HasInHand(CardId.WhiteDragon);
        bool alternative = Bot.HasInHand(CardId.AlternativeWhiteDragon);
        if (Bot.HasInHand(CardId.TradeIn) && !white && !alternative)
            AI.SelectCard(CardId.WhiteDragon);
        else if (AlternativeWhiteDragonSummoned) return false;
        else if (white && !alternative && Bot.HasInGraveyard(CardId.AlternativeWhiteDragon))
            AI.SelectCard(CardId.AlternativeWhiteDragon);
        else if (alternative && !white && Bot.HasInGraveyard(CardId.WhiteDragon))
            AI.SelectCard(CardId.WhiteDragon);
        else return false;
        return true;
    }

    private bool WhiteStoneSummon()
    {
        return Bot.HasInMonstersZone(new[]
            {
                CardId.SageWithEyesOfBlue,
                CardId.WhiteStoneOfAncients,
                CardId.WhiteStoneOfLegend,
                CardId.AlternativeWhiteDragon,
                CardId.WhiteDragon,
                CardId.DragonSpiritOfWhite
            });
    }

    private bool HasTwoInHand(int id) => Bot.Hand.Count(card => card != null && card.IsCode(id)) >= 2;

    private bool HaveEnoughWhiteDragonInHand()
    {
        return HasTwoInHand(CardId.WhiteDragon) || (
            Bot.HasInGraveyard(CardId.WhiteDragon)
            && Bot.HasInGraveyard(CardId.WhiteStoneOfAncients)
            );
    }
}
