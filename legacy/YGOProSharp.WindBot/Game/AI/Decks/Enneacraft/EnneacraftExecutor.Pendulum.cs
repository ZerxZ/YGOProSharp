namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private bool Level1PendulumSearch()
    {
        if (Card == null || !IsLevel1(Card.Id) || !IsPendulumScale(Card))
            return false;
        if (ActivateDescription != Util.GetStringId(Card.Id, 0))
            return false;
        if (!IsOwnMainPhase() || Bot.LifePoints <= 900
            || pendulumSearchAttempted.Contains(Card.Id))
            return false;

        TurnPlanStep step = GetTurnPlanStep();
        if (step != TurnPlanStep.OpeningPreSearch
            && step != TurnPlanStep.OpeningPostSearch
            && step != TurnPlanStep.RecoverySearch)
            return false;

        desiredSearchId = ChoosePendulumSearchTarget(Card.Id);
        selectionMode = SelectionMode.RevealThree;
        pendulumSearchAttempted.Add(Card.Id);
        if (step == TurnPlanStep.OpeningPostSearch)
            postReturnSearchAttempts++;
        searchResolutionPending = true;
        searchResolutionSourceId = Card.Id;
        searchResolutionMovedId = 0;
        searchResolutionSourceCard = Card;
        return true;
    }

    private bool RoutePendulumPlacement()
    {
        if (!IsOwnMainPhase() || !IsPendulumPlacementPrompt(Card)
            || Card == null || !IsLevel1(Card.Id)
            || PendulumScaleCount() >= 2 || ShouldPrioritizeBoardOverScales())
            return false;
        if (Object.ReferenceEquals(Card, GetProtectedBoardAnchor(Bot.Hand)))
            return false;

        TurnPlanStep step = GetTurnPlanStep();
        if (step != TurnPlanStep.OpeningPreScale
            && step != TurnPlanStep.OpeningPostSearch
            && step != TurnPlanStep.RecoveryScale)
            return false;

        List<ClientCard> candidates;
        if (step == TurnPlanStep.OpeningPreScale)
            candidates = GetPreFieldScaleCandidates();
        else if (step == TurnPlanStep.OpeningPostSearch)
            candidates = GetPostReturnScaleCandidates();
        else
            candidates = GetRecoveryRouteScaleCandidates();

        if (candidates.Count == 0 || !Object.ReferenceEquals(candidates[0], Card))
            return false;

        unresolvedRouteScalePlacements.Add(Card);
        return true;
    }

    private IList<ClientCard> SelectScaleFromDeck(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> selected = cards.Where(IsFreshLevel1SearchCard)
            .OrderBy(RouteScalePriority)
            .Take(1)
            .ToList();
        if (selected.Count == 0)
        {
            selected = cards.Where(c => c != null && IsLevel1(c.Id))
                .OrderBy(c => pendulumSearchAttempted.Contains(c.Id) ? 1 : 0)
                .ThenBy(RouteScalePriority)
                .Take(1)
                .ToList();
        }
        if (selected.Count == 0)
            selected.Add(cards[0]);
        if (selected.Count > 0)
            unresolvedRouteScalePlacements.Add(selected[0]);
        return selected;
    }

    private IList<ClientCard> SelectRecoverFromExtra(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> selected = cards.Where(IsFreshLevel1SearchCard)
            .OrderBy(RouteScalePriority)
            .Take(1)
            .ToList();
        if (selected.Count == 0)
        {
            selected = cards.Where(c => c != null && IsLevel1(c.Id))
                .OrderBy(c => pendulumSearchAttempted.Contains(c.Id) ? 1 : 0)
                .ThenBy(RouteScalePriority)
                .Take(1)
                .ToList();
        }
        if (selected.Count == 0)
            selected.Add(cards[0]);
        releaseGraveSelectionMade = selected.Count > 0;
        return selected;
    }
}
