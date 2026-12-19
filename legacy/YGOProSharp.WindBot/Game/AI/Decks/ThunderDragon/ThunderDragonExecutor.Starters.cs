namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private bool BatterymanSolarSummon()
    {
        if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Deck) || HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Deck)
                 || HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Deck) || HasInZoneNoActivate(CardId.BlackDragonCollapserpent, CardLocation.Hand)
                 || HasInZoneNoActivate(CardId.WhiteDragonWyverburster, CardLocation.Hand) || HasInZoneNoActivate(CardId.BystialDruiswurm, CardLocation.Hand)
                 || HasInZoneNoActivate(CardId.BystialMagnamhut, CardLocation.Hand) || Bot.HasInHand(CardId.TheChaosCreator))
        {
            isSummoned = true;
            return true;
        }
        return false;
    }

    private bool AloofLupineEffect()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (Bot.Hand.Count(card => card != null && card.HasRace(CardRace.Thunder)) <= 0) return false;
            bool _ThunderDragonroar = false, _ThunderDragondark = false, _ThunderDragonmatrix = false;
            if (Bot.Hand.Count(card => card != null && card.HasRace(CardRace.Thunder) && !(card.IsCode(CardId.ThunderDragonhawk) && activate_ThunderDragonhawk)) <= 0
                && GetRemainingThunderCount(true) <= 0) return false;
            if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Hand) && Bot.GetMonstersInMainZone().Count() < 5
                && GetRemainingThunderCount() > 0)
            {
                AI.SelectCard(CardId.ThunderDragonroar);
                _ThunderDragonroar = true;
            }
            else if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Hand) && GetRemainingThunderCount() > 0)
            {
                AI.SelectCard(CardId.ThunderDragondark);
                _ThunderDragondark = true;
            }
            else if (HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Hand) && GetRemainingThunderCount() > 0)
            {
                AI.SelectCard(CardId.ThunderDragonmatrix);
                _ThunderDragonmatrix = true;
            }
            else if (Bot.Hand.GetCardCount(CardId.NormalThunderDragon) > 1)
                AI.SelectCard(CardId.NormalThunderDragon);
            else
            {
                IList<ClientCard> cards = Bot.Hand.Where(card => card != null && card.HasRace(CardRace.Thunder)).ToList();
                if (cards.Count() > 0) AI.SelectCard(cards);
                else AI.SelectCard(CardId.ThunderDragonlord, CardId.BatterymanSolar, CardId.TheChaosCreator, CardId.NormalThunderDragon);
            }
            if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Deck) && !_ThunderDragonroar
                && Bot.GetMonstersInMainZone().Count < 5 && !Bot.HasInMonstersZone(CardId.ThunderDragonroar, false, false, true))
                AI.SelectNextCard(CardId.ThunderDragonroar);
            else if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Deck) && !_ThunderDragondark
                && !Bot.HasInMonstersZone(CardId.ThunderDragondark, false, false, true))
                AI.SelectNextCard(CardId.ThunderDragondark);
            else if (HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Deck) && !_ThunderDragonmatrix
                  && !Bot.HasInMonstersZone(CardId.ThunderDragonmatrix, false, false, true))
                AI.SelectNextCard(CardId.ThunderDragonmatrix);
            else if (Bot.HasInGraveyard(CardId.TheChaosCreator) && !activate_ChaosSpace_grave && Bot.HasInDeck(CardId.ThunderDragonlord))
                AI.SelectNextCard(CardId.ThunderDragonlord);
            else
                AI.SelectNextCard(CardId.NormalThunderDragon);
            return true;
        }
        else
        {
            int[] ids = new int[]
            {
                CardId.ThunderDragonhawk,CardId.ThunderDragonColossus,
                CardId.BystialMagnamhut,CardId.BystialDruiswurm,
                CardId.BlackDragonCollapserpent,CardId.WhiteDragonWyverburster,
                CardId.TheChaosCreator,CardId.TheBystialLubellion
            };
            AI.SelectCard(ids);
            return true;
        }

    }

    private bool AloofLupineSummon()
    {
        if (Bot.Hand.Count <= 1 || !Bot.Hand.Any(card => card != null && card.HasRace(CardRace.Thunder) && card != Card)) return false;
        if (CheckThunderRemove())
        {
            isSummoned = true;
            return true;
        }
        return false;
    }

    private bool BatterymanSolarEffect()
    {
        if (HasInZoneNoActivate(CardId.BystialDruiswurm, CardLocation.Hand)
             || HasInZoneNoActivate(CardId.BystialMagnamhut, CardLocation.Hand))
        {
            if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Deck))
                AI.SelectCard(CardId.ThunderDragonroar);
            else if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Deck)
                && !Bot.HasInMonstersZone(CardId.ThunderDragondark, false, false, true))
                AI.SelectCard(CardId.ThunderDragondark);
            else if ((HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Deck)))
                AI.SelectCard(CardId.ThunderDragonmatrix);
            else if (Bot.HasInDeck(CardId.NormalThunderDragon))
                AI.SelectCard(CardId.NormalThunderDragon);
            else if (Bot.HasInDeck(CardId.TheChaosCreator))
                AI.SelectCard(CardId.TheChaosCreator);
            else AI.SelectCard(CardId.ThunderDragonmatrix);
        }
        else if (HasInZoneNoActivate(CardId.WhiteDragonWyverburster, CardLocation.Hand))
        {
            if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Deck))
                AI.SelectCard(CardId.ThunderDragonroar);
            else if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Deck))
                AI.SelectCard(CardId.ThunderDragondark);
            else if (Bot.HasInDeck(CardId.TheChaosCreator))
                AI.SelectCard(CardId.TheChaosCreator);
            else AI.SelectCard(CardId.ThunderDragonmatrix);

        }
        else if (Bot.HasInHand(CardId.ChaosSpace) && !activate_ChaosSpace_hand)
        {
            if ((Bot.Hand.Count(card => card != null && card.HasAttribute(CardAttribute.Dark)) > 0
                || Bot.Hand.Count(card => card != null && card.HasAttribute(CardAttribute.Light)) > 0)
                && HasInZoneNoActivate(CardId.WhiteDragonWyverburster, CardLocation.Deck)
                && HasInZoneNoActivate(CardId.BlackDragonCollapserpent, CardLocation.Deck))
            {
                if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Deck))
                    AI.SelectCard(CardId.ThunderDragonroar);
                else if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Deck))
                    AI.SelectCard(CardId.ThunderDragondark);
                else
                    AI.SelectCard(CardId.ThunderDragonmatrix, CardId.ThunderDragonhawk, CardId.NormalThunderDragon);
            }
        }
        else if (HasInZoneNoActivate(CardId.BlackDragonCollapserpent, CardLocation.Hand))
            AI.SelectCard(CardId.ThunderDragonmatrix, CardId.ThunderDragonhawk);
        else
        {
            if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Deck))
                AI.SelectCard(CardId.ThunderDragonroar);
            else if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Deck))
                AI.SelectCard(CardId.ThunderDragondark);
            else AI.SelectCard(CardId.ThunderDragonmatrix, CardId.ThunderDragonhawk);
        }
        return true;
    }
}
