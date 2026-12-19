namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private IList<ClientCard> SelectStrictEnemyTarget(
        IList<ClientCard> cards,
        int min,
        int max)
    {
        if (cards == null || min <= 0)
            return null;

        List<ClientCard> result = new List<ClientCard>();
        result.AddRange(GetEnemyFieldPriority(cards, false).Where(cards.Contains));
        result.AddRange(GetEnemyGravePriority(cards).Where(cards.Contains));
        result.AddRange(cards.Where(c => c != null && c.Controller == 1));
        result = result.Distinct().ToList();

        if (result.Count < min)
            return null;

        int take = Math.Min(min, Math.Min(max, result.Count));
        return result.Take(take).ToList();
    }

    private ClientCard GetBestInfiniteImpermanenceTarget()
    {
        ClientCard last = Util.GetLastChainCard();
        if (last != null
            && last.Controller == 1
            && last.Location == CardLocation.MonsterZone
            && last.IsFaceup()
            && !last.IsDisabled()
            && !last.IsShouldNotBeTarget())
        {
            return last;
        }

        return Enemy.GetMonsters()
            .Where(c => c != null
                && c.Controller == 1
                && c.Location == CardLocation.MonsterZone
                && c.IsFaceup()
                && !c.IsDisabled()
                && !c.IsShouldNotBeTarget()
                && !currentNegateCardList.Contains(c))
            .OrderBy(c => IsKnownLiveNegateMonster(c) ? 0 : 1)
            .ThenBy(c => c.IsMonsterShouldBeDisabledBeforeItUseEffect() ? 0 : 1)
            .ThenByDescending(c => c.IsMonsterDangerous())
            .ThenByDescending(c => c.GetDefensePower())
            .FirstOrDefault();
    }

    private IList<ClientCard> SelectInfiniteImpermanenceTarget(
        IList<ClientCard> cards,
        int min,
        int max)
    {
        if (cards == null || min <= 0)
            return null;

        ClientCard exact = FindMatchingCandidate(
            cards, pendingInfiniteImpermanenceTarget);
        if (exact != null)
        {
            pendingInfiniteImpermanenceTarget = null;
            DebugRoute("Infinite Impermanence target=" + exact.Id);
            return Util.CheckSelectCount(
                new List<ClientCard> { exact }, cards, min, max);
        }

        List<ClientCard> legal = cards
            .Where(c => c != null
                && c.Controller == 1
                && c.Location == CardLocation.MonsterZone
                && c.IsFaceup()
                && !c.IsDisabled())
            .OrderBy(c => IsKnownLiveNegateMonster(c) ? 0 : 1)
            .ThenBy(c => c.IsMonsterShouldBeDisabledBeforeItUseEffect() ? 0 : 1)
            .ThenByDescending(c => c.IsMonsterDangerous())
            .ThenByDescending(c => c.GetDefensePower())
            .ToList();

        pendingInfiniteImpermanenceTarget = null;
        if (legal.Count > 0)
        {
            DebugRoute("Infinite Impermanence fallback target=" + legal[0].Id);
            return Util.CheckSelectCount(legal, cards, min, max);
        }
        return null;
    }

    private void SelectSTPlace(ClientCard card = null, bool avoidImpermanence = true)
    {
        card = card ?? Card;
        if (card != null && card.Location == CardLocation.SpellZone)
            return;

        List<int> zones = new List<int>();
        for (int i = 0; i < 5; i++)
        {
            if (Bot.SpellZone[i] != null)
                continue;
            if (avoidImpermanence && infiniteImpermanenceNegatedColumns.Contains(i))
                continue;
            zones.Add(i);
        }

        foreach (int zoneId in zones)
        {
            ClientCard opposite = Enemy.SpellZone[4 - zoneId];
            if (opposite != null && opposite.IsFacedown())
                continue;
            AI.SelectPlace(1 << zoneId);
            return;
        }

        if (zones.Count > 0)
        {
            AI.SelectPlace(1 << zones[WindBotRuntime.Random.Next(zones.Count)]);
            return;
        }

        AI.SelectPlace(0);
    }

    private bool GhostBelleActivate()
    {
        if (!CanUseEarthMonsterEffects() || IsCardEffectNegated())
            return false;
        return DefaultGhostBelleAndHauntedMansion();
    }

    private bool MaxxCActivate()
    {
        if (!CanUseEarthMonsterEffects())
            return false;
        return DefaultMaxxC();
    }

    private bool InfiniteImpermanenceActivate()
    {
        if (!DefaultInfiniteImpermanence())
            return false;

        ClientCard target = GetBestInfiniteImpermanenceTarget();
        if (target == null)
            return false;

        pendingInfiniteImpermanenceTarget = target;
        currentNegateCardList.Add(target);
        DebugRoute("ACCEPT Infinite Impermanence target=" + target.Id);
        SelectSTPlace(Card, true);
        return true;
    }

    private bool DominusImpulseActivate()
    {
        if (IsCardEffectNegated())
            return false;

        if (Card.Location == CardLocation.Hand)
        {
            DebugRoute("HOLD Dominus in hand: preserve LIGHT/EARTH/WIND engine; Set it first");
            return false;
        }

        ClientCard last = Util.GetLastChainCard();
        if (!IsOpponentChainWorthNegating(last))
            return false;

        currentNegateCardList.Add(last);
        SelectSTPlace(Card, true);
        DebugRoute("ACCEPT set Dominus negate id=" + last.Id);
        return true;
    }

    private bool VortexOfTimeActivate()
    {
        if (IsCardEffectNegated() || Duel.LastChainPlayer != 1)
            return false;
        if (!HasFaceupCall() || !Bot.GetMonsters().Any(IsZombie))
            return false;

        ClientCard last = Util.GetLastChainCard();
        if (last == null || last.IsDisabled())
            return false;

        int ourZombieCount = Bot.GetMonsters().Count(IsZombie);
        bool emergency = last.IsMonsterShouldBeDisabledBeforeItUseEffect()
            || GetEnemyFieldPriority().Count > ourZombieCount
            || Enemy.GetMonsters().Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints;

        return ourZombieCount <= 1 || emergency;
    }

    private bool DoomkingBalerdrochActivate()
    {
        if (IsCardEffectNegated())
            return false;

        if (Card.Location == CardLocation.Grave)
            return HasFaceupFieldSpell() && HasOpenMainMonsterZone();

        ClientCard last = Util.GetLastChainCard();
        if (last == null || last.IsCode(CardId.DoomkingBalerdroch))
            return false;

        if (Duel.LastChainPlayer == 1 && Duel.CurrentChain.Count > 0 && !last.IsDisabled())
        {
            doomkingOptionPending = true;
            doomkingPreferNegate = true;
            currentNegateCardList.Add(last);
            DebugRoute("ACCEPT Doomking: prefer NEGATE opponent chain id=" + last.Id
                + " location=" + last.Location);
            return true;
        }

        if (IsFriendlyChainInProgress())
            DebugRoute("HOLD Doomking: do not chain to our own Zombie effect");

        return false;
    }

    private bool VarudrasActivate()
    {
        if (IsCardEffectNegated())
            return false;
        if (IsFriendlyChainInProgress())
        {
            DebugRoute("HOLD Varudras: do not chain to our own effect");
            return false;
        }

        int negateOrBattleDesc = Util.GetStringId(CardId.Varudras, 1);
        int destroyedDesc = Util.GetStringId(CardId.Varudras, 2);
        bool hasEnemyFieldCard = Enemy.GetMonsters().Concat(Enemy.GetSpells())
            .Any(c => c != null && c.IsOnField());

        DebugRoute("Varudras desc=" + ActivateDescription
            + " chainPlayer=" + Duel.LastChainPlayer
            + " chainCount=" + Duel.CurrentChain.Count
            + " enemyField=" + hasEnemyFieldCard);

        bool opponentChain = Duel.LastChainPlayer == 1
            && Duel.CurrentChain.Count > 0;
        if (opponentChain
            && (ActivateDescription == negateOrBattleDesc
                || ActivateDescription == -1))
        {
            ClientCard last = Util.GetLastChainCard();
            if (!CanVarudrasNegateCurrentChain())
            {
                DebugRoute("HOLD Varudras: Samuel or another narrower answer covers chain id="
                    + (last != null ? last.Id : 0));
                return false;
            }

            currentNegateCardList.Add(last);
            pendingInterruptMode = InterruptMode.VarudrasHardNegate;
            bool sourceWasAlreadyFaceup =
                WasAlreadyFaceupBeforeCurrentChain(last);
            ClearVarudrasDestroyPlan();
            varudrasNegatedChainSource = last;
            varudrasNegatedSourceWasAlreadyFaceup =
                sourceWasAlreadyFaceup;
            SetStrategicPlan(StrategicGoal.NegateImmediateThreat,
                currentComboRoute, "Varudras hard negate");
            ClearEnemyCommitment("opponent chain started");
            DebugRoute("ACCEPT Varudras hard negate id="
                + (last != null ? last.Id : 0)
                + " sourceAlreadyFaceup="
                + varudrasNegatedSourceWasAlreadyFaceup);
            return true;
        }

        if (!opponentChain
            && (ActivateDescription == negateOrBattleDesc
                || ActivateDescription == destroyedDesc
                || ActivateDescription == -1))
        {
            ClearVarudrasDestroyPlan();
            ClientCard enemyTarget = GetEnemyFieldPriority(
                    Enemy.GetMonsters().Concat(Enemy.GetSpells()).ToList(),
                    false)
                .FirstOrDefault(c => c != null
                    && c.Controller == 1
                    && c.IsOnField());
            if (enemyTarget == null)
            {
                DebugRoute("DECLINE Varudras destroy: no enemy field card");
                return false;
            }

            pendingVarudrasDestroyMode =
                VarudrasDestroyMode.TriggeredEnemyRemoval;
            pendingVarudrasDestroyTarget = enemyTarget;
            DebugRoute("ACCEPT Varudras destroy: enemy target="
                + enemyTarget.Id);
            return true;
        }

        return false;
    }

    private bool EvolzarLarsActivate()
    {
        if (IsCardEffectNegated() || Duel.LastChainPlayer != 1)
            return false;
        return Enemy.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() && !c.IsShouldNotBeTarget())
            || Enemy.GetSpells().Any(c => c.IsFaceup() && !c.IsDisabled() && !c.IsShouldNotBeTarget());
    }
}
