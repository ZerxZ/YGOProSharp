namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    public override void OnNewTurn()
    {
        if (Duel.Player == 0)
        {
            myTurnCount++;
        }
        // reset
        useLightningCrash = false;
        useHamonSearchEffectAlready = false;
        currentNegateCardList.Clear();
        currentDestroyCardList.Clear();
        enemyPlaceThisTurn.Clear();
        paradise = 3;
        normalSummon = false;
        useRaviel = false;
        useOchestFromField = false;
        //useOchestFromGY = false;
        unleashingHamonLinePlan = false;
        fallenParadiseTarget = 0;
        fallenParadiseCostCode = 0;
        Martyrx3 = false;
        resolvingColossusSummon = false;
        resolvingSPLittleKnightSummon = false;
        spLittleKnightMaterialPlan.Clear();
        resolvingRank10Summon = false;
        rank10MaterialPlan.Clear();
        resolvingGustavRocketSummon = false;
        gustavRocketDiscardPlan = null;
        gustavRocketDiscardSelected = false;
        gustavRocketMaxSelected = false;

        base.OnNewTurn();
    }

    public override void OnChainEnd()
    {
        // 连锁被中断时也必须清除尚未执行的目标和选卡计划。
        currentNegateCardList.Clear();
        currentDestroyCardList.Clear();
        unleashingHamonLinePlan = false;
        fallenParadiseTarget = 0;
        fallenParadiseCostCode = 0;

        base.OnChainEnd();
    }

    public override bool OnSelectHand() => true;

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.AmeNoMurakumoNoMitsurugi, 3))
        {
            bool shouldDiscard = Bot.Hand.Count >= 2;
            Logger.DebugWriteLine($"[MURAKUMO] Sacred Beast choose discard={shouldDiscard}, hand={Bot.Hand.Count}");
            return shouldDiscard;
        }

        return base.OnSelectYesNo(desc);
    }

    public override int OnSelectOption(IList<int> options)
    {
        ChainInfo currentSolvingChain = Duel.GetCurrentSolvingChainInfo();
        Logger.DebugWriteLine($"OnSelectOption: CurrentSolving={currentSolvingChain} count={options.Count} options=[{string.Join(", ", options.Select((v, i) => $"{i}:{v}"))}]");
        if (Duel.Phase == DuelPhase.End && Duel.Player == 0 && Bot.HasInMonstersZone(CardId.SuperdreadnoughtRailCannonGustavRocket, true))
        {
            ClientCard rocket = Bot.GetMonsters()
                .FirstOrDefault(c => c != null
                    && c.IsFaceup()
                    && c.IsCode(CardId.SuperdreadnoughtRailCannonGustavRocket));

            if (rocket != null && rocket.Overlays != null && rocket.Overlays.Count > 0)
            {
                Logger.DebugWriteLine("Gustav Rocket End Phase: detach overlay YES");
                return 0;
            }
        }
        if (currentSolvingChain != null
            && currentSolvingChain.ActivatePlayer == 0
            && currentSolvingChain.IsActivateCode(CardId.FallenParadiseOfTheSacredBeasts))
        {
            Logger.DebugWriteLine("Fallen Paradise SelectYesNo: YES");
            return 0;
        }
        Logger.DebugWriteLine("OnSelectOption Default");
        return base.OnSelectOption(options);
    }
}
