namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private IList<ClientCard> SelectBanishTargets(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        IList<ClientCard> res = CardsIdToClientCards(new List<int>() { CardId.HeraldofGreenLight, CardId.HeraldofOrangeLight, CardId.DivineroftheHerald }, cards.Where(card => card != null && card.Location == CardLocation.Grave).ToList(), false);
        List<ClientCard> eres = cards.Where(card => card != null && card.Controller == 1 && !avoidBanishing.Contains(card.Id)).ToList();
        eres.Sort(CardContainer.CompareCardAttack);
        eres.Reverse();
        return eres.Count > 0 ? Util.CheckSelectCount(eres, cards, min, max) : res.Count > 0 ? Util.CheckSelectCount(res, cards, min, max) : null;
    }

    private IList<ClientCard> SelectShuffleTargets(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        var ours = cards.Where(c => c?.Controller == 0).ToList();
        var enemy = cards.Where(c => c != null && c.Controller != 0).ToList();
        if (enemy.Count == 0 && Bot.Deck.Count > 2) return null;
        if (Duel.CurrentChain == null || Duel.ChainTargets == null) return Util.CheckSelectCount(cards, cards, min, max);

        List<ClientCard> priority = [];
        List<ClientCard> secondary = [];
        foreach (var card in Duel.CurrentChain.Concat(Duel.ChainTargets))
        {
            if (!enemy.Contains(card) || card.Location != CardLocation.Grave || avoidShuffling.Contains(card.Id))
                continue;
            if (shufflePriorities.Contains(card.Id) && !priority.Contains(card)) priority.Add(card);
            else if (!secondary.Contains(card)) secondary.Add(card);
        }
        foreach (var card in enemy)
        {
            if (card.Location == CardLocation.Grave && shufflePriorities.Contains(card.Id)
                && !priority.Contains(card) && !secondary.Contains(card)) secondary.Add(card);
        }

        // 影依兽即将抽卡，优先把我方卡洗回空卡组。
        if (Bot.Deck.Count == 0 && Duel.CurrentChain.Any(c => c?.Controller == 0 && c.Id == CardId.ShaddollBeast))
        {
            var triggers = CardsIdToClientCards([CardId.TearlamentsScheiren, CardId.TearlamentsMerrli, CardId.TearlamentsHavnis], ours);
            foreach (var card in (triggers.Count > 0 ? triggers : ours).Take(2))
                if (!priority.Contains(card)) priority.Insert(0, card);
        }
        priority.AddRange(secondary);
        if (Bot.Deck.Count < 3) AddDeckRecoveryTargets(priority, cards, ours);
        priority.AddRange(enemy.Where(card => !priority.Contains(card)).ToList());
        return Util.CheckSelectCount(priority.Count > 0 ? priority : enemy, cards, min, max);
    }

    private void AddDeckRecoveryTargets(List<ClientCard> priority, IList<ClientCard> cards, List<ClientCard> ours)
    {
        List<int> ids = [];

        if (ours.Count > 0 && Bot.ExtraDeck.Any(card => card != null && card.HasType(CardType.Fusion) && card.Id != CardId.ElderEntityNtss))
        {
            if (!Bot.HasInDeck(CardId.TearlamentsScheiren) && HasInList(cards, CardId.TearlamentsScheiren)) ids.Add(CardId.TearlamentsScheiren);
            if (!Bot.HasInDeck(CardId.TearlamentsMerrli) && HasInList(cards, CardId.TearlamentsMerrli)) ids.Add(CardId.TearlamentsMerrli);
            if (!Bot.HasInDeck(CardId.TearlamentsHavnis) && HasInList(cards, CardId.TearlamentsHavnis)) ids.Add(CardId.TearlamentsHavnis);
        }

        if (HasInList(cards, CardId.NaelshaddollAriel)) ids.Add(CardId.NaelshaddollAriel);
        if (!Bot.HasInDeck(CardId.KelbektheAncientVanguard) && HasInList(cards, CardId.KelbektheAncientVanguard)) ids.Add(CardId.KelbektheAncientVanguard);
        if (!Bot.HasInDeck(CardId.AgidotheAncientSentinel) && HasInList(cards, CardId.AgidotheAncientSentinel)) ids.Add(CardId.AgidotheAncientSentinel);
        if (!Bot.HasInDeck(CardId.HeraldofOrangeLight) && HasInList(cards, CardId.HeraldofOrangeLight)) ids.Add(CardId.HeraldofOrangeLight);
        if (!Bot.HasInDeck(CardId.HeraldofGreenLight) && HasInList(cards, CardId.HeraldofGreenLight)) ids.Add(CardId.HeraldofGreenLight);

        foreach (var card in CardsIdToClientCards(ids, ours).Concat(ours))
            if (!priority.Contains(card)) priority.Add(card);
    }
}
