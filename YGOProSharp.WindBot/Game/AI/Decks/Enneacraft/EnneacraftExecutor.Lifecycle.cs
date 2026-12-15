namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private const CardLocation ReturnZones = CardLocation.Onfield | CardLocation.PendulumZone | CardLocation.FieldZone;

    private void TrackScaleDeparture(ClientCard card, CardLocation from, CardLocation to)
    {
        const CardLocation scales = CardLocation.SpellZone | CardLocation.PendulumZone;
        if ((from & scales) == 0 || (to & scales) != 0 || !unresolvedRouteScalePlacements.Remove(card))
            return;

        // 先判断是否为计划内的回手，再由 TrackHandArrival 扣除同名卡的待回手张数。
        bool expected = openingReturnPending && (from & ReturnZones) != 0 && (to & CardLocation.Hand) != 0
            && openingReturnExpected.GetValueOrDefault(card.Id) > 0;
        if (IsOwnMainPhase() && !expected)
            RegisterScaleRouteInterruption(card);
    }

    private void TrackMonsterSet(ClientCard card, CardLocation from, CardLocation to)
    {
        bool inMonsterZone = (to & CardLocation.MonsterZone) != 0;
        if (card.Id != 0 && (from & CardLocation.Hand) != 0 && inMonsterZone && IsEnneacraftMonster(card))
            monstersSetThisTurn.Add(card);
        if ((from & CardLocation.MonsterZone) != 0 && !inMonsterZone)
            monstersSetThisTurn.Remove(card);
    }

    private void TrackHandArrival(ClientCard card, CardLocation from)
    {
        if (searchResolutionPending && card.Id != 0 && (from & CardLocation.Deck) != 0)
            searchResolutionMovedId = card.Id;
        if ((from & ReturnZones) != 0 && ConsumeReturn(openingReturnExpected, card.Id))
            openingReturnMovedCount++;
        if ((from & CardLocation.MonsterZone) != 0 && ConsumeReturn(recoveryReturnExpected, card.Id))
            recoveryReturnMovedCount++;
    }

    private static bool ConsumeReturn(Dictionary<int, int> expected, int id)
    {
        if (!expected.TryGetValue(id, out int count) || count <= 0) return false;
        expected[id] = count - 1;
        return true;
    }

    public override bool OnSelectHand()
    {
        return true;
    }

    public override void OnNewTurn()
    {
        if (Duel.Player == 0)
        {
            ownTurnCount++;
            monstersSetThisTurn.Clear();
            resetMainAttempted = false;
            enneapolisReturnAttempted = false;
            reverthMainAttempted = false;
            releaseMainAttempted = false;
            releaseGravePending = false;
            releaseGraveSelectionMade = false;
            recoveryFlipStarted = false;
            recoveryReturnPending = false;
            recoveryReturnResolved = false;
            recoveryReturnExpected.Clear();
            recoveryReturnMovedCount = 0;
            openingReturnPending = false;
            scaleRouteInterruptions = 0;
            scaleRouteAborted = false;
            unresolvedRouteScalePlacements.Clear();
            searchResolutionPending = false;
            searchResolutionSourceId = 0;
            searchResolutionMovedId = 0;
            searchResolutionSourceCard = null;
            recoveryHadFacedownAtTurnStart = ownTurnCount >= 2
                && GetFacedownEnneacraftMonsters().Any();

            if (ownTurnCount == 1)
            {
                openingPairReturned = false;
                postReturnSearchAttempts = 0;
                openingReturnExpected.Clear();
                openingReturnMovedCount = 0;
            }
        }

        pendulumSearchAttempted.Clear();
        selectionMode = SelectionMode.None;
        optionMode = OptionMode.None;
        desiredSearchId = 0;
        pendingAstaOptionalBanish = false;
        pendingTritoSpecialSet = false;
        reverthGravePending = false;

        base.OnNewTurn();
    }

    public override void OnChaining(int player, ClientCard card)
    {
        if (player == 1 && card != null && card.Id != 0)
        {
            AddEnemyGraveBehaviorScore(card.Id, 8);

            if ((card.Location & CardLocation.Grave) != 0)
                AddEnemyGraveBehaviorScore(card.Id, 220);
            else if ((card.Location & CardLocation.Removed) != 0)
                AddEnemyGraveBehaviorScore(card.Id, 240);
        }

        base.OnChaining(player, card);
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation,
        int currentControler, int currentLocation)
    {
        TrackEnemyGraveBehavior(card, previousControler, previousLocation,
            currentControler, currentLocation);
        if (card != null && previousControler == 0)
        {
            var from = (CardLocation)previousLocation;
            var to = currentControler == 0 ? (CardLocation)currentLocation : (CardLocation)0;
            TrackScaleDeparture(card, from, to);
            TrackMonsterSet(card, from, to);
            if ((to & CardLocation.Hand) != 0)
                TrackHandArrival(card, from);
        }
        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }

    public override void OnChainEnd()
    {
        if (openingReturnPending)
        {
            if (openingReturnMovedCount >= 2)
            {
                openingPairReturned = true;
            }
            else
            {
                openingPairReturned = false;
                enneapolisReturnAttempted = false;
                scaleRouteAborted = true;
            }

            openingReturnPending = false;
            openingReturnExpected.Clear();
            openingReturnMovedCount = 0;
        }

        if (recoveryReturnPending)
        {
            recoveryReturnResolved = recoveryReturnMovedCount > 0;
            recoveryReturnPending = false;
            recoveryReturnExpected.Clear();
            recoveryReturnMovedCount = 0;
        }

        if (searchResolutionPending)
        {
            if (searchResolutionMovedId != 0)
                unresolvedRouteScalePlacements.Remove(searchResolutionSourceCard);
            searchResolutionPending = false;
            searchResolutionSourceId = 0;
            searchResolutionMovedId = 0;
            searchResolutionSourceCard = null;
        }

        if (releaseGravePending)
        {
            releaseGravePending = false;
            releaseGraveSelectionMade = false;
        }

        selectionMode = SelectionMode.None;
        desiredSearchId = 0;
        optionMode = OptionMode.None;
        pendingAstaOptionalBanish = false;
        pendingTritoSpecialSet = false;
        reverthGravePending = false;
        base.OnChainEnd();
    }
}
