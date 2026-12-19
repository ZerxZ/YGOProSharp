namespace WindBot.Game.AI.Decks;

internal partial class BlueEyesExecutor
{
    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var current = Duel.GetCurrentChainCard();
        if (hint == HintMsg.Faceup && min == 1 && max == 1 && current is { Controller: 0 }
            && current.IsCode(CardId.HopeHarbingerDragonTitanicGalaxy) && cards.Contains(current))
            return [current];

        var chain = Duel.GetCurrentSolvingChainInfo();
        if (hint == HintMsg.AddToHand && max == 2 && chain is { ActivatePlayer: 0 }
            && chain.IsActivateCode(CardId.MelodyOfAwakeningDragon) && cards.Count > 0
            && cards.All(card => card.Location == CardLocation.Deck))
            return SelectMelodyDragons(cards, min, max);
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private IList<ClientCard> SelectMelodyDragons(IList<ClientCard> cards, int min, int max)
    {
        var preferred = new List<ClientCard>();
        if (!Bot.HasInHand(CardId.WhiteDragon))
            preferred.AddRange(cards.Where(card => card.IsOriginalCode(CardId.WhiteDragon)).Take(1));
        preferred.AddRange(cards.Where(card => card.IsOriginalCode(CardId.AlternativeWhiteDragon)));
        return Util.CheckSelectCount(preferred, cards, min, max);
    }

    public override IList<ClientCard> OnSelectXyzMaterial(IList<ClientCard> cards, int min, int max)
    {

        IList<ClientCard> result = Util.SelectPreferredCards(UsedAlternativeWhiteDragon, cards, min, max);
        foreach (ClientCard card in result)
            UsedAlternativeWhiteDragon.Remove(card);
        return Util.CheckSelectCount(result, cards, min, max);
    }

    public override IList<ClientCard> OnSelectSynchroMaterial(IList<ClientCard> cards,
        IList<ClientCard> mandatoryCards, int sum, int min, int max)
    {
        if (min != 1 || (sum != 0 && sum - mandatoryCards.Sum(card => card.OpParam1) != 8)) return null;
        var material = UsedAlternativeWhiteDragon.FirstOrDefault(cards.Contains);
        if (material == null) return null;
        UsedAlternativeWhiteDragon.Remove(material);
        return [material];
    }
}
