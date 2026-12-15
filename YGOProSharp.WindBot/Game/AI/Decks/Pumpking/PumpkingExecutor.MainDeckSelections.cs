namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private IList<ClientCard> SelectForPumpkingTheKingOfGraveGhosts(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.Set)
            return SelectByIdPriority(cards, min, max, CardId.CallOfTheHaunted);
        if (hint == HintMsg.Discard || hint == HintMsg.ToGrave)
            return SelectPumpkingDiscard(cards, min, max);
        if (hint == HintMsg.SpSummon)
            return SelectPumpkingDeckSummonTarget(cards, min, max);
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForStareOfTheSnakeHair(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.AddToHand)
        {

            DebugRoute("Snakehair search target: Ectoplasmic first");
            return SelectByIdPriority(cards, min, max,
                CardId.EctoplasmicFortification,
                CardId.CallOfTheHaunted,
                CardId.VortexOfTime);
        }
        if (hint == HintMsg.Disable
            && pendingSnakehairDisableTarget != null)
        {
            ClientCard exact = FindMatchingCandidate(
                cards, pendingSnakehairDisableTarget);
            if (exact != null)
            {
                pendingSnakehairDisableTarget = null;
                return Util.CheckSelectCount(
                    new List<ClientCard> { exact }, cards, min, max);
            }
        }
        return SelectEnemyField(cards, min, max);
    }

    private IList<ClientCard> SelectForEctoplasmicFortification(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.AddToHand)
        {
            int searchTarget = GetEctoplasmicSearchTargetId();
            if (searchTarget == CardId.Hublot)
            {
                DebugRoute("Ectoplasmic search target: Hublot (no Hublot in hand)");
                return SelectByIdPriority(cards, min, max,
                    CardId.Hublot,
                    CardId.PumpkingTheKingOfGraveGhosts,
                    CardId.ArmyOfTheHaunted,
                    CardId.ChangshiTheSpiridao,
                    CardId.OfficiatingReverie);
            }

            DebugRoute("Ectoplasmic search target: Pumpking (Hublot already in hand)");
            return SelectByIdPriority(cards, min, max,
                CardId.PumpkingTheKingOfGraveGhosts,
                CardId.Hublot,
                CardId.ArmyOfTheHaunted,
                CardId.ChangshiTheSpiridao,
                CardId.OfficiatingReverie);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForDeltaOfInvitation(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.ToGrave)
        {
            if (CanStartEldlichRoute()
                && cards.Any(c => c.IsCode(CardId.EldlichTheGoldenLord)))
            {
                selectedDeltaSendId = CardId.EldlichTheGoldenLord;
                return SelectByIdPriority(cards, min, max,
                    CardId.EldlichTheGoldenLord);
            }

            selectedDeltaSendId = cards.Any(c => c.IsCode(CardId.DoomkingBalerdroch))
                ? CardId.DoomkingBalerdroch
                : CardId.EldlichTheGoldenLord;
            return SelectByIdPriority(cards, min, max,
                selectedDeltaSendId);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForFoolishBurial(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.ToGrave)
        {
            int plannedTarget = selectedFoolishBurialSendId;
            if (plannedTarget == 0
                || !cards.Any(c => c != null && c.IsCode(plannedTarget)))
            {
                plannedTarget = GetFoolishBurialPlannedTargetId(cards);
            }

            if (plannedTarget == 0)
            {
                DebugRoute("ERROR Foolish prompt lost its profitable planned target");
                return null;
            }

            selectedFoolishBurialSendId = plannedTarget;
            DebugRoute("Foolish committed target=" + plannedTarget
                + " reason=" + GetFoolishBurialPlanReason(plannedTarget));
            return SelectByIdPriority(cards, min, max, plannedTarget);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForOfficiatingReverie(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.Discard || hint == HintMsg.ToGrave)
            return SelectReverieDiscard(cards, min, max);
        if (hint == HintMsg.SpSummon)
            return SelectReverieReviveTarget(cards, min, max);
        if (hint == HintMsg.XyzMaterial)
            return SelectReverieOverlayReloadTarget(cards, min, max);
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForArmyOfTheHaunted(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.Set)
            return SelectByIdPriority(cards, min, max, CardId.CallOfTheHaunted);
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForCallOfTheHaunted(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.SpSummon)
            return SelectCallReviveTarget(cards, min, max);
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForMezuki(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.SpSummon)
            return SelectMezukiReviveTarget(cards, min, max);
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForChangshiTheSpiridao(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.ToGrave)
            return SelectChangshiDeckTarget(cards, min, max);
        if (hint == HintMsg.Remove)
        {
            return SelectByIdPriority(cards, min, max,
                CardId.VampireGrace,
                CardId.Mezuki,
                CardId.ArmyOfTheHaunted,
                CardId.GreatMammothOfTheNetherworld,
                CardId.StareOfTheSnakeHair,
                CardId.DoomkingBalerdroch,
                CardId.PumpkingTheKingOfGraveGhosts);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForGreatMammothOfTheNetherworld(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.Destroy)
        {
            if (pendingMammothDestroyTarget != null)
            {
                ClientCard exact = FindMatchingCandidate(
                    cards, pendingMammothDestroyTarget);
                if (exact != null)
                {
                    pendingMammothDestroyTarget = null;
                    return Util.CheckSelectCount(
                        new List<ClientCard> { exact }, cards, min, max);
                }
            }
            return SelectEnemyField(cards, min, max);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForEldlichTheGoldenLord(CardSelectionPrompt prompt, ChainInfo chain)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.SpSummon)
        {
            DebugRoute("Eldlich GY effect summon target: Eldlich");
            return SelectByIdPriority(cards, min, max,
                CardId.EldlichTheGoldenLord,
                CardId.EldlichTheMadGoldenLord,
                CardId.DoomkingBalerdroch);
        }
        if (hint == HintMsg.ToGrave)
        {
            if (chain != null && chain.ActivateLocation == CardLocation.Hand)
            {
                bool handCostPrompt = cards.All(c => c.Location == CardLocation.Hand);
                if (handCostPrompt)
                {
                    List<ClientCard> handCosts = cards
                        .Where(c => c.Controller == 0 && (c.IsSpell() || c.IsTrap()))
                        .OrderBy(c => c.IsCode(CardId.FoolishBurial) ? 0 : 1)
                        .ThenBy(c => c.IsCode(CardId.Terraforming) ? 0 : 1)
                        .ThenBy(c => c.IsCode(CardId.DeltaOfInvitation) ? 1 : 2)
                        .ThenBy(c => c.IsCode(CardId.CallOfTheHaunted) ? 10 : 1)
                        .ToList();
                    return Util.CheckSelectCount(handCosts, cards, min, max);
                }
                return SelectEnemyField(cards, min, max);
            }

            ClientCard selectedCost = FindMatchingCandidate(
                cards, pendingEldlichGraveFieldCost);
            if (selectedCost == null
                || GetEldlichGraveFieldCostScore(selectedCost) == int.MaxValue)
            {
                selectedCost = cards
                    .Where(c => GetEldlichGraveFieldCostScore(c) < int.MaxValue)
                    .OrderBy(GetEldlichGraveFieldCostScore)
                    .ThenBy(c => c.Sequence)
                    .FirstOrDefault();
            }
            pendingEldlichGraveFieldCost = null;
            if (selectedCost == null)
            {
                DebugRoute("ERROR Eldlich GY cost prompt has no committed safe instance");
                return null;
            }

            ClientCard linked = GetCallLinkedMonster(selectedCost);
            DebugRoute("Eldlich GY cost instance=" + selectedCost.Id
                + " seq=" + selectedCost.Sequence
                + " linkedMonster=" + (linked == null ? 0 : linked.Id)
                + " score=" + GetEldlichGraveFieldCostScore(selectedCost));
            return Util.CheckSelectCount(
                new List<ClientCard> { selectedCost }, cards, min, max);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForDoomkingBalerdroch(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.Remove)
        {
            List<ClientCard> field = GetEnemyFieldPriority(cards).Where(cards.Contains).ToList();
            if (field.Count > 0)
                return Util.CheckSelectCount(field, cards, min, max);
            return SelectEnemyGrave(cards, min, max);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForHublot(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.ToGrave)
        {
            selectedHublotSendId = GetHublotSendTargetId(cards);
            selectedHublotRecoverId = 0;
            if (changshiHandRescueRouteActive
                && selectedHublotSendId == CardId.OfficiatingReverie)
            {
                selectedHublotRecoverId = CardId.OfficiatingReverie;
                DebugRoute("Hublot rescue recover: Reverie to discard Changshi");
            }
            else if (CanRecoverPumpkingFromHublotNow()
                && (HasPumpkingInGrave()
                    || selectedHublotSendId == CardId.PumpkingTheKingOfGraveGhosts))
            {
                selectedHublotRecoverId = CardId.PumpkingTheKingOfGraveGhosts;
            }
            else if ((HasPumpkingInGrave()
                    || selectedHublotSendId == CardId.PumpkingTheKingOfGraveGhosts)
                && !HasPumpkingInHand())
            {
                DebugRoute("Hublot skip Pumpking recovery: no executable Call line");
            }
            else if (selectedHublotSendId == CardId.EldlichTheGoldenLord
                && ShouldRecoverEldlichFromHublot())
            {
                selectedHublotRecoverId = CardId.EldlichTheGoldenLord;
            }
            selectedHublotRecover = selectedHublotRecoverId != 0;
            DebugRoute("Hublot send=" + selectedHublotSendId
                + " recover=" + selectedHublotRecoverId);
            return SelectByIdPriority(cards, min, max, selectedHublotSendId);
        }

        if (hint == HintMsg.AddToHand)
        {
            return SelectByIdPriority(cards, min, max,
                selectedHublotRecoverId,
                CardId.PumpkingTheKingOfGraveGhosts,
                CardId.EldlichTheGoldenLord,
                selectedHublotSendId);
        }

        if (hint == HintMsg.SpSummon)
        {
            if (changshiHandRescueRouteActive
                && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao)
                && !HasGreatPumpkingOnField())
            {
                DebugRoute("Hublot rescue Xyz target: Great Pumpking first");
                return SelectHublotXyzTarget(cards, min, max,
                    CardId.PumpkingTheGreatGhostKing,
                    CardId.OfficiatorOfDoomSamuel);
            }

            if (IsVampireGraceRouteLive()
                && !HasGreatPumpkingOnField())
            {
                DebugRoute("Hublot Grace Xyz target: Great Pumpking first to release Call");
                return SelectHublotXyzTarget(cards, min, max,
                    CardId.PumpkingTheGreatGhostKing,
                    CardId.OfficiatorOfDoomSamuel);
            }

            if (Duel.Player == 1)
            {
                if (!Bot.HasInMonstersZone(CardId.OfficiatorOfDoomSamuel, faceUp: true))
                {
                    return SelectHublotXyzTarget(cards, min, max,
                        CardId.OfficiatorOfDoomSamuel,
                        HasFaceupCall() ? CardId.PumpkingTheGreatGhostKing : 0,
                        CardId.WollowFounderOfTheDrudgeDragons);
                }
                if (HasFaceupCall())
                {
                    return SelectHublotXyzTarget(cards, min, max,
                        CardId.PumpkingTheGreatGhostKing,
                        CardId.WollowFounderOfTheDrudgeDragons);
                }
            }

            if (samuelReviveResolved)
            {
                return SelectHublotXyzTarget(cards, min, max,
                    CardId.PumpkingTheGreatGhostKing,
                    CardId.OfficiatorOfDoomSamuel,
                    CardId.DhampirVampireSheridan,
                    CardId.WollowFounderOfTheDrudgeDragons);
            }

            return SelectHublotXyzTarget(cards, min, max,
                CardId.OfficiatorOfDoomSamuel,
                CardId.PumpkingTheGreatGhostKing,
                CardId.DhampirVampireSheridan,
                CardId.WollowFounderOfTheDrudgeDragons);
        }
        return SelectFallback(prompt);
    }
}
