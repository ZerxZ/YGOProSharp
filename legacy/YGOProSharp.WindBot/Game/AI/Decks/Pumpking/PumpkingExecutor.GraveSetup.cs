namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private bool CanSnakehairReachPumpkingBeforeHublot()
    {

        bool ectoplasmicHasStarterTarget =
            (!HasHublotInHand() && Bot.HasInDeck(CardId.Hublot))
            || (HasHublotInHand() && !HasPumpkingInHand()
                && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts));

        return Bot.GetMonsterCount() == 0
            && !ectoplasmicSearchUsed
            && !Bot.HasInHand(CardId.EctoplasmicFortification)
            && Bot.HasInHand(CardId.StareOfTheSnakeHair)
            && Bot.HasInDeck(CardId.EctoplasmicFortification)
            && ectoplasmicHasStarterTarget
            && DefaultCheckWhetherBotCanSearch();
    }

    private bool CanEctoplasmicReachPumpkingBeforeHublot()
    {
        return !ectoplasmicSearchUsed
            && !HasPumpkingInHand()
            && Bot.GetMonsterCount() == 0
            && Bot.HasInHand(CardId.EctoplasmicFortification)
            && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts)
            && DefaultCheckWhetherBotCanSearch();
    }

    private bool ShouldDelayHublotForPumpkingSearch()
    {
        return CanSnakehairReachPumpkingBeforeHublot()
            || CanEctoplasmicReachPumpkingBeforeHublot();
    }

    private bool HasUsefulEldlichCost()
    {
        return Bot.Hand.Any(c => c != null && (c.IsSpell() || c.IsTrap()))
            || Bot.GetSpells().Any(c => c != null);
    }

    private bool HasSeriousEnemyProblem()
    {
        return Enemy.GetMonsters().Any(c => c != null && c.IsFaceup()
                && (c.IsFloodgate() || c.IsMonsterDangerous() || c.IsMonsterInvincible()))
            || Enemy.GetSpells().Any(c => c != null && c.IsFaceup() && c.IsFloodgate());
    }

    private bool ShouldRecoverEldlichFromHublot()
    {
        return HasSeriousEnemyProblem() && HasUsefulEldlichCost() && CanUseLightMonsterEffects();
    }

    private bool CanPayVampireGraceCost()
    {
        return Bot.LifePoints > 2000;
    }

    private bool HasVampireGraceRank6Payoff()
    {
        return Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
            || Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
            || Bot.HasInExtra(CardId.DhampirVampireSheridan)
            || Bot.HasInExtra(CardId.EvolzarLars)
            || Bot.HasInExtra(CardId.WollowFounderOfTheDrudgeDragons);
    }

    private bool CanPrimeVampireGraceFromHublot(IList<ClientCard> cards)
    {
        return Duel.Player == 0
            && !changshiHandRescueRouteActive
            && CanPayVampireGraceCost()
            && HasVampireGraceRank6Payoff()
            && HasPumpkingInHand()
            && !pumpkingHandEffectAttempted
            && HasSettableCallForPumpking()
            && HasOpenSpellZone()
            && GetOpenMainMonsterZoneCount() >= 3
            && Bot.HasInDeck(CardId.EldlichTheGoldenLord)
            && cards != null
            && cards.Any(c => c != null && c.IsCode(CardId.VampireGrace));
    }

    private bool CanPrimeVampireGraceFromChangshi()
    {
        if (Duel.Player != 0
            || !CanPayVampireGraceCost()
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
        return armyTrigger || reverieTrigger;
    }

    private bool CanDiscardVampireGraceForReverie()
    {
        return Duel.Player == 0
            && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
            && CanPayVampireGraceCost()
            && HasVampireGraceRank6Payoff()
            && GetOpenMainMonsterZoneCount() >= 2;
    }

    private bool CanStartChangshiHandRescueRoute(IList<ClientCard> cards)
    {
        if (Duel.Player != 0 || changshiHandRescueRouteActive
            || !Bot.HasInHand(CardId.ChangshiTheSpiridao)
            || Bot.HasInHand(CardId.OfficiatingReverie))
        {
            return false;
        }

        bool hublotAccessible = HasHublotInHand()
            || Bot.HasInMonstersZone(CardId.Hublot, faceUp: true)
            || Bot.HasInDeck(CardId.Hublot)
            || (cards != null && cards.Any(c => c != null && IsHublot(c)));
        bool reverieAvailable = Bot.HasInDeck(CardId.OfficiatingReverie)
            || (cards != null && cards.Any(c => c != null
                && c.Location == CardLocation.Deck
                && c.IsCode(CardId.OfficiatingReverie)));
        bool pumpkingAvailable = HasPumpkingAccessible()
            || Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts);
        bool callAvailable = HasAnyCall() || HasSettableCallForPumpking();

        return hublotAccessible
            && reverieAvailable
            && pumpkingAvailable
            && callAvailable
            && Bot.HasInDeck(CardId.ArmyOfTheHaunted)
            && Bot.HasInDeck(CardId.EldlichTheGoldenLord)
            && Bot.HasInExtra(CardId.PumpkingTheGreatGhostKing)
            && Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
            && Bot.HasInExtra(CardId.TheUndyingLegion)
            && HasEldlichRouteExtraDeck();
    }

    private bool CanContinueChangshiHandRescueBeforeUndying()
    {
        if (!changshiHandRescueRouteActive
            || changshiHandRescueEldlichLoaded
            || Duel.Player != 0)
        {
            return false;
        }

        if (HasChangshiOnField()
            && !changshiMillAttempted
            && Bot.HasInDeck(CardId.EldlichTheGoldenLord))
        {
            return true;
        }

        ClientCard samuel = Bot.GetMonsters().FirstOrDefault(c => c != null
            && c.IsCode(CardId.OfficiatorOfDoomSamuel)
            && c.IsFaceup());
        if (samuel != null
            && samuel.Overlays != null
            && samuel.Overlays.Count > 0
            && !samuelFieldEffectCommittedThisTurn
            && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao))
        {
            return true;
        }

        if (HasGreatPumpkingOnField())
        {
            if (CanUsePumpkingHandEffectNow()
                || HasImmediatePumpkingActionPending())
            {
                return true;
            }

            List<ClientCard> materials = GetSamuelMaterials();
            if (!HasSamuelOnField()
                && materials.Count == 2
                && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao))
            {
                return true;
            }
        }

        bool hublotAndReverieReady = Bot.GetMonsters().Any(c => c != null
                && c.IsFaceup() && IsHublot(c))
            && Bot.HasInMonstersZone(CardId.OfficiatingReverie, faceUp: true);
        if (!HasGreatPumpkingOnField() && hublotAndReverieReady)
            return true;

        return Bot.HasInHand(CardId.OfficiatingReverie)
            && Bot.HasInHand(CardId.ChangshiTheSpiridao);
    }

    private int GetHublotSendTargetId(IList<ClientCard> cards)
    {
        if (changshiHandRescueRouteActive
            && Bot.HasInHand(CardId.ChangshiTheSpiridao)
            && cards.Any(c => c != null
                && c.IsCode(CardId.OfficiatingReverie)))
        {
            DebugRoute("Hublot rescue send: Reverie for Changshi discard");
            return CardId.OfficiatingReverie;
        }

        if (CanStartChangshiHandRescueRoute(cards))
        {
            changshiHandRescueRouteActive = true;
            changshiHandRescueEldlichLoaded = false;
            DebugRoute("START Changshi-hand rescue: Hublot send/recover Reverie");
            return CardId.OfficiatingReverie;
        }

        if (CanPrimeVampireGraceFromHublot(cards))
        {
            vampireGraceRouteActive = true;
            DebugRoute("START Vampire Grace route: Hublot loads Grace before Pumpking/Changshi");
            return CardId.VampireGrace;
        }

        bool pumpkingReady = HasPumpkingInHand() || HasPumpkingInGrave()
            || pumpkingSearchSucceeded;

        if (!pumpkingReady)
        {
            ClientCard pumpking = cards.FirstOrDefault(c => c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
            if (pumpking != null)
                return CardId.PumpkingTheKingOfGraveGhosts;
        }

        if (!Bot.HasInGraveyard(CardId.OfficiatingReverie)
            && cards.Any(c => c.IsCode(CardId.OfficiatingReverie)))
        {
            return CardId.OfficiatingReverie;
        }

        if (!Bot.HasInGraveyard(CardId.ArmyOfTheHaunted)
            && cards.Any(c => c.IsCode(CardId.ArmyOfTheHaunted)))
        {
            return CardId.ArmyOfTheHaunted;
        }

        if (!HasFaceupFieldSpell()
            && !Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
            && cards.Any(c => c.IsCode(CardId.EldlichTheGoldenLord)))
        {
            return CardId.EldlichTheGoldenLord;
        }

        if (HasFaceupFieldSpell()
            && !Bot.HasInGraveyard(CardId.DoomkingBalerdroch)
            && cards.Any(c => c.IsCode(CardId.DoomkingBalerdroch)))
        {
            return CardId.DoomkingBalerdroch;
        }

        if (cards.Any(c => c.IsCode(CardId.Mezuki)))
            return CardId.Mezuki;
        if (cards.Any(c => c.IsCode(CardId.ChangshiTheSpiridao)))
            return CardId.ChangshiTheSpiridao;
        if (cards.Any(c => c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)))
            return CardId.PumpkingTheKingOfGraveGhosts;

        return cards.FirstOrDefault()?.Id ?? 0;
    }

    private bool CanAcceptZombieLock()
    {
        if (zombieLockedThisTurn)
            return true;

        if (Bot.HasInExtra(CardId.Varudras)
            && Bot.GetMonsters().Count(c => c.IsFaceup() && c.Level == 10
                && !c.HasType(CardType.Xyz | CardType.Link)) >= 2)
        {
            return false;
        }

        return true;
    }

    private static readonly int[] ChangshiKnownDeckTargets =
    {
        CardId.VampireGrace,
        CardId.AshBlossom,
        CardId.Mezuki,
        CardId.Hublot,
        CardId.PumpkingTheKingOfGraveGhosts,
        CardId.GreatMammothOfTheNetherworld,
        CardId.StareOfTheSnakeHair,
        CardId.ArmyOfTheHaunted,
        CardId.DoomkingBalerdroch,
        CardId.EldlichTheGoldenLord,
        CardId.OfficiatingReverie
    };

    private bool HasChangshiDeckTargetAvailable()
    {

        return GetChangshiMillTargetId(null, false) != 0;
    }

    private int GetChangshiMillTargetId(
        IList<ClientCard> cards,
        bool logDecision = true)
    {

        List<ClientCard> deckCards = cards == null
            ? new List<ClientCard>()
            : cards.Where(c => c != null && c.Location == CardLocation.Deck).ToList();
        Func<int, bool> available = id => cards == null
            ? Bot.HasInDeck(id)
            : deckCards.Any(c => c.IsCode(id));

        if (changshiHandRescueRouteActive
            && HasSamuelOnField()
            && available(CardId.EldlichTheGoldenLord))
        {
            if (logDecision)
                DebugRoute("Changshi rescue target: Eldlich from Deck");
            return CardId.EldlichTheGoldenLord;
        }

        if (IsVampireGraceRouteLive()
            && available(CardId.EldlichTheGoldenLord))
        {
            if (logDecision)
                DebugRoute("Changshi Grace route target: Eldlich from Deck");
            return CardId.EldlichTheGoldenLord;
        }

        if (ShouldStartAshReplayLine(available(CardId.AshBlossom)))
        {
            if (logDecision)
                DebugRoute("Changshi target: Ash Blossom from Deck (Urara route)");
            return CardId.AshBlossom;
        }

        bool hasLevel6ReviveTarget = Bot.Graveyard.Any(c => IsLevel6Zombie(c) && c.IsCanRevive()
            && !c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));

        if (available(CardId.VampireGrace)
            && CanPrimeVampireGraceFromChangshi())
        {
            vampireGraceRouteActive = true;
            if (logDecision)
                DebugRoute("Changshi target: Vampire Grace with guaranteed Army/Reverie trigger");
            return CardId.VampireGrace;
        }

        if (Bot.HasInHand(CardId.OfficiatingReverie)
            && available(CardId.ArmyOfTheHaunted))
        {
            if (logDecision)
                DebugRoute("Changshi target: Army from Deck; preserve hand Reverie extender");
            return CardId.ArmyOfTheHaunted;
        }

        if (!hasLevel6ReviveTarget
            && available(CardId.OfficiatingReverie))
        {
            if (logDecision)
                DebugRoute("Changshi target: Reverie from Deck for Samuel revive");
            return CardId.OfficiatingReverie;
        }

        if (Duel.Turn >= 2
            && Bot.Graveyard.Any(c => IsZombie(c) && c.IsCanRevive())
            && available(CardId.Mezuki))
        {
            if (logDecision)
                DebugRoute("Changshi target: Mezuki from Deck (turn 2+ extender)");
            return CardId.Mezuki;
        }

        if (HasFaceupFieldSpell()
            && !Bot.HasInGraveyard(CardId.DoomkingBalerdroch)
            && !Bot.HasInMonstersZone(CardId.DoomkingBalerdroch, faceUp: true)
            && available(CardId.DoomkingBalerdroch))
        {
            if (logDecision)
                DebugRoute("Changshi target: Doomking from Deck for self-revive");
            return CardId.DoomkingBalerdroch;
        }

        if (available(CardId.ArmyOfTheHaunted))
        {
            if (logDecision)
                DebugRoute("Changshi target: Army from Deck fallback");
            return CardId.ArmyOfTheHaunted;
        }
        if (available(CardId.EldlichTheGoldenLord))
        {
            if (logDecision)
                DebugRoute("Changshi target: Eldlich from Deck fallback");
            return CardId.EldlichTheGoldenLord;
        }
        if (available(CardId.Mezuki))
        {
            if (logDecision)
                DebugRoute("Changshi target: Mezuki from Deck fallback");
            return CardId.Mezuki;
        }
        if (available(CardId.OfficiatingReverie))
            return CardId.OfficiatingReverie;
        if (available(CardId.GreatMammothOfTheNetherworld))
            return CardId.GreatMammothOfTheNetherworld;
        if (available(CardId.PumpkingTheKingOfGraveGhosts))
            return CardId.PumpkingTheKingOfGraveGhosts;
        if (available(CardId.Hublot))
            return CardId.Hublot;
        if (available(CardId.StareOfTheSnakeHair))
            return CardId.StareOfTheSnakeHair;

        if (logDecision)
            DebugRoute("HOLD Changshi mill: no profitable Deck target");
        return 0;
    }

    private IList<ClientCard> SelectPumpkingDeckSummonTarget(
        IList<ClientCard> cards,
        int min,
        int max)
    {
        if (Duel.Player == 1)
        {

            if (pendingSnakehairDisableTarget != null
                && IsLiveEnemyMonster(pendingSnakehairDisableTarget)
                && pendingSnakehairDisableTarget.IsAttack()
                && cards.Any(c => c.IsCode(CardId.StareOfTheSnakeHair)))
            {
                DebugRoute("Pumpking opponent-turn bridge: fetch Snakehair target="
                    + pendingSnakehairDisableTarget.Id);
                return SelectByIdPriority(cards, min, max,
                    CardId.StareOfTheSnakeHair);
            }

            if (pendingMammothDestroyTarget != null
                && IsLiveEnemyFieldCard(pendingMammothDestroyTarget)
                && !pendingMammothDestroyTarget.IsShouldNotBeTarget()
                && cards.Any(c => c.IsCode(CardId.GreatMammothOfTheNetherworld)))
            {
                DebugRoute("Pumpking opponent-turn bridge: fetch Mammoth target="
                    + pendingMammothDestroyTarget.Id);
                return SelectByIdPriority(cards, min, max,
                    CardId.GreatMammothOfTheNetherworld);
            }

            ClientCard dangerousAttack = Enemy.GetMonsters()
                .Where(ShouldPreemptWithSnakehair)
                .OrderByDescending(c => c.IsMonsterDangerous())
                .ThenByDescending(c => c.Attack)
                .FirstOrDefault();
            if (dangerousAttack != null
                && cards.Any(c => c.IsCode(CardId.StareOfTheSnakeHair)))
            {
                pendingSnakehairDisableTarget = dangerousAttack;
                DebugRoute("Pumpking opponent-turn summon: Snakehair target="
                    + dangerousAttack.Id);
                return SelectByIdPriority(cards, min, max,
                    CardId.StareOfTheSnakeHair);
            }

            ClientCard mammothTarget = GetMammothPreemptTarget();
            if (mammothTarget != null
                && cards.Any(c => c.IsCode(CardId.GreatMammothOfTheNetherworld)))
            {
                pendingMammothDestroyTarget = mammothTarget;
                DebugRoute("Pumpking opponent-turn summon: Mammoth target="
                    + mammothTarget.Id);
                return SelectByIdPriority(cards, min, max,
                    CardId.GreatMammothOfTheNetherworld);
            }

            DebugRoute("Pumpking opponent-turn target disappeared: forced recovery body");
            return SelectByIdPriority(cards, min, max,
                CardId.ArmyOfTheHaunted,
                CardId.OfficiatingReverie,
                CardId.ChangshiTheSpiridao,
                CardId.StareOfTheSnakeHair,
                CardId.GreatMammothOfTheNetherworld,
                CardId.Hublot);
        }

        if (!changshiHandRescueRouteActive
            && CanStartChangshiHandRescueRoute(cards)
            && cards.Any(c => c != null && IsHublot(c)))
        {
            changshiHandRescueRouteActive = true;
            changshiHandRescueEldlichLoaded = false;
            DebugRoute("START Changshi-hand rescue: Pumpking fetch Hublot");
            return SelectByIdPriority(cards, min, max, CardId.Hublot);
        }

        if (changshiHandRescueRouteActive
            && Bot.HasInHand(CardId.ChangshiTheSpiridao)
            && cards.Any(c => c != null && IsHublot(c)))
        {
            DebugRoute("Pumpking rescue summon target: Hublot; convert Changshi hand brick");
            return SelectByIdPriority(cards, min, max, CardId.Hublot);
        }

        if (changshiHandRescueRouteActive
            && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao)
            && cards.Any(c => c != null && c.IsCode(CardId.ArmyOfTheHaunted)))
        {
            DebugRoute("Pumpking rescue summon target: Army; preserve Changshi for Samuel");
            return SelectByIdPriority(cards, min, max,
                CardId.ArmyOfTheHaunted);
        }

        return SelectByIdPriority(cards, min, max,
            CardId.ChangshiTheSpiridao,
            CardId.ArmyOfTheHaunted,
            CardId.OfficiatingReverie,
            CardId.VampireGrace,
            CardId.Hublot,
            CardId.GreatMammothOfTheNetherworld,
            CardId.StareOfTheSnakeHair);
    }

    private IList<ClientCard> SelectChangshiDeckTarget(
        IList<ClientCard> cards,
        int min,
        int max)
    {
        List<ClientCard> deckCards = cards
            .Where(c => c != null && c.Location == CardLocation.Deck)
            .ToList();
        selectedChangshiMillId = GetChangshiMillTargetId(deckCards);

        ClientCard target = selectedChangshiMillId == 0
            ? null
            : deckCards.FirstOrDefault(c => c.IsCode(selectedChangshiMillId));
        if (target == null)
        {
            DebugRoute("BLOCK Changshi selection: no profitable Deck candidate; never spend a hand card");
            return null;
        }

        selectedChangshiMillId = target.Id;
        return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
    }
}
