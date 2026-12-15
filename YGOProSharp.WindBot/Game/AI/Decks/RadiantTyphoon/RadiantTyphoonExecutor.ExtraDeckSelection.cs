namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private IList<ClientCard> SelectTyphonReturn(IList<ClientCard> cards, int min, int max)
    {
        // TY-PHON returns a monster without targeting. The candidate
        // list can therefore contain monsters from both fields. Never
        // let the generic first-card fallback choose one of our own
        // monsters while an opponent monster is available.
        List<ClientCard> enemyCandidates = cards.Where(c => c != null &&
            c.Controller == 1 && (c.IsMonster() ||
                c.Location == CardLocation.MonsterZone)).ToList();
        if (enemyCandidates.Count == 0)
        {
            // The opponent monster used to justify activation may have
            // left the field while the chain was resolving. At that
            // point the server may leave only our monsters as legal
            // candidates; do not manufacture an invalid selection.
            return null;
        }

        List<ClientCard> priority = new List<ClientCard>();
        ClientCard preferred = FindMatchingCard(enemyCandidates,
            Util.GetProblematicEnemyMonster(0, false));
        if (preferred == null)
        {
            preferred = FindMatchingCard(enemyCandidates,
                Util.GetBestEnemyMonster(false, false));
        }
        if (preferred != null)
        {
            priority.Add(preferred);
        }

        priority.AddRange(enemyCandidates.Where(c => !priority.Contains(c))
            .OrderByDescending(c => c.IsFaceup())
            .ThenByDescending(c => c.Attack)
            .ThenByDescending(c => c.Defense));
        return SelectCount(priority, cards, min, max, 1);
    }

    private IList<ClientCard> SelectFavoriteHEROFlameWingmanHandSummon(IList<ClientCard> cards,
        int min, int max)
    {
        List<int> ids = BuildSearchPriorityWithoutFieldMeghala(
            CardId.RadiantTyphoonMeghala,
            CardId.RadiantTyphoonSwen,
            CardId.RadiantTyphoonDachs,
            CardId.AshBlossomJoyousSpring,
            CardId.MaxxC,
            CardId.DrollLockBird);
        List<ClientCard> priority = new List<ClientCard>();
        foreach (int id in ids)
        {
            priority.AddRange(cards.Where(c => c.IsCode(id) && !priority.Contains(c)));
        }
        priority.AddRange(cards.Where(c => !priority.Contains(c)).OrderBy(GetDiscardPriority));
        return SelectCount(priority, cards, min, max, 1);
    }

    private int GetShiningFlareRecyclePriority(ClientCard card)
    {
        if (card == null)
        {
            return 1000;
        }
        if (card.IsCode(CardId.AlbionTheBrandedDragon, CardId.EcclesiaAndTheDarkDragon))
        {
            return 100;
        }
        if (card.IsCode(CardId.RadiantTyphoonFonixTheGreatFlame,
            CardId.RadiantTyphoonVaruroonTheVibrantVortex))
        {
            return 90;
        }
        if (card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link))
        {
            return 0;
        }
        if (IsRadiantCard(card) &&
            (card.IsCode(CardId.RadiantTyphoonMeghala)
                ? WasRadiantFieldEffectUsedThisTurn(card.Id)
                : WasRadiantEffectUsedThisTurn(card.Id)))
        {
            return 10;
        }
        if (IsRadiantCard(card))
        {
            return 70;
        }
        return 30;
    }
}
