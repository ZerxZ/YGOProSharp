namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (max == 1 && cards[0].Location == CardLocation.Deck
            && Util.GetLastChainCard() != null && Util.GetLastChainCard().IsCode(23002292) && Bot.HasInDeck(CardId.WakingtheDragon))
        {
            IList<ClientCard> result = new List<ClientCard>();
            foreach (ClientCard card in cards)
            {
                if (card.IsCode(CardId.WakingtheDragon))
                {
                    result.Add(card);
                    AI.SelectPlace(SelectSetPlace());
                    break;
                }
            }
            if (result.Count > 0) return result;
        }
        else if (Util.GetLastChainCard() != null && Util.GetLastChainCard().IsCode(CardId.EvenlyMatched) && Duel.LastChainPlayer != 0)
        {
            Logger.DebugWriteLine("EvenlyMatched: min=" + min.ToString() + ", max=" + max.ToString());
        }
        else if (cards[0].Location == CardLocation.Hand && cards[cards.Count - 1].Location == CardLocation.Hand
            && (hint == HintMsg.Discard || hint == HintMsg.ToGrave) && min == max)
        {
            return SelectDiscard(cards, min);
        }

        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private IList<ClientCard> SelectDiscard(IList<ClientCard> cards, int count)
    {
        if (Duel.LastChainPlayer == 0 && Util.GetLastChainCard().IsCode(CardId.OneForOne)) return null;
        List<ClientCard> result = [];
        HashSet<int> seen = [];
        foreach (var card in cards)
        {
            if (card.Id != 0 && seen.Add(card.Id)) continue;
            result.Add(card);
            if (result.Count >= count) return result;
        }

        foreach (int id in cards_improper)
        {
            foreach (var card in cards)
            {
                if (!card.IsCode(id) || result.Contains(card)) continue;
                result.Add(card);
                if (result.Count >= count) return result;
            }
        }
        return null;
    }
}
