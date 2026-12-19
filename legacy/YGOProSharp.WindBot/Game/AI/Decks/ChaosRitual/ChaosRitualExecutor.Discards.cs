namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private IList<ClientCard> SelectBlackSkullDragonDiscardCard(
        IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> ordered = new List<ClientCard>();
        ordered.AddRange(cards.Where(c => c != null &&
            c.IsCode(CardId.LightAndDarknessRitual)));
        ordered.AddRange(cards.Where(IsDuplicateSpellInHand)
            .Where(c => !ordered.Contains(c)));
        ordered.AddRange(cards.Where(c => c != null &&
            c.IsCode(CardId.SpatialTrunade) &&
            !CanUseSpatialTrunadeOnEnemyField())
            .Where(c => !ordered.Contains(c)));
        ordered.AddRange(cards.Where(c => IsBlackSkullDiscardSpell(c) &&
            WasCardActivatedThisTurn(c)).Where(c => !ordered.Contains(c)));

        if (ordered.Count == 0)
            return null;
        return Util.CheckSelectCount(ordered, cards, min, max);
    }

    private IList<ClientCard> SelectCelticMysticDiscardCards(IList<ClientCard> cards,
        int min, int max)
    {
        List<ClientCard> ordered = new List<ClientCard>();
        ordered.AddRange(cards.Where(c => c != null && c.IsCode(
            CardId.MulcharmyPurulia, CardId.SkullArchfiendOfChaos,
            CardId.TheWorldsGreatestGallantThief)));
        ordered.AddRange(cards.Where(c => IsDuplicateInSelection(c, cards))
            .Where(c => !ordered.Contains(c)));
        ordered.AddRange(cards.Where(WasCardActivatedThisTurn)
            .Where(c => !ordered.Contains(c)));
        ordered.AddRange(cards.Where(c => !ordered.Contains(c))
            .OrderBy(GetDiscardPriority));

        if (ordered.Count == 0)
            return null;
        return Util.CheckSelectCount(ordered, cards, min, max);
    }

    private List<ClientCard> GetOrderedDiscardCards(IList<ClientCard> cards)
    {
        return cards.OrderBy(c => IsDuplicateInSelection(c, cards) ? 0 : 1)
            .ThenBy(c => WasCardActivatedThisTurn(c) ? 0 : 1)
            .ThenBy(GetDiscardPriority).ToList();
    }

    private bool IsDuplicateSpellInHand(ClientCard card)
    {
        return IsBlackSkullDiscardSpell(card) &&
            Bot.Hand.Count(c => c != null && c.IsCode(card.Id)) > 1;
    }

    private bool IsBlackSkullDiscardSpell(ClientCard card)
    {
        return card != null && card.Id != 0 && card.IsSpell() &&
            (card.HasType(CardType.QuickPlay) ||
                card.IsCode(CardId.LightAndDarknessRitual));
    }

    private int GetDiscardPriority(ClientCard card)
    {
        if (card.IsCode(CardId.SpatialTrunade))
            return 0;
        if (card.IsCode(CardId.TheFallenTheVirtuous,
            CardId.SpellShatteringSword, CardId.CrimsonCall))
            return 1;
        if (card.IsCode(CardId.RaggedRecordsOfRites,
            CardId.MindShuffle))
            return 2;
        if (card.IsCode(CardId.LightAndDarknessRitual) &&
            Bot.Hand.Count(c => c.IsCode(CardId.LightAndDarknessRitual)) > 1)
            return 3;
        if (card.IsCode(CardId.FallenOfTheWhiteDragon,
            CardId.CelticMystic, CardId.Griffoh))
            return 5;
        if (card.IsCode(CardId.BlackChaos,
            CardId.BlackLusterSoldierSoldierOfLightAndDarkness))
            return 20;
        return 10;
    }

    private bool IsDuplicateInSelection(ClientCard card, IList<ClientCard> cards)
    {
        return card != null && card.Id != 0 &&
            cards.Count(c => c != null && c.Id == card.Id) > 1;
    }
}
