namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private bool Level1ReactiveEffect()
    {
        if (Card == null || !IsLevel1(Card.Id)
            || Card.Location != CardLocation.MonsterZone || !Card.IsFacedown())
            return false;
        if (ActivateDescription != Util.GetStringId(Card.Id, 2))
            return false;

        selectionMode = SelectionMode.SearchOne;
        desiredSearchId = ChooseReactiveSearchTarget();
        searchResolutionPending = true;
        searchResolutionSourceId = Card.Id;
        searchResolutionMovedId = 0;
        searchResolutionSourceCard = Card;
        return true;
    }

    private bool Level9ReactiveEffect()
    {
        if (Card == null || !IsLevel9(Card.Id)
            || Card.Location != CardLocation.MonsterZone || !Card.IsFacedown())
            return false;
        if (ActivateDescription != Util.GetStringId(Card.Id, 2))
            return false;

        if (Card.IsCode(CardId.Aiza))
            selectionMode = SelectionMode.AizaReturn;
        if (Card.IsCode(CardId.Asta))
            pendingAstaOptionalBanish = true;

        return true;
    }

    private bool Level9PendulumEffect()
    {
        if (Card == null || !IsLevel9(Card.Id) || !IsPendulumScale(Card)
            || ActivateDescription != Util.GetStringId(Card.Id, 0))
            return false;
        if (!Enemy.GetMonsters().Any())
            return false;

        selectionMode = SelectionMode.EnemyMonster;
        return true;
    }

    private bool ResetGraveEffect()
    {
        if (Card == null || !Card.IsCode(CardId.Reset)
            || Card.Location != CardLocation.Grave
            || ActivateDescription != Util.GetStringId(CardId.Reset, 1))
            return false;
        if (PendulumScaleCount() == 0
            || !GetFaceupEnneacraftMonsters().Any())
            return false;

        selectionMode = SelectionMode.ResetSetFaceup;
        return true;
    }

    private bool ReverthGraveEffect()
    {
        if (Card == null || !Card.IsCode(CardId.Reverth)
            || Card.Location != CardLocation.Grave)
            return false;
        bool canSet = OpenMonsterZones() > 0 && Bot.Hand.Any(IsEnneacraftMonster);
        bool canFlip = GetFacedownEnneacraftMonsters().Any();
        if (!canSet && !canFlip)
            return false;

        optionMode = OptionMode.ReverthGrave;
        reverthGravePending = true;
        return true;
    }

    private bool EnneapolisPostFlipEffect()
    {
        if (Card == null || !Card.IsCode(CardId.Enneapolis)
            || !IsCurrentFieldSpell(Card)
            || (ActivateDescription != -1
                && ActivateDescription != Util.GetStringId(CardId.Enneapolis, 1)))
            return false;

        if (Duel.Player == 0 && ownTurnCount >= 2 && recoveryFlipStarted)
            return false;

        return true;
    }

    private bool EnneapolisMainEffect()
    {
        if (Card == null || !Card.IsCode(CardId.Enneapolis))
            return false;

        if (!IsCurrentFieldSpell(Card) || Card.IsFacedown())
        {
            if (!IsSpellActivationFromHandOrSet(Card) || IsEnneapolisOnField())
                return false;
            if (!IsOwnMainPhase())
                return false;
            TurnPlanStep fieldStep = GetTurnPlanStep();
            if (fieldStep != TurnPlanStep.OpeningFieldAccess
                && fieldStep != TurnPlanStep.RecoveryFieldAccess)
                return false;

            return true;
        }

        if (ActivateDescription != Util.GetStringId(CardId.Enneapolis, 0)
            || !IsOwnMainPhase() || enneapolisReturnAttempted)
            return false;

        TurnPlanStep plan = GetTurnPlanStep();
        if (plan == TurnPlanStep.OpeningPolisReturn)
        {
            enneapolisReturnAttempted = true;
            openingReturnPending = true;
            openingReturnExpected.Clear();
            openingReturnMovedCount = 0;
            selectionMode = SelectionMode.EnneapolisOpeningReturn;
            return true;
        }

        if (plan == TurnPlanStep.RecoveryPolisReturn)
        {
            enneapolisReturnAttempted = true;
            recoveryReturnPending = true;
            recoveryReturnResolved = false;
            selectionMode = SelectionMode.EnneapolisRecoveryReturn;
            return true;
        }

        return false;
    }

    private bool ReleaseEffect()
    {
        if (Card == null || !Card.IsCode(CardId.Release))
            return false;

        if (Card.Location == CardLocation.Grave
            && ActivateDescription == Util.GetStringId(CardId.Release, 1))
        {
            if (!IsOwnMainPhase() || releaseGravePending || !NeedLevel1Resource())
                return false;
            if (NeedsBoardAnchor() && Bot.Hand.Any(IsEnneacraftMonster))
                return false;
            TurnPlanStep graveStep = GetTurnPlanStep();
            if (graveStep != TurnPlanStep.OpeningPostSearch
                && graveStep != TurnPlanStep.RecoverySearch
                && graveStep != TurnPlanStep.RecoveryScale)
                return false;

            releaseGravePending = true;
            releaseGraveSelectionMade = false;
            selectionMode = SelectionMode.RecoverFromExtra;
            return true;
        }

        if (!IsSpellActivationFromHandOrSet(Card)
            || ActivateDescription != Util.GetStringId(CardId.Release, 0))
            return false;
        if (!IsOwnMainPhase() || releaseMainAttempted || PendulumScaleCount() >= 2
            || ShouldPrioritizeBoardOverScales())
            return false;
        TurnPlanStep mainStep = GetTurnPlanStep();
        if (mainStep != TurnPlanStep.OpeningPreScale
            && mainStep != TurnPlanStep.OpeningPostSearch
            && mainStep != TurnPlanStep.RecoveryScale)
            return false;
        if (!ShouldUseReleaseForScale())
            return false;

        releaseMainAttempted = true;
        selectionMode = SelectionMode.ScaleFromDeck;
        return true;
    }

    private bool ResetMainEffect()
    {
        if (Card == null || !Card.IsCode(CardId.Reset)
            || !IsSpellActivationFromHandOrSet(Card)
            || ActivateDescription != Util.GetStringId(CardId.Reset, 0))
            return false;
        if (!IsOwnMainPhase() || resetMainAttempted || IsEnneapolisOnField())
            return false;
        if (GetTurnPlanStep() != TurnPlanStep.OpeningFieldAccess
            && GetTurnPlanStep() != TurnPlanStep.RecoveryFieldAccess)
            return false;

        resetMainAttempted = true;
        selectionMode = SelectionMode.EnneapolisFromDeckOrGrave;
        return true;
    }

    private bool ReverthMainEffect()
    {
        if (Card == null || !Card.IsCode(CardId.Reverth)
            || !IsSpellActivationFromHandOrSet(Card)
            || ActivateDescription != Util.GetStringId(CardId.Reverth, 0))
            return false;
        if (!IsOwnMainPhase() || reverthMainAttempted)
            return false;

        IList<ClientCard> safe = BuildSafeReverthSelection(GetReverthEligibleVisibleCards());
        if (safe.Count == 0)
            return false;

        TurnPlanStep plan = GetTurnPlanStep();
        if (plan != TurnPlanStep.OpeningReverth
            && plan != TurnPlanStep.RecoveryReverth)
            return false;

        reverthMainAttempted = true;
        selectionMode = SelectionMode.ReverthShuffle;
        return true;
    }
}
