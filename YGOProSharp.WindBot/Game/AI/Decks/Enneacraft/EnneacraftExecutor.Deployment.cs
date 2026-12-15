namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private bool HandSpecialSetEffect()
    {
        if (Card == null || !IsEnneacraftMonster(Card)
            || Card.Location != CardLocation.Hand
            || ActivateDescription != Util.GetStringId(Card.Id, 1))
            return false;
        TurnPlanStep plan = GetTurnPlanStep();
        if (!IsOwnMainPhase() || OpenMonsterZones() <= 0
            || (plan != TurnPlanStep.OpeningBoard
                && plan != TurnPlanStep.RecoveryBoard))
            return false;
        if (!GetDeployableHandMonsters().Any())
            return false;

        selectionMode = SelectionMode.SpecialSet;
        return true;
    }

    private bool OwnTurnFlip()
    {
        if (Card == null || !IsOwnMainPhase() || ownTurnCount < 2
            || Card.Location != CardLocation.MonsterZone
            || !Card.IsFacedown() || !IsEnneacraftMonster(Card)
            || monstersSetThisTurn.Contains(Card)
            || recoveryReturnResolved)
            return false;
        if (GetTurnPlanStep() != TurnPlanStep.RecoveryFlip)
            return false;

        recoveryFlipStarted = true;
        return true;
    }

    private bool FinalPendulumPlacement()
    {
        if (!IsOwnMainPhase() || !IsPendulumPlacementPrompt(Card)
            || Card == null || !IsLevel1(Card.Id)
            || PendulumScaleCount() >= 2)
            return false;
        if (Object.ReferenceEquals(Card, GetProtectedBoardAnchor(Bot.Hand)))
            return false;

        TurnPlanStep plan = GetTurnPlanStep();
        if (plan != TurnPlanStep.OpeningFinalScales
            && plan != TurnPlanStep.RecoveryFinalScales)
            return false;

        List<ClientCard> candidates = GetFinalScaleCandidates();
        if (candidates.Count == 0 || !Object.ReferenceEquals(candidates[0], Card))
            return false;

        unresolvedRouteScalePlacements.Add(Card);
        return true;
    }

    private bool FallbackMonsterSet()
    {
        if (Card == null || !IsOwnMainPhase() || !IsEnneacraftMonster(Card)
            || Card.Location != CardLocation.Hand || OpenMonsterZones() <= 0)
            return false;
        TurnPlanStep plan = GetTurnPlanStep();
        if (plan != TurnPlanStep.OpeningBoard
            && plan != TurnPlanStep.RecoveryBoard)
            return false;

        List<ClientCard> candidates = GetDeployableHandMonsters()
            .OrderBy(DeploymentPriority)
            .ToList();
        return candidates.Count > 0 && candidates[0].Id == Card.Id;
    }

    private IList<ClientCard> SelectFaceDownSPSummonMonster(IList<ClientCard> cards,
        int min, int max)
    {
        HashSet<ClientCard> deployable = new HashSet<ClientCard>(GetDeployableHandMonsters());
        List<ClientCard> selected = cards.Where(c => c != null && deployable.Contains(c))
            .OrderBy(DeploymentPriority)
            .Take(1)
            .ToList();
        if (selected.Count == 0)
        {
            selected = cards.Where(IsEnneacraftMonster)
                .OrderBy(DeploymentPriority)
                .Take(1)
                .ToList();
        }
        if (selected.Count == 0)
            selected.Add(cards[0]);
        return selected;
    }

    private IList<ClientCard> SelectResetSetTargets(IList<ClientCard> cards, int min, int max)
    {
        int count = Math.Min(max, Math.Max(min, PendulumScaleCount()));
        return cards.Where(c => c != null && c.Controller == 0
                && c.Location == CardLocation.MonsterZone && c.IsFaceup()
                && IsEnneacraftMonster(c))
            .OrderBy(DeploymentPriority)
            .Take(count)
            .ToList();
    }
}
