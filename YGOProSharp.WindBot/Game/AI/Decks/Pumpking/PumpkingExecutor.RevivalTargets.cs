namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private ClientCard GetOpponentTurnCallReviveTarget(
        IEnumerable<ClientCard> revivable)
    {
        if (revivable == null
            || Duel.CurrentChain.Count == 0
            || Duel.LastChainPlayer != 1)
        {
            return null;
        }

        List<ClientCard> pool = revivable.Where(c => c != null).ToList();
        ClientCard chainSource = Util.GetLastChainCard();

        bool chainTargetsEnemyGraveMonster = Duel.ChainTargets.Any(c =>
            c != null
            && c.Controller == 1
            && c.Location == CardLocation.Grave
            && c.IsMonster());

        ClientCard snakehairTarget = null;
        if (IsLiveEnemyMonster(chainSource)
            && chainSource.IsAttack()
            && !chainSource.IsDisabled()
            && !chainSource.IsShouldNotBeTarget()
            && (ShouldPreemptWithSnakehair(chainSource)
                || chainTargetsEnemyGraveMonster))
        {
            snakehairTarget = chainSource;
        }

        if (snakehairTarget == null)
        {
            snakehairTarget = Enemy.GetMonsters()
                .Where(ShouldPreemptWithSnakehair)
                .OrderBy(c => IsKnownLiveNegateMonster(c) ? 0 : 1)
                .ThenByDescending(c => c.IsMonsterDangerous())
                .ThenByDescending(c => c.Attack)
                .FirstOrDefault();
        }

        ClientCard mammothTarget = GetMammothPreemptTarget();

        ClientCard pumpking = pool.FirstOrDefault(c => c.IsCode(
            CardId.PumpkingTheKingOfGraveGhosts));
        if (pumpking != null && !pumpkingSummonEffectAttempted)
        {
            if (snakehairTarget != null
                && Bot.HasInDeck(CardId.StareOfTheSnakeHair))
            {
                pendingSnakehairDisableTarget = snakehairTarget;
                pendingMammothDestroyTarget = null;
                DebugRoute("Call plan: Pumpking -> Snakehair target="
                    + snakehairTarget.Id);
                return pumpking;
            }

            if (mammothTarget != null
                && Bot.HasInDeck(CardId.GreatMammothOfTheNetherworld))
            {
                pendingMammothDestroyTarget = mammothTarget;
                pendingSnakehairDisableTarget = null;
                DebugRoute("Call plan: Pumpking -> Mammoth target="
                    + mammothTarget.Id);
                return pumpking;
            }
        }

        ClientCard snakehair = pool.FirstOrDefault(c => c.IsCode(
            CardId.StareOfTheSnakeHair));
        if (snakehair != null && snakehairTarget != null)
        {
            pendingSnakehairDisableTarget = snakehairTarget;
            pendingMammothDestroyTarget = null;
            DebugRoute("Call plan: revive Snakehair target="
                + snakehairTarget.Id);
            return snakehair;
        }

        ClientCard mammoth = pool.FirstOrDefault(c => c.IsCode(
            CardId.GreatMammothOfTheNetherworld));
        if (mammoth != null && mammothTarget != null)
        {
            pendingMammothDestroyTarget = mammothTarget;
            pendingSnakehairDisableTarget = null;
            DebugRoute("Call plan: revive Mammoth target="
                + mammothTarget.Id);
            return mammoth;
        }

        return null;
    }

    private bool IsAvailableOwnTurnCallTarget(ClientCard card)
    {
        if (card == null)
            return false;

        return !card.IsCode(CardId.ArmyOfTheHaunted)
            || armySpecialSummonEffectCommittedThisTurn;
    }

    private bool HasConfirmedOpenStateBattleLethal()
    {
        return Duel.CurrentChain.Count == 0
            && HasConfirmedLethalWithoutRank6Overlay();
    }

    private ClientCard GetOwnTurnCallLethalTarget(
        IEnumerable<ClientCard> revivable)
    {
        if (revivable == null
            || Duel.CurrentChain.Count > 0
            || !BattlePhaseIsAvailableThisTurn()
            || Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0)
        {
            return null;
        }

        int currentAttack = GetPotentialDirectBattleDamage();
        int missingDamage = Enemy.LifePoints - currentAttack;
        if (missingDamage <= 0)
            return null;

        return revivable
            .Where(c => c != null
                && c.Attack > 0
                && IsAvailableOwnTurnCallTarget(c))
            .OrderByDescending(c => c.Attack)
            .FirstOrDefault(c => c.Attack >= missingDamage);
    }

    private IList<ClientCard> SelectCallReviveTarget(
        IList<ClientCard> cards,
        int min,
        int max)
    {
        if (cards == null || min <= 0)
            return null;

        ClientCard target = plannedCallReviveId != 0
            ? cards.FirstOrDefault(c => c != null
                && c.IsCode(plannedCallReviveId))
            : null;
        if (target == null)
        {
            target = Duel.Player == 1
                ? GetOpponentTurnCallReviveTarget(cards)
                : cards.FirstOrDefault(c => c.IsCode(
                    CardId.PumpkingTheKingOfGraveGhosts));
        }

        if (Duel.Player == 0
            && target != null
            && !IsAvailableOwnTurnCallTarget(target))
        {
            target = null;
        }

        callReviveSelectionPending = false;
        plannedCallReviveId = 0;
        if (target == null)
            return null;

        DebugRoute("Call revive target=" + target.Id);
        return Util.CheckSelectCount(
            new List<ClientCard> { target }, cards, min, max);
    }

    private IList<ClientCard> SelectSamuelGraveRecycleTarget(
        IList<ClientCard> cards,
        int min,
        int max)
    {
        if (cards == null || min <= 0)
            return null;

        List<ClientCard> own = cards.Where(c => c != null
                && c.Controller == 0
                && c.Location == CardLocation.Grave
                && c.IsMonster())
            .ToList();

        List<ClientCard> priority = new List<ClientCard>();
        priority.AddRange(own.Where(c => c.IsCode(CardId.ChangshiTheSpiridao)));
        priority.AddRange(own.Where(c => c.HasType(
                CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link))
            .OrderBy(c => c.IsCode(CardId.OfficiatorOfDoomSamuel) ? 0 : 1)
            .ThenBy(c => c.IsCode(CardId.PumpkingTheGreatGhostKing) ? 0 : 1)
            .ThenBy(c => c.IsCode(CardId.TheUndyingLegion) ? 0 : 1));

        priority.AddRange(GetEnemyGravePriority(cards).Where(cards.Contains));
        priority.AddRange(own);
        priority = priority.Distinct().ToList();

        samuelGraveRecycleSelectionPending = false;
        if (priority.Count == 0)
            return null;

        DebugRoute("Samuel GY recycle target=" + priority[0].Id
            + " controller=" + priority[0].Controller);
        return Util.CheckSelectCount(priority, cards, min, max);
    }

    private int ScoreUndyingFieldRemovalTarget(ClientCard card)
    {
        if (card == null
            || card.Controller != 1
            || card.Location != CardLocation.MonsterZone
            || !card.IsFaceup()
            || !card.IsAttack()
            || card.IsShouldNotBeTarget())
        {
            return int.MinValue;
        }

        int score = card.GetDefensePower();
        if (IsKnownLiveNegateMonster(card))
            score += 5000;
        if (card.IsMonsterShouldBeDisabledBeforeItUseEffect())
            score += 3000;
        if (card.IsFloodgate())
            score += 2600;
        if (card.IsMonsterDangerous())
            score += 2200;
        if (card.IsMonsterInvincible())
            score += 1800;
        if (card.HasType(CardType.Xyz))
        {
            int materials = card.Overlays == null ? 0 : card.Overlays.Count;
            score += 700 + materials * 500;
        }
        return score;
    }

    private ClientCard GetUndyingOpenStateFieldTarget()
    {

        return Enemy.GetMonsters()
            .Where(c => c != null
                && c.IsFaceup()
                && c.IsAttack()
                && !c.IsShouldNotBeTarget()
                && (IsKnownLiveNegateMonster(c)
                    || c.IsMonsterShouldBeDisabledBeforeItUseEffect()
                    || c.IsFloodgate()
                    || c.IsMonsterDangerous()
                    || c.IsMonsterInvincible()
                    || (c.HasType(CardType.Xyz)
                        && c.Overlays != null
                        && c.Overlays.Count > 0)))
            .OrderByDescending(ScoreUndyingFieldRemovalTarget)
            .FirstOrDefault();
    }

    private ClientCard GetUndyingReactiveTarget()
    {
        if (Duel.Player != 1
            || (Duel.Phase != DuelPhase.Main1
                && Duel.Phase != DuelPhase.Main2))
        {
            return null;
        }

        if (IsFriendlyChainInProgress())
            return null;

        if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 1)
        {
            ClientCard last = Util.GetLastChainCard();
            if (last == null)
                return null;

            ClientCard announcedGraveTarget = Duel.ChainTargets.LastOrDefault(c =>
                c != null
                && c.Controller == 1
                && c.Location == CardLocation.Grave
                && c.IsMonster());
            if (announcedGraveTarget != null)
            {
                DebugRoute("Undying intercept opposing GY target="
                    + announcedGraveTarget.Id + " source=" + last.Id);
                return announcedGraveTarget;
            }

            if (last.IsCode(CardId.CallOfTheHaunted))
            {
                ClientCard reviveTarget = Enemy.Graveyard
                    .Where(c => c != null && c.IsMonster())
                    .OrderBy(c => c.IsCode(CardId.PumpkingTheKingOfGraveGhosts) ? 0 : 1)
                    .ThenByDescending(c => c.IsMonsterDangerous())
                    .ThenByDescending(c => c.Attack)
                    .FirstOrDefault();
                if (reviveTarget != null)
                    return reviveTarget;
            }

            if (last.Controller == 1
                && last.Location == CardLocation.Grave
                && last.IsMonster())
            {
                DebugRoute("HOLD Undying: absorbing activated GY source does not stop effect id="
                    + last.Id);
                return null;
            }

            if (last.Controller == 1
                && last.Location == CardLocation.MonsterZone
                && last.IsFaceup()
                && last.IsAttack()
                && !last.IsShouldNotBeTarget()
                && (ShouldPreemptWithSnakehair(last)
                    || IsKnownLiveNegateMonster(last)))
            {
                return last;
            }

            ClientCard fieldTarget = GetUndyingOpenStateFieldTarget();
            if (fieldTarget != null)
            {
                DebugRoute("Undying chain-window field removal target="
                    + fieldTarget.Id);
                return fieldTarget;
            }

            return null;
        }

        ClientCard openStateTarget = GetUndyingOpenStateFieldTarget();
        if (openStateTarget != null)
        {
            DebugRoute("Undying open-state field removal target="
                + openStateTarget.Id);
        }
        return openStateTarget;
    }

    private IList<ClientCard> SelectUndyingReactiveTarget(
        IList<ClientCard> cards,
        int min,
        int max)
    {
        if (cards == null || min <= 0)
            return null;

        ClientCard exact = FindMatchingCandidate(cards, pendingUndyingTarget);
        pendingUndyingTarget = null;
        if (exact != null)
        {
            DebugRoute("Undying reactive target=" + exact.Id
                + " location=" + exact.Location);
            return Util.CheckSelectCount(
                new List<ClientCard> { exact }, cards, min, max);
        }

        List<ClientCard> fallback = new List<ClientCard>();
        fallback.AddRange(GetEnemyGravePriority(cards).Where(cards.Contains));
        fallback.AddRange(GetEnemyFieldPriority(cards, false).Where(cards.Contains));
        fallback = fallback.Distinct().ToList();
        return Util.CheckSelectCount(fallback, cards, min, max);
    }

    private bool IsHostileTargetHint(int hint)
    {
        return hint == HintMsg.Destroy
            || hint == HintMsg.ToGrave
            || hint == HintMsg.ReturnToHand
            || hint == HintMsg.Remove
            || hint == HintMsg.Disable;
    }

    private bool CanMammothTriggerAfterReverieRevive()
    {

        return HasFaceupCall() || Bot.GetMonsters().Any(c => c != null
            && c.IsFaceup() && IsZombie(c)
            && !c.IsCode(CardId.GreatMammothOfTheNetherworld));
    }

    private ClientCard GetReverieSnakehairTarget()
    {
        ClientCard chainSource = Util.GetLastChainCard();
        if (chainSource != null && chainSource.Controller == 1
            && IsLiveEnemyMonster(chainSource) && chainSource.IsAttack()
            && !chainSource.IsDisabled() && !chainSource.IsShouldNotBeTarget())
        {
            return chainSource;
        }

        return Enemy.GetMonsters()
            .Where(ShouldPreemptWithSnakehair)
            .OrderByDescending(c => c.IsMonsterShouldBeDisabledBeforeItUseEffect())
            .ThenByDescending(c => c.IsMonsterDangerous())
            .ThenByDescending(c => c.Attack)
            .FirstOrDefault();
    }

    private int GetReverieZombieXyzScore(ClientCard card)
    {
        if (card == null || !card.HasType(CardType.Xyz) || !IsZombie(card))
            return int.MinValue;

        if (card.IsCode(CardId.PumpkingTheGreatGhostKing))
        {
            bool searchStillLive = !greatPumpkingSearchAttempted
                && !greatPumpkingSearchResolved;
            int searchValue = searchStillLive ? 180 : 0;
            int callProtection = HasFaceupCall() ? 40 : 0;
            return 300 + searchValue + callProtection;
        }

        if (card.IsCode(CardId.OfficiatorOfDoomSamuel))
        {
            bool usefulRecycleExists = Bot.Graveyard.Any(c => c != null
                && (c.IsCode(CardId.ChangshiTheSpiridao)
                    || c.HasType(CardType.Fusion | CardType.Synchro
                        | CardType.Xyz | CardType.Link)));
            return 340 + (usefulRecycleExists ? 40 : 0);
        }

        return int.MinValue;
    }

    private IList<ClientCard> SelectReverieReviveTarget(
        IList<ClientCard> cards,
        int min,
        int max)
    {
        if (cards == null || min <= 0)
            return null;

        ClientCard snakehairTarget = GetReverieSnakehairTarget();
        if (snakehairTarget != null
            && cards.Any(c => c.IsCode(CardId.StareOfTheSnakeHair)))
        {
            pendingSnakehairDisableTarget = snakehairTarget;
            DebugRoute("Reverie revive target=Snakehair interaction target="
                + snakehairTarget.Id);
            return SelectByIdPriority(cards, min, max,
                CardId.StareOfTheSnakeHair);
        }

        ClientCard mammothTarget = GetMammothPreemptTarget()
            ?? GetEnemyFieldPriority().FirstOrDefault(c =>
                c != null && !c.IsShouldNotBeTarget());
        if (mammothTarget != null && CanMammothTriggerAfterReverieRevive()
            && cards.Any(c => c.IsCode(CardId.GreatMammothOfTheNetherworld)))
        {
            pendingMammothDestroyTarget = mammothTarget;
            DebugRoute("Reverie revive target=Mammoth interaction target="
                + mammothTarget.Id);
            return SelectByIdPriority(cards, min, max,
                CardId.GreatMammothOfTheNetherworld);
        }

        ClientCard xyzTarget = cards
            .Where(c => GetReverieZombieXyzScore(c) > int.MinValue)
            .OrderByDescending(GetReverieZombieXyzScore)
            .ThenByDescending(c => c.Defense)
            .FirstOrDefault();
        if (xyzTarget != null)
        {
            DebugRoute("Reverie revive target=Xyz " + xyzTarget.Id
                + " score=" + GetReverieZombieXyzScore(xyzTarget));
            return Util.CheckSelectCount(
                new List<ClientCard> { xyzTarget }, cards, min, max);
        }

        DebugRoute("Reverie revive fallback: no interaction or Zombie Xyz candidate");
        return SelectZombieToRevive(cards, min, max);
    }

    private IList<ClientCard> SelectZombieToRevive(IList<ClientCard> cards, int min, int max)
    {

        IList<ClientCard> selectable = cards;
        if (HasFaceupFieldSpell())
        {
            selectable = cards
                .Where(c => !c.IsCode(CardId.DoomkingBalerdroch))
                .ToList();
            if (selectable.Count < min)
                return null;
        }

        bool enemyHasFieldCard = Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0;
        bool enemyHasAttackMonster = Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack());

        List<int> priority = new List<int>();
        if (Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0)
            priority.Add(CardId.GreatMammothOfTheNetherworld);
        if (enemyHasAttackMonster)
            priority.Add(CardId.StareOfTheSnakeHair);

        priority.AddRange(new[]
        {
            CardId.PumpkingTheKingOfGraveGhosts,
            CardId.Hublot,
            CardId.DoomkingBalerdroch,
            CardId.EldlichTheGoldenLord,
            CardId.ArmyOfTheHaunted,
            CardId.ChangshiTheSpiridao,
            CardId.OfficiatingReverie,
            CardId.VampireGrace,
            CardId.GreatMammothOfTheNetherworld,
            CardId.StareOfTheSnakeHair
        });

        if (!enemyHasFieldCard)
            priority.Remove(CardId.GreatMammothOfTheNetherworld);

        return SelectByIdPriority(selectable, min, max, priority.ToArray());
    }

    private bool IsWorthwhileMezukiReviveTarget(ClientCard card)
    {
        if (card == null || !IsZombie(card) || !card.IsCanRevive()
            || card.IsCode(CardId.AshBlossom))
        {
            return false;
        }

        if (HasFaceupFieldSpell() && card.IsCode(CardId.DoomkingBalerdroch))
            return false;

        return true;
    }

    private IList<ClientCard> SelectMezukiReviveTarget(
        IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> selectable = cards
            .Where(IsWorthwhileMezukiReviveTarget)
            .Where(c => !mezukiLevel6ExtensionPending
                || CanMezukiReviveCreateImmediateFollowUp(c))
            .ToList();
        if (selectable.Count < min)
        {
            DebugRoute("ERROR Mezuki target prompt has no planned Level 6 Zombie");
            mezukiLevel6ExtensionPending = false;
            return null;
        }

        List<int> priority = new List<int>();
        if (!HasSmallPumpkingOnField())
            priority.Add(CardId.PumpkingTheKingOfGraveGhosts);
        if (Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0)
            priority.Add(CardId.GreatMammothOfTheNetherworld);
        if (Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack()))
            priority.Add(CardId.StareOfTheSnakeHair);

        priority.AddRange(new[]
        {
            CardId.Hublot,
            CardId.ChangshiTheSpiridao,
            CardId.ArmyOfTheHaunted,
            CardId.OfficiatingReverie,
            CardId.EldlichTheGoldenLord,
            CardId.DoomkingBalerdroch,
            CardId.GreatMammothOfTheNetherworld,
            CardId.StareOfTheSnakeHair,
            CardId.PumpkingTheKingOfGraveGhosts
        });

        IList<ClientCard> selected = SelectByIdPriority(
            selectable, min, max, priority.ToArray());
        if (selected != null)
        {
            DebugRoute("Mezuki Level 6 revive target="
                + string.Join(",", selected.Select(c => c.Id.ToString()).ToArray()));
        }
        mezukiLevel6ExtensionPending = false;
        return selected;
    }

    private ClientCard GetSamuelOpponentTurnReviveCandidate(
        IEnumerable<ClientCard> cards, ClientCard negateTarget)
    {
        if (cards == null || negateTarget == null)
            return null;

        int requiredAttack = Math.Max(0, negateTarget.Attack);
        List<ClientCard> legal = cards
            .Where(c => c != null
                && IsZombie(c)
                && c.IsCanRevive()
                && Math.Max(0, c.Attack) >= requiredAttack)
            .ToList();
        if (legal.Count == 0)
            return null;

        int[] priority =
        {
            CardId.PumpkingTheKingOfGraveGhosts,
            CardId.GreatMammothOfTheNetherworld,
            CardId.StareOfTheSnakeHair,
            CardId.Hublot,
            CardId.DoomkingBalerdroch,
            CardId.EldlichTheGoldenLord,
            CardId.EldlichTheMadGoldenLord,
            CardId.PumpkingTheGreatGhostKing,
            CardId.OfficiatingReverie
        };

        foreach (int id in priority)
        {
            ClientCard target = legal.FirstOrDefault(c => c.IsCode(id));
            if (target != null)
                return target;
        }

        return legal
            .OrderByDescending(c => c.Attack)
            .FirstOrDefault();
    }
}
