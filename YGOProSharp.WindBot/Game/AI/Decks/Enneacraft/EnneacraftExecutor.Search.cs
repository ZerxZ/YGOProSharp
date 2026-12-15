namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private int ChoosePendulumSearchTarget(int sourceId)
    {
        if (ownTurnCount == 1 && !openingPairReturned)
        {
            if (pendulumSearchAttempted.Count == 0)
                return ChooseFreshLevel1Target(sourceId);
            if (!IsEnneapolisOnField() && !Bot.HasInHand(CardId.Reset)
                && !Bot.HasInHand(CardId.Enneapolis))
                return CardId.Reset;
            return ChooseFreshLevel1Target(sourceId);
        }

        List<int> missing = MissingCoreIds();
        if (ownTurnCount == 1 && openingPairReturned)
        {
            if (postReturnSearchAttempts == 0 && missing.Count > 0)
                return missing[0];
            if (!Bot.HasInHand(CardId.Reverth))
                return CardId.Reverth;
            if (missing.Count > 0)
                return missing[0];
        }
        else
        {
            if (missing.Count > 0)
                return missing[0];
            if (!Bot.HasInHand(CardId.Reverth))
                return CardId.Reverth;
        }
        if (!IsEnneapolisOnField() && !Bot.HasInHand(CardId.Enneapolis)
            && !Bot.HasInHand(CardId.Reset))
            return CardId.Reset;
        return CardId.Aiza;
    }

    private int ChooseFreshLevel1Target(int sourceId)
    {
        foreach (int id in RouteLevel1Priority)
        {
            if (id == sourceId)
                continue;
            if (!HasVisibleOwnCard(id))
                return id;
        }
        foreach (int id in RouteLevel1Priority)
        {
            if (id != sourceId)
                return id;
        }
        return CardId.Trito;
    }

    private int ChooseReactiveSearchTarget()
    {
        List<int> missing = MissingCoreIds();
        if (missing.Count > 0)
            return missing[0];
        if (!Bot.HasInHand(CardId.Reverth))
            return CardId.Reverth;
        if (!IsEnneapolisOnField() && !Bot.HasInHand(CardId.Reset))
            return CardId.Reset;
        return CardId.Aiza;
    }

    private IList<ClientCard> SelectRevealThree(IList<ClientCard> cards, int min, int max)
    {
        int count = Math.Min(max, 3);
        List<ClientCard> selected = cards.Where(c => c != null && c.Id == desiredSearchId)
            .Take(count)
            .ToList();

        foreach (ClientCard card in OrderSearchCandidates(cards))
        {
            if (selected.Count >= count)
                break;
            if (!selected.Contains(card))
                selected.Add(card);
        }
        return selected;
    }

    private IList<ClientCard> SelectSearchOne(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> selected = cards.Where(c => c != null && c.Id == desiredSearchId)
            .Take(1)
            .ToList();
        if (selected.Count == 0)
            selected.Add(OrderSearchCandidates(cards).First());
        return selected;
    }

    private IEnumerable<ClientCard> OrderSearchCandidates(IList<ClientCard> cards)
    {
        List<int> priority = new List<int>();
        AddUnique(priority, desiredSearchId);
        if (desiredSearchId == CardId.Reset)
            AddUnique(priority, CardId.Enneapolis);
        else if (desiredSearchId == CardId.Enneapolis)
            AddUnique(priority, CardId.Reset);
        foreach (int id in MissingCoreIds())
            AddUnique(priority, id);
        AddUnique(priority, CardId.Reverth);
        AddUnique(priority, CardId.Reset);
        foreach (int id in RouteLevel1Priority)
            AddUnique(priority, id);
        AddUnique(priority, CardId.Aiza);
        AddUnique(priority, CardId.Archa);
        AddUnique(priority, CardId.Atil);
        AddUnique(priority, CardId.Release);
        AddUnique(priority, CardId.Enneapolis);

        return cards.Where(c => c != null)
            .OrderBy(c => PriorityIndex(priority, c.Id));
    }
}
