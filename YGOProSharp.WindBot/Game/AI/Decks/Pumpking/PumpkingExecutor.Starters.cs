namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private bool TerraformingActivate()
    {
        if (IsCardEffectNegated() || !DefaultCheckWhetherBotCanSearch())
            return false;
        if (Bot.HasInHand(CardId.DeltaOfInvitation)
            || Bot.HasInSpellZone(CardId.DeltaOfInvitation, faceUp: true))
        {
            return false;
        }
        SelectSTPlace(Card, true);
        return true;
    }

    private bool DeltaOfInvitationActivate()
    {
        if (IsCardEffectNegated())
            return false;

        if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
        {
            bool createToken = ShouldCreateDeltaTokenNow();
            pendingDeltaTokenFieldInstance = createToken ? Card : null;
            DebugRoute(createToken
                ? "ACCEPT Delta Token: planned Flying Mary/Sucker Link material"
                : "HOLD Delta Token: preserve Main Monster Zone");
            return createToken;
        }

        if (CanTakeProductivePumpkingActionNow())
        {
            DebugRoute("HOLD Delta activation: complete available Hublot/Pumpking action first");
            return false;
        }

        if (!CanStartEldlichRoute())
        {
            DebugRoute("HOLD Delta activation: no complete Eldlich/Flying Mary route available");
            return false;
        }

        SelectSTPlace(Card, true);
        return true;
    }

    private bool EctoplasmicFortificationActivate()
    {
        if (IsCardEffectNegated())
            return false;

        if (Bot.GetMonsterCount() == 0 && DefaultCheckWhetherBotCanSearch())
        {
            int searchTarget = GetEctoplasmicSearchTargetId();
            if (searchTarget != 0)
            {
                DebugRoute("ACCEPT Ectoplasmic search target=" + searchTarget
                    + "; hublotInHand=" + HasHublotInHand());
                SelectSTPlace(Card, true);
                return true;
            }
        }

        if (Bot.GetMonsters().Any(IsZombie) && HasFaceupCall())
        {
            SelectSTPlace(Card, true);
            return true;
        }

        return false;
    }

    private bool StareOfTheSnakeHairHandActivate()
    {
        if (Card.Location != CardLocation.Hand || IsCardEffectNegated())
            return false;

        if (ectoplasmicSearchUsed
            || Bot.HasInHand(CardId.EctoplasmicFortification)
            || !Bot.HasInDeck(CardId.EctoplasmicFortification))
        {
            return false;
        }

        bool ectoplasmicHasStarterTarget =
            (!HasHublotInHand() && Bot.HasInDeck(CardId.Hublot))
            || (HasHublotInHand() && !HasPumpkingInHand()
                && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts));
        if (!ectoplasmicHasStarterTarget)
            return false;

        DebugRoute("ACCEPT Snakehair hand effect: search Ectoplasmic first");
        return DefaultCheckWhetherBotCanSearch();
    }

    private bool StareOfTheSnakeHairFieldActivate()
    {
        if (Card.Location != CardLocation.MonsterZone || IsCardEffectNegated())
            return false;

        if (pendingSnakehairDisableTarget != null)
        {
            if (IsLiveEnemyMonster(pendingSnakehairDisableTarget)
                && pendingSnakehairDisableTarget.IsAttack()
                && !pendingSnakehairDisableTarget.IsShouldNotBeTarget())
            {
                DebugRoute("ACCEPT Snakehair pre-emptive trigger target="
                    + pendingSnakehairDisableTarget.Id);
                return true;
            }
            pendingSnakehairDisableTarget = null;
        }

        return Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack()
            && !c.IsDisabled() && !c.IsShouldNotBeTarget());
    }

    private bool PumpkingHandActivate()
    {
        if (Card.Location != CardLocation.Hand
            || IsCardEffectNegated()
            || HasConfirmedOpenStateBattleLethal())
        {
            return false;
        }
        if (!HasOpenSpellZone()
            || !HasSettableCallForPumpking()
            || !HasPumpkingDeckSummonTargetInDeck()
            || pumpkingHandEffectAttempted)
        {
            return false;
        }

        if (Duel.Player == 0 && GetOpenMainMonsterZoneCount() < 2)
        {
            DebugRoute("HOLD Pumpking hand effect: need two open Main Monster Zones for Call + Deck summon");
            return false;
        }

        if (summonCount > 0
            && !HasHublotOnField()
            && HasHublotInHand()
            && HasOpenMainMonsterZone())
        {
            return false;
        }

        pumpkingHandEffectAttempted = true;
        _pumpkingHand.Begin(Card, discardSelf: !HasPumpkingInGrave());
        return true;
    }

    private bool PumpkingSummonActivate()
    {
        if (Card.Location != CardLocation.MonsterZone || IsCardEffectNegated())
            return false;
        if (!HasOpenMainMonsterZone() || pumpkingSummonEffectAttempted)
            return false;

        if (Duel.Player == 1)
        {
            bool hasSnakehairLine = Bot.HasInDeck(CardId.StareOfTheSnakeHair)
                && ((pendingSnakehairDisableTarget != null
                        && IsLiveEnemyMonster(pendingSnakehairDisableTarget)
                        && pendingSnakehairDisableTarget.IsAttack())
                    || Enemy.GetMonsters().Any(ShouldPreemptWithSnakehair));
            bool hasMammothLine = Bot.HasInDeck(CardId.GreatMammothOfTheNetherworld)
                && ((pendingMammothDestroyTarget != null
                        && CanMammothDestroyTarget(pendingMammothDestroyTarget))
                    || GetMammothPreemptTarget() != null);

            if (!hasSnakehairLine && !hasMammothLine)
            {
                DebugRoute("HOLD opponent-turn Pumpking: no live Snakehair/Mammoth interaction");
                return false;
            }

            pumpkingSummonEffectAttempted = true;
            DebugRoute("ACCEPT opponent-turn Pumpking: live interaction available");
            return true;
        }

        pumpkingSummonEffectAttempted = true;
        DebugRoute("ACCEPT revived Pumpking trigger: summon Changshi");
        return true;
    }

    private bool ShouldDelayFoolishForGreatPumpkingSearch()
    {

        if (greatPumpkingSearchWindowPending
            || (greatPumpkingSearchAttempted && !greatPumpkingSearchResolved)
            || (HasGreatPumpkingOnField() && !greatPumpkingSearchResolved))
        {
            return true;
        }

        if (CanTakeProductivePumpkingExtraDeckStep())
            return true;

        return ashReplayLineActive
            && !greatPumpkingSearchResolved
            && Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
            && GetGreatPumpkingMaterials().Count == 2;
    }

    private bool IsFoolishCandidateAvailable(
        int cardId,
        IEnumerable<ClientCard> candidates = null)
    {
        return candidates == null
            ? Bot.HasInDeck(cardId)
            : candidates.Any(c => c != null && c.IsCode(cardId));
    }

    private bool CanUseFoolishForMissingMezukiBody()
    {
        if (!CanUseEarthMonsterEffects() || !HasOpenMainMonsterZone())
            return false;

        bool hasImmediateLevel6Revive = Bot.Graveyard.Any(c =>
            IsWorthwhileMezukiReviveTarget(c) && IsLevel6Zombie(c));
        if (!hasImmediateLevel6Revive)
            return false;

        return currentStrategicGoal == StrategicGoal.ProduceLevel6Bodies
            || NeedsAdditionalLevel6BodyForCurrentPlan()
            || (IsPumpkingComboInProgress()
                && !CanTakeProductivePumpkingActionNow());
    }

    private bool CanUseFoolishForMissingEldlich()
    {
        if (!CanUseLightMonsterEffects()
            || !HasOpenMainMonsterZone()
            || !HasUsefulEldlichCost()
            || Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
            || Bot.HasInMonstersZone(CardId.EldlichTheGoldenLord, faceUp: true))
        {
            return false;
        }

        return CanStartEldlichRoute() || HasSeriousEnemyProblem();
    }

    private bool CanUseFoolishForDoomkingValue()
    {

        return HasFaceupFieldSpell()
            && !Bot.HasInGraveyard(CardId.DoomkingBalerdroch)
            && !Bot.HasInMonstersZone(CardId.DoomkingBalerdroch, faceUp: true);
    }

    private bool CanUseFoolishForVampireGrace()
    {
        if (!CanPayVampireGraceCost()
            || !HasVampireGraceRank6Payoff()
            || GetOpenMainMonsterZoneCount() < 2
            || Bot.HasInGraveyard(CardId.VampireGrace)
            || Bot.HasInMonstersZone(CardId.VampireGrace, faceUp: true))
        {
            return false;
        }

        bool armyTrigger = HasFaceupCall()
            && !armySpecialSummonEffectCommittedThisTurn
            && (Bot.HasInHand(CardId.ArmyOfTheHaunted)
                || Bot.Graveyard.Any(c => c != null
                    && c.IsCode(CardId.ArmyOfTheHaunted)
                    && c.IsCanRevive()));
        bool reverieTrigger = Bot.HasInHand(CardId.OfficiatingReverie)
            && Bot.Hand.Count > 1;
        bool pumpkingTrigger = HasSmallPumpkingOnField()
            && !pumpkingSummonEffectAttempted
            && HasPumpkingDeckSummonTargetInDeck();
        return armyTrigger || reverieTrigger || pumpkingTrigger;
    }

    private int GetFoolishBurialPlannedTargetId(
        IEnumerable<ClientCard> candidates = null)
    {

        if (IsFoolishCandidateAvailable(CardId.Mezuki, candidates)
            && CanUseFoolishForMissingMezukiBody())
        {
            return CardId.Mezuki;
        }

        if (IsFoolishCandidateAvailable(CardId.EldlichTheGoldenLord, candidates)
            && CanUseFoolishForMissingEldlich())
        {
            return CardId.EldlichTheGoldenLord;
        }

        if (IsFoolishCandidateAvailable(CardId.DoomkingBalerdroch, candidates)
            && CanUseFoolishForDoomkingValue())
        {
            return CardId.DoomkingBalerdroch;
        }

        if (IsFoolishCandidateAvailable(CardId.VampireGrace, candidates)
            && CanUseFoolishForVampireGrace())
        {
            return CardId.VampireGrace;
        }

        return 0;
    }

    private string GetFoolishBurialPlanReason(int targetId)
    {
        if (targetId == CardId.Mezuki)
            return "supply missing Level 6 extender";
        if (targetId == CardId.EldlichTheGoldenLord)
            return "supply missing Eldlich route piece";
        if (targetId == CardId.DoomkingBalerdroch)
            return "prepare Doomking self-revive under Field Spell";
        if (targetId == CardId.VampireGrace)
            return "low-priority Grace extender with guaranteed trigger";
        return "no profitable target";
    }

    private bool FoolishBurialActivate()
    {
        if (IsCardEffectNegated() || HasImmediatePumpkingActionPending()
            || eldlichRouteRank10CommitPending)
            return false;

        if (HasConfirmedOpenStateBattleLethal())
        {
            DebugRoute("HOLD Foolish Burial: current open-state board is already lethal");
            return false;
        }

        if (ShouldDelayFoolishForGreatPumpkingSearch())
        {
            DebugRoute("HOLD Foolish Burial: finish Great Pumpking/Army core line first");
            return false;
        }

        if (summonCount > 0 && HasHublotInHand()
            && HasOpenMainMonsterZone() && !ShouldDelayHublotForPumpkingSearch())
        {
            return false;
        }

        selectedFoolishBurialSendId = GetFoolishBurialPlannedTargetId();
        if (selectedFoolishBurialSendId == 0)
        {
            DebugRoute("HOLD Foolish Burial: no missing piece or profitable GY target");
            return false;
        }

        SelectSTPlace(Card, true);
        DebugRoute("ACCEPT Foolish Burial target=" + selectedFoolishBurialSendId
            + " reason=" + GetFoolishBurialPlanReason(selectedFoolishBurialSendId));
        return true;
    }

    private bool HublotSummon()
    {
        if (IsCardEffectNegated() || !HasOpenMainMonsterZone() || summonCount <= 0)
            return false;
        if (ShouldDelayHublotForPumpkingSearch())
            return false;

        RecalculateStrategicPlan("evaluate Hublot Normal Summon");
        if (currentComboRoute != ComboRoute.NormalPumpking)
            return false;

        DebugRoute("ACCEPT Normal Summon Hublot for goal="
            + currentStrategicGoal);
        return true;
    }

    private bool BrickZombieNormalSummon()
    {
        if (Card == null || !IsZombie(Card) || summonCount <= 0
            || !HasOpenMainMonsterZone())
        {
            return false;
        }

        RecalculateStrategicPlan("brick Zombie Normal Summon");
        if (currentStrategicGoal != StrategicGoal.EnableEldlichWithNormalZombie
            || currentComboRoute != ComboRoute.BrickEldlich)
        {
            return false;
        }

        if (!Card.IsCode(CardId.Mezuki, CardId.AshBlossom))
            return false;

        DebugRoute("ACCEPT brick Zombie Normal Summon id=" + Card.Id
            + " to seed Eldlich/Flying Mary");
        return true;
    }

    private bool HublotActivate()
    {
        if (IsCardEffectNegated())
            return false;

        int xyzDescription = Util.GetStringId(Card.Id, 2);
        if (ActivateDescription != xyzDescription)
        {
            DebugRoute("ACCEPT Hublot mill/recover effect");
            return true;
        }

        if (Duel.Player == 1)
        {
            DebugRoute("ACCEPT Hublot opponent-turn Xyz trigger");
            return true;
        }

        SurplusRank6Plan recoveryRank6Plan = GetSurplusRank6Plan();
        if (IsLaterTurnRecoveryState()
            && (recoveryRank6Plan == SurplusRank6Plan.LarsNegate
                || recoveryRank6Plan == SurplusRank6Plan.SheridanRemoval))
        {
            DebugRoute("HOLD Hublot Xyz trigger: preserve Level 6 pair for generic recovery Rank 6="
                + recoveryRank6Plan);
            return false;
        }

        if (samuelReviveResolved && HasSamuelOnField()
            && CountFreeLevel6ForGreatPumpking() >= 2)
        {
            DebugRoute("ACCEPT Hublot Xyz trigger after Samuel revive");
            return true;
        }

        if (HasSmallPumpkingOnField() || IsPumpkingComboInProgress())
            return false;

        bool useFallback = Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0
            && CountFreeLevel6ForGreatPumpking() >= 2;
        if (useFallback)
            DebugRoute("ACCEPT Hublot fallback Xyz trigger");
        return useFallback;
    }
}
