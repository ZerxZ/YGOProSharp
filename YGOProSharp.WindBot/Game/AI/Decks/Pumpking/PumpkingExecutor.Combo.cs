namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private bool IsPumpkingComboInProgress()
    {
        return pumpkingComboState != PumpkingComboState.None
            && pumpkingComboState != PumpkingComboState.UndyingSummoned;
    }

    private bool CanContinueCorePumpkingExtraDeckLineNow()
    {
        if (Duel.Player != 0 || zombieLockedThisTurn)
            return false;

        if (HasImmediatePumpkingActionPending())
            return true;

        if (ashReplayLineActive)
        {
            if (!HasGreatPumpkingOnField()
                && Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
                && GetGreatPumpkingMaterials().Count == 2)
            {
                return true;
            }

            if (HasGreatPumpkingOnField()
                && !HasSamuelOnField()
                && Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
                && GetSamuelMaterials().Count == 2)
            {
                return true;
            }
        }
        else
        {

            if (!HasGreatPumpkingOnField()
                && Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
                && GetRank6Materials(true).Count >= 2)
            {
                return true;
            }

            if (!HasSamuelOnField()
                && Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel))
            {
                List<ClientCard> samuelMaterials = GetSamuelMaterials();
                if (samuelMaterials.Count == 2
                    && CanNormalSamuelFirstReachGreatPumpking(samuelMaterials))
                {
                    return true;
                }
            }
        }

        if (Bot.HasInExtra(CardId.TheUndyingLegion)
            && GetUndyingOverlayBases().Count > 0)
        {
            return true;
        }

        return false;
    }

    private bool ShouldHoldGenericRank6ForPumpkingCombo()
    {
        if (!IsPumpkingComboInProgress())
            return false;

        if (CanContinueCorePumpkingExtraDeckLineNow())
            return true;

        DebugRoute("RELEASE stale Pumpking combo state=" + pumpkingComboState
            + ": no executable Great Pumpking/Samuel/Undying step; allow generic Rank 6");
        pumpkingComboState = PumpkingComboState.None;
        if (currentComboRoute == ComboRoute.NormalPumpking
            || currentComboRoute == ComboRoute.UraraRecovery)
        {
            currentComboRoute = ComboRoute.None;
        }
        return false;
    }

    private int CountFreeLevel6ForGreatPumpking()
    {
        return Bot.GetMonsters().Count(c => IsLevel6Zombie(c));
    }

    private bool CanMakeLink2WithoutGreatPumpking()
    {
        int otherZombieCount = Bot.GetMonsters().Count(c => c.IsFaceup() && IsZombie(c)
            && !c.IsCode(CardId.PumpkingTheGreatGhostKing));
        return otherZombieCount >= 2
            && (Bot.HasInExtra(CardId.FlyingMary) || Bot.HasInExtra(CardId.VampireSucker));
    }

    private bool CanTakeProductivePumpkingExtraDeckStep()
    {
        if (Duel.Player != 0 || zombieLockedThisTurn)
            return false;

        bool liveGreatPumpkingSearch = Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
            && !HasGreatPumpkingOnField()
            && !greatPumpkingSearchAttempted
            && !greatPumpkingSearchResolved
            && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts)
            && DefaultCheckWhetherBotCanSearch();
        if (liveGreatPumpkingSearch && GetRank6Materials(true).Count >= 2)
            return true;

        if (HasGreatPumpkingOnField() && !HasSamuelOnField())
        {
            if (Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
                && GetRank6Materials(false).Count >= 2)
            {
                return true;
            }

            if (HasUnusedArmySpecialSummonAvailable()
                && NeedsAdditionalLevel6BodyForCurrentPlan())
            {
                return true;
            }
        }

        if (HasGreatPumpkingOnField() && HasSamuelOnField()
            && Bot.HasInExtra(CardId.TheUndyingLegion))
        {
            return true;
        }

        return HasImmediatePumpkingActionPending();
    }

    private bool ShouldHoldRank6ForFlyingMaryRank10()
    {
        if (!eldlichRouteRank10CommitPending)
            return false;

        return !Bot.HasInMonstersZone(CardId.Varudras, faceUp: true);
    }

    private bool ShouldContinueEldlichLine()
    {
        if (zombieLockedThisTurn || dominusImpulseHandLock)
            return false;

        bool eldlichAvailable = Bot.HasInHand(CardId.EldlichTheGoldenLord)
            || Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
            || Bot.HasInMonstersZone(CardId.EldlichTheGoldenLord, faceUp: true);
        bool fieldAvailable = HasFaceupFieldSpell()
            || Bot.HasInHand(CardId.DeltaOfInvitation)
            || Bot.HasInHand(CardId.Terraforming);
        return eldlichAvailable || fieldAvailable;
    }

    private bool HasDirectPumpkingLineAvailable()
    {
        return HasPumpkingAccessible()
            || HasHublotInHand()
            || CanSnakehairReachPumpkingBeforeHublot()
            || CanEctoplasmicReachPumpkingBeforeHublot();
    }

    private void ObservePumpkingStarterState()
    {
        if (pumpkingStarterSeenThisDuel)
            return;

        bool snakehairBridge = Bot.HasInHand(CardId.StareOfTheSnakeHair)
            && (Bot.HasInHand(CardId.EctoplasmicFortification)
                || Bot.HasInDeck(CardId.EctoplasmicFortification));
        if (Bot.HasInHand(CardId.PumpkingTheKingOfGraveGhosts)
            || HasHublotInHand()
            || Bot.HasInHand(CardId.EctoplasmicFortification)
            || snakehairBridge
            || pumpkingComboState != PumpkingComboState.None)
        {
            pumpkingStarterSeenThisDuel = true;
        }
    }

    private bool HasEldlichLinkSeedOnField()
    {
        return Bot.GetMonsters().Any(c => c.IsFaceup() && IsZombie(c)
            && !c.IsCode(CardId.EldlichTheGoldenLord)
            && !c.HasType(CardType.Link));
    }

    private bool HasEldlichRouteExtraDeck()
    {
        return Bot.HasInExtra(CardId.FallenAngelOfTheGoldenLand)
            && Bot.HasInExtra(CardId.FlyingMary)
            && Bot.HasInExtra(CardId.EldlichTheMadGoldenLord)
            && Bot.HasInExtra(CardId.Varudras);
    }

    private bool HasEldlichCostBesidesDelta()
    {
        return Bot.Hand.Any(c => c != null
                && !c.IsCode(CardId.DeltaOfInvitation)
                && (c.IsSpell() || c.IsTrap()))
            || Bot.GetSpells().Any(c => c != null
                && !c.IsCode(CardId.DeltaOfInvitation));
    }

    private bool CanStartEldlichRoute()
    {
        if (zombieLockedThisTurn || dominusImpulseHandLock
            || !HasEldlichRouteExtraDeck() || !HasOpenMainMonsterZone())
        {
            return false;
        }

        bool eldlichCanReachGrave = Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
            || Bot.HasInDeck(CardId.EldlichTheGoldenLord);
        if (!eldlichCanReachGrave)
            return false;

        return HasEldlichLinkSeedOnField() || HasEldlichCostBesidesDelta();
    }

    private bool CanContinueEldlichRouteFromCurrentBoard()
    {
        if (zombieLockedThisTurn || dominusImpulseHandLock || !HasEldlichRouteExtraDeck())
            return false;
        if (!HasEldlichLinkSeedOnField())
            return false;

        if (Bot.HasInMonstersZone(CardId.EldlichTheGoldenLord, faceUp: true))
            return true;

        return Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
            && HasUsefulEldlichCost()
            && HasOpenMainMonsterZone();
    }

    private bool ShouldStartAshReplayLine(bool ashAvailable)
    {

        if (Duel.Turn != 1 || !HasFaceupCall() || !HasHublotOnField())
            return false;
        if (!Bot.HasInMonstersZone(CardId.PumpkingTheKingOfGraveGhosts, faceUp: true)
            || !Bot.HasInMonstersZone(CardId.ChangshiTheSpiridao, faceUp: true))
            return false;
        bool armyAvailable = Bot.HasInHand(CardId.ArmyOfTheHaunted)
            || Bot.HasInGraveyard(CardId.ArmyOfTheHaunted)
            || Bot.HasInDeck(CardId.ArmyOfTheHaunted);
        if (!ashAvailable || !armyAvailable)
            return false;
        if (!Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
            || !Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
            || !Bot.HasInExtra(CardId.TheUndyingLegion))
            return false;

        return !CanContinueEldlichRouteFromCurrentBoard();
    }
}
