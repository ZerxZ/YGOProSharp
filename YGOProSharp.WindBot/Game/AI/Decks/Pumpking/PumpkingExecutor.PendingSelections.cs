namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private bool TrySelectCostOrSearch(CardSelectionPrompt prompt, out IList<ClientCard> selection)
    {
        var (cards, min, max, hint, _) = prompt;
        selection = null;
        if (pendingEldlichGraveFieldCost != null
            && hint == HintMsg.ToGrave
            && cards != null
            && cards.Count > 0
            && cards.All(c => c != null
                && c.Controller == 0
                && c.Location == CardLocation.SpellZone
                && (c.IsSpell() || c.IsTrap())))
        {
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
                DebugRoute("ERROR Eldlich GY exact cost vanished; no whitelist fallback");
                return true;
            }

            ClientCard linked = GetCallLinkedMonster(selectedCost);
            DebugRoute("LOCK Eldlich GY cost instance=" + selectedCost.Id
                + " seq=" + selectedCost.Sequence
                + " linkedMonster=" + (linked == null ? 0 : linked.Id)
                + " score=" + GetEldlichGraveFieldCostScore(selectedCost));
            selection = Util.CheckSelectCount(
                new List<ClientCard> { selectedCost }, cards, min, max);
            return true;
        }

        bool reverieOverlayPrompt = reverieOverlaySelectionPending
            && cards != null
            && cards.Count > 0
            && cards.All(c => c != null
                && c.Controller == 0
                && c.IsOnField()
                && c.IsFaceup()
                && IsZombie(c)
                && c.HasType(CardType.Xyz));
        if (reverieOverlayPrompt)
        {
            IList<ClientCard> reload = SelectReverieOverlayReloadTarget(
                cards, min, max);
            if (reload != null)
            {
                selection = reload;
                return true;
            }
        }

        if (eldlichRouteRank10CommitPending
            && hint == HintMsg.SpSummon
            && cards != null
            && cards.Count > 0)
        {
            ClientCard mad = cards.FirstOrDefault(c => c != null
                && c.IsCode(CardId.EldlichTheMadGoldenLord));
            if (mad != null)
            {
                DebugRoute("Fallen Angel target fallback: Mad Golden for committed Rank 10 line");
                selection = Util.CheckSelectCount(
                    new List<ClientCard> { mad }, cards, min, max);
                return true;
            }
        }

        if (greatPumpkingSearchAttempted && !greatPumpkingSearchResolved
            && hint == HintMsg.AddToHand
            && cards.Any(c => c.Location == CardLocation.Deck))
        {
            selection = SelectGreatPumpkingSearchTarget(cards, min, max);
            return true;
        }

        if (hint == HintMsg.RemoveXyz)
        {
            selection = SelectXyzDetachMaterial(cards, min, max);
            return true;
        }
        return false;
    }

    private bool TrySelectRevival(CardSelectionPrompt prompt, out IList<ClientCard> selection)
    {
        var (cards, min, max, hint, _) = prompt;
        selection = null;
        if (callReviveSelectionPending
            && hint == HintMsg.SpSummon
            && cards != null
            && cards.Count > 0
            && cards.All(c => c != null
                && c.Controller == 0
                && c.Location == CardLocation.Grave))
        {
            IList<ClientCard> target = SelectCallReviveTarget(cards, min, max);
            if (target != null)
            {
                selection = target;
                return true;
            }
        }

        if (pendingInfiniteImpermanenceTarget != null
            && hint == HintMsg.Disable)
        {
            IList<ClientCard> target = SelectInfiniteImpermanenceTarget(
                cards, min, max);
            if (target != null)
            {
                selection = target;
                return true;
            }
        }

        if (samuelGraveRecycleSelectionPending
            && hint == HintMsg.ToDeck
            && cards != null
            && cards.Count > 0
            && cards.All(c => c != null
                && c.Location == CardLocation.Grave))
        {
            IList<ClientCard> target = SelectSamuelGraveRecycleTarget(
                cards, min, max);
            if (target != null)
            {
                selection = target;
                return true;
            }
        }

        if (pendingUndyingTarget != null
            && hint == HintMsg.XyzMaterial)
        {
            IList<ClientCard> target = SelectUndyingReactiveTarget(
                cards, min, max);
            if (target != null)
            {
                selection = target;
                return true;
            }
        }

        if (samuelReviveSelectionPending
            && cards != null
            && cards.Count > 0
            && cards.All(c => c != null
                && c.Controller == 0
                && c.Location == CardLocation.Grave)
            && (hint == HintMsg.SpSummon
                || (ashReplayLineActive
                    && cards.Any(c => c.IsCode(CardId.AshBlossom)))))
        {
            IList<ClientCard> target = SelectSamuelReviveTarget(cards, min, max);
            if (target != null)
            {
                samuelReviveSelectionPending = false;
                selection = target;
                return true;
            }
        }

        if (mezukiReviveSelectionPending
            && cards != null
            && cards.Count > 0
            && cards.All(c => c != null
                && c.Controller == 0
                && c.Location == CardLocation.Grave)
            && hint == HintMsg.SpSummon)
        {
            IList<ClientCard> target = SelectMezukiReviveTarget(cards, min, max);
            mezukiReviveSelectionPending = false;
            if (target != null)
            {
                selection = target;
                return true;
            }
        }

        if (flyingMaryEldlichReviveSelectionPending
            && hint == HintMsg.Target
            && cards != null
            && cards.Count > 0)
        {
            ClientCard eldlich = cards.FirstOrDefault(c => c != null
                && c.Controller == 0
                && c.IsCode(CardId.EldlichTheGoldenLord)
                && (c.Location == CardLocation.Grave
                    || c.Location == CardLocation.Removed));
            if (eldlich != null)
            {
                flyingMaryEldlichReviveSelectionPending = false;
                DebugRoute("Flying Mary committed target: Eldlich");
                selection = Util.CheckSelectCount(
                    new List<ClientCard> { eldlich }, cards, min, max);
                return true;
            }

            DebugRoute("ABORT Flying Mary Rank 10 target lock: Eldlich is no longer legal");
            flyingMaryEldlichReviveSelectionPending = false;
        }

        if (flyingMaryComebackPumpkingPending
            && hint == HintMsg.SpSummon
            && cards != null
            && cards.Count > 0)
        {
            ClientCard pumpking = cards.FirstOrDefault(c => c != null
                && c.Controller == 0
                && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
            if (pumpking != null)
            {
                flyingMaryComebackPumpkingPending = false;
                DebugRoute("Flying Mary comeback target: Pumpking");
                selection = Util.CheckSelectCount(
                    new List<ClientCard> { pumpking }, cards, min, max);
                return true;
            }
        }
        return false;
    }

    private bool TrySelectInterruptTarget(CardSelectionPrompt prompt, out IList<ClientCard> selection)
    {
        var (cards, min, max, hint, _) = prompt;
        selection = null;
        if (samuelOpponentNegatePending
            && hint == HintMsg.Disable
            && cards != null
            && cards.Count > 0)
        {
            ClientCard exact = cards.FirstOrDefault(c =>
                c == samuelNegateTarget
                || (c != null && samuelNegateTarget != null
                    && c.Controller == samuelNegateTarget.Controller
                    && c.Location == samuelNegateTarget.Location
                    && c.Sequence == samuelNegateTarget.Sequence
                    && c.Id == samuelNegateTarget.Id));
            if (exact != null)
            {
                samuelOpponentNegatePending = false;
                DebugRoute("Samuel negate target=" + exact.Id);
                selection = Util.CheckSelectCount(
                    new List<ClientCard> { exact }, cards, min, max);
                return true;
            }
        }

        if (pendingSnakehairDisableTarget != null
            && hint == HintMsg.Disable
            && cards != null
            && cards.Count > 0)
        {
            ClientCard exact = FindMatchingCandidate(
                cards, pendingSnakehairDisableTarget);
            if (exact != null)
            {
                DebugRoute("Snakehair disable target=" + exact.Id);
                pendingSnakehairDisableTarget = null;
                selection = Util.CheckSelectCount(
                    new List<ClientCard> { exact }, cards, min, max);
                return true;
            }
        }

        if (pendingMammothDestroyTarget != null
            && hint == HintMsg.Destroy
            && cards != null
            && cards.Count > 0)
        {
            ClientCard exact = FindMatchingCandidate(
                cards, pendingMammothDestroyTarget);
            if (exact != null)
            {
                DebugRoute("Mammoth destroy target=" + exact.Id);
                pendingMammothDestroyTarget = null;
                selection = Util.CheckSelectCount(
                    new List<ClientCard> { exact }, cards, min, max);
                return true;
            }
        }
        return false;
    }

    private bool TrySelectRemoval(CardSelectionPrompt prompt, int activateId, out IList<ClientCard> selection)
    {
        var (cards, min, max, hint, _) = prompt;
        selection = null;
        if (greatPumpkingBounceAttempted
            && !greatPumpkingBounceResolved
            && hint == HintMsg.ReturnToHand)
        {
            selection = SelectGreatPumpkingBounceTargets(cards, min, max);
            return true;
        }

        if (eldlichHandSelectionPending && hint == HintMsg.ToGrave)
        {
            if (!eldlichHandCostPromptCompleted && prompt.AllFromOurHand)
            {
                IList<ClientCard> cost = SelectEldlichHandSpellTrapCost(cards, min, max);
                if (cost != null)
                {
                    eldlichHandCostPromptCompleted = true;
                    selection = cost;
                    return true;
                }
            }

            bool fieldTargetPrompt = eldlichHandCostPromptCompleted
                && cards != null
                && cards.Any(c => c != null && c.IsOnField());
            if (fieldTargetPrompt)
            {
                IList<ClientCard> enemyTarget = SelectEldlichHandFieldTarget(cards, min, max);
                if (enemyTarget != null)
                {
                    DebugRoute("ELDLICH HAND TARGET priority enemy="
                        + string.Join(",", enemyTarget.Select(c => c.Id.ToString()).ToArray()));
                    eldlichHandSelectionPending = false;
                    eldlichHandCostPromptCompleted = false;
                    selection = enemyTarget;
                    return true;
                }

                DebugRoute("ERROR Eldlich target prompt contained no enemy card; refusing self target");
                eldlichHandSelectionPending = false;
                eldlichHandCostPromptCompleted = false;
                return true;
            }
        }

        bool varudrasFieldDestroyPrompt = cards != null
            && cards.Count > 0
            && cards.All(c => c != null && c.IsOnField())
            && (pendingVarudrasDestroyMode != VarudrasDestroyMode.None
                || (activateId == CardId.Varudras
                    && hint == HintMsg.Destroy));
        if (varudrasFieldDestroyPrompt)
        {
            selection = SelectVarudrasDestroyTarget(cards, min, max);
            return true;
        }
        return false;
    }
}
