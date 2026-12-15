namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private IList<ClientCard> SelectSkullArchfiendRecycleCards(IList<ClientCard> cards,
        int min, int max)
    {
        List<ClientCard> candidates = LimitSkullArchfiendRitualCopies(
            cards.Where(IsSkullArchfiendRecycleCandidate));
        if (candidates.Count < min)
            return null;

        List<ClientCard> ordered = candidates
            .OrderBy(GetSkullArchfiendRecycleLocationPriority)
            .ThenBy(GetSkullArchfiendRecycleCardPriority)
            .ThenByDescending(c => IsDuplicateInGrave(c, cards))
            .ToList();

        // The script's gcheck requires at least one of the three selected
        // cards to have "Light and Darkness Ritual" in its card text.
        // SelectSubGroup cannot roll back an invalid preselection, so do
        // not rely on sorting alone: explicitly place the highest-priority
        // qualifying card inside the selected prefix. The activation check
        // already requires one known qualifying card; returning null here
        // only protects against an unexpected candidate-snapshot mismatch.
        ClientCard ritualRelated = ordered.FirstOrDefault(IsRitualRelatedCard);
        if (ritualRelated == null)
            return null;
        ordered.Remove(ritualRelated);
        ordered.Insert(0, ritualRelated);
        int desired = Math.Min(max, Math.Max(min, 3));
        return SelectCount(ordered, cards, min, max, desired);
    }

    private int GetSkullArchfiendRecycleLocationPriority(ClientCard card)
    {
        if (card != null && card.IsCode(CardId.MindShuffle) &&
            card.Location == CardLocation.Removed)
            return 0;
        if (card != null && card.IsCode(CardId.MindShuffle) &&
            card.Location == CardLocation.Grave)
            return 1;
        if (card != null && card.Location == CardLocation.Removed)
            return 2;
        return 3;
    }

    private int GetSkullArchfiendRecycleCardPriority(ClientCard card)
    {
        if (card == null)
            return 99;
        if (card.IsCode(CardId.BlackChaos))
            return 0;
        if (card.IsCode(CardId.BlackSkullDragonTheArchfiendDragonOfUnity))
            return 1;
        if (card.IsCode(CardId.TheFallenTheVirtuous))
            return 2;
        if (card.IsCode(CardId.MaxxC))
            return 3;
        if (card.IsCode(CardId.FallenOfTheWhiteDragon))
            return 4;
        if (card.IsCode(CardId.Griffoh))
            return 5;
        if (card.IsCode(CardId.CelticMystic))
            return 6;
        if (card.IsCode(CardId.AshBlossomJoyousSpring))
            return 7;
        if (card.IsCode(CardId.SkullArchfiendOfChaos))
            return 8;
        return 9;
    }

    private bool IsOwnGraveyardRitualMonster(ClientCard card)
    {
        return card != null && card.Controller == 0 &&
            card.Location == CardLocation.Grave &&
            HasKnownCardType(card, CardType.Monster) &&
            HasKnownCardType(card, CardType.Ritual);
    }

    private bool IsDuplicateInGrave(ClientCard card, IList<ClientCard> cards)
    {
        return card != null && card.Id != 0 && cards.Count(c => c != null &&
            c.Location == CardLocation.Grave && c.Id == card.Id) > 1;
    }

    private bool HasRitualMonsterSearchTarget()
    {
        return Bot.HasInDeck(CardId.BlackLusterSoldierSoldierOfLightAndDarkness) ||
            Bot.HasInDeck(CardId.MagicianOfDarkChaosBlackChaos) ||
            Bot.HasInDeck(CardId.SkullArchfiendOfChaos) ||
            Bot.HasInDeck(CardId.BlackSkullDragonTheArchfiendDragonOfUnity) ||
            Bot.HasInDeck(CardId.BlackChaos) ||
            Bot.HasInDeck(CardId.CelticMystic) ||
            Bot.HasInDeck(CardId.Griffoh);
    }

    private List<ClientCard> GetRitualRecycleCandidates()
    {
        return LimitSkullArchfiendRitualCopies(Bot.Graveyard.Concat(Bot.Banished)
            .Concat(Enemy.Graveyard).Concat(Enemy.Banished)
            .Where(IsSkullArchfiendRecycleCandidate)
            );
    }

    private List<ClientCard> LimitSkullArchfiendRitualCopies(
        IEnumerable<ClientCard> source)
    {
        List<ClientCard> candidates = source.Where(c => c != null).ToList();
        ClientCard ritual = candidates.FirstOrDefault(c => c.IsCode(
            CardId.LightAndDarknessRitual));

        if (ritual == null)
            return candidates;

        // Skull Archfiend may recover three cards, but this strategy never
        // returns more than one copy of Light and Darkness Ritual in the
        // same activation. This is especially important when two copies
        // are both in our Graveyard.
        return candidates.Where(c => !c.IsCode(CardId.LightAndDarknessRitual) ||
            c == ritual).ToList();
    }

    private bool IsSkullArchfiendRecycleCandidate(ClientCard card)
    {
        if (card == null || card.Id == 0 ||
            card.IsCode(CardId.SkullArchfiendOfChaos) ||
            IsOwnGraveyardRitualMonster(card))
            return false;

        // Preserve the last copy of Light and Darkness Ritual in the
        // Graveyard. It may be returned by Skull Archfiend only when two
        // copies are already present there.
        if (card.IsCode(CardId.LightAndDarknessRitual) &&
            Bot.Graveyard.Count(c => c != null &&
                c.IsCode(CardId.LightAndDarknessRitual)) < 2)
            return false;

        return true;
    }

    private bool IsSkullArchfiendReturnPending(ClientCard card)
    {
        if (card == null)
            return false;

        if (_pendingLightAndDarknessReturnCards.Contains(card))
            return true;

        // The return card is selected during resolution, but Skull
        // Archfiend can be offered its Graveyard effect while the chain
        // is still being built. Until the selection is known, conservatively
        // reserve Skull whenever our Graveyard Ritual effect is pending.
        return Duel.CurrentChainInfo.Any(chain => chain != null &&
            chain.ActivatePlayer == 0 &&
            chain.IsActivateCode(CardId.LightAndDarknessRitual) &&
            chain.HasLocation(CardLocation.Grave));
    }
}
