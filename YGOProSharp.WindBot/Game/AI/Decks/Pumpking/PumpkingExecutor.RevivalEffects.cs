namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private int GetReverieOverlayReloadScore(ClientCard card)
    {
        if (card == null || card.Controller != 0 || !card.IsFaceup()
            || !card.IsOnField() || !IsZombie(card)
            || !card.HasType(CardType.Xyz))
        {
            return int.MinValue;
        }

        int materials = card.Overlays == null ? 0 : card.Overlays.Count;

        int score = materials == 0 ? 10000 : -materials * 1000;

        if (card.IsCode(CardId.PumpkingTheGreatGhostKing))
            score += Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0 ? 520 : 360;
        else if (card.IsCode(CardId.OfficiatorOfDoomSamuel))
            score += HasOpenMainMonsterZone()
                && Bot.Graveyard.Any(c => c != null && IsZombie(c) && c.IsCanRevive())
                    ? 500 : 340;
        else if (card.IsCode(CardId.DhampirVampireSheridan))
            score += Enemy.GetMonsterCount() > 0 ? 430 : 220;
        else if (card.IsCode(CardId.WollowFounderOfTheDrudgeDragons))
            score += Enemy.Graveyard.Count > 0 ? 400 : 210;
        else if (card.IsCode(CardId.TheUndyingLegion))
            score += 40;
        else
            score += 180;

        return score;
    }

    private IList<ClientCard> SelectReverieOverlayReloadTarget(
        IList<ClientCard> cards,
        int min,
        int max)
    {
        if (cards == null || min <= 0)
            return null;

        ClientCard target = cards
            .Where(c => GetReverieOverlayReloadScore(c) > int.MinValue)
            .OrderByDescending(GetReverieOverlayReloadScore)
            .ThenBy(c => c.Overlays == null ? 0 : c.Overlays.Count)
            .ThenByDescending(c => c.Attack)
            .FirstOrDefault();
        if (target == null)
            return null;

        int materials = target.Overlays == null ? 0 : target.Overlays.Count;
        DebugRoute("Reverie banished reload target=" + target.Id
            + " materials=" + materials
            + " score=" + GetReverieOverlayReloadScore(target));
        reverieOverlaySelectionPending = false;
        return Util.CheckSelectCount(
            new List<ClientCard> { target }, cards, min, max);
    }

    private int GetCommittedRank10ReservedMainMonsterZones()
    {
        if (!eldlichRouteRank10CommitPending)
            return 0;

        int reserved = 0;
        if (!Bot.HasInMonstersZone(CardId.EldlichTheMadGoldenLord, faceUp: true))
            reserved++;
        if (!Bot.HasInMonstersZone(CardId.EldlichTheGoldenLord, faceUp: true))
            reserved++;
        return reserved;
    }

    private int GetFriendlyChainReservedMainMonsterZones()
    {
        if (!IsFriendlyChainInProgress())
            return 0;

        ClientCard source = Util.GetLastChainCard();
        if (source == null)
            return 0;

        if (source.IsCode(CardId.FallenAngelOfTheGoldenLand))
            return 2;
        if (source.IsCode(CardId.PumpkingTheKingOfGraveGhosts,
                CardId.CallOfTheHaunted,
                CardId.ArmyOfTheHaunted,
                CardId.Mezuki,
                CardId.EldlichTheGoldenLord,
                CardId.FlyingMary))
        {
            return 1;
        }

        return 0;
    }

    private int GetReservedMainMonsterZonesForPriorityRoute()
    {
        return Math.Max(GetCommittedRank10ReservedMainMonsterZones(),
            GetFriendlyChainReservedMainMonsterZones());
    }

    private bool HasSurplusMainMonsterZoneForReverie()
    {
        int freeZones = GetOpenMainMonsterZoneCount();
        int reservedZones = GetReservedMainMonsterZonesForPriorityRoute();
        bool available = freeZones - reservedZones > 0;
        if (!available)
        {
            DebugRoute("HOLD Reverie: free MZ=" + freeZones
                + " reserved for priority route=" + reservedZones);
        }
        return available;
    }

    private bool OfficiatingReverieActivate()
    {
        if (IsCardEffectNegated())
            return false;

        if (Card.Location == CardLocation.Hand)
        {
            if (Duel.Player != 0
                || HasImmediatePumpkingActionPending()
                || HasConfirmedOpenStateBattleLethal())
            {
                return false;
            }

            if (Bot.Hand.Count <= 1 || !HasSurplusMainMonsterZoneForReverie())
                return false;

            if (changshiHandRescueRouteActive
                && Bot.HasInHand(CardId.ChangshiTheSpiridao))
            {
                DebugRoute("ACCEPT Reverie rescue: discard Changshi and Special Summon");
                return true;
            }

            bool pumpkingLineExtender = HasSmallPumpkingOnField()
                && HasChangshiOnField()
                && !HasSamuelOnField()
                && !HasGreatPumpkingOnField();
            if (pumpkingLineExtender)
            {
                DebugRoute("ACCEPT Reverie from hand after Pumpking/Changshi setup");
                return true;
            }

            return true;
        }

        if (Card.Location == CardLocation.Grave)
        {
            if (HasConfirmedOpenStateBattleLethal()
                || !HasSurplusMainMonsterZoneForReverie())
            {
                return false;
            }

            return Bot.Graveyard.Any(c => c != Card
                && IsZombie(c)
                && c.IsCanRevive());
        }

        if (Card.Location == CardLocation.Removed)
        {
            bool canReload = Bot.GetMonsters().Any(c => c.IsFaceup()
                && IsZombie(c) && c.HasType(CardType.Xyz));
            reverieOverlaySelectionPending = canReload;
            if (canReload)
                DebugRoute("ACCEPT Reverie banished effect: reload spent Zombie Xyz");
            return canReload;
        }

        return false;
    }

    private bool ArmyOfTheHauntedActivate()
    {
        if (IsCardEffectNegated())
            return false;
        if (eldlichRouteRank10CommitPending)
        {
            DebugRoute("HOLD Army: finish committed Rank 10 first");
            return false;
        }

        if ((Card.Location == CardLocation.Hand || Card.Location == CardLocation.Grave)
            && HasFaceupCall())
        {

            if (!HasUnusedArmySpecialSummonAvailable())
                return false;

            armySpecialSummonEffectCommittedThisTurn = true;
            DebugRoute("ACCEPT Army Special Summon before considering Mezuki");
            return true;
        }

        return Card.Location == CardLocation.Grave
            && HasOpenSpellZone()
            && Bot.HasInGraveyard(CardId.CallOfTheHaunted);
    }

    private bool HasUnusedArmySpecialSummonAvailable()
    {
        if (armySpecialSummonEffectCommittedThisTurn
            || !HasFaceupCall()
            || !HasOpenMainMonsterZone())
        {
            return false;
        }

        bool armyAvailable = Bot.Hand.Any(c => c != null
                && c.IsCode(CardId.ArmyOfTheHaunted))
            || Bot.Graveyard.Any(c => c != null
                && c.IsCode(CardId.ArmyOfTheHaunted)
                && c.IsCanRevive());
        if (!armyAvailable)
            return false;

        if (ashReplayLineActive)
        {
            return HasGreatPumpkingOnField()
                && greatPumpkingSearchResolved
                && NeedsAdditionalLevel6BodyForCurrentPlan();
        }

        return !HasImmediatePumpkingActionPending()
            && NeedsAdditionalLevel6BodyForCurrentPlan();
    }

    private bool CallOfTheHauntedActivate()
    {
        if (IsCardEffectNegated() || !HasOpenMainMonsterZone())
            return false;
        if (Duel.Player == 1 && IsFriendlyChainInProgress())
        {
            DebugRoute("HOLD Call: do not chain to our own effect");
            return false;
        }

        List<ClientCard> revivable = Bot.Graveyard
            .Where(c => c.IsMonster() && c.IsCanRevive())
            .Where(c => !HasFaceupFieldSpell()
                || !c.IsCode(CardId.DoomkingBalerdroch))
            .ToList();
        if (revivable.Count == 0)
        {
            if (HasFaceupFieldSpell()
                && Bot.HasInGraveyard(CardId.DoomkingBalerdroch))
            {
                DebugRoute("HOLD Call of the Haunted: Doomking will self-revive under Field Spell");
            }
            return false;
        }

        if (Duel.Player == 0)
        {

            bool pumpkingComboRevive = callSetByPumpking
                && Card.IsFacedown()
                && HasPumpkingInGrave()
                && !pumpkingSummonEffectAttempted
                && GetOpenMainMonsterZoneCount() >= 2
                && HasPumpkingDeckSummonTargetInDeck();
            if (pumpkingComboRevive)
            {
                plannedCallReviveId = CardId.PumpkingTheKingOfGraveGhosts;
                callReviveSelectionPending = true;
                DebugRoute("ACCEPT Call of the Haunted immediately: revive Pumpking");
                return true;
            }

            if (Duel.CurrentChain.Count > 0)
            {
                DebugRoute("HOLD Call lethal/extender: wait for open state");
                return false;
            }

            ClientCard lethalTarget = GetOwnTurnCallLethalTarget(revivable);
            if (lethalTarget != null)
            {
                plannedCallReviveId = lethalTarget.Id;
                callReviveSelectionPending = true;
                DebugRoute("ACCEPT Call for lethal: revive=" + lethalTarget.Id
                    + " atk=" + lethalTarget.Attack
                    + " enemyLP=" + Enemy.LifePoints);
                return true;
            }

            return false;
        }

        if (Duel.CurrentChain.Count == 0 || Duel.LastChainPlayer != 1)
        {
            DebugRoute("HOLD Call: wait for opposing chain");
            return false;
        }

        ClientCard target = GetOpponentTurnCallReviveTarget(revivable);
        if (target == null)
        {
            DebugRoute("HOLD Call: no concrete Snakehair/Mammoth interaction target");
            return false;
        }

        plannedCallReviveId = target.Id;
        callReviveSelectionPending = true;
        DebugRoute("ACCEPT Call on opponent chain: planned revive=" + target.Id);
        return true;
    }

    private bool NeedsAdditionalLevel6BodyForCurrentPlan()
    {
        if (Duel.Player != 0 || HasCorePumpkingEndboard())
            return false;

        int requiredBodies = 0;

        if (ashReplayLineActive || currentComboRoute == ComboRoute.UraraRecovery)
        {
            if (!HasGreatPumpkingOnField() || HasSamuelOnField())
                return false;

            requiredBodies = 2;
        }
        else if (HasGreatPumpkingOnField() && !HasSamuelOnField())
        {
            requiredBodies = 2;
        }
        else if (HasSamuelOnField() && !HasGreatPumpkingOnField())
        {
            requiredBodies = 2;
        }
        else if (!HasSamuelOnField() && !HasGreatPumpkingOnField()
            && (IsPumpkingComboInProgress()
                || currentComboRoute == ComboRoute.NormalPumpking))
        {
            requiredBodies = 3;
        }

        if (requiredBodies > 0
            && CountFreeLevel6ForGreatPumpking() < requiredBodies)
        {
            return true;
        }

        return !HasSmallPumpkingOnField()
            && !pumpkingSummonEffectAttempted
            && Bot.Graveyard.Any(c => c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                && c.IsCanRevive());
    }

    private bool CanMezukiReviveCreateImmediateFollowUp(ClientCard target)
    {
        if (!IsWorthwhileMezukiReviveTarget(target) || !IsLevel6Zombie(target))
            return false;

        if (target.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
            && !pumpkingSummonEffectAttempted
            && GetOpenMainMonsterZoneCount() >= 2
            && HasPumpkingDeckSummonTargetInDeck())
        {
            return true;
        }

        int resultingFreeLevel6 = CountFreeLevel6ForGreatPumpking() + 1;
        if (resultingFreeLevel6 < 2)
            return false;

        if (HasGreatPumpkingOnField() && !HasSamuelOnField()
            && Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel))
        {
            return true;
        }

        if (HasSamuelOnField() && !HasGreatPumpkingOnField()
            && Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing))
        {
            return true;
        }

        return Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
            || Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
            || Bot.HasInExtra(CardId.DhampirVampireSheridan)
            || Bot.HasInExtra(CardId.EvolzarLars)
            || Bot.HasInExtra(CardId.WollowFounderOfTheDrudgeDragons);
    }

    private bool MezukiActivate()
    {
        if (!CanUseEarthMonsterEffects() || IsCardEffectNegated()
            || eldlichRouteRank10CommitPending)
            return false;
        if (Card.Location != CardLocation.Grave || !HasOpenMainMonsterZone())
            return false;
        if (HasImmediatePumpkingActionPending())
            return false;

        if (HasUnusedArmySpecialSummonAvailable())
        {
            DebugRoute("HOLD Mezuki: unused Army Special Summon must resolve first");
            return false;
        }

        RecalculateStrategicPlan("evaluate Mezuki Level 6 extension");
        if (!NeedsAdditionalLevel6BodyForCurrentPlan())
        {
            DebugRoute("HOLD Mezuki: current plan does not need another Level 6 body");
            return false;
        }

        bool hasLevel6Target = Bot.Graveyard.Any(c => c != Card
            && CanMezukiReviveCreateImmediateFollowUp(c));
        if (!hasLevel6Target)
        {
            DebugRoute("HOLD Mezuki: no revive target has an immediate follow-up");
            return false;
        }

        mezukiReviveSelectionPending = true;
        mezukiLevel6ExtensionPending = true;
        DebugRoute("ACCEPT Mezuki: revive completes an executable follow-up");
        return true;
    }

    private bool VampireGraceActivate()
    {
        if (eldlichRouteRank10CommitPending)
            return false;

        if (IsCardEffectNegated()
            || Card.Location != CardLocation.Grave
            || vampireGraceReviveCommittedThisTurn
            || Duel.Player != 0
            || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
            || !CanPayVampireGraceCost()
            || !HasOpenMainMonsterZone()
            || !HasVampireGraceRank6Payoff())
        {
            return false;
        }

        if (CountFreeLevel6ForGreatPumpking() < 1)
        {
            DebugRoute("HOLD Vampire Grace: paid revive has no immediate Rank 6 partner");
            return false;
        }

        vampireGraceReviveCommittedThisTurn = true;
        vampireGraceRouteActive = true;
        DebugRoute("ACCEPT Vampire Grace GY revive: immediate Level 6 pair available");
        return true;
    }

    private bool ChangshiTheSpiridaoActivate()
    {
        if (IsCardEffectNegated())
            return false;

        if (Card.Location == CardLocation.MonsterZone)
        {
            if (Duel.Player != 0 || changshiMillAttempted)
                return false;
            if (!HasChangshiDeckTargetAvailable())
            {
                DebugRoute("HOLD Changshi mill: no known Zombie remains in Deck; preserve hand");
                return false;
            }
            changshiMillAttempted = true;
            DebugRoute("ACCEPT Changshi mill from Deck only");
            return true;
        }

        if (Card.Location == CardLocation.Removed)
            return HasOpenMainMonsterZone() && Bot.Graveyard.Any(c => IsZombie(c));

        return false;
    }

    private bool EldlichTheGoldenLordActivate()
    {
        if (!CanUseLightMonsterEffects() || IsCardEffectNegated())
            return false;

        bool hasHandSpellTrapCost = Bot.Hand.Any(c => c != Card
            && (c.IsSpell() || c.IsTrap()));

        if (Card.Location == CardLocation.Hand)
        {
            if (HasConfirmedOpenStateBattleLethal())
                return false;

            bool canActivate = hasHandSpellTrapCost
                && GetEnemyFieldPriority().Count > 0;
            if (!canActivate)
                return false;

            eldlichHandSelectionPending = true;
            eldlichHandCostPromptCompleted = false;
            DebugRoute("ACCEPT Eldlich hand effect: enemy-only field target");
            return true;
        }

        if (Card.Location == CardLocation.Grave)
        {
            if (HasConfirmedOpenStateBattleLethal())
            {
                DebugRoute("HOLD Eldlich GY effect: current board is already lethal");
                return false;
            }

            if (CanTakeProductivePumpkingActionNow())
            {
                DebugRoute("HOLD Eldlich GY effect: finish available Hublot/Pumpking action first");
                return false;
            }

            ClientCard exactCost = GetBestEldlichGraveFieldCost();
            if (!HasOpenMainMonsterZone() || exactCost == null)
            {
                pendingEldlichGraveFieldCost = null;
                DebugRoute("HOLD Eldlich GY effect: no whitelisted field cost");
                return false;
            }

            pendingEldlichGraveFieldCost = exactCost;
            DebugRoute("COMMIT Eldlich GY cost instance=" + exactCost.Id
                + " seq=" + exactCost.Sequence);
            return true;
        }

        return false;
    }

    private bool GreatMammothActivate()
    {
        if (IsCardEffectNegated())
            return false;

        if (pendingMammothDestroyTarget != null)
        {
            if (CanMammothDestroyTarget(pendingMammothDestroyTarget))
            {
                DebugRoute("ACCEPT Mammoth pre-emptive trigger target="
                    + pendingMammothDestroyTarget.Id);
                return true;
            }
            DebugRoute("CANCEL Mammoth target: protected, untargetable, or left field");
            pendingMammothDestroyTarget = null;
        }

        ClientCard target = GetMammothPreemptTarget();
        if (target == null)
        {
            DebugRoute("HOLD Mammoth: no destructible meaningful target");
            return false;
        }

        pendingMammothDestroyTarget = target;
        DebugRoute(Duel.Player == 1
            ? "ACCEPT Mammoth opponent-turn trigger target=" + target.Id
            : "ACCEPT Mammoth own-turn trigger target=" + target.Id);
        return true;
    }
}
