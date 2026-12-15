namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private bool MatchesCard(ClientCard left, ClientCard right) => left.MatchesSnapshot(right);

    private ClientCard FindMatchingCandidate(
        IEnumerable<ClientCard> cards,
        ClientCard target)
    {
        if (cards == null || target == null)
            return null;
        return cards.FirstOrDefault(c => MatchesCard(c, target));
    }

    private void ClearEnemyCommitment(string reason)
    {
        if (enemyCommitmentWindow)
            DebugRoute("COMMITMENT clear reason=" + reason);
        freshEnemyMonster = null;
        freshEnemyFaceupCard = null;
        enemyCommitmentWindow = false;
        enemyCommitmentTurn = -1;
    }

    private bool IsLiveEnemyFieldCard(ClientCard card)
    {
        return card != null && card.Controller == 1 && card.IsOnField();
    }

    private bool IsLiveEnemyMonster(ClientCard card)
    {
        return IsLiveEnemyFieldCard(card)
            && card.Location == CardLocation.MonsterZone
            && card.IsFaceup();
    }

    private bool IsSamuelReactiveSource(ClientCard source)
    {
        return source != null
            && source.Controller == 1
            && source.Location == CardLocation.MonsterZone
            && source.IsFaceup()
            && !source.IsDisabled()
            && IsOpponentChainWorthNegating(source);
    }

    private bool ShouldPreemptWithSnakehair(ClientCard monster)
    {
        if (!IsLiveEnemyMonster(monster) || !monster.IsAttack()
            || monster.IsShouldNotBeTarget() || monster.IsDisabled())
        {
            return false;
        }

        return monster.IsCode(CardId.EldlichTheMadGoldenLord)
            || IsKnownLiveNegateMonster(monster)
            || monster.IsMonsterShouldBeDisabledBeforeItUseEffect()
            || monster.IsFloodgate()
            || monster.IsMonsterDangerous()
            || monster.IsMonsterInvincible();
    }

    private ClientCard GetMammothPreemptTarget()
    {
        ClientCard fresh = freshEnemyFaceupCard;
        if (CanMammothDestroyTarget(fresh))
        {
            bool continuousProblem = fresh.IsMonster()
                ? fresh.IsFloodgate() || fresh.IsMonsterDangerous()
                    || fresh.IsMonsterInvincible()
                    || fresh.IsMonsterShouldBeDisabledBeforeItUseEffect()
                : fresh.HasType(CardType.Field | CardType.Continuous | CardType.Equip)
                    || fresh.IsFloodgate();
            if (continuousProblem)
                return fresh;
        }

        ClientCard publicThreat = GetEnemyFieldPriority()
            .FirstOrDefault(c => CanMammothDestroyTarget(c)
                && (c.IsFloodgate()
                    || (c.IsMonster()
                        && (c.IsMonsterDangerous()
                            || c.IsMonsterShouldBeDisabledBeforeItUseEffect()))));
        if (publicThreat != null)
            return publicThreat;

        ClientCard setBackrow = Enemy.GetSpells()
            .Where(c => c != null && c.IsFacedown()
                && CanMammothDestroyTarget(c))
            .OrderBy(c => c.Sequence)
            .FirstOrDefault();
        if (setBackrow != null)
            return setBackrow;

        return Enemy.GetSpells()
            .Where(CanMammothDestroyTarget)
            .OrderBy(c => c.Sequence)
            .FirstOrDefault();
    }

    private ClientCard GetSamuelPumpkingBridgeTarget(
        IEnumerable<ClientCard> reviveTargets,
        int deckFollowUpId)
    {
        if (reviveTargets == null
            || pumpkingSummonEffectAttempted
            || pumpkingSummonEffectResolved
            || GetOpenMainMonsterZoneCount() < 2
            || !Bot.HasInDeck(deckFollowUpId))
        {
            return null;
        }

        return reviveTargets.FirstOrDefault(c => c != null
            && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
            && IsZombie(c)
            && c.IsCanRevive());
    }

    private ClientCard GetMadGoldenControlTarget()
    {
        if (Duel.CurrentChain.Count == 0 || Duel.LastChainPlayer != 1)
            return null;

        ClientCard source = Util.GetLastChainCard();
        if (source == null
            || !source.IsCode(CardId.EldlichTheMadGoldenLord)
            || source.Controller != 1
            || source.Location != CardLocation.MonsterZone)
        {
            return null;
        }

        return Duel.ChainTargets.LastOrDefault(c => c != null
            && c.Controller == 0
            && c.Location == CardLocation.MonsterZone
            && c.IsFaceup());
    }

    private ClientCard GetSamuelEmergencyReviveBeforeControlCandidate(
        IEnumerable<ClientCard> cards)
    {
        if (cards == null)
            return null;

        List<ClientCard> legal = cards
            .Where(c => c != null && IsZombie(c) && c.IsCanRevive())
            .ToList();
        if (legal.Count == 0)
            return null;

        ClientCard pumpking = legal.FirstOrDefault(c =>
            c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
        if (pumpking != null)
            return pumpking;

        int[] priority =
        {
            CardId.PumpkingTheGreatGhostKing,
            CardId.OfficiatingReverie,
            CardId.VampireGrace,
            CardId.GreatMammothOfTheNetherworld,
            CardId.StareOfTheSnakeHair,
            CardId.Hublot,
            CardId.ArmyOfTheHaunted,
            CardId.ChangshiTheSpiridao
        };

        foreach (int id in priority)
        {
            ClientCard target = legal.FirstOrDefault(c => c.IsCode(id));
            if (target != null)
                return target;
        }

        return legal.OrderByDescending(c => c.Attack).FirstOrDefault();
    }

    private bool IsWorthDisablingWithSamuel(
        ClientCard monster,
        bool isCurrentChainSource)
    {
        if (!IsLiveEnemyMonster(monster) || monster.IsDisabled())
            return false;

        if (isCurrentChainSource)
            return IsOpponentChainWorthNegating(monster);

        return monster.IsCode(CardId.EldlichTheMadGoldenLord)
            || IsKnownLiveNegateMonster(monster)
            || monster.IsMonsterShouldBeDisabledBeforeItUseEffect()
            || monster.IsFloodgate()
            || monster.IsMonsterInvincible();
    }

    private int ScoreSamuelDisableTarget(
        ClientCard monster,
        ClientCard preferredChainSource)
    {
        if (monster == null)
            return int.MinValue;

        int score = 0;
        if (MatchesCard(monster, preferredChainSource))
            score += 10000;
        if (IsKnownLiveNegateMonster(monster))
            score += 5000;
        if (monster.IsMonsterShouldBeDisabledBeforeItUseEffect())
            score += 3600;
        if (monster.IsFloodgate())
            score += 3200;
        if (monster.IsMonsterInvincible())
            score += 2600;
        if (monster.IsCode(CardId.EldlichTheMadGoldenLord))
            score += 2200;
        score += Math.Max(0, monster.Attack);
        return score;
    }

    private ClientCard GetSamuelOptionalDisableTargetForRevive(
        ClientCard reviveTarget,
        ClientCard preferredChainSource)
    {
        if (reviveTarget == null)
            return null;

        int coveredAttack = Math.Max(0, reviveTarget.Attack);
        return Enemy.GetMonsters()
            .Where(c => c != null
                && c.IsFaceup()
                && !c.IsDisabled()
                && Math.Max(0, c.Attack) <= coveredAttack
                && IsWorthDisablingWithSamuel(
                    c,
                    MatchesCard(c, preferredChainSource)))
            .OrderByDescending(c => ScoreSamuelDisableTarget(
                c, preferredChainSource))
            .FirstOrDefault();
    }

    private ClientCard GetBestSamuelDirectDisableTarget(
        IEnumerable<ClientCard> reviveTargets,
        ClientCard preferredChainSource,
        out ClientCard selectedRevive)
    {
        selectedRevive = null;
        if (reviveTargets == null)
            return null;

        List<ClientCard> orderedTargets = Enemy.GetMonsters()
            .Where(c => c != null
                && c.IsFaceup()
                && !c.IsDisabled()
                && IsWorthDisablingWithSamuel(
                    c,
                    MatchesCard(c, preferredChainSource)))
            .OrderByDescending(c => ScoreSamuelDisableTarget(
                c, preferredChainSource))
            .ToList();

        foreach (ClientCard target in orderedTargets)
        {
            ClientCard revive = GetSamuelOpponentTurnReviveCandidate(
                reviveTargets, target);
            if (revive == null)
                continue;

            selectedRevive = revive;
            return target;
        }

        return null;
    }

    private ClientCard GetSamuelSnakehairInteractionTarget(
        ClientCard preferredChainSource)
    {
        bool chainTargetsEnemyGraveMonster = Duel.CurrentChain.Count > 0
            && Duel.LastChainPlayer == 1
            && Duel.ChainTargets.Any(c => c != null
                && c.Controller == 1
                && c.Location == CardLocation.Grave
                && c.IsMonster());

        if (IsLiveEnemyMonster(preferredChainSource)
            && preferredChainSource.IsAttack()
            && !preferredChainSource.IsShouldNotBeTarget()
            && (IsWorthDisablingWithSamuel(preferredChainSource, true)
                || chainTargetsEnemyGraveMonster))
        {
            return preferredChainSource;
        }

        return Enemy.GetMonsters()
            .Where(c => c != null
                && c.IsFaceup()
                && c.IsAttack()
                && !c.IsDisabled()
                && !c.IsShouldNotBeTarget()
                && IsWorthDisablingWithSamuel(c, false))
            .OrderByDescending(c => ScoreSamuelDisableTarget(c, null))
            .FirstOrDefault();
    }

    private bool IsWorthSamuelMammothTarget(ClientCard card)
    {
        if (!CanMammothDestroyTarget(card))
            return false;

        if (card.IsMonster())
        {
            return IsKnownLiveNegateMonster(card)
                || card.IsMonsterShouldBeDisabledBeforeItUseEffect()
                || card.IsFloodgate()
                || card.IsMonsterDangerous();
        }

        if (card.IsFacedown() && card.Location == CardLocation.SpellZone)
            return true;

        return card.IsFaceup()
            && (card.IsFloodgate()
                || card.HasType(
                    CardType.Field | CardType.Continuous | CardType.Equip));
    }

    private ClientCard GetSamuelMammothInteractionTarget(
        ClientCard preferredChainSource)
    {
        if (IsWorthSamuelMammothTarget(preferredChainSource))
            return preferredChainSource;

        if (IsWorthSamuelMammothTarget(freshEnemyFaceupCard))
            return freshEnemyFaceupCard;

        return Enemy.GetMonsters().Concat(Enemy.GetSpells())
            .Where(IsWorthSamuelMammothTarget)
            .OrderBy(c => c.IsMonster() && IsKnownLiveNegateMonster(c) ? 0 : 1)
            .ThenBy(c => c.IsMonster()
                && c.IsMonsterShouldBeDisabledBeforeItUseEffect() ? 0 : 1)
            .ThenByDescending(c => c.IsMonster() ? c.GetDefensePower() : 0)
            .FirstOrDefault();
    }

    private ClientCard GetSamuelBridgeReviveTarget(
        IEnumerable<ClientCard> reviveTargets,
        int directReviveId,
        int pumpkingDeckFollowUpId)
    {
        if (reviveTargets == null)
            return null;

        if (!activatedThisTurn.Contains(directReviveId))
        {
            ClientCard direct = reviveTargets.FirstOrDefault(c => c != null
                && c.IsCode(directReviveId)
                && IsZombie(c)
                && c.IsCanRevive());
            if (direct != null)
                return direct;
        }

        return GetSamuelPumpkingBridgeTarget(
            reviveTargets, pumpkingDeckFollowUpId);
    }
}
