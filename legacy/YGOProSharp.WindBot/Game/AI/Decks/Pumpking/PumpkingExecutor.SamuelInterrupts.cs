namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private InterruptPlan BuildSamuelBridgePlan(
        IEnumerable<ClientCard> reviveTargets,
        ClientCard chainSource)
    {
        ClientCard snakehairTarget = GetSamuelSnakehairInteractionTarget(
            chainSource);
        if (snakehairTarget != null)
        {
            ClientCard revive = GetSamuelBridgeReviveTarget(
                reviveTargets,
                CardId.StareOfTheSnakeHair,
                CardId.StareOfTheSnakeHair);
            if (revive != null)
            {
                return new InterruptPlan
                {
                    Mode = InterruptMode.SamuelPreemptSnakehair,
                    ChainSource = chainSource,
                    EnemyTarget = snakehairTarget,
                    FollowUpTarget = snakehairTarget,
                    SamuelReviveTarget = revive,
                    SamuelDisableTarget = GetSamuelOptionalDisableTargetForRevive(
                        revive, chainSource),
                    Reason = revive.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                        ? "revive Pumpking to fetch Snakehair for a threat Samuel cannot directly cover"
                        : "revive Snakehair to stop a meaningful attack-position threat"
                };
            }
        }

        ClientCard mammothTarget = GetSamuelMammothInteractionTarget(
            chainSource);
        if (mammothTarget != null
            && !activatedThisTurn.Contains(CardId.GreatMammothOfTheNetherworld))
        {
            ClientCard revive = GetSamuelBridgeReviveTarget(
                reviveTargets,
                CardId.GreatMammothOfTheNetherworld,
                CardId.GreatMammothOfTheNetherworld);
            if (revive != null)
            {
                return new InterruptPlan
                {
                    Mode = InterruptMode.SamuelPreemptMammoth,
                    ChainSource = chainSource,
                    EnemyTarget = mammothTarget,
                    FollowUpTarget = mammothTarget,
                    SamuelReviveTarget = revive,
                    SamuelDisableTarget = GetSamuelOptionalDisableTargetForRevive(
                        revive, chainSource),
                    Reason = revive.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                        ? "revive Pumpking to fetch Mammoth for a field threat Samuel cannot directly cover"
                        : "revive Mammoth to remove a meaningful field threat"
                };
            }
        }

        return null;
    }

    private InterruptPlan BuildSamuelOpponentPlan()
    {
        if (Duel.Player != 1
            || IsFriendlyChainInProgress()
            || (Duel.Phase != DuelPhase.Main1
                && Duel.Phase != DuelPhase.Main2)
            || !HasSamuelOnField()
            || samuelFieldEffectCommittedThisTurn
            || !HasOpenMainMonsterZone())
        {
            return null;
        }

        ClientCard samuel = Bot.GetMonsters().FirstOrDefault(c => c != null
            && c.IsFaceup()
            && c.IsCode(CardId.OfficiatorOfDoomSamuel));
        if (samuel == null || samuel.IsDisabled()
            || IsCardEffectNegated(samuel)
            || samuel.Overlays == null || samuel.Overlays.Count <= 0)
        {
            return null;
        }

        List<ClientCard> reviveTargets = Bot.Graveyard
            .Where(c => c != null && c != samuel && IsZombie(c) && c.IsCanRevive())
            .ToList();
        if (reviveTargets.Count == 0)
            return null;

        ClientCard chainSource = Duel.CurrentChain.Count > 0
            && Duel.LastChainPlayer == 1
                ? Util.GetLastChainCard() : null;

        if (chainSource != null)
        {
            ClientCard madGoldenControlTarget = GetMadGoldenControlTarget();
            if (madGoldenControlTarget != null)
            {
                ClientCard emergencyRevive =
                    GetSamuelEmergencyReviveBeforeControlCandidate(reviveTargets);
                if (emergencyRevive != null)
                {
                    return new InterruptPlan
                    {
                        Mode = InterruptMode.SamuelReactiveReviveBeforeControl,
                        ChainSource = chainSource,
                        EnemyTarget = madGoldenControlTarget,
                        SamuelReviveTarget = emergencyRevive,
                        SamuelDisableTarget = GetSamuelOptionalDisableTargetForRevive(
                            emergencyRevive, chainSource),
                        Reason = "Mad Golden targeted our field monster; spend Samuel and revive value before control changes"
                    };
                }
            }

            if (IsSamuelReactiveSource(chainSource))
            {
                ClientCard directRevive = GetSamuelOpponentTurnReviveCandidate(
                    reviveTargets, chainSource);
                if (directRevive != null)
                {
                    return new InterruptPlan
                    {
                        Mode = InterruptMode.SamuelReactiveNegate,
                        ChainSource = chainSource,
                        EnemyTarget = chainSource,
                        SamuelReviveTarget = directRevive,
                        SamuelDisableTarget = chainSource,
                        Reason = "revive a Zombie whose ATK covers the current monster chain source"
                    };
                }
            }

            InterruptPlan bridge = BuildSamuelBridgePlan(
                reviveTargets, chainSource);
            if (bridge != null)
                return bridge;

            ClientCard otherRevive;
            ClientCard otherTarget = GetBestSamuelDirectDisableTarget(
                reviveTargets, null, out otherRevive);
            if (otherTarget != null && otherRevive != null)
            {
                return new InterruptPlan
                {
                    Mode = InterruptMode.SamuelPreemptNegate,
                    ChainSource = chainSource,
                    EnemyTarget = otherTarget,
                    SamuelReviveTarget = otherRevive,
                    SamuelDisableTarget = otherTarget,
                    Reason = "current source is not coverable; revive value and disable another live field threat"
                };
            }

            return null;
        }

        if (!enemyCommitmentWindow || enemyCommitmentTurn != Duel.Turn)
            return null;

        ClientCard selectedRevive;
        ClientCard disableTarget = GetBestSamuelDirectDisableTarget(
            reviveTargets, null, out selectedRevive);
        if (disableTarget != null && selectedRevive != null)
        {
            return new InterruptPlan
            {
                Mode = InterruptMode.SamuelPreemptNegate,
                EnemyTarget = disableTarget,
                SamuelReviveTarget = selectedRevive,
                SamuelDisableTarget = disableTarget,
                Reason = "revive a sufficient-ATK Zombie and disable the best live field threat"
            };
        }

        return BuildSamuelBridgePlan(reviveTargets, null);
    }

    private void CommitSamuelInterruptPlan(InterruptPlan plan)
    {
        pendingInterruptMode = plan != null ? plan.Mode : InterruptMode.Hold;
        plannedSamuelReviveId = plan != null && plan.SamuelReviveTarget != null
            ? plan.SamuelReviveTarget.Id : 0;
        samuelNegateTarget = plan != null
            ? plan.SamuelDisableTarget : null;

        samuelOpponentNegatePending = plan != null
            && samuelNegateTarget != null
            && samuelNegateTarget.IsMonster()
            && plan.SamuelReviveTarget != null
            && plan.SamuelReviveTarget.Attack
                >= Math.Max(0, samuelNegateTarget.Attack);

        if (plan != null && plan.Mode == InterruptMode.SamuelPreemptSnakehair)
            pendingSnakehairDisableTarget = plan.FollowUpTarget;
        if (plan != null && plan.Mode == InterruptMode.SamuelPreemptMammoth)
            pendingMammothDestroyTarget = plan.FollowUpTarget;

        samuelReviveSelectionPending = plan != null;
        samuelFieldEffectCommittedThisTurn = plan != null;
        plannedSamuelReviveResolved = false;
        selectedSamuelReviveId = 0;
        if (plan != null)
        {
            SetStrategicPlan(
                plan.Mode == InterruptMode.SamuelReactiveNegate
                    || plan.Mode == InterruptMode.SamuelPreemptNegate
                    || plan.Mode == InterruptMode.SamuelPreemptSnakehair
                    ? StrategicGoal.NegateImmediateThreat
                    : plan.Mode == InterruptMode.SamuelReactiveReviveBeforeControl
                        ? StrategicGoal.PreserveEndboard
                        : StrategicGoal.RemoveImmediateThreat,
                currentComboRoute,
                plan.Reason);
            DebugRoute("INTERRUPT mode=" + plan.Mode
                + " revive=" + plannedSamuelReviveId
                + " target=" + (plan.EnemyTarget != null
                    ? plan.EnemyTarget.Id.ToString() : "0")
                + " reason=" + plan.Reason);
            ClearEnemyCommitment("Samuel plan committed");
        }
    }

    private void ClearSamuelInterruptPlan()
    {
        pendingInterruptMode = InterruptMode.Hold;
        plannedSamuelReviveId = 0;
        plannedSamuelReviveResolved = false;
        samuelReviveSelectionPending = false;
        samuelOwnTurnValueRevivePending = false;
        samuelOpponentNegatePending = false;
        samuelNegateTarget = null;
    }
}
