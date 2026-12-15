namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    private IList<ClientCard> SelectEnemyGraveBanish(CardSelectionPrompt prompt)
    {
        if (selectingCalledByTheGrave)
        {
            selectingCalledByTheGrave = false;
            return null;
        }
        var (cards, min, max, _, _) = prompt;
        int[] priority = [44097050, 15291624, 63288573, 70369116, 83152482, 72329844, 24094258, 86066372,
            74997493, 85289965, 21887175, 11738489, 98127546, 50588353, 10389142, 90590303, 27548199];
        var important = cards.Where(c => c != null && c.IsCode(priority)).ToList();
        if (important.Count > 0) return Util.CheckSelectCount(important, cards, min, max);
        var duplicates = FilterdRepeatIdCards(cards);
        duplicates.Sort(CardContainer.CompareCardAttack);
        duplicates.Reverse();
        return Util.CheckSelectCount(duplicates, cards, min, max);
    }

    private IList<ClientCard> SelectProsperityCost(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        var duplicates = FilterdRepeatIdCards(cards);
        if (preferredLinkMode == 1 && duplicates.Count >= 3)
            return Util.CheckSelectCount(duplicates, cards, min, max);

        int[] priority = [CardId.BagooskatheTerriblyTiredTapir, CardId.BorreloadSavageDragon, CardId.CupidPitch,
            CardId.QliphortGenius, CardId.IP, CardId.MechaPhantomBeastAuroradon, CardId.MekkKnightCrusadiaAvramax,
            CardId.ThunderDragonColossus];
        var choices = CardsIdToClientCards(priority, cards).ToList();
        // 走超量路线时先用重复卡支付，连接路线保留额外卡组的同名副本。
        if (preferredLinkMode == 0) choices.InsertRange(0, duplicates);
        if (preferredLinkMode == 1) choices.AddRange(duplicates);
        return choices.Count == 0 ? null : Util.CheckSelectCount(choices, cards, min, max);
    }

    private IList<ClientCard> SelectKashtiraCost(CardSelectionPrompt prompt)
    {
        var choice = pendingBanishCosts.FirstOrDefault(prompt.Cards.Contains);
        pendingBanishCosts.Clear();
        choice ??= prompt.Cards.FirstOrDefault(c => c?.Location == CardLocation.Grave);
        return choice == null ? null : [choice];
    }

    private List<ClientCard> FilterdRepeatIdCards(IList<ClientCard> cards)
    {
        HashSet<int> seen = [];
        HashSet<int> repeated = [];
        List<ClientCard> copies = [];
        foreach (var card in cards)
        {
            if (card != null && !seen.Add(card.Id) && repeated.Add(card.Id)) copies.Add(card);
        }
        return copies;
    }

    private IList<ClientCard> CardsIdToClientCards(IList<int> cardsId, IList<ClientCard> cardsList, bool uniqueId = true, bool alias = true) =>
        RankMaterialsByCode(cardsId, cardsList, uniqueId, alias);

    private IList<int> ClientCardsToCardsId(IList<ClientCard> cardsList, bool uniqueId = false, bool alias = false)
    {
        if (cardsList == null) return null;
        if (cardsList.Count <= 0) return new List<int>();
        IList<int> res = new List<int>();
        foreach (var card in cardsList)
        {
            if (card == null) continue;
            if (card.Alias != 0 && alias && !(res.Contains(card.Alias) & uniqueId)) res.Add(card.Alias);
            else if (card.Id != 0 && !(res.Contains(card.Id) & uniqueId)) res.Add(card.Id);
        }
        return res;
    }
}
