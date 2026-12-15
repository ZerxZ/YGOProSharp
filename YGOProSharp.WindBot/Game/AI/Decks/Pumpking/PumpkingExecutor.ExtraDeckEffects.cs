namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private bool PumpkingGreatGhostKingActivate()
    {
        if (IsCardEffectNegated())
            return false;

        int searchDescription = Util.GetStringId(CardId.PumpkingTheGreatGhostKing, 1);
        int bounceDescription = Util.GetStringId(CardId.PumpkingTheGreatGhostKing, 2);
        bool explicitBounce = ActivateDescription == bounceDescription;
        bool searchWindow = ActivateDescription == searchDescription
            || (greatPumpkingSearchWindowPending && !explicitBounce);

        if (searchWindow && !greatPumpkingSearchAttempted
            && !greatPumpkingSearchResolved)
        {
            greatPumpkingSearchAttempted = true;
            greatPumpkingSearchWindowPending = false;
            DebugRoute("ACCEPT Great Pumpking on-summon search; desc="
                + ActivateDescription);
            return true;
        }

        if (explicitBounce)
        {

            if (ashReplayLineActive
                && !Bot.HasInMonstersZone(CardId.AshBlossom, faceUp: true))
            {
                return false;
            }
            if (greatPumpkingBounceAttempted || !HasSafeGreatPumpkingBounceTarget())
                return false;
            greatPumpkingBounceAttempted = true;
            DebugRoute("ACCEPT Great Pumpking bounce");
            return true;
        }

        return false;
    }

    private bool DhampirVampireSheridanActivate()
    {
        if (IsCardEffectNegated())
            return false;

        if (Card.Location == CardLocation.MonsterZone
            && Card.Overlays != null
            && Card.Overlays.Count > 0
            && GetSheridanSurplusRemovalTarget() != null)
        {
            sheridanRemovalAttemptedThisTurn = true;
            DebugRoute("ACCEPT Sheridan removal before any Undying overlay");
            return true;
        }

        return Card.Location == CardLocation.Grave
            && HasOpenMainMonsterZone()
            && Enemy.Graveyard.Any(c => c.IsMonster());
    }

    private bool OfficiatorOfDoomSamuelActivate()
    {
        if (IsCardEffectNegated())
            return false;

        if (Card.Location == CardLocation.Grave)
        {
            bool hasRecycleTarget = Bot.Graveyard.Any(c => c.IsMonster())
                || Enemy.Graveyard.Any(c => c.IsMonster());
            samuelGraveRecycleSelectionPending = hasRecycleTarget;
            return hasRecycleTarget;
        }

        if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
            return false;
        if (Card.Overlays.Count <= 0 || !HasOpenMainMonsterZone())
            return false;

        List<ClientCard> reviveTargets = Bot.Graveyard
            .Where(c => c != Card && IsZombie(c) && c.IsCanRevive())
            .ToList();
        if (reviveTargets.Count == 0)
            return false;

        if (Duel.Player == 1)
        {
            InterruptPlan plan = BuildSamuelOpponentPlan();
            if (plan == null)
            {
                DebugRoute("HOLD Samuel: no reactive/pre-emptive plan");
                return false;
            }

            CommitSamuelInterruptPlan(plan);
            return true;
        }

        ClientCard ownTurnValueTarget = null;

        if (changshiHandRescueRouteActive
            && !changshiHandRescueEldlichLoaded)
        {
            ownTurnValueTarget = reviveTargets.FirstOrDefault(c => c != null
                && c.IsCode(CardId.ChangshiTheSpiridao));
            if (ownTurnValueTarget == null)
            {
                DebugRoute("HOLD rescue Samuel: Changshi is not a legal revive target");
                return false;
            }
        }

        else if (ashReplayLineActive)
        {
            if (!reviveTargets.Any(c => c.IsCode(CardId.AshBlossom)))
            {
                DebugRoute("HOLD Samuel revive: Urara route has no legal Ash target");
                return false;
            }
        }
        else
        {
            bool completesGreatPumpking = CountFreeLevel6ForGreatPumpking() >= 1
                && reviveTargets.Any(c => IsLevel6Zombie(c)
                    && !c.IsCode(CardId.AshBlossom));
            if (!completesGreatPumpking)
            {
                ownTurnValueTarget = GetSamuelOwnTurnValueReviveTarget(
                    reviveTargets, commitFollowUpTarget: true);
                if (ownTurnValueTarget == null)
                {
                    DebugRoute("HOLD Samuel revive: no profitable own-turn value target");
                    return false;
                }
            }
        }

        pendingInterruptMode = InterruptMode.Hold;
        plannedSamuelReviveId = ownTurnValueTarget != null
            ? ownTurnValueTarget.Id : 0;
        plannedSamuelReviveResolved = false;
        samuelOpponentNegatePending = false;
        samuelNegateTarget = null;
        samuelReviveSelectionPending = true;
        samuelOwnTurnValueRevivePending = ownTurnValueTarget != null;
        samuelFieldEffectCommittedThisTurn = true;
        selectedSamuelReviveId = 0;
        DebugRoute(changshiHandRescueRouteActive
            && ownTurnValueTarget != null
            && ownTurnValueTarget.IsCode(CardId.ChangshiTheSpiridao)
                ? "ACCEPT rescue Samuel revive: lock Changshi target"
            : ashReplayLineActive
                ? "ACCEPT Samuel revive: lock Ash Blossom target"
                : ownTurnValueTarget != null
                    ? "ACCEPT Samuel revive before Undying: value target="
                        + ownTurnValueTarget.Id
                    : "ACCEPT Samuel revive: Level 6 continuation");
        return true;
    }

    private bool WollowActivate()
    {
        if (IsCardEffectNegated() || Enemy.Graveyard.Count == 0
            || IsFriendlyChainInProgress())
        {
            return false;
        }

        int desc = ActivateDescription;
        bool shuffleEffect = desc == Util.GetStringId(
            CardId.WollowFounderOfTheDrudgeDragons, 0);
        bool summonOrSetEffect = desc == Util.GetStringId(
            CardId.WollowFounderOfTheDrudgeDragons, 1);

        if (shuffleEffect && Card.Overlays.Count < 1)
            return false;
        if (summonOrSetEffect
            && (Card.Overlays.Count < 2 || !HasOpenMainMonsterZone()))
        {
            return false;
        }

        ClientCard lastChainCard = Duel.CurrentChain.Count > 0
            && Duel.LastChainPlayer == 1
            ? Util.GetLastChainCard()
            : null;
        bool chainTargetsEnemyGraveMonster = Duel.CurrentChain.Count > 0
            && Duel.LastChainPlayer == 1
            && Duel.ChainTargets.Any(c => c != null
                && c.Controller == 1
                && c.Location == CardLocation.Grave
                && c.IsMonster());
        bool reactingToEnemyGrave = lastChainCard != null
            && (lastChainCard.Location == CardLocation.Grave
                || lastChainCard.Location == CardLocation.Removed
                || chainTargetsEnemyGraveMonster);
        bool lateWindow = Duel.Phase >= DuelPhase.Main2;

        if (chainTargetsEnemyGraveMonster && summonOrSetEffect)
        {
            DebugRoute("HOLD Wollow summon/set mode: wait for graveyard-interrupt option");
            return false;
        }

        bool shouldActivate = reactingToEnemyGrave || lateWindow;
        DebugRoute(shouldActivate
            ? chainTargetsEnemyGraveMonster
                ? "ACCEPT Wollow: intercept announced enemy GY revival target"
                : "ACCEPT Wollow at reactive/late window"
            : "HOLD Wollow: preserve Quick Effect for meaningful timing");
        return shouldActivate;
    }

    private bool TheUndyingLegionActivate()
    {
        if (IsCardEffectNegated() || Duel.Player != 1)
            return false;
        if (IsFriendlyChainInProgress())
        {
            DebugRoute("HOLD Undying: do not chain to our own effect");
            return false;
        }
        if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
            return false;

        ClientCard target = GetUndyingReactiveTarget();
        if (target == null)
        {
            DebugRoute("HOLD Undying: wait for a meaningful opposing chain");
            return false;
        }

        pendingUndyingTarget = target;
        DebugRoute("ACCEPT Undying reactive attach target=" + target.Id
            + " location=" + target.Location);
        return true;
    }

    private bool FallenAngelActivate()
    {
        bool activate = Card.Location == CardLocation.Grave && !IsCardEffectNegated();
        if (activate && eldlichRouteRank10CommitPending)
            DebugRoute("ACCEPT Fallen Angel GY trigger: summon Mad Golden for Rank 10 line");
        return activate;
    }

    private bool IsMadGoldenControlTargetSafe(ClientCard target)
    {
        if (target == null
            || target.Controller != 1
            || target.Location != CardLocation.MonsterZone
            || !target.IsFaceup()
            || target.IsShouldNotBeTarget()
            || target.IsMonsterInvincible())
        {
            return false;
        }

        bool protectedDarkMagician = target.IsCode(CardId.DarkMagician)
            && Enemy.GetSpells().Any(c => c != null
                && c.IsFaceup()
                && !c.IsDisabled()
                && c.IsCode(CardId.EternalSoul));
        return !protectedDarkMagician;
    }

    private ClientCard GetMadGoldenSafeControlTarget(
        IEnumerable<ClientCard> source = null)
    {
        return (source ?? Enemy.GetMonsters())
            .Where(IsMadGoldenControlTargetSafe)
            .OrderByDescending(c => c.IsMonsterDangerous())
            .ThenByDescending(c => c.IsFloodgate())
            .ThenByDescending(c => c.GetDefensePower())
            .FirstOrDefault();
    }

    private bool EldlichTheMadGoldenLordActivate()
    {
        if (IsCardEffectNegated() || eldlichRouteRank10CommitPending)
            return false;
        return Bot.GetMonsters().Any(c => c != Card && IsZombie(c))
            && GetMadGoldenSafeControlTarget() != null;
    }

    private bool FlyingMaryActivate()
    {
        if (IsCardEffectNegated())
            return false;

        if (Card.Location == CardLocation.MonsterZone)
        {
            if (eldlichRouteRank10CommitPending
                && (Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
                    || Bot.Banished.Any(c => c != null && c.IsCode(CardId.EldlichTheGoldenLord))))
            {
                flyingMaryComebackPumpkingPending = false;
                flyingMaryEldlichReviveSelectionPending = true;
                DebugRoute("ACCEPT Flying Mary Eldlich revive: lock Eldlich target for Rank 10 line");
                return true;
            }

            if (ShouldFlyingMaryRevivePumpkingForComeback())
            {
                flyingMaryComebackPumpkingPending = true;
                DebugRoute("ACCEPT Flying Mary comeback: revive Pumpking; "
                    + "turn=" + Duel.Turn
                    + " pumpkingSummonEffectUsed="
                    + pumpkingSummonEffectAttempted);
                return true;
            }

            flyingMaryComebackPumpkingPending = false;
            return Bot.Graveyard.Any(c => IsZombie(c) && c.Level >= 5 && c.IsCanRevive())
                || Bot.Banished.Any(c => IsZombie(c) && c.Level >= 5);
        }

        if (Card.Location == CardLocation.SpellZone)
        {
            int highestZombieAttack = Bot.GetMonsters()
                .Where(c => IsZombie(c) && c.Level >= 5)
                .Select(c => c.Attack)
                .DefaultIfEmpty(0)
                .Max();
            return Enemy.GetMonsters().Any(c => c.Attack <= highestZombieAttack && !c.IsShouldNotBeTarget());
        }

        return false;
    }

    private bool VampireSuckerActivate()
    {
        if (IsCardEffectNegated())
            return false;

        if (ActivateDescription == Util.GetStringId(CardId.VampireSucker, 0))
        {
            DebugRoute("HOLD Vampire Sucker opponent-GY revive effect");
            return false;
        }

        return true;
    }
}
