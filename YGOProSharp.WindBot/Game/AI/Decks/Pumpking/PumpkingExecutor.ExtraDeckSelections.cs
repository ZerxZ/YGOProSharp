namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private IList<ClientCard> SelectForPumpkingTheGreatGhostKing(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.AddToHand)
            return SelectGreatPumpkingSearchTarget(cards, min, max);
        if (hint == HintMsg.ReturnToHand)
            return SelectGreatPumpkingBounceTargets(cards, min, max);
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForDhampirVampireSheridan(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.ToGrave)
            return SelectEnemyField(cards, min, max);
        if (hint == HintMsg.SpSummon)
            return SelectEnemyGrave(cards, min, max);
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForOfficiatorOfDoomSamuel(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.SpSummon)
            return SelectSamuelReviveTarget(cards, min, max);
        if (hint == HintMsg.Disable)
        {
            if (samuelOpponentNegatePending && samuelNegateTarget != null)
            {
                ClientCard exact = FindMatchingCandidate(
                    cards, samuelNegateTarget);
                if (exact != null)
                {
                    samuelOpponentNegatePending = false;
                    samuelNegateTarget = null;
                    DebugRoute("Samuel negate target=" + exact.Id);
                    return Util.CheckSelectCount(
                        new List<ClientCard> { exact }, cards, min, max);
                }
            }

            List<ClientCard> meaningful = cards
                .Where(c => IsWorthDisablingWithSamuel(c, false))
                .OrderByDescending(c => ScoreSamuelDisableTarget(c, null))
                .ToList();
            samuelOpponentNegatePending = false;
            samuelNegateTarget = null;
            if (meaningful.Count > 0)
            {
                DebugRoute("Samuel negate fallback target="
                    + meaningful[0].Id);
                return Util.CheckSelectCount(
                    meaningful, cards, min, max);
            }

            DebugRoute("ERROR Samuel disable prompt lost planned meaningful target");
            return null;
        }
        if (cards.All(c => c.Location == CardLocation.Grave))
            return SelectSamuelGraveRecycleTarget(cards, min, max);
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForWollowFounderOfTheDrudgeDragons(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (cards.Any(c => c.Location == CardLocation.Grave))
            return SelectEnemyGrave(cards, min, max);
        return SelectEnemyField(cards, min, max);
    }

    private IList<ClientCard> SelectForFallenAngelOfTheGoldenLand(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.SpSummon)
        {
            ClientCard mad = cards.FirstOrDefault(c => c != null
                && c.IsCode(CardId.EldlichTheMadGoldenLord));
            if (mad != null)
            {
                DebugRoute("Fallen Angel target: Mad Golden for committed Rank 10 line");
                return Util.CheckSelectCount(
                    new List<ClientCard> { mad }, cards, min, max);
            }
            if (eldlichRouteRank10CommitPending)
            {
                DebugRoute("ABORT Flying Mary Rank 10 commit: Mad Golden is not a legal Fallen Angel target");
                eldlichRouteRank10CommitPending = false;
            }
            return SelectByIdPriority(cards, min, max,
                CardId.EldlichTheGoldenLord,
                CardId.FallenAngelOfTheGoldenLand);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForEldlichTheMadGoldenLord(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.Release)
        {
            List<ClientCard> tribute = cards.Where(c => c.Controller == 0 && IsZombie(c) && !c.IsCode(CardId.EldlichTheMadGoldenLord))
                .OrderBy(GetMaterialValue).ToList();
            return Util.CheckSelectCount(tribute, cards, min, max);
        }
        ClientCard safeMadGoldenTarget = GetMadGoldenSafeControlTarget(cards);
        if (safeMadGoldenTarget == null)
        {
            DebugRoute("BLOCK Mad Golden target: no monster will receive the control effect");
            return null;
        }
        return Util.CheckSelectCount(
            new List<ClientCard> { safeMadGoldenTarget }, cards, min, max);
    }

    private IList<ClientCard> SelectForFlyingMary(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.Target)
        {
            if (eldlichRouteRank10CommitPending
                && cards.Any(c => c != null
                    && c.IsCode(CardId.EldlichTheGoldenLord)))
            {
                flyingMaryEldlichReviveSelectionPending = false;
                DebugRoute("Flying Mary target priority: committed Eldlich");
                return SelectByIdPriority(cards, min, max,
                    CardId.EldlichTheGoldenLord,
                    CardId.PumpkingTheKingOfGraveGhosts,
                    CardId.DoomkingBalerdroch);
            }

            if (ShouldFlyingMaryRevivePumpkingForComeback()
                && cards.Any(c => c != null
                    && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)))
            {
                flyingMaryComebackPumpkingPending = false;
                DebugRoute("Flying Mary target priority: Pumpking comeback");
                return SelectByIdPriority(cards, min, max,
                    CardId.PumpkingTheKingOfGraveGhosts,
                    CardId.EldlichTheGoldenLord,
                    CardId.DoomkingBalerdroch);
            }

            if (eldlichRouteActive || eldlichRouteMarySummoned)
            {
                return SelectByIdPriority(cards, min, max,
                    CardId.EldlichTheGoldenLord,
                    CardId.PumpkingTheKingOfGraveGhosts);
            }
            return SelectByIdPriority(cards, min, max,
                CardId.PumpkingTheKingOfGraveGhosts,
                CardId.EldlichTheGoldenLord,
                CardId.DoomkingBalerdroch);
        }
        if (hint == HintMsg.Destroy)
            return SelectEnemyField(cards, min, max);
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForVampireSucker(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.SpSummon)
            return SelectEnemyGrave(cards, min, max);
        return SelectFallback(prompt);
    }
}
