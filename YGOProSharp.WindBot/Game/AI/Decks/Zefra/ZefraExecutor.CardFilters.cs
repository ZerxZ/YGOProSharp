namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    // 统一过滤未占用的位置。每个条件直接绑定本次参数，嵌套查询不会覆盖外层条件。
    private static bool AnyCard(IList<ClientCard> cards, Func<ClientCard, bool> predicate) =>
        cards != null && cards.Any(c => c != null && predicate(c));

    private static bool AllCards(IList<ClientCard> cards, Func<ClientCard, bool> predicate) =>
        cards != null && cards.All(c => c == null || predicate(c));

    private static int CountCards(IList<ClientCard> cards, Func<ClientCard, bool> predicate) =>
        cards?.Count(c => c != null && predicate(c)) ?? -1;

    private static List<ClientCard> FilterCards(IList<ClientCard> cards, Func<ClientCard, bool> predicate) =>
        cards?.Where(c => c != null && predicate(c)).ToList() ?? [];

    private static bool MatchesCode(ClientCard card, params int[] ids) => card?.IsCode(ids) == true;

    private static bool MatchesSet(ClientCard card, params int[] codes) =>
        card != null && codes.Any(code => card.HasSetcode(code));

    private static List<ClientCard> GetZoneCards(ClientField player, CardLocation zones, bool faceUp = false, bool disabled = false)
    {
        bool Visible(ClientCard c) => c != null && (!faceUp || c.IsFaceup());
        bool OnField(ClientCard c) => Visible(c) && (!faceUp || !disabled || c.IsDisabled());

        List<ClientCard> result = [];
        if ((zones & CardLocation.Hand) != 0) result.AddRange(player.Hand.Where(c => c != null));
        if ((zones & CardLocation.MonsterZone) != 0) result.AddRange(player.MonsterZone.Where(OnField));
        if ((zones & CardLocation.SpellZone) != 0) result.AddRange(player.SpellZone.Where(OnField));
        if ((zones & CardLocation.PendulumZone) != 0)
        {
            if (OnField(player.SpellZone[0])) result.Add(player.SpellZone[0]);
            if (OnField(player.SpellZone[4])) result.Add(player.SpellZone[4]);
        }
        if ((zones & CardLocation.Grave) != 0) result.AddRange(player.Graveyard.Where(c => c != null));
        if ((zones & CardLocation.Removed) != 0) result.AddRange(player.Banished.Where(Visible));
        if ((zones & CardLocation.Extra) != 0) result.AddRange(player.ExtraDeck.Where(Visible));
        return result.Distinct().ToList();
    }

    private static bool HasInZone(ClientField player, CardLocation zones, int id, bool faceUp = false, bool disabled = false) =>
        GetZoneCards(player, zones, faceUp, disabled).Any(c => c.IsCode(id));

    private static List<T> MergeList<T>(params List<T>[] lists)
    {
        List<T> result = new List<T>();
        foreach (var list in lists)
        {
            if (list == null) continue;
            result.AddRange(list);
        }
        return result;
    }

    private static List<ClientCard> CardsIdToClientCards(IList<int> priority, IList<ClientCard> cards, bool uniqueId = true)
    {
        List<ClientCard> result = [];
        foreach (int id in priority.Distinct())
        {
            foreach (var card in cards)
            {
                if (card == null || !card.IsCode(id)) continue;
                result.Add(card);
                if (uniqueId) break;
            }
        }
        return result;
    }

    private static List<int> ClientCardsToCardsId(IList<ClientCard> cardsList, bool uniqueId = false, bool alias = false)
    {
        if (cardsList?.Count <= 0) return new List<int>();
        List<int> res = new List<int>();
        foreach (var card in cardsList)
        {
            if (card == null) continue;
            if (card.Alias != 0 && alias && !(res.Contains(card.Alias) & uniqueId)) res.Add(card.Alias);
            else if (card.Id != 0 && !(res.Contains(card.Id) & uniqueId)) res.Add(card.Id);
        }
        return res;
    }

    private static List<int> GetCardsRepeatCardsId(IList<ClientCard> cards)
    {
        if (cards?.Count <= 0) return new List<int>() { -1 };
        IList<int> cardsid = new List<int>();
        List<int> res = new List<int>();
        foreach (var card in cards)
        {
            if (card == null) continue;
            cardsid.Add(card.Id);
        }
        for (int i = 0; i < cardsid.Count; i++)
        {
            if (res.Contains(cardsid[i])) continue;
            int times = 0;
            for (int j = 0; j < cardsid.Count; j++)
            {
                if (times > 1) { res.Add(cardsid[i]); break; }
                if (cardsid[i] == cardsid[j]) ++times;
            }
        }
        if (res.Count <= 0) return new List<int>() { -1 };
        return res;
    }
}
