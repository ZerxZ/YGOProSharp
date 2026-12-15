namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private IList<ClientCard> SelectMindShuffleCard(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.AddToHand)
            return SelectMindShuffleSearchCard(cards, min, max);
        if (hint == HintMsg.SpSummon)
            return SelectMindShuffleSummonMonster(cards, min, max);
        if (hint == HintMsg.Discard)
            return SelectMindShuffleDiscardCards(cards, min, max);
        if (hint == HintMsg.ReturnToHand)
            return SelectMindShuffleReturn(prompt);
        return null;
    }

    private IList<ClientCard> SelectMindShuffleReturn(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> returnCandidates = cards
            .Where(IsMindShuffleReturnCandidate).ToList();
        bool magicianTargeted = returnCandidates.Any(c =>
            c.IsCode(CardId.MagicianOfDarkChaosBlackChaos) &&
            IsOpponentTargetedByCurrentChain(c));
        if (IsMindShuffleProtectionThreat() && !magicianTargeted)
        {
            returnCandidates = returnCandidates.Where(c =>
                !c.IsCode(CardId.MagicianOfDarkChaosBlackChaos)).ToList();
        }
        returnCandidates = returnCandidates
            .OrderByDescending(IsOpponentTargetedByCurrentChain)
            .ThenByDescending(WasCardActivatedThisTurn)
            .ThenBy(GetMindShuffleReturnPriority)
            .ToList();
        IList<ClientCard> selected = SelectCount(returnCandidates, cards,
            min, max, 1);
        _pendingMindShuffleReturnCards.Clear();
        if (selected != null)
        {
            foreach (ClientCard selectedCard in selected)
            {
                if (selectedCard != null)
                    _pendingMindShuffleReturnCards.Add(selectedCard);
            }
        }
        return selected;
    }

    private IList<ClientCard> SelectMindShuffleSummonMonster(IList<ClientCard> cards,
        int min, int max)
    {
        ClientCard returnTarget = GetMindShuffleReturnTarget();
        bool allowUsedTargets = returnTarget != null &&
            IsOpponentTargetedByCurrentChain(returnTarget);
        List<int> summonOrder = GetMindShuffleSummonOrderForCurrentChain();
        List<ClientCard> ordered = new List<ClientCard>();
        foreach (int id in summonOrder)
        {
            ordered.AddRange(cards.Where(c => c != null &&
                c.Location == CardLocation.Hand && c.IsCode(id) &&
                (allowUsedTargets || !WasCardActivatedThisTurn(c)) &&
                (returnTarget == null || !c.IsCode(returnTarget.Id)) &&
                !ordered.Contains(c)));
        }
        ordered.AddRange(cards.Where(c => c != null && c.Location == CardLocation.Hand &&
            c.IsMonster() && (allowUsedTargets || !WasCardActivatedThisTurn(c)) &&
            (returnTarget == null || !c.IsCode(returnTarget.Id)) &&
            !ordered.Contains(c)));

        IList<ClientCard> selected = SelectCount(ordered, cards, min, max, 1);
        if (selected != null && selected.Count > 0)
            _pendingMindShuffleSummonId = selected[0].Id;
        return selected;
    }

    private IList<ClientCard> SelectMindShuffleSearchCard(IList<ClientCard> cards,
        int min, int max)
    {
        if (!ShouldUseMindShuffleFallback())
        {
            IList<ClientCard> skull = SelectHandMissingIds(cards, min, max,
                CardId.SkullArchfiendOfChaos);
            if (skull != null)
                return skull;
        }

        IList<ClientCard> fallback = SelectHandMissingIds(cards, min, max,
            CardId.BlackSkullDragonTheArchfiendDragonOfUnity,
            CardId.MagicianOfDarkChaosBlackChaos,
            CardId.BlackLusterSoldierSoldierOfLightAndDarkness,
            CardId.BlackChaos, CardId.CelticMystic, CardId.Griffoh);
        if (fallback != null)
            return fallback;

        return SelectRitualMonster(cards, min, max);
    }

    private IList<ClientCard> SelectMindShuffleDiscardCards(IList<ClientCard> cards,
        int min, int max)
    {
        List<ClientCard> ordered = new List<ClientCard>();
        if (!ShouldUseMindShuffleFallback())
        {
            ordered.AddRange(cards.Where(c => c != null &&
                c.IsCode(CardId.SkullArchfiendOfChaos)));
            ordered.AddRange(GetOrderedDiscardCards(cards)
                .Where(c => !ordered.Contains(c)));
        }
        else
        {
            ordered.AddRange(cards.Where(c => c != null &&
                c.IsCode(CardId.MulcharmyPurulia)));
            ordered.AddRange(cards.Where(c => IsDuplicateInSelection(c, cards))
                .Where(c => !ordered.Contains(c)));
            ordered.AddRange(cards.Where(c => c != null &&
                c.IsCode(CardId.TheWorldsGreatestGallantThief))
                .Where(c => !ordered.Contains(c)));
            ordered.AddRange(GetOrderedDiscardCards(cards)
                .Where(c => !ordered.Contains(c)));
        }

        if (ordered.Count == 0)
            return null;
        return Util.CheckSelectCount(ordered, cards, min, max);
    }

    private bool IsMindShuffleReturnCandidate(ClientCard card)
    {
        if (card == null || card.Controller != 0 || !card.IsFaceup())
            return false;

        // These are the only monsters that Mind Shuffle is allowed to
        // return in this deck. In particular, Gallant Thief and other
        // Extra Deck monsters must never be chosen. Fydraulis is the
        // intentional Extra Deck exception in the requested priority.
        return card.IsCode(CardId.FydraulisHarmonia,
            CardId.BlackSkullDragonTheArchfiendDragonOfUnity,
            CardId.BlackLusterSoldierSoldierOfLightAndDarkness,
            CardId.MagicianOfDarkChaosBlackChaos,
            CardId.BlackChaos);
    }

    private int GetMindShuffleReturnPriority(ClientCard card)
    {
        if (card == null)
            return 99;
        int priority = _mindShuffleReturnOrder.IndexOf(card.Id);
        return priority >= 0 ? priority : 99;
    }

    private void EnsureMindShufflePriorityOverride()
    {
        if (_mindShufflePriorityOverrideApplied || Duel.Player != 0 ||
            Duel.Turn == 1 || !Bot.Graveyard.Any(c => c.IsCode(CardId.LightAndDarknessRitual)))
            return;

        _mindShuffleSummonOrder.Remove(CardId.BlackChaos);
        _mindShuffleSummonOrder.Insert(0, CardId.BlackChaos);
        _mindShufflePriorityOverrideApplied = true;
    }

    private void ResetMindShuffleSummonOrder()
    {
        _mindShuffleSummonOrder.Clear();
        _mindShuffleSummonOrder.Add(CardId.MagicianOfDarkChaosBlackChaos);
        _mindShuffleSummonOrder.Add(CardId.BlackSkullDragonTheArchfiendDragonOfUnity);
        _mindShuffleSummonOrder.Add(CardId.BlackLusterSoldierSoldierOfLightAndDarkness);
        _mindShuffleSummonOrder.Add(CardId.BlackChaos);
    }

    private void MoveMindShuffleSummonToEnd(int cardId)
    {
        if (!_mindShuffleSummonOrder.Contains(cardId))
            return;
        _mindShuffleSummonOrder.Remove(cardId);
        _mindShuffleSummonOrder.Add(cardId);
    }

    private void ResetMindShuffleReturnOrder()
    {
        _mindShuffleReturnOrder.Clear();
        _mindShuffleReturnOrder.Add(CardId.FydraulisHarmonia);
        _mindShuffleReturnOrder.Add(CardId.BlackSkullDragonTheArchfiendDragonOfUnity);
        _mindShuffleReturnOrder.Add(CardId.BlackLusterSoldierSoldierOfLightAndDarkness);
        _mindShuffleReturnOrder.Add(CardId.MagicianOfDarkChaosBlackChaos);
        _mindShuffleReturnOrder.Add(CardId.BlackChaos);
    }

    private void MoveMindShuffleReturnToEnd(int cardId)
    {
        if (!_mindShuffleReturnOrder.Contains(cardId))
            return;
        _mindShuffleReturnOrder.Remove(cardId);
        _mindShuffleReturnOrder.Add(cardId);
    }
}
