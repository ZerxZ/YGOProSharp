namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private TurnPlanStep GetTurnPlanStep()
    {
        if (!IsOwnMainPhase())
            return TurnPlanStep.None;
        if (ownTurnCount == 1)
            return GetOpeningPlanStep();
        if (ownTurnCount >= 2)
            return GetRecoveryPlanStep();
        return TurnPlanStep.None;
    }

    private TurnPlanStep GetOpeningPlanStep()
    {
        if (openingReturnPending)
            return TurnPlanStep.OpeningPolisReturnPending;

        if (!openingPairReturned)
        {
            if (IsEnneapolisOnField() && PendulumScaleCount() >= 2
                && !enneapolisReturnAttempted)
                return TurnPlanStep.OpeningPolisReturn;

            if (GetUnusedSearchScales().Any()
                && pendulumSearchAttempted.Count < 2)
                return TurnPlanStep.OpeningPreSearch;

            if (!ShouldPrioritizeBoardOverScales() && PendulumScaleCount() < 2
                && (GetPreFieldScaleCandidates().Any()
                    || Bot.HasInHand(CardId.Release) && ShouldUseReleaseForScale()))
                return TurnPlanStep.OpeningPreScale;

            if (!IsEnneapolisOnField()
                && (Bot.HasInHand(CardId.Reset) || Bot.HasInHand(CardId.Enneapolis)))
                return TurnPlanStep.OpeningFieldAccess;

            return GetOpeningFinishStep();
        }

        if (NeedPostReturnSearch() && postReturnSearchAttempts < 2)
        {
            if (GetUnusedSearchScales().Any())
                return TurnPlanStep.OpeningPostSearch;
            if (!ShouldPrioritizeBoardOverScales() && PendulumScaleCount() < 2
                && (GetPostReturnScaleCandidates().Any()
                    || Bot.HasInHand(CardId.Release) && ShouldUseReleaseForScale()))
                return TurnPlanStep.OpeningPostSearch;
        }

        if (!reverthMainAttempted && Bot.HasInHand(CardId.Reverth)
            && BuildSafeReverthSelection(GetReverthEligibleVisibleCards()).Count > 0)
            return TurnPlanStep.OpeningReverth;

        return GetOpeningFinishStep();
    }

    private TurnPlanStep GetOpeningFinishStep()
    {
        if (NeedsBoardAnchor() && Bot.Hand.Any(IsEnneacraftMonster))
            return TurnPlanStep.OpeningBoard;
        if (OpenMonsterZones() > 0 && GetDeployableHandMonsters().Any())
            return TurnPlanStep.OpeningBoard;
        if (PendulumScaleCount() < 2 && GetFinalScaleCandidates().Any())
            return TurnPlanStep.OpeningFinalScales;
        return TurnPlanStep.Complete;
    }

    private TurnPlanStep GetRecoveryPlanStep()
    {
        if (NeedsBoardAnchor() && Bot.Hand.Any(IsEnneacraftMonster))
            return TurnPlanStep.RecoveryBoard;

        if (recoveryReturnResolved)
            return GetRecoveryFinishStep();

        if (!recoveryFlipStarted)
        {
            if (NeedRecoverySearch())
            {
                if (GetUnusedSearchScales().Any())
                    return TurnPlanStep.RecoverySearch;
                if (!ShouldPrioritizeBoardOverScales() && PendulumScaleCount() < 2
                    && (GetRecoverySearchScaleCandidates().Any()
                        || Bot.HasInHand(CardId.Release) && ShouldUseReleaseForScale()))
                    return TurnPlanStep.RecoveryScale;
            }

            if (!reverthMainAttempted && Bot.HasInHand(CardId.Reverth)
                && NeedReverthRecovery()
                && BuildSafeReverthSelection(GetReverthEligibleVisibleCards()).Count > 0)
                return TurnPlanStep.RecoveryReverth;

            if (!IsEnneapolisOnField()
                && (Bot.HasInHand(CardId.Reset) || Bot.HasInHand(CardId.Enneapolis)))
                return TurnPlanStep.RecoveryFieldAccess;

            if (!ShouldPrioritizeBoardOverScales() && PendulumScaleCount() < 2
                && GetRecoveryRouteScaleCandidates().Any())
                return TurnPlanStep.RecoveryScale;
        }

        if (GetFlippableFacedownEnneacraftMonsters().Any())
            return TurnPlanStep.RecoveryFlip;

        if (GetFaceupEnneacraftMonsters().Any() && IsEnneapolisOnField()
            && !enneapolisReturnAttempted)
            return TurnPlanStep.RecoveryPolisReturn;

        return GetRecoveryFinishStep();
    }

    private TurnPlanStep GetRecoveryFinishStep()
    {
        if (NeedsBoardAnchor() && Bot.Hand.Any(IsEnneacraftMonster))
            return TurnPlanStep.RecoveryBoard;
        if (OpenMonsterZones() > 0 && GetDeployableHandMonsters().Any())
            return TurnPlanStep.RecoveryBoard;
        if (PendulumScaleCount() < 2 && GetFinalScaleCandidates().Any())
            return TurnPlanStep.RecoveryFinalScales;
        return TurnPlanStep.Complete;
    }

    private bool NeedPostReturnSearch()
    {
        return MissingCoreIds().Count > 0 || !Bot.HasInHand(CardId.Reverth);
    }

    private bool NeedRecoverySearch()
    {
        if (MissingCoreIds().Count > 0)
            return true;
        if (!IsEnneapolisOnField() && !Bot.HasInHand(CardId.Enneapolis)
            && !Bot.HasInHand(CardId.Reset))
            return true;
        if (!Bot.HasInHand(CardId.Reverth) && NeedReverthRecovery())
            return true;
        return false;
    }

    private bool NeedReverthRecovery()
    {
        if (MissingCoreIds().Count > 0)
            return true;
        if (GetFaceupLevel9SpellZoneCards().Any())
            return true;
        return BuildSafeReverthSelection(GetReverthEligibleVisibleCards()).Count >= 2;
    }

    private bool ShouldUseReleaseForScale()
    {
        if (releaseMainAttempted || ShouldPrioritizeBoardOverScales())
            return false;
        if (PendulumScaleCount() >= 2)
            return false;
        if (!HasFreshLevel1SearchId())
            return false;

        if (ownTurnCount == 1)
        {
            if (!openingPairReturned)
                return pendulumSearchAttempted.Count < 2 && !GetPreFieldScaleCandidates().Any();
            return postReturnSearchAttempts < 2 && NeedPostReturnSearch()
                && !GetPostReturnScaleCandidates().Any();
        }

        if (ownTurnCount >= 2 && !recoveryFlipStarted)
            return NeedRecoverySearch() && !GetRecoverySearchScaleCandidates().Any();

        return false;
    }

    private bool NeedLevel1Resource()
    {
        if (ownTurnCount == 1)
            return openingPairReturned && !reverthMainAttempted
                && postReturnSearchAttempts < 2 && NeedPostReturnSearch();
        return ownTurnCount >= 2 && (NeedRecoverySearch() || PendulumScaleCount() < 2);
    }

    private bool HasFreshLevel1SearchId()
    {
        return Level1Ids.Any(id => !pendulumSearchAttempted.Contains(id));
    }

    private bool IsFreshLevel1SearchCard(ClientCard card)
    {
        return card != null && IsLevel1(card.Id)
            && !pendulumSearchAttempted.Contains(card.Id);
    }
}
