namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private IList<ClientCard> SelectBlackChaosSupport(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        IList<ClientCard> selected = SelectPreferredIds(cards, min, max,
            CardId.MindShuffle);
        _pendingBlackChaosSupportSearch = false;
        if (selected != null)
            ReservePendingDeckSearch(selected);
        return selected;
    }

    private IList<ClientCard> SelectBrandedSupport(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        // 加手和盖放共用优先级，优先保留下一回合的干扰。
        return SelectPreferredIds(cards, min, max, CardId.TheFallenTheVirtuous)
            ?? SelectCount(cards.Where(c => c != null && c.HasSetcode(0x15d)), cards, min, max, 1);
    }

    private IList<ClientCard> SelectRitualMonster(IList<ClientCard> cards,
        int min, int max)
    {
        List<ClientCard> ordered = cards.Where(IsRitualMonster)
            .OrderBy(GetRitualMonsterPriority).ToList();
        return SelectCount(ordered, cards, min, max, 1);
    }

    private IList<ClientCard> SelectLightAndDarknessGraveCard(
        IList<ClientCard> cards, int min, int max)
    {
        return SelectPreferredIds(cards, min, max,
            CardId.BlackSkullDragonTheArchfiendDragonOfUnity,
            CardId.CelticMystic,
            CardId.SkullArchfiendOfChaos,
            CardId.MagicianOfDarkChaosBlackChaos,
            CardId.BlackLusterSoldierSoldierOfLightAndDarkness,
            CardId.LightAndDarknessRitual);
    }

    private IList<ClientCard> SelectGriffohSetCard(IList<ClientCard> cards,
        int min, int max)
    {
        // Griffoh's hand effect is specifically intended to establish
        // Mind Shuffle.  Having one copy in hand is not a reason to
        // skip the search: a second copy can be set from the Deck while
        // the hand copy remains available.  Only an already established
        // field copy, or no remaining Deck copy, allows the fallback
        // support cards to move ahead of Mind Shuffle.
        if (!HasPendingBlackChaosSupportSearch() &&
            !HasMindShuffleOnField() && Bot.HasInDeck(CardId.MindShuffle))
        {
            IList<ClientCard> mindShuffle = SelectCount(cards.Where(c =>
                c != null && c.IsCode(CardId.MindShuffle) &&
                !IsPendingDeckSearch(c)), cards, min, max, 1);
            if (mindShuffle != null)
            {
                ReservePendingDeckSearch(mindShuffle);
                return mindShuffle;
            }
        }

        if (HasPendingBlackChaosSupportSearch())
        {
            // Black Chaos was activated earlier in this same chain and
            // still needs Mind Shuffle for its own resolution. Let
            // Griffoh consume another legal support card first.
            int[] alternatives =
            {
                CardId.SpellShatteringSword
            };
            foreach (int id in alternatives)
            {
                if (IsSearchTargetUnavailable(id))
                    continue;

                IList<ClientCard> selected = SelectPreferredIds(cards,
                    min, max, id);
                if (selected != null)
                {
                    ReservePendingDeckSearch(selected);
                    return selected;
                }
            }

            // Black Chaos will consume the available Mind Shuffle when it
            // resolves later in this chain. If no different legal support
            // card remains, do not preselect the same Deck copy for both
            // effects.
            return null;
        }

        return SelectCommonRitualSupportCard(cards, min, max);
    }

    private bool HasPendingBlackChaosSupportSearch()
    {
        return _pendingBlackChaosSupportSearch;
    }

    private IList<ClientCard> SelectBlackSkullDragonSupportCard(
        IList<ClientCard> cards, int min, int max)
    {
        if (ShouldPrioritizeLightAndDarknessRitual())
        {
            IList<ClientCard> ritual = SelectPreferredIdPreferGrave(cards, min,
                max, CardId.LightAndDarknessRitual);
            if (ritual != null)
                return ritual;
        }

        int[] preferredIds =
        {
            CardId.MindShuffle,
            CardId.SpellShatteringSword,
            CardId.LightAndDarknessRitual
        };
        foreach (int id in preferredIds)
        {
            if (IsSearchTargetUnavailable(id))
                continue;

            IList<ClientCard> selected = SelectPreferredIdPreferGrave(cards,
                min, max, id);
            if (selected != null)
                return selected;
        }

        return null;
    }

    private IList<ClientCard> SelectRaggedRecordsSearchCard(IList<ClientCard> cards,
        int min, int max)
    {
        int[] preferredIds =
        {
            CardId.Griffoh,
            CardId.BlackChaos,
            CardId.CelticMystic,
            CardId.BlackSkullDragonTheArchfiendDragonOfUnity
        };

        // Prefer a card that is both unused this turn and absent from the
        // hand. If that combination is unavailable, keep the same two
        // criteria as the next tie-breakers before using the original
        // card-purpose order.
        List<ClientCard> ordered = cards.Where(c => c != null &&
                preferredIds.Contains(c.Id) && !IsPendingDeckSearch(c))
            .OrderBy(c =>
            {
                bool unused = !WasCardActivatedThisTurn(c);
                bool missingFromHand = !Bot.HasInHand(c.Id);
                if (unused && missingFromHand)
                    return 0;
                if (unused)
                    return 1;
                if (missingFromHand)
                    return 2;
                return 3;
            })
            .ThenBy(c => Array.IndexOf(preferredIds, c.Id))
            .ToList();
        if (ordered.Count > 0)
            return Util.CheckSelectCount(ordered, cards, min, max);

        return SelectRitualMonster(cards, min, max);
    }

    private IList<ClientCard> SelectCommonRitualSupportCard(IList<ClientCard> cards,
        int min, int max)
    {
        int[] preferredIds =
        {
            CardId.MindShuffle,
            CardId.SpellShatteringSword
        };

        foreach (int id in preferredIds)
        {
            if (IsSearchTargetUnavailable(id))
                continue;

            IList<ClientCard> selected = SelectPreferredIds(cards, min, max, id);
            if (selected != null)
            {
                ReservePendingDeckSearch(selected);
                return selected;
            }
        }

        return null;
    }

    private IList<ClientCard> SelectHandMissingIds(IList<ClientCard> cards,
        int min, int max, params int[] ids)
    {
        List<ClientCard> ordered = new List<ClientCard>();
        foreach (int id in ids)
        {
            if (Bot.HasInHand(id))
                continue;
            ordered.AddRange(cards.Where(c => c != null && c.IsCode(id) &&
                !IsPendingDeckSearch(c) &&
                !ordered.Contains(c)));
        }

        if (ordered.Count == 0)
            return null;
        return Util.CheckSelectCount(ordered, cards, min, max);
    }

    private bool IsDeckSearchSelectionHint(int hint)
    {
        return hint == HintMsg.AddToHand || hint == HintMsg.Set ||
            hint == HintMsg.ToField || hint == HintMsg.SpSummon;
    }

    private bool IsPendingDeckSearch(ClientCard card)
    {
        return card != null && card.Id != 0 &&
            (card.Location & CardLocation.Deck) != 0 &&
            _pendingDeckSearchIds.Contains(card.Id);
    }

    private void ReservePendingDeckSearch(IList<ClientCard> selected)
    {
        if (selected == null)
            return;

        foreach (ClientCard card in selected)
        {
            if (card != null && card.Id != 0 &&
                (card.Location & CardLocation.Deck) != 0)
                _pendingDeckSearchIds.Add(card.Id);
        }
    }
}
