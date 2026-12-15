namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private IList<ClientCard> SelectReverthShuffle(IList<ClientCard> cards, int min, int max)
    {
        IList<ClientCard> selected = BuildSafeReverthSelection(cards);
        return selected.Take(max).ToList();
    }

    private IList<ClientCard> BuildSafeReverthSelection(IEnumerable<ClientCard> source)
    {
        List<ClientCard> candidates = source.Where(c => c != null && IsEnneacraftMonster(c)
                && (c.Location == CardLocation.Hand || c.IsFaceup()))
            .Distinct()
            .ToList();
        HashSet<ClientCard> protectedCore = new HashSet<ClientCard>();

        foreach (int coreId in CoreFourIds)
        {
            if (Bot.MonsterZone.Any(c => c != null && c.Id == coreId && c.IsFacedown()))
                continue;

            IEnumerable<ClientCard> keepCandidates = candidates.Where(c => c.Id == coreId);
            if (ownTurnCount == 1 && openingPairReturned)
                keepCandidates = keepCandidates.Where(c => !IsPendulumScale(c));

            ClientCard keep = keepCandidates.OrderBy(CoreKeepLocationPriority)
                .FirstOrDefault();
            if (keep != null)
                protectedCore.Add(keep);
        }

        return candidates.Where(c => !protectedCore.Contains(c))
            .OrderBy(ReverthShufflePriority)
            .ToList();
    }

    private IList<ClientCard> GetReverthEligibleVisibleCards()
    {
        List<ClientCard> cards = new List<ClientCard>();
        cards.AddRange(Bot.Hand.Where(IsEnneacraftMonster));
        cards.AddRange(Bot.GetMonsters().Where(c => c != null && c.IsFaceup()
            && IsEnneacraftMonster(c)));
        cards.AddRange(GetPendulumScales().Where(IsEnneacraftMonster));
        return cards.Distinct().ToList();
    }

    private IList<ClientCard> SelectReverthFlipTarget(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> selected = cards.Where(c => c != null && c.Controller == 0
                && c.Location == CardLocation.MonsterZone && c.IsFacedown()
                && IsEnneacraftMonster(c))
            .OrderBy(FlipPriority)
            .Take(1)
            .ToList();
        if (selected.Count == 0)
            selected.Add(cards[0]);
        return selected;
    }
}
