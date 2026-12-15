namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private bool CanVarudrasNegateCurrentChain()
    {
        if (Duel.LastChainPlayer != 1 || Duel.CurrentChain.Count == 0)
            return false;
        ClientCard last = Util.GetLastChainCard();
        if (!IsOpponentChainWorthNegating(last))
            return false;
        if (last.IsCode(CardId.UpstartGoblin))
        {
            DebugRoute("HOLD Varudras: do not spend material on Upstart Goblin");
            return false;
        }

        InterruptPlan samuelPlan = BuildSamuelOpponentPlan();
        return samuelPlan == null
            || samuelPlan.Mode != InterruptMode.SamuelReactiveNegate;
    }

    private void RefreshOpponentFaceupBeforeChainSnapshot()
    {
        opponentFaceupBeforeCurrentChain.Clear();
        opponentFaceupBeforeCurrentChain.AddRange(
            Enemy.GetMonsters().Concat(Enemy.GetSpells())
                .Where(c => c != null && c.IsOnField() && c.IsFaceup()));
    }

    private void TrackOpponentFaceupMonsterAtOpenState(ClientCard card)
    {
        if (card == null || Duel.CurrentChain.Count > 0)
            return;

        opponentFaceupBeforeCurrentChain.RemoveAll(c => MatchesCard(c, card));
        if (card.Controller == 1
            && card.Location == CardLocation.MonsterZone
            && card.IsFaceup())
        {
            opponentFaceupBeforeCurrentChain.Add(card);
        }
    }

    private bool WasAlreadyFaceupBeforeCurrentChain(ClientCard card)
    {
        return card != null
            && opponentFaceupBeforeCurrentChain.Any(c => MatchesCard(c, card));
    }

    private void ClearVarudrasDestroyPlan()
    {
        pendingVarudrasDestroyMode = VarudrasDestroyMode.None;
        pendingVarudrasDestroyTarget = null;
        varudrasNegatedChainSource = null;
        varudrasNegatedSourceWasAlreadyFaceup = false;
    }

    private bool IsLiveVarudrasEnemyTarget(ClientCard card)
    {
        return card != null
            && card.Controller == 1
            && card.IsOnField();
    }

    private ClientCard GetPersistentVarudrasNegatedSource(
        IEnumerable<ClientCard> source = null)
    {
        if (!varudrasNegatedSourceWasAlreadyFaceup
            || varudrasNegatedChainSource == null)
        {
            return null;
        }

        IEnumerable<ClientCard> pool = source
            ?? Enemy.GetMonsters().Concat(Enemy.GetSpells());
        return pool.FirstOrDefault(c => IsLiveVarudrasEnemyTarget(c)
            && MatchesCard(c, varudrasNegatedChainSource));
    }

    private ClientCard FindOtherVarudrasEnemyTarget(
        IEnumerable<ClientCard> source = null)
    {
        List<ClientCard> pool = (source
                ?? Enemy.GetMonsters().Concat(Enemy.GetSpells()))
            .Where(IsLiveVarudrasEnemyTarget)
            .Where(c => !MatchesCard(c, varudrasNegatedChainSource))
            .ToList();

        return GetEnemyFieldPriority(pool, false)
            .FirstOrDefault(IsLiveVarudrasEnemyTarget);
    }

    private bool PlanVarudrasPostNegateDestroy()
    {
        pendingVarudrasDestroyMode = VarudrasDestroyMode.None;
        pendingVarudrasDestroyTarget = null;

        ClientCard persistentSource = GetPersistentVarudrasNegatedSource();
        if (persistentSource != null)
        {
            pendingVarudrasDestroyMode =
                VarudrasDestroyMode.PostNegateRemoval;
            pendingVarudrasDestroyTarget = persistentSource;
            DebugRoute("VARUDRAS post-negate plan=source target="
                + persistentSource.Id
                + " reason=source was already face-up before Chain");
            return true;
        }

        ClientCard otherEnemyTarget = FindOtherVarudrasEnemyTarget();
        if (otherEnemyTarget != null)
        {
            pendingVarudrasDestroyMode =
                VarudrasDestroyMode.PostNegateRemoval;
            pendingVarudrasDestroyTarget = otherEnemyTarget;
            DebugRoute("VARUDRAS post-negate plan=other enemy target="
                + otherEnemyTarget.Id
                + " reason=negated source will not remain");
            return true;
        }

        DebugRoute("VARUDRAS post-negate destroy=False reason="
            + "negated source will leave and no other enemy field card");
        return false;
    }

    private ClientCard FindBestVarudrasTargetFromPrompt(
        IList<ClientCard> cards)
    {
        if (cards == null)
            return null;

        ClientCard persistentSource =
            GetPersistentVarudrasNegatedSource(cards);
        if (persistentSource != null)
            return persistentSource;

        return FindOtherVarudrasEnemyTarget(cards);
    }

    private IList<ClientCard> SelectVarudrasDestroyTarget(
        IList<ClientCard> cards,
        int min,
        int max)
    {
        if (cards == null || cards.Count == 0)
        {
            ClearVarudrasDestroyPlan();
            return null;
        }

        ClientCard planned =
            FindMatchingCandidate(cards, pendingVarudrasDestroyTarget);
        if (IsLiveVarudrasEnemyTarget(planned))
        {
            string targetStage = pendingVarudrasDestroyMode
                == VarudrasDestroyMode.TriggeredEnemyRemoval
                ? "triggered" : "post-negate";
            DebugRoute("VARUDRAS " + targetStage + " target="
                + planned.Id
                + " mode=" + pendingVarudrasDestroyMode);
            ClearVarudrasDestroyPlan();
            return Util.CheckSelectCount(
                new List<ClientCard> { planned }, cards, min, max);
        }

        ClientCard recalculated = FindBestVarudrasTargetFromPrompt(cards);
        if (recalculated != null)
        {
            DebugRoute("VARUDRAS recalculated enemy target="
                + recalculated.Id
                + " mode=" + pendingVarudrasDestroyMode);
            ClearVarudrasDestroyPlan();
            return Util.CheckSelectCount(
                new List<ClientCard> { recalculated }, cards, min, max);
        }

        DebugRoute("ERROR Varudras destroy prompt has no enemy target; refuse friendly fallback");
        ClearVarudrasDestroyPlan();
        return null;
    }
}
