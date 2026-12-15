namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private bool TheChaosCreatorSummon()
    {
        IList<int> cardsid = new List<int>();
        if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Grave) && Bot.GetMonstersInMainZone().Count < 4)
            cardsid.Add(CardId.ThunderDragonroar);
        if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Grave))
            cardsid.Add(CardId.ThunderDragondark);
        if (HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Grave))
            cardsid.Add(CardId.ThunderDragonmatrix);
        if (Bot.HasInGraveyard(CardId.ChaosSpace) && !activate_ChaosSpace_grave)
        {
            cardsid.Add(CardId.BlackDragonCollapserpent);
            cardsid.Add(CardId.WhiteDragonWyverburster);
            cardsid.Add(CardId.TheBystialLubellion);
            cardsid.Add(CardId.ThunderDragonlord);
        }
        if (!Bot.HasInSpellZone(CardId.BrandedRegained, true, true)
            || Bot.GetGraveyardMonsters().GetCardCount(new[] { CardId.BystialMagnamhut, CardId.BystialDruiswurm }) > 1)
        {
            cardsid.Add(CardId.BystialMagnamhut);
            cardsid.Add(CardId.BystialDruiswurm);
        }
        List<ClientCard> cards = Bot.GetGraveyardMonsters().Where(card => card != null && (card.HasAttribute(CardAttribute.Dark) || card.HasAttribute(CardAttribute.Light))).ToList();
        cards.Sort(CardContainer.CompareCardAttack);
        foreach (var card in cards)
            if (card != null) cardsid.Add(card.Id);
        AI.SelectCard(cardsid);
        AI.SelectCard(cardsid);
        return true;
    }

    private bool BlackDragonCollapserpentSummon_2()
    {
        if (Bot.HasInGraveyard(CardId.WhiteDragonWyverburster) && Bot.HasInGraveyard(CardId.ChaosSpace)
               && !activate_ChaosSpace_grave)
            AI.SelectCard(CardId.WhiteDragonWyverburster);
        else if (Bot.HasInGraveyard(CardId.ThunderDragonlord) && Bot.HasInGraveyard(CardId.ChaosSpace)
            && !activate_ChaosSpace_grave)
            AI.SelectCard(CardId.ThunderDragonlord);
        else if (HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Grave))
            AI.SelectCard(CardId.ThunderDragonmatrix);
        else if (HasInZoneNoActivate(CardId.ThunderDragonhawk, CardLocation.Grave) && !(GetZoneRepeatCardsId(0, Bot.Hand, false)).Contains(-1))
            AI.SelectCard(CardId.ThunderDragonhawk);
        else
            AI.SelectCard(CardId.WhiteDragonWyverburster, CardId.BatterymanSolar);
        summon_BlackDragonCollapserpent = true;
        return true;
    }

    private bool BlackDragonCollapserpentSummon()
    {
        if (Bot.Graveyard.Count(card => card != null && card.HasAttribute(CardAttribute.Light)) <= 1
            && Bot.HasInGraveyard(CardId.TheBystialLubellion) && Bot.HasInDeck(CardId.BrandedRegained) && !summon_TheBystialLubellion)
            return false;
        return BlackDragonCollapserpentSummon_2();
    }

    private bool WhiteDragonWyverbursterSummon()
    {
        if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Grave)
            && Bot.GetMonstersInMainZone().Count < 5)
            AI.SelectCard(CardId.ThunderDragonroar);
        else if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Grave))
            AI.SelectCard(CardId.ThunderDragondark);
        else
        {
            List<int> cardsid = new List<int>() { CardId.BlackDragonCollapserpent, CardId.TheChaosCreator };
            foreach (var card in Bot.Graveyard)
            {
                if (card != null && !card.HasSetcode(0x11c) && card.HasAttribute(CardAttribute.Dark))
                    cardsid.Add(card.Id);
            }
            foreach (var card in Bot.Graveyard)
            {
                if (card != null && card.HasSetcode(0x11c) && card.HasAttribute(CardAttribute.Dark))
                    cardsid.Add(card.Id);
            }

            AI.SelectCard(cardsid);
        }
        summon_WhiteDragonWyverburster = true;
        return true;
    }
}
