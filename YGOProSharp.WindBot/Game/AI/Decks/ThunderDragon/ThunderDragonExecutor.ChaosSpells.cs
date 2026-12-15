namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private bool AllureofDarknessEffect_2()
    {
        return !Bot.HasInHand(CardId.G) && Bot.Hand.Count <= 3 && Bot.Deck.Count > 2;
    }

    private bool GoldSarcophagusEffect()
    {
        if (GetRemainingThunderCount() <= 0) return false;
        if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Deck) && Bot.GetMonstersInMainZone().Count < 5)
            AI.SelectCard(CardId.ThunderDragonroar);
        else if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Deck))
            AI.SelectCard(CardId.ThunderDragondark);
        else if (HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Deck))
            AI.SelectCard(CardId.ThunderDragonmatrix);
        else AI.SelectCard(CardId.ThunderDragonmatrix);
        if (Card.Location == CardLocation.Hand)
        {
            AI.SelectPlace(SelectSTPlace(Card, true));
        }
        return true;
    }

    private bool ChaosSpaceEffect_2()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if ((Bot.HasInDeck(CardId.ThunderDragonFusion) || Bot.HasInHandOrInSpellZone(CardId.ThunderDragonFusion))
               && !Bot.HasInExtra(CardId.ThunderDragonTitan))
                AI.SelectCard(CardId.ThunderDragonTitan, CardId.ThunderDragonColossus, CardId.BlackDragonCollapserpent, CardId.WhiteDragonWyverburster, CardId.TheBystialLubellion);
            else
                AI.SelectCard(CardId.ThunderDragonColossus, CardId.WhiteDragonWyverburster, CardId.BlackDragonCollapserpent, CardId.TheBystialLubellion);
            activate_ChaosSpace_grave = true;
            return true;
        }
        return false;
    }

    private bool ChaosSpaceEffect()
    {
        if (Card.Location != CardLocation.Grave)
        {
            if (Bot.Hand.GetCardCount(CardId.ThunderDragonmatrix) > 1 && !activate_ThunderDragonmatrix
                && !CheckHandThunder() && Bot.Hand.Any(card => card != null &&
                (card.HasAttribute(CardAttribute.Dark) || card.HasAttribute(CardAttribute.Light))
                && !card.IsCode(CardId.ThunderDragonroar) && !card.IsCode(CardId.ThunderDragondark) && !card.IsCode(CardId.ThunderDragonhawk)
                && !card.IsCode(CardId.NormalThunderDragon))) return false;
            ResetFlag();
            pendingSelections.Add(Select.ChaosSpaceCost);
            activate_ChaosSpace_hand = true;
            if (Card.Location == CardLocation.Hand)
            {
                AI.SelectPlace(SelectSTPlace(Card, true));
            }
            return true;
        }
        return false;
    }

    private bool AllureofDarknessEffect()
    {
        if (Bot.Deck.Count <= 2) return false;
        if (Bot.Hand.Count(card => card != null && card.HasAttribute(CardAttribute.Dark)) <= 0) return false;
        if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Hand) && Bot.GetMonstersInMainZone().Count < 5)
            AI.SelectCard(CardId.ThunderDragonroar);
        else if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Hand))
            AI.SelectCard(CardId.ThunderDragondark);
        else
        {
            List<int> cardsid = new List<int>();
            IList<int> cardsid_1 = GetZoneRepeatCardsId((int)CardAttribute.Dark, Bot.Hand).ToList();
            IList<int> cardsid_2 = new List<int>();
            if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Deck) && Bot.GetMonstersInMainZone().Count < 5) cardsid.Add(CardId.ThunderDragonroar);
            if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Deck)) cardsid.Add(CardId.ThunderDragondark);
            if (HasInZoneNoActivate(CardId.TheBystialLubellion, CardLocation.Hand)) { cardsid_2.Add(CardId.BystialDruiswurm); cardsid_2.Add(CardId.BystialMagnamhut); }
            if (!Bot.HasInExtra(CardId.Linkuriboh) || isSummoned) cardsid_2.Add(CardId.DragonBusterDestructionSword);
            if (!HasInZoneNoActivate(CardId.BlackDragonCollapserpent, CardLocation.Hand)) cardsid_2.Add(CardId.BlackDragonCollapserpent);
            if (isSummoned) cardsid_2.Add(CardId.AloofLupine);
            cardsid.AddRange(cardsid_1);
            cardsid.AddRange(cardsid_2);
            AI.SelectCard(cardsid);
        }
        if (Card.Location == CardLocation.Hand)
        {
            AI.SelectPlace(SelectSTPlace(Card, true));
        }
        return true;
    }
}
