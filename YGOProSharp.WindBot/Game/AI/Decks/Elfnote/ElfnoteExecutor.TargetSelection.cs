namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    private IList<ClientCard> SelectBaronneTarget(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> ranked = GetNormalEnemyTargetList(true, false);
        List<ClientCard> picked = new List<ClientCard>();
        foreach (ClientCard card in ranked)
        {
            if (cards.Contains(card) && !picked.Contains(card))
                picked.Add(card);
        }
        if (picked.Count > 0)
        {
            if (!currentDestroyCardList.Contains(picked[0]))
                currentDestroyCardList.Add(picked[0]);
            ElfnoteLog("Baronne ① select " + CardStr(picked[0]));
            return Util.CheckSelectCount(picked, cards, min, max);
        }
        return null;
    }

    private IList<ClientCard> SelectVeilerTarget(ClientCard activating, IList<ClientCard> cards, int min, int max)
    {
        var veilerPick = cards.FirstOrDefault(c => c.MatchesSnapshot(preferNegateCard));
        if (veilerPick == null)
        {
            if (Duel.CurrentChain != null)
            {
                for (int i = Duel.CurrentChain.Count - 1; i >= 0; i--)
                {
                    ClientCard chainingCard = Duel.CurrentChain[i];
                    if (chainingCard == null || chainingCard == activating) continue;
                    if (chainingCard.Controller != 1) continue;
                    if (chainingCard.Location != CardLocation.MonsterZone) continue;
                    if (!cards.Contains(chainingCard)) continue;
                    veilerPick = chainingCard;
                    break;
                }
            }
            if (veilerPick == null)
            {
                List<ClientCard> shouldNegate = GetMonsterListForTargetNegate(true, CardType.Monster);
                foreach (ClientCard card in shouldNegate)
                {
                    if (card != null && cards.Contains(card))
                    {
                        veilerPick = card;
                        break;
                    }
                }
            }
        }
        preferNegateCard = null;
        if (veilerPick != null)
        {
            if (!currentNegateCardList.Contains(veilerPick))
                currentNegateCardList.Add(veilerPick);
            ElfnoteLog("Veiler target " + CardStr(veilerPick));
            return Util.CheckSelectCount(new List<ClientCard> { veilerPick }, cards, min, max);
        }
        return null;
    }

    private IList<ClientCard> SelectAncientFishTargets(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> problems = GetAncientFishDestroyTargets();
        List<ClientCard> picked = new List<ClientCard>();
        foreach (ClientCard card in problems)
        {
            if (cards.Contains(card)) picked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.Controller == 1 && !picked.Contains(card)
                && !ShouldSkipAncientFishDestroy(card))
                picked.Add(card);
        }
        if (picked.Count > 0)
            return Util.CheckSelectCount(picked, cards, min, max);
        return null;
    }
}
