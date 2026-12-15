namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private bool IsHublot(ClientCard card)
    {
        return card != null && card.IsCode(CardId.Hublot);
    }

    private bool IsHublotId(int id)
    {
        return id == CardId.Hublot;
    }

    [System.Diagnostics.Conditional("PUMPKING_DEBUG")]
    private void DebugRoute(string message)
    {
    }

    [System.Diagnostics.Conditional("PUMPKING_DEBUG")]
    private void DebugCards(string label, IEnumerable<ClientCard> cards)
    {
    }

    private void SetStrategicPlan(
        StrategicGoal goal,
        ComboRoute route,
        string reason)
    {
        if (goal != currentStrategicGoal || route != currentComboRoute)
        {
            DebugRoute("PLAN goal=" + goal + " route=" + route
                + " reason=" + reason);
        }

        currentStrategicGoal = goal;
        currentComboRoute = route;
    }

    private bool HasCorePumpkingEndboard()
    {
        return Bot.HasInMonstersZone(CardId.TheUndyingLegion, faceUp: true)
            && Bot.HasInMonstersZone(CardId.OfficiatorOfDoomSamuel, faceUp: true);
    }

    private bool IsLaterTurnRecoveryState()
    {

        return Duel.Player == 0
            && Duel.Turn > 2
            && !HasCorePumpkingEndboard()
            && !HasConfirmedOpenStateBattleLethal()
            && !changshiHandRescueRouteActive
            && !eldlichRouteRank10CommitPending;
    }

    private bool CanBuildSurplusVarudras()
    {
        if (zombieLockedThisTurn || !Bot.HasInExtra(CardId.Varudras))
            return false;
        if (GetRank10Materials().Count != 2)
            return false;

        return eldlichRouteRank10CommitPending
            || eldlichRouteMarySummoned
            || HasCorePumpkingEndboard();
    }

    private bool CanEnableEldlichWithNormalZombie()
    {
        if (Duel.Player != 0 || summonCount <= 0 || zombieLockedThisTurn
            || dominusImpulseHandLock || !HasOpenMainMonsterZone())
        {
            return false;
        }
        if (HasDirectPumpkingLineAvailable())
            return false;
        if (!HasEldlichRouteExtraDeck())
            return false;

        bool fieldAccess = HasFaceupFieldSpell()
            || Bot.HasInHand(CardId.DeltaOfInvitation)
            || Bot.HasInHand(CardId.Terraforming);
        bool eldlichAccess = Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
            || Bot.HasInDeck(CardId.EldlichTheGoldenLord);
        return fieldAccess && eldlichAccess;
    }

    private void RecalculateStrategicPlan(string reason)
    {
        ObservePumpkingStarterState();

        if (Duel.Player == 1)
        {
            if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 1)
            {
                SetStrategicPlan(StrategicGoal.NegateImmediateThreat,
                    currentComboRoute, reason);
                return;
            }

            if (enemyCommitmentWindow)
            {
                SetStrategicPlan(StrategicGoal.RemoveImmediateThreat,
                    currentComboRoute, reason);
                return;
            }

            SetStrategicPlan(StrategicGoal.PreserveEndboard,
                currentComboRoute, reason);
            return;
        }

        if (ashReplayLineActive)
        {
            SetStrategicPlan(StrategicGoal.CompleteUraraRoute,
                ComboRoute.UraraRecovery, reason);
            return;
        }

        if (eldlichRouteRank10CommitPending)
        {
            SetStrategicPlan(StrategicGoal.CompleteEldlichRoute,
                ComboRoute.EldlichRank10, reason);
            return;
        }

        if (IsPumpkingComboInProgress())
        {
            int requiredLevel6Bodies = HasSamuelOnField() ? 2 : 3;
            StrategicGoal goal = CountFreeLevel6ForGreatPumpking()
                    < requiredLevel6Bodies
                ? StrategicGoal.ProduceLevel6Bodies
                : StrategicGoal.CompleteNormalPumpkingRoute;
            SetStrategicPlan(goal, ComboRoute.NormalPumpking, reason);
            return;
        }

        if (eldlichRouteActive || eldlichRouteMarySummoned)
        {
            SetStrategicPlan(StrategicGoal.CompleteEldlichRoute,
                ComboRoute.EldlichRank10, reason);
            return;
        }

        if (CanBuildSurplusVarudras())
        {
            SetStrategicPlan(StrategicGoal.BuildVarudras,
                ComboRoute.VarudrasExtension, reason);
            return;
        }

        if (HasCorePumpkingEndboard())
        {
            SetStrategicPlan(StrategicGoal.PreserveEndboard,
                ComboRoute.PumpkingRecoveryLoop, reason);
            return;
        }

        if (HasDirectPumpkingLineAvailable())
        {
            SetStrategicPlan(StrategicGoal.SecurePumpking,
                ComboRoute.NormalPumpking, reason);
            return;
        }

        if (CanEnableEldlichWithNormalZombie())
        {
            SetStrategicPlan(StrategicGoal.EnableEldlichWithNormalZombie,
                ComboRoute.BrickEldlich, reason);
            return;
        }

        SetStrategicPlan(StrategicGoal.None, ComboRoute.None, reason);
    }
}
