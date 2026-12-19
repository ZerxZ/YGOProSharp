namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private bool ThunderDragonlordEffect()
    {
        if (Duel.Phase == DuelPhase.End)
        {
            int count = Bot.Graveyard.Count(card => card != null && card.HasRace(CardRace.Thunder));
            if ((Bot.HasInGraveyard(CardId.ThunderDragonroar) || Bot.HasInGraveyard(CardId.ThunderDragondark) && count > 1) && Bot.HasInDeck(CardId.ThunderDragonFusion))
                AI.SelectCard(CardId.ThunderDragonFusion);
            else if (!Bot.HasInGraveyard(CardId.ThunderDragonroar) && Bot.HasInDeck(CardId.ThunderDragonroar))
                AI.SelectCard(CardId.ThunderDragonroar);
            else if (!Bot.HasInGraveyard(CardId.ThunderDragondark) && Bot.HasInDeck(CardId.ThunderDragondark))
                AI.SelectCard(CardId.ThunderDragondark);
            else AI.SelectCard(CardId.ThunderDragonmatrix, CardId.NormalThunderDragon, CardId.BatterymanSolar);
            return true;
        }
        if (Duel.Phase == DuelPhase.Standby)
        {
            List<ClientCard> Thundercards = Bot.Graveyard.Where(card => card != null && card.HasRace(CardRace.Thunder)).ToList();
            List<ClientCard> NoThundercards = Bot.Graveyard.Where(card => card != null && !card.HasRace(CardRace.Thunder) && !card.IsCode(CardId.ThunderDragonFusion) && !card.IsCode(CardId.ChaosSpace)).ToList();
            if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Grave) && Bot.GetMonstersInMainZone().Count < 5)
                AI.SelectCard(CardId.ThunderDragonroar);
            else if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Grave))
                AI.SelectCard(CardId.ThunderDragondark);
            else if (HasInZoneNoActivate(CardId.ThunderDragonhawk, CardLocation.Grave) && !GetZoneRepeatCardsId(0, Bot.Hand).Contains(-1))
                AI.SelectCard(CardId.ThunderDragonhawk);
            else if (HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Grave))
                AI.SelectCard(CardId.ThunderDragonmatrix);
            else if (Thundercards.Count > 0)
                AI.SelectCard(Thundercards);
            else AI.SelectCard(CardId.ThunderDragonmatrix);

            List<ClientCard> Spellcards = Bot.GetGraveyardSpells().Where(card => card != null && !card.IsCode(CardId.ThunderDragonFusion) && !card.IsCode(CardId.ChaosSpace)).ToList();
            if (Spellcards.Count > 0) AI.SelectNextCard(Spellcards);
            else if (NoThundercards.Count > 0) AI.SelectNextCard(NoThundercards);
            else if (Thundercards.Count > 0) AI.SelectNextCard(Thundercards);
            else AI.SelectNextCard(CardId.ChaosSpace);
            AI.SelectThirdCard(CardId.ThunderDragonColossus, CardId.ThunderDragonTitan, CardId.ThunderDragonlord, CardId.TheChaosCreator);
            return true;
        }
        return false;
    }

    private bool ThunderDragonlordSummon()
    {
        if (Bot.GetMonstersInMainZone().Count > 4 && Bot.GetMonstersInMainZone().Count(card => card != null && card.Level <= 8 && card.HasType(CardType.Tuner) && !card.IsExtraCard() && card.IsFaceup()) <= 0) return false;
        IList<int> cardsId = new List<int>();
        if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Hand)
            || HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.MonsterZone, true))
            cardsId.Add(CardId.ThunderDragonroar);
        if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Hand)
            || HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.MonsterZone, true))
            cardsId.Add(CardId.ThunderDragondark);
        if (HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Hand)
            || HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.MonsterZone, true))
            cardsId.Add(CardId.ThunderDragonmatrix);
        List<ClientCard> handCards = Bot.Hand.Where(card => card != null).ToList();
        handCards.Sort(CardContainer.CompareCardLevel);
        List<ClientCard> monsterCards = Bot.GetMonsters().ToList();
        monsterCards.Sort(CardContainer.CompareCardAttack);
        foreach (var card in handCards)
        {
            if (card != null && card.HasRace(CardRace.Thunder) && card.Level <= 8)
                cardsId.Add(card.Id);
        }
        foreach (var card in monsterCards)
        {
            if (card != null && card.HasRace(CardRace.Thunder) && card.Level <= 8
                && card.Id != CardId.ThunderDragonColossus && card.IsFaceup())
                cardsId.Add(card.Id);
        }
        if (cardsId.Count <= 0) return false;
        AI.SelectCard(cardsId);
        return true;
    }
}
