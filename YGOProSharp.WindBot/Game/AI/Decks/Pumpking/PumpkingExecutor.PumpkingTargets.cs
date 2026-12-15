namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private IList<ClientCard> SelectPumpkingDiscard(IList<ClientCard> cards, int min, int max)
    {
        if (!HasPumpkingInGrave())
        {
            ClientCard self = cards.FirstOrDefault(c => c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
            if (self != null)
            {
                DebugRoute("Pumpking discard target: self");
                return Util.CheckSelectCount(new List<ClientCard> { self }, cards, min, max);
            }
        }

        List<ClientCard> nonPumpking = cards
            .Where(c => !c.IsCode(CardId.PumpkingTheKingOfGraveGhosts))
            .ToList();
        DebugRoute("Pumpking discard target: preserve Pumpking already in GY");
        if (nonPumpking.Count > 0)
            return SelectDiscard(nonPumpking, min, Math.Min(max, nonPumpking.Count));
        return SelectDiscard(cards, min, max);
    }

    private ClientCard GetSamuelOwnTurnValueReviveTarget(
        IEnumerable<ClientCard> source,
        bool commitFollowUpTarget = false)
    {
        if (source == null
            || Duel.Player != 0
            || samuelFieldEffectCommittedThisTurn
            || HasConfirmedOpenStateBattleLethal()
            || ShouldHoldRank6ForFlyingMaryRank10()
            || eldlichRouteRank10CommitPending)
        {
            return null;
        }

        List<ClientCard> pool = source
            .Where(c => c != null
                && IsZombie(c)
                && c.IsCanRevive())
            .ToList();
        if (pool.Count == 0)
            return null;

        bool hasPumpkingDeckFollowUp = Bot.HasInDeck(
            CardId.ChangshiTheSpiridao,
            CardId.ArmyOfTheHaunted,
            CardId.OfficiatingReverie,
            CardId.Hublot,
            CardId.GreatMammothOfTheNetherworld,
            CardId.StareOfTheSnakeHair
        );
        if (!pumpkingSummonEffectAttempted
            && !pumpkingSummonEffectResolved
            && GetOpenMainMonsterZoneCount() >= 2
            && hasPumpkingDeckFollowUp)
        {
            ClientCard pumpking = pool.FirstOrDefault(c =>
                c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
            if (pumpking != null)
                return pumpking;
        }

        if (!greatPumpkingSearchAttempted && !greatPumpkingSearchResolved)
        {
            ClientCard great = pool.FirstOrDefault(c =>
                c.IsCode(CardId.PumpkingTheGreatGhostKing));
            if (great != null)
                return great;
        }

        ClientCard mammothTarget = GetMammothPreemptTarget();
        if (mammothTarget != null)
        {
            ClientCard mammoth = pool.FirstOrDefault(c =>
                c.IsCode(CardId.GreatMammothOfTheNetherworld));
            if (mammoth != null)
            {
                if (commitFollowUpTarget)
                    pendingMammothDestroyTarget = mammothTarget;
                return mammoth;
            }
        }

        ClientCard snakehairTarget = Enemy.GetMonsters()
            .Where(ShouldPreemptWithSnakehair)
            .OrderByDescending(c => IsKnownLiveNegateMonster(c))
            .ThenByDescending(c => c.IsMonsterDangerous())
            .ThenByDescending(c => c.Attack)
            .FirstOrDefault();
        if (snakehairTarget != null)
        {
            ClientCard snakehair = pool.FirstOrDefault(c =>
                c.IsCode(CardId.StareOfTheSnakeHair));
            if (snakehair != null)
            {
                if (commitFollowUpTarget)
                    pendingSnakehairDisableTarget = snakehairTarget;
                return snakehair;
            }
        }

        bool hasExistingLevel6Partner = Bot.GetMonsters().Any(c =>
            c != null
            && c != Card
            && c.IsFaceup()
            && !c.HasType(CardType.Xyz | CardType.Link)
            && IsLevel6Zombie(c));
        if (!hasExistingLevel6Partner)
            return null;

        int[] priority =
        {
            CardId.OfficiatingReverie,
            CardId.VampireGrace,
            CardId.GreatMammothOfTheNetherworld,
            CardId.StareOfTheSnakeHair,
            CardId.Hublot,
            CardId.ArmyOfTheHaunted,
            CardId.ChangshiTheSpiridao,
            CardId.PumpkingTheKingOfGraveGhosts
        };
        foreach (int id in priority)
        {
            ClientCard target = pool.FirstOrDefault(c =>
                c.IsCode(id) && IsLevel6Zombie(c));
            if (target != null)
                return target;
        }

        return pool.FirstOrDefault(IsLevel6Zombie);
    }

    private IList<ClientCard> SelectSamuelReviveTarget(IList<ClientCard> cards, int min, int max)
    {
        ClientCard target = null;

        if (pendingInterruptMode != InterruptMode.Hold)
        {
            target = cards.FirstOrDefault(c => c != null
                && c.IsCode(plannedSamuelReviveId));
            if (target == null)
            {
                DebugRoute("ERROR Samuel planned revive target unavailable mode="
                    + pendingInterruptMode + " id=" + plannedSamuelReviveId);
                return null;
            }
        }
        else if (samuelOwnTurnValueRevivePending
            && plannedSamuelReviveId != 0)
        {
            target = cards.FirstOrDefault(c => c != null
                && c.IsCode(plannedSamuelReviveId));
            if (target == null)
            {
                DebugRoute("ERROR Samuel own-turn value target unavailable id="
                    + plannedSamuelReviveId);
                samuelOwnTurnValueRevivePending = false;
                return null;
            }
            samuelOwnTurnValueRevivePending = false;
        }
        else if (ashReplayLineActive)
        {

            target = cards.FirstOrDefault(c => c.IsCode(CardId.AshBlossom));
            if (target == null)
            {
                DebugRoute("ERROR Samuel Urara target prompt has no Ash Blossom");
                return null;
            }
        }
        else
        {

            List<ClientCard> level6Targets = cards
                .Where(c => c != null && IsLevel6Zombie(c)
                    && !c.IsCode(CardId.AshBlossom))
                .ToList();
            if (level6Targets.Count < min)
            {
                DebugRoute("HOLD Samuel revive: no legal Level 6 continuation");
                return null;
            }

            int[] priority =
            {
                CardId.OfficiatingReverie,
                CardId.GreatMammothOfTheNetherworld,
                CardId.StareOfTheSnakeHair,
                CardId.Hublot,
                CardId.ArmyOfTheHaunted,
                CardId.ChangshiTheSpiridao,
                CardId.PumpkingTheKingOfGraveGhosts
            };

            foreach (int id in priority)
            {
                target = level6Targets.FirstOrDefault(c => c.IsCode(id));
                if (target != null)
                    break;
            }

            if (target == null)
                target = level6Targets.FirstOrDefault();
        }

        selectedSamuelReviveId = target != null ? target.Id : 0;
        DebugRoute("Samuel revive target=" + selectedSamuelReviveId
            + (pendingInterruptMode != InterruptMode.Hold
                ? " mode=" + pendingInterruptMode : string.Empty));
        if (target == null)
            return null;

        return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
    }

    private IList<ClientCard> SelectGreatPumpkingSearchTarget(
        IList<ClientCard> cards, int min, int max)
    {
        List<int> priority = new List<int>();

        if (changshiHandRescueRouteActive
            && !pumpkingHandEffectAttempted
            && cards.Any(c => c != null
                && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)))
        {
            priority.Add(CardId.PumpkingTheKingOfGraveGhosts);
            DebugRoute("Great Pumpking rescue search: small Pumpking first");
        }

        bool needSmallPumpkingStarter = !pumpkingHandEffectAttempted
            && !HasPumpkingAccessible()
            && cards.Any(c => c != null
                && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
        if (needSmallPumpkingStarter)
        {
            priority.Add(CardId.PumpkingTheKingOfGraveGhosts);
            DebugRoute("Great Pumpking search: recover route with small Pumpking first");
        }

        bool armyMakesImmediateSamuel = cards.Any(c => c != null
                && c.IsCode(CardId.ArmyOfTheHaunted))
            && Bot.HasInExtra(CardId.OfficiatorOfDoomSamuel)
            && !HasSamuelOnField()
            && !armySpecialSummonEffectCommittedThisTurn
            && HasOpenMainMonsterZone()
            && Bot.GetMonsters().Any(c => c != null
                && c.IsFaceup()
                && !c.HasType(CardType.Xyz | CardType.Link)
                && IsLevel6Zombie(c));
        if (armyMakesImmediateSamuel)
        {
            priority.Add(CardId.ArmyOfTheHaunted);
            DebugRoute("Great Pumpking search: Army first for immediate Samuel");
        }

        if (Duel.Turn == 1)
        {
            priority.Add(CardId.ArmyOfTheHaunted);
        }
        else
        {
            if (!activatedThisTurn.Contains(CardId.StareOfTheSnakeHair))
                priority.Add(CardId.StareOfTheSnakeHair);
            priority.Add(CardId.EctoplasmicFortification);
        }

        if (!HasAnyCall())
            priority.Add(CardId.CallOfTheHaunted);
        if (HasFaceupCall() && !Bot.HasInHand(CardId.VortexOfTime)
            && !Bot.HasInSpellZone(CardId.VortexOfTime))
        {
            priority.Add(CardId.VortexOfTime);
        }
        priority.AddRange(new[]
        {
            CardId.ArmyOfTheHaunted,
            CardId.PumpkingTheKingOfGraveGhosts,
            CardId.StareOfTheSnakeHair,
            CardId.EctoplasmicFortification,
            CardId.VortexOfTime,
            CardId.CallOfTheHaunted
        });

        IList<ClientCard> selected = SelectByIdPriority(
            cards, min, max, priority.ToArray());
        ClientCard target = selected != null ? selected.FirstOrDefault() : null;
        selectedGreatPumpkingSearchId = target != null ? target.Id : 0;
        DebugRoute("Great Pumpking search priority="
            + string.Join(",", priority.Select(id => id.ToString()).ToArray())
            + " selected=" + selectedGreatPumpkingSearchId);
        return selected;
    }

    private IList<ClientCard> SelectGreatPumpkingBounceTargets(
        IList<ClientCard> cards, int min, int max)
    {
        if (cards == null || cards.Count == 0)
            return null;

        List<ClientCard> enemies = GetGreatPumpkingEnemyBouncePriority(cards)
            .Where(c => c != null && c.Controller == 1)
            .Distinct()
            .Take(max)
            .ToList();

        List<ClientCard> result = new List<ClientCard>();

        if (enemies.Count >= 2)
        {
            result.AddRange(enemies.Take(2));
        }
        else if (enemies.Count == 1)
        {
            result.Add(enemies[0]);
            if (result.Count < max)
            {
                ClientCard ownUtility =
                    GetGreatPumpkingOwnUtilityBounceTarget(cards);
                if (ownUtility != null)
                    result.Add(ownUtility);
            }
        }
        else
        {
            ClientCard ownUtility = GetGreatPumpkingOwnUtilityBounceTarget(cards);
            if (ownUtility != null)
                result.Add(ownUtility);
        }

        if (result.Count < min)
        {
            DebugRoute("BLOCK Great Pumpking bounce selection: no profitable target");
            return null;
        }

        DebugRoute("Great Pumpking bounce targets: "
            + string.Join(",", result.Select(c => c.Id.ToString()).ToArray()));
        return Util.CheckSelectCount(result, cards, min, max);
    }

    private IList<ClientCard> SelectXyzDetachMaterial(
        IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> ordered = new List<ClientCard>();

        bool reverieInGrave = Bot.HasInGraveyard(CardId.OfficiatingReverie);
        if (reverieInGrave)
        {
            ordered.AddRange(cards.Where(c => c != null
                && c.HasType(CardType.Xyz)
                && !ordered.Contains(c)));
        }

        bool pumpkingInGrave = HasPumpkingInGrave();
        if (!pumpkingInGrave)
        {
            ordered.AddRange(cards.Where(c => c != null
                && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                && !ordered.Contains(c)));
        }

        int[] namedPriority =
        {
            CardId.ArmyOfTheHaunted,
            CardId.ChangshiTheSpiridao,
            CardId.OfficiatingReverie,
            CardId.GreatMammothOfTheNetherworld
        };
        foreach (int id in namedPriority)
        {
            ordered.AddRange(cards.Where(c => c != null
                && c.IsCode(id)
                && !ordered.Contains(c)));
        }

        ordered.AddRange(cards.Where(c => c != null && !ordered.Contains(c))
            .OrderBy(GetMaterialValue)
            .ThenBy(c => c.Attack));

        IList<ClientCard> selected = Util.CheckSelectCount(ordered, cards, min, max);
        if (selected != null)
        {
            DebugRoute("XYZ DETACH priority="
                + string.Join(",", selected.Select(c => c.Id.ToString()).ToArray())
                + "; reverieInGY=" + reverieInGrave
                + "; pumpkingInGY=" + pumpkingInGrave);
        }
        return selected;
    }
}
