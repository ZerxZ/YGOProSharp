namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private static List<ClientCard> GetZoneCards(CardLocation loc, ClientField player)
    {
        List<ClientCard> cards = [];
        if ((loc & CardLocation.Hand) != 0) cards.AddRange(player.Hand.Where(c => c != null));
        if ((loc & CardLocation.MonsterZone) != 0) cards.AddRange(player.GetMonsters());
        if ((loc & CardLocation.SpellZone) != 0) cards.AddRange(player.GetSpells());
        if ((loc & CardLocation.Grave) != 0) cards.AddRange(player.Graveyard.Where(c => c != null));
        if ((loc & CardLocation.Removed) != 0) cards.AddRange(player.Banished.Where(c => c != null));
        if ((loc & CardLocation.Extra) != 0) cards.AddRange(player.ExtraDeck.Where(c => c != null));
        return cards;
    }

    private IList<ClientCard> CardsIdToClientCards(IList<int> cardsId, IList<ClientCard> cardsList, bool uniqueId = true, bool alias = true) =>
        RankMaterialsByCode(cardsId, cardsList, uniqueId, alias);

    private bool HasInList(IList<ClientCard> cards, int id)
    {
        if (cards == null || cards.Count <= 0) return false;
        return cards.Any(card => card != null && card.Id == id);
    }
}
