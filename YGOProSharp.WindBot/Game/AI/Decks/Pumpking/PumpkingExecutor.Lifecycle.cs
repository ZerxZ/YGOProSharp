namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private void ClearPendingSelections()
    {
        currentNegateCardList.Clear();
        selectedHublotXyzId = 0;
        selectedChangshiMillId = 0;
        selectedDeltaSendId = 0;
        pendingDeltaTokenFieldInstance = null;
        selectedFoolishBurialSendId = 0;
        selectedSamuelReviveId = 0;
        _pumpkingHand.Reset();
        doomkingOptionPending = false;
        doomkingPreferNegate = false;
        ClearVarudrasDestroyPlan();
        ClearSamuelInterruptPlan();
        mezukiReviveSelectionPending = false;
        reverieOverlaySelectionPending = false;
        mezukiLevel6ExtensionPending = false;
        eldlichHandSelectionPending = false;
        eldlichHandCostPromptCompleted = false;
        pendingEldlichGraveFieldCost = null;
        flyingMaryComebackPumpkingPending = false;
        callReviveSelectionPending = false;
        plannedCallReviveId = 0;
        pendingInfiniteImpermanenceTarget = null;
        samuelGraveRecycleSelectionPending = false;
        pendingUndyingTarget = null;
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation,
        int currentControler, int currentLocation)
    {
        if (card != null)
        {
            bool movedToOurMonsterZone = currentControler == 0
                && (currentLocation & (int)CardLocation.MonsterZone) != 0;
            bool movedToOurSpellZone = currentControler == 0
                && (currentLocation & (int)CardLocation.SpellZone) != 0;
            bool movedFromOurSpellZone = previousControler == 0
                && (previousLocation & (int)CardLocation.SpellZone) != 0;
            bool movedFromOurHand = previousControler == 0
                && (previousLocation & (int)CardLocation.Hand) != 0;
            bool movedToOurHand = currentControler == 0
                && (currentLocation & (int)CardLocation.Hand) != 0;
            bool movedToEnemyMonsterZone = currentControler == 1
                && (currentLocation & (int)CardLocation.MonsterZone) != 0;
            bool movedToEnemySpellZone = currentControler == 1
                && (currentLocation & (int)CardLocation.SpellZone) != 0;

            bool remainsOnEnemyFieldForSnapshot = currentControler == 1
                && ((currentLocation & (int)CardLocation.MonsterZone) != 0
                    || (currentLocation & (int)CardLocation.SpellZone) != 0);
            if (!remainsOnEnemyFieldForSnapshot || !card.IsFaceup())
            {
                opponentFaceupBeforeCurrentChain.RemoveAll(c =>
                    MatchesCard(c, card));
            }
            else if (movedToEnemyMonsterZone)
            {

                TrackOpponentFaceupMonsterAtOpenState(card);
            }

            if (card.IsCode(CardId.CallOfTheHaunted))
            {
                if (movedToOurSpellZone
                    && card.IsFacedown()
                    && _pumpkingHand.IsPending)
                {
                    freshSetCallByPumpkingInstance = card;
                }
                else if (MatchesCard(card, freshSetCallByPumpkingInstance)
                    && (!movedToOurSpellZone || !card.IsFacedown()))
                {
                    freshSetCallByPumpkingInstance = null;
                }
            }

            if (card.IsCode(CardId.DeltaOfInvitation))
            {
                if (movedToOurSpellZone && !movedFromOurSpellZone)
                    spentDeltaFieldInstance = null;
                else if (movedFromOurSpellZone && !movedToOurSpellZone)
                {
                    if (MatchesCard(card, spentDeltaFieldInstance))
                        spentDeltaFieldInstance = null;
                    if (MatchesCard(card, pendingDeltaTokenFieldInstance))
                        pendingDeltaTokenFieldInstance = null;
                }
            }

            if (movedToOurMonsterZone && IsDeltaToken(card))
            {
                spentDeltaFieldInstance = Bot.GetSpells().FirstOrDefault(c => c != null
                    && c.IsCode(CardId.DeltaOfInvitation)
                    && c.IsFaceup());
                if (spentDeltaFieldInstance != null)
                {
                    DebugRoute("MARK Delta field spent after Token instance seq="
                        + spentDeltaFieldInstance.Sequence);
                }
            }

            if (Duel.Player == 1 && movedToEnemyMonsterZone && card.IsFaceup())
            {
                freshEnemyMonster = card;
                freshEnemyFaceupCard = card;
                enemyCommitmentWindow = true;
                enemyCommitmentTurn = Duel.Turn;
                DebugRoute("COMMITMENT enemy monster=" + card.Id
                    + " atk=" + card.Attack);
                RecalculateStrategicPlan("enemy monster entered field");
            }
            else if (Duel.Player == 1 && movedToEnemySpellZone && card.IsFaceup())
            {
                freshEnemyFaceupCard = card;
                enemyCommitmentWindow = true;
                enemyCommitmentTurn = Duel.Turn;
                DebugRoute("COMMITMENT enemy face-up S/T=" + card.Id);
                RecalculateStrategicPlan("enemy face-up S/T entered field");
            }

            bool remainsOnEnemyField = currentControler == 1
                && ((currentLocation & (int)CardLocation.MonsterZone) != 0
                    || (currentLocation & (int)CardLocation.SpellZone) != 0);
            if ((MatchesCard(card, freshEnemyMonster)
                    || MatchesCard(card, freshEnemyFaceupCard))
                && !remainsOnEnemyField)
            {
                ClearEnemyCommitment("tracked card left opponent field");
            }
            if (MatchesCard(card, pendingSnakehairDisableTarget)
                && !remainsOnEnemyField)
            {
                pendingSnakehairDisableTarget = null;
            }
            if (MatchesCard(card, pendingMammothDestroyTarget)
                && !remainsOnEnemyField)
            {
                pendingMammothDestroyTarget = null;
            }

            if (movedToOurHand)
            {
                if (card.IsCode(CardId.PumpkingTheKingOfGraveGhosts,
                    CardId.Hublot,
                    CardId.EctoplasmicFortification))
                {
                    pumpkingStarterSeenThisDuel = true;
                }

                if (greatPumpkingSearchAttempted
                    && selectedGreatPumpkingSearchId != 0
                    && card.IsCode(selectedGreatPumpkingSearchId)
                    && (previousLocation & (int)CardLocation.Deck) != 0)
                {
                    greatPumpkingSearchResolved = true;
                    greatPumpkingSearchWindowPending = false;
                    DebugRoute("RESOLVED Great Pumpking search by move id=" + card.Id);
                }

                if (ashReplayLineActive
                    && card.IsCode(CardId.AshBlossom)
                    && (previousLocation & (int)CardLocation.MonsterZone) != 0)
                {
                    ashReplayLineActive = false;
                }
            }

            if (movedToOurMonsterZone)
            {
                if (movedFromOurHand && !card.IsSpecialSummoned)
                    summonCount = 0;

                if ((previousLocation & (int)CardLocation.Grave) != 0
                    && selectedSamuelReviveId != 0
                    && card.IsCode(selectedSamuelReviveId))
                {
                    samuelRevivedCardId = card.Id;
                    samuelReviveResolved = true;
                    plannedSamuelReviveResolved = pendingInterruptMode != InterruptMode.Hold;
                    samuelReviveSelectionPending = false;
                    pumpkingComboState = PumpkingComboState.SamuelRevived;
                    DebugRoute("RESOLVED Samuel revive by move id=" + card.Id);
                }

                if (IsHublot(card))
                {
                    if (movedFromOurHand && !card.IsSpecialSummoned)
                        summonCount = 0;
                    pumpkingStarterSeenThisDuel = true;
                    pumpkingComboState = PumpkingComboState.HublotSummoned;
                }
                else if (card.IsCode(CardId.PumpkingTheKingOfGraveGhosts))
                {
                    if ((previousLocation & (int)CardLocation.Grave) != 0)
                        pumpkingComboState = PumpkingComboState.PumpkingRevived;
                }
                else if (card.IsCode(CardId.ChangshiTheSpiridao))
                {
                    pumpkingComboState = PumpkingComboState.ChangshiSummoned;
                }
                else if (card.IsCode(CardId.OfficiatorOfDoomSamuel))
                {
                    pumpkingComboState = PumpkingComboState.SamuelSummoned;
                }
                else if (card.IsCode(CardId.PumpkingTheGreatGhostKing))
                {
                    pumpkingComboState = PumpkingComboState.GreatPumpkingSummoned;
                    greatPumpkingSearchWindowPending = true;
                    DebugRoute("OPEN Great Pumpking on-summon search window");
                }
                else if (card.IsCode(CardId.TheUndyingLegion))
                {
                    pumpkingComboState = PumpkingComboState.UndyingSummoned;
                }
                else if (card.IsCode(CardId.FallenAngelOfTheGoldenLand))
                {
                    eldlichRouteActive = true;
                    if (HasRecoverableEldlichForFlyingMary()
                        && Bot.HasInExtra(CardId.FlyingMary)
                        && CanAssemblePersistentFlyingMaryRoute())
                    {
                        eldlichRouteRank10CommitPending = true;
                        DebugRoute("COMMIT Fallen Angel route: Flying Mary then Rank 10 before generic fallback");
                    }
                }
                else if (card.IsCode(CardId.FlyingMary))
                {
                    eldlichRouteMarySummoned = true;
                    if (eldlichRouteActive
                        || HasRecoverableEldlichForFlyingMary())
                    {
                        eldlichRouteActive = true;
                        eldlichRouteRank10CommitPending = true;
                        DebugRoute("COMMIT Flying Mary route: finish Level 10 Xyz before Rank 6 fallback");
                    }
                }
                else if (card.IsCode(CardId.Varudras))
                {
                    if (eldlichRouteRank10CommitPending)
                        DebugRoute("RESOLVED Flying Mary Rank 10 line with Xyz=" + card.Id);
                    eldlichRouteRank10CommitPending = false;
                    eldlichRouteActive = false;
                    eldlichRouteMarySummoned = false;
                    flyingMaryEldlichReviveSelectionPending = false;
                }
            }

            if (Duel.Turn > 0 && (movedToOurMonsterZone || movedToOurHand))
                RecalculateStrategicPlan("our visible state changed");
        }

        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }

    public override void OnDraw(int player)
    {
        base.OnDraw(player);
        if (player == 0)
        {
            ObservePumpkingStarterState();
            RecalculateStrategicPlan("draw");
        }
    }

    public override void OnChainSolved(int chainIndex)
    {
        ChainInfo chain = Duel.GetCurrentSolvingChainInfo();
        bool solvingChainNegated = Duel.IsCurrentSolvingChainNegated();
        if (chain != null
            && chain.ActivateId == CardId.DeltaOfInvitation
            && solvingChainNegated)
        {
            pendingDeltaTokenFieldInstance = null;
        }
        if (chain != null && chain.ActivateController == 0 && !solvingChainNegated)
        {
            activatedThisTurn.Add(chain.ActivateId);

            if (chain.ActivateId == CardId.StareOfTheSnakeHair
                && chain.ActivateLocation == CardLocation.MonsterZone)
            {
                pendingSnakehairDisableTarget = null;
                DebugRoute("RESOLVED Snakehair pre-emptive disable");
            }

            if (chain.ActivateId == CardId.GreatMammothOfTheNetherworld)
            {
                pendingMammothDestroyTarget = null;
                DebugRoute("RESOLVED Mammoth pre-emptive destroy");
            }

            if (chain.ActivateId == CardId.DominusImpulse
                && chain.ActivateLocation == CardLocation.Hand)
            {
                dominusImpulseHandLock = true;
            }

            if (chain.ActivateId == CardId.StareOfTheSnakeHair
                && chain.ActivateLocation == CardLocation.Hand)
            {
                pumpkingComboState = PumpkingComboState.PreparingPumpking;
            }

            if (chain.ActivateId == CardId.EctoplasmicFortification)
            {
                ectoplasmicSearchUsed = true;
                if (Bot.HasInHand(CardId.PumpkingTheKingOfGraveGhosts))
                {
                    pumpkingSearchSucceeded = true;
                    pumpkingComboState = PumpkingComboState.PumpkingReady;
                }
                else if (HasHublotInHand())
                {
                    pumpkingStarterSeenThisDuel = true;
                    pumpkingComboState = PumpkingComboState.PreparingPumpking;
                }
            }

            if (chain.ActivateId == CardId.DeltaOfInvitation)
            {
                if (pendingDeltaTokenFieldInstance != null)
                {
                    spentDeltaFieldInstance = Bot.GetSpells().FirstOrDefault(c => c != null
                        && c.IsCode(CardId.DeltaOfInvitation)
                        && c.IsFaceup()
                        && MatchesCard(c, pendingDeltaTokenFieldInstance))
                        ?? Bot.GetSpells().FirstOrDefault(c => c != null
                            && c.IsCode(CardId.DeltaOfInvitation)
                            && c.IsFaceup());
                    pendingDeltaTokenFieldInstance = null;
                    if (spentDeltaFieldInstance != null)
                    {
                        DebugRoute("MARK Delta field spent after resolved Token effect seq="
                            + spentDeltaFieldInstance.Sequence);
                    }
                }

                if (selectedDeltaSendId == CardId.EldlichTheGoldenLord
                    && Bot.HasInGraveyard(CardId.EldlichTheGoldenLord))
                {
                    eldlichRouteActive = true;
                }
                else if (selectedDeltaSendId == CardId.DoomkingBalerdroch)
                {
                    eldlichRouteActive = false;
                }
            }

            if (IsHublotId(chain.ActivateId))
            {
                if (chain.ActivateDescription == Util.GetStringId(chain.ActivateId, 1))
                {
                    if (Bot.HasInHand(CardId.PumpkingTheKingOfGraveGhosts))
                        pumpkingSearchSucceeded = true;
                    pumpkingComboState = PumpkingComboState.HublotResolved;
                }
            }

            if (chain.ActivateId == CardId.EldlichTheGoldenLord
                && chain.ActivateLocation == CardLocation.Hand)
            {
                eldlichHandSelectionPending = false;
                eldlichHandCostPromptCompleted = false;
            }

            if (chain.ActivateId == CardId.PumpkingTheKingOfGraveGhosts)
            {
                if (chain.ActivateLocation == CardLocation.Hand
                    && pumpkingHandEffectAttempted
                    && !activatedThisTurn.Contains(PumpkingHandMarker))
                {
                    activatedThisTurn.Add(PumpkingHandMarker);
                    _pumpkingHand.Reset();
                    callSetByPumpking = Bot.HasInSpellZone(CardId.CallOfTheHaunted);
                    if (callSetByPumpking && freshSetCallByPumpkingInstance == null)
                    {
                        List<ClientCard> setCalls = Bot.GetSpells()
                            .Where(c => c != null
                                && c.IsCode(CardId.CallOfTheHaunted)
                                && c.IsFacedown())
                            .ToList();
                        if (setCalls.Count == 1)
                            freshSetCallByPumpkingInstance = setCalls[0];
                    }
                    pumpkingStarterSeenThisDuel = true;

                    if (callSetByPumpking && HasPumpkingInGrave())
                    {
                        pumpkingComboState = PumpkingComboState.CallReady;
                        DebugRoute("RESOLVED Pumpking hand effect: Call set and Pumpking in GY");
                    }
                    else
                    {
                        DebugRoute("RESOLVED Pumpking hand effect INCOMPLETE: callSet="
                            + callSetByPumpking + " pumpInGY=" + HasPumpkingInGrave());
                        DebugCards("HAND AFTER PUMPKING", Bot.Hand);
                        DebugCards("GY AFTER PUMPKING", Bot.Graveyard);
                    }
                }
                else if (chain.ActivateLocation == CardLocation.MonsterZone)
                {
                    pumpkingSummonEffectResolved = true;
                    pumpkingComboState = PumpkingComboState.ChangshiSummoned;
                    DebugRoute("RESOLVED Pumpking summon effect");
                }
            }

            if (chain.ActivateId == CardId.CallOfTheHaunted
                && Bot.HasInMonstersZone(CardId.PumpkingTheKingOfGraveGhosts, faceUp: true))
            {
                pumpkingComboState = PumpkingComboState.PumpkingRevived;
            }

            if (chain.ActivateId == CardId.FoolishBurial
                && selectedFoolishBurialSendId == CardId.VampireGrace
                && Bot.HasInGraveyard(CardId.VampireGrace))
            {
                vampireGraceRouteActive = true;
                DebugRoute("RESOLVED Foolish Grace setup: wait for guaranteed Zombie summon trigger");
            }

            if (chain.ActivateId == CardId.ChangshiTheSpiridao)
            {
                changshiMillResolved = true;
                DebugRoute("RESOLVED Changshi mill=" + selectedChangshiMillId);
                if (changshiHandRescueRouteActive
                    && selectedChangshiMillId == CardId.EldlichTheGoldenLord
                    && Bot.HasInGraveyard(CardId.EldlichTheGoldenLord))
                {
                    changshiHandRescueEldlichLoaded = true;
                    eldlichRouteActive = true;
                    DebugRoute("RESOLVED Changshi-hand rescue: Eldlich loaded; Undying then Rank 10");
                }
                if (selectedChangshiMillId == CardId.AshBlossom
                    && Bot.HasInGraveyard(CardId.AshBlossom))
                {
                    ashReplayLineActive = true;
                }
            }

            if (chain.ActivateId == CardId.OfficiatorOfDoomSamuel
                && selectedSamuelReviveId != 0)
            {

                if (Bot.HasInMonstersZone(selectedSamuelReviveId, faceUp: true))
                {
                    samuelReviveResolved = true;
                    plannedSamuelReviveResolved = pendingInterruptMode != InterruptMode.Hold;
                    samuelRevivedCardId = selectedSamuelReviveId;
                    pumpkingComboState = PumpkingComboState.SamuelRevived;
                    DebugRoute("RESOLVED Samuel revive by chain id="
                        + selectedSamuelReviveId + "; desc="
                        + chain.ActivateDescription);
                }
                else
                {
                    DebugRoute("Samuel revive did not place selected target; id="
                        + selectedSamuelReviveId + "; desc="
                        + chain.ActivateDescription);
                }
                samuelReviveSelectionPending = false;
            }

            if (chain.ActivateId == CardId.PumpkingTheGreatGhostKing)
            {
                int bounceDescription = Util.GetStringId(
                    CardId.PumpkingTheGreatGhostKing, 2);
                if (chain.ActivateDescription == bounceDescription)
                {
                    greatPumpkingBounceResolved = true;
                    DebugRoute("RESOLVED Great Pumpking bounce");
                    if (ashReplayLineActive && Bot.HasInHand(CardId.AshBlossom))
                    {
                        ashReplayLineActive = false;
                    }
                }
                else if (greatPumpkingSearchAttempted)
                {

                    greatPumpkingSearchResolved = true;
                    greatPumpkingSearchWindowPending = false;
                    DebugRoute("RESOLVED Great Pumpking search; desc="
                        + chain.ActivateDescription);
                }
            }

            RecalculateStrategicPlan("chain solved id=" + chain.ActivateId);
        }

        base.OnChainSolved(chainIndex);
    }

    public override void OnChainEnd()
    {
        if ((pendingInterruptMode == InterruptMode.SamuelPreemptSnakehair
                || pendingInterruptMode == InterruptMode.SamuelPreemptMammoth)
            && plannedSamuelReviveId != 0
            && !plannedSamuelReviveResolved)
        {
            pendingSnakehairDisableTarget = null;
            pendingMammothDestroyTarget = null;
            DebugRoute("CANCEL pre-emptive follow-up: Samuel revive failed");
        }
        ClearPendingSelections();
        if (vampireGraceRouteActive && !IsVampireGraceRouteLive())
        {
            vampireGraceRouteActive = false;
            DebugRoute("CLEAR Vampire Grace route: Grace no longer exists in field/GY/overlay route state");
        }
        base.OnChainEnd();
        RefreshOpponentFaceupBeforeChainSnapshot();
    }

    public override void OnNewTurn()
    {
        ClearPendingSelections();
        activatedThisTurn.Clear();
        pumpkingComboState = PumpkingComboState.None;
        pumpkingHandEffectAttempted = false;
        samuelFieldEffectCommittedThisTurn = false;
        pendingSnakehairDisableTarget = null;
        pendingMammothDestroyTarget = null;
        ClearEnemyCommitment("new turn");
        currentStrategicGoal = StrategicGoal.None;
        currentComboRoute = ComboRoute.None;
        armySpecialSummonEffectCommittedThisTurn = false;
        pumpkingSummonEffectAttempted = false;
        pumpkingSummonEffectResolved = false;
        changshiMillAttempted = false;
        changshiMillResolved = false;
        greatPumpkingSearchAttempted = false;
        greatPumpkingSearchWindowPending = false;
        selectedGreatPumpkingSearchId = 0;
        greatPumpkingBounceAttempted = false;
        sheridanRemovalAttemptedThisTurn = false;
        ectoplasmicSearchUsed = false;
        pumpkingSearchSucceeded = false;
        callSetByPumpking = false;
        freshSetCallByPumpkingInstance = null;
        samuelReviveResolved = false;
        greatPumpkingSearchResolved = false;
        greatPumpkingBounceResolved = false;
        vampireGraceRouteActive = false;
        vampireGraceReviveCommittedThisTurn = false;
        zombieLockedThisTurn = false;
        changshiHandRescueRouteActive = false;
        changshiHandRescueEldlichLoaded = false;
        ashReplayLineActive = false;
        eldlichRouteActive = false;
        eldlichRouteMarySummoned = false;
        eldlichRouteRank10CommitPending = false;
        flyingMaryEldlichReviveSelectionPending = false;
        lastSuckerMaterialPlanLog = null;
        selectedHublotSendId = 0;
        selectedHublotRecoverId = 0;
        selectedHublotRecover = false;
        samuelRevivedCardId = 0;
        summonCount = 1;
        base.OnNewTurn();
        RefreshOpponentFaceupBeforeChainSnapshot();
        RestorePersistentEldlichRouteState();
        ObservePumpkingStarterState();
        RecalculateStrategicPlan("new turn");
        DebugRoute("NEW TURN " + Duel.Turn + " starterSeen=" + pumpkingStarterSeenThisDuel
            + " goal=" + currentStrategicGoal + " route=" + currentComboRoute);
        DebugCards("HAND", Bot.Hand);
    }
}
