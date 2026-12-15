namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private bool PumpkingGreatGhostKingSummon()
    {

        if (ShouldHoldRank6ForFlyingMaryRank10())
        {
            DebugRoute("HOLD Great Pumpking: finish Flying Mary Rank 10 line first");
            return false;
        }

        RecalculateStrategicPlan("evaluate Great Pumpking Xyz");

        if (ashReplayLineActive)
        {
            if (!Bot.HasInGraveyard(CardId.AshBlossom) || HasGreatPumpkingOnField())
                return false;

            List<ClientCard> replayMaterials = GetGreatPumpkingMaterials();
            if (replayMaterials.Count != 2)
                return false;

            AI.SelectMaterials(replayMaterials);
            DebugRoute("ACCEPT Urara-route Great Pumpking: Hublot + small Pumpking");
            return true;
        }

        List<ClientCard> comboMaterials = GetGreatPumpkingMaterials();
        if (comboMaterials.Count == 2)
        {
            AI.SelectMaterials(comboMaterials);
            DebugRoute(changshiHandRescueRouteActive
                ? "ACCEPT rescue Great Pumpking: linked Level 6 + Level 6"
                : IsVampireGraceRouteLive()
                    ? "ACCEPT Vampire Grace route Great Pumpking: linked Level 6 + Level 6"
                    : "ACCEPT normal-route Great Pumpking after Samuel revive");
            return true;
        }

        List<ClientCard> plannedSamuelMaterials = GetSamuelMaterials();
        bool samuelRouteAvailable = plannedSamuelMaterials.Count == 2
            && CanNormalSamuelFirstReachGreatPumpking(plannedSamuelMaterials);
        if (samuelRouteAvailable && !HasSamuelOnField())
            return false;

        List<ClientCard> fallback = GetRank6Materials(true).Take(2).ToList();
        if (fallback.Count != 2)
            return false;

        AI.SelectMaterials(fallback);
        DebugRoute("ACCEPT fallback Great Pumpking; prevent end-phase pass");
        return true;
    }

    private int GetPotentialAttackContribution(ClientCard card)
    {
        if (card == null || !card.IsFaceup() || card.Attack <= 0)
            return 0;
        if (card.IsAttack())
            return card.Attack;

        if (BattlePhaseIsAvailableThisTurn()
            && card.IsCode(CardId.OfficiatorOfDoomSamuel, CardId.Varudras))
        {
            return card.Attack;
        }

        return 0;
    }

    private int GetPotentialDirectBattleDamage(
        IEnumerable<ClientCard> excluded = null)
    {
        HashSet<ClientCard> excludedSet = excluded == null
            ? new HashSet<ClientCard>()
            : new HashSet<ClientCard>(excluded.Where(c => c != null));
        return Bot.GetMonsters()
            .Where(c => c != null && !excludedSet.Contains(c))
            .Sum(GetPotentialAttackContribution);
    }

    private bool HasConfirmedLethalWithoutRank6Overlay()
    {
        return BattlePhaseIsAvailableThisTurn()
            && Enemy.GetMonsterCount() + Enemy.GetSpellCount() == 0
            && GetPotentialDirectBattleDamage() >= Enemy.LifePoints;
    }

    private ClientCard GetSheridanSurplusRemovalTarget()
    {
        return GetEnemyFieldPriority(
                Enemy.GetMonsters().Concat(Enemy.GetSpells()).ToList(),
                true)
            .FirstOrDefault(c => c != null
                && c.Controller == 1
                && c.IsOnField()
                && c.IsFaceup());
    }

    private bool WouldWollowPowerMatter(List<ClientCard> materials)
    {
        if (materials == null || materials.Count != 2
            || Enemy.Graveyard.Count <= 0)
        {
            return false;
        }

        NamedCard wollowData = CardDatabase.Get(
            CardId.WollowFounderOfTheDrudgeDragons);
        int wollowBaseAttack = wollowData == null ? 0 : wollowData.Attack;
        int boost = Enemy.Graveyard.Count * 100;
        List<ClientCard> remainingAttackers = Bot.GetMonsters()
            .Where(c => c != null
                && !materials.Contains(c)
                && GetPotentialAttackContribution(c) > 0)
            .ToList();

        int currentDamage = GetPotentialDirectBattleDamage();
        int materialDamage = materials.Sum(GetPotentialAttackContribution);
        int projectedDamage = currentDamage - materialDamage
            + wollowBaseAttack
            + boost * (remainingAttackers.Count + 1);

        if (BattlePhaseIsAvailableThisTurn()
            && Enemy.GetMonsterCount() + Enemy.GetSpellCount() == 0
            && currentDamage < Enemy.LifePoints
            && projectedDamage >= Enemy.LifePoints)
        {
            return true;
        }

        int enemyPower = Enemy.GetMonsters()
            .Where(c => c != null && c.IsFaceup())
            .Select(c => c.GetDefensePower())
            .DefaultIfEmpty(0)
            .Max();
        int currentPower = Bot.GetMonsters()
            .Where(c => c != null)
            .Select(GetPotentialAttackContribution)
            .DefaultIfEmpty(0)
            .Max();
        int projectedPower = Math.Max(
            wollowBaseAttack + boost,
            remainingAttackers
                .Select(c => c.Attack + boost)
                .DefaultIfEmpty(0)
                .Max());
        return enemyPower > 0
            && currentPower <= enemyPower
            && projectedPower > enemyPower;
    }

    private SurplusRank6Plan GetSurplusRank6Plan()
    {
        List<ClientCard> materials = GetRank6Materials(false)
            .Take(2)
            .ToList();
        if (materials.Count != 2)
            return SurplusRank6Plan.None;

        if (HasConfirmedLethalWithoutRank6Overlay())
            return SurplusRank6Plan.None;

        if (Bot.HasInExtra(CardId.DhampirVampireSheridan)
            && GetSheridanSurplusRemovalTarget() != null)
        {
            return SurplusRank6Plan.SheridanRemoval;
        }

        if (IsLaterTurnRecoveryState()
            && Bot.HasInExtra(CardId.EvolzarLars))
        {
            return SurplusRank6Plan.LarsNegate;
        }

        if (Bot.HasInExtra(CardId.WollowFounderOfTheDrudgeDragons)
            && WouldWollowPowerMatter(materials))
        {
            return SurplusRank6Plan.WollowPower;
        }

        return Bot.HasInExtra(CardId.EvolzarLars)
            ? SurplusRank6Plan.LarsNegate
            : SurplusRank6Plan.None;
    }

    private bool DhampirVampireSheridanSummon()
    {

        if (ShouldHoldRank6ForFlyingMaryRank10()
            || ShouldHoldGenericRank6ForPumpkingCombo()
            || GetSurplusRank6Plan() != SurplusRank6Plan.SheridanRemoval)
        {
            return false;
        }

        ClientCard target = GetSheridanSurplusRemovalTarget();
        if (target == null || !SelectRank6Materials(zombiesOnly: false))
            return false;

        DebugRoute("ACCEPT surplus Rank 6 Sheridan: remove enemy card id="
            + target.Id);
        return true;
    }

    private bool OfficiatorOfDoomSamuelSummon()
    {

        if (ShouldHoldRank6ForFlyingMaryRank10())
            return false;

        RecalculateStrategicPlan("evaluate Samuel Xyz");
        if (ashReplayLineActive
            && currentComboRoute != ComboRoute.UraraRecovery)
        {
            return false;
        }
        if (!ashReplayLineActive
            && currentComboRoute != ComboRoute.NormalPumpking)
        {
            return false;
        }

        if (ashReplayLineActive)
        {
            if (!HasGreatPumpkingOnField() || !Bot.HasInGraveyard(CardId.AshBlossom))
                return false;
        }
        else if (!IsVampireGraceRouteLive()
            && !Bot.Graveyard.Any(c => IsZombie(c) && c.IsCanRevive()))
        {
            return false;
        }

        List<ClientCard> materials = GetSamuelMaterials();
        if (materials.Count != 2)
            return false;

        bool changshiRescueSamuel = changshiHandRescueRouteActive
            && HasGreatPumpkingOnField()
            && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao)
            && materials.Count == 2;
        bool vampireGraceSamuel = IsVampireGraceRouteLive()
            && HasGreatPumpkingOnField()
            && materials.Count == 2;

        if (!ashReplayLineActive
            && !changshiRescueSamuel
            && !vampireGraceSamuel
            && !CanNormalSamuelFirstReachGreatPumpking(materials))
        {
            DebugRoute("HOLD Samuel summon: would leave fewer than two Level 6 bodies for Great Pumpking");
            return false;
        }

        AI.SelectMaterials(materials);
        DebugRoute(changshiRescueSamuel
            ? "ACCEPT rescue Samuel: remaining Level 6 + Level 6; revive Changshi next"
            : vampireGraceSamuel
                ? "ACCEPT Vampire Grace route Samuel: remaining Level 6 + Level 6"
                : "ACCEPT Xyz Samuel with " + materials[0].Id + "," + materials[1].Id);
        return true;
    }

    private bool EvolzarLarsSummon()
    {
        if (ShouldHoldRank6ForFlyingMaryRank10()
            || ShouldHoldGenericRank6ForPumpkingCombo()
            || GetSurplusRank6Plan() != SurplusRank6Plan.LarsNegate)
        {
            return false;
        }

        if (!SelectRank6Materials(zombiesOnly: false))
            return false;

        DebugRoute("ACCEPT surplus Rank 6 Lars: non-lethal board needs next-turn negate");
        return true;
    }

    private bool WollowSummon()
    {

        if (ShouldHoldRank6ForFlyingMaryRank10()
            || ShouldHoldGenericRank6ForPumpkingCombo()
            || GetSurplusRank6Plan() != SurplusRank6Plan.WollowPower)
        {
            return false;
        }

        if (!SelectRank6Materials(zombiesOnly: false))
            return false;

        DebugRoute("ACCEPT surplus Rank 6 Wollow: graveyard boost changes battle math");
        return true;
    }

    private bool TheUndyingLegionSummon()
    {
        if (ShouldHoldRank6ForFlyingMaryRank10())
            return false;

        if (changshiHandRescueRouteActive
            && !changshiHandRescueEldlichLoaded)
        {
            if (CanContinueChangshiHandRescueBeforeUndying())
            {
                DebugRoute("HOLD Undying: finish Samuel -> Changshi -> Eldlich rescue line");
                return false;
            }

            DebugRoute("RELEASE Changshi-hand rescue: no executable pre-Undying step remains");
            changshiHandRescueRouteActive = false;
        }

        List<ClientCard> bases = GetUndyingOverlayBases();
        if (bases.Count == 0)
        {
            DebugRoute("HOLD Undying summon: no legal Rank 6 Zombie Xyz base with material");
            return false;
        }

        ClientCard samuel = bases.FirstOrDefault(c =>
            c.IsCode(CardId.OfficiatorOfDoomSamuel));
        if (samuel != null
            && !samuelFieldEffectCommittedThisTurn)
        {
            ClientCard valueTarget = GetSamuelOwnTurnValueReviveTarget(
                Bot.Graveyard.Where(c => c != samuel));
            if (valueTarget != null)
            {
                DebugRoute("HOLD Undying: Samuel still has profitable revive target="
                    + valueTarget.Id);
                return false;
            }
        }

        ClientCard sheridan = bases.FirstOrDefault(c =>
            c.IsCode(CardId.DhampirVampireSheridan));
        if (sheridan != null
            && !sheridanRemovalAttemptedThisTurn
            && GetSheridanSurplusRemovalTarget() != null)
        {
            DebugRoute("HOLD Undying: Sheridan still has a live removal target");
            return false;
        }

        ClientCard greatPumpking = bases.FirstOrDefault(c =>
            c.IsCode(CardId.PumpkingTheGreatGhostKing));
        if (greatPumpking != null
            && HasSafeGreatPumpkingBounceTarget()
            && !greatPumpkingBounceAttempted)
        {

            return false;
        }

        if (ashReplayLineActive
            && !Bot.HasInHand(CardId.AshBlossom)
            && !greatPumpkingBounceAttempted)
        {
            return false;
        }

        ClientCard baseXyz = greatPumpking ?? bases
            .Where(c => !c.IsCode(CardId.PumpkingTheGreatGhostKing)
                || greatPumpkingBounceAttempted
                || !HasSafeGreatPumpkingBounceTarget())
            .OrderBy(c => c.Overlays.Count)
            .ThenBy(GetMaterialValue)
            .FirstOrDefault();
        if (baseXyz == null)
            return false;

        AI.SelectMaterials(new List<ClientCard> { baseXyz });
        DebugRoute("ACCEPT overlay Undying on loaded Rank 6 base="
            + baseXyz.Id + " materials=" + baseXyz.Overlays.Count);
        return true;
    }

    private bool VarudrasSummon()
    {
        if (!eldlichRouteRank10CommitPending)
            RecalculateStrategicPlan("evaluate Varudras extension");

        if (zombieLockedThisTurn || !Bot.HasInExtra(CardId.Varudras))
            return false;

        List<ClientCard> materials = GetRank10Materials();
        if (materials.Count != 2)
        {
            if (eldlichRouteRank10CommitPending)
                DebugRoute("HOLD committed Rank 10: waiting for second Level 10 body");
            return false;
        }

        if (!eldlichRouteRank10CommitPending && !CanBuildSurplusVarudras())
            return false;

        AI.SelectMaterials(materials);
        DebugRoute("ACCEPT Varudras: consume ready Level 10 pair before any other action");
        return true;
    }

    private bool FallenAngelSummon()
    {

        if (zombieLockedThisTurn
            || !CanUseLightMonsterEffects()
            || HasConfirmedOpenStateBattleLethal())
        {
            return false;
        }
        if (CanTakeProductivePumpkingExtraDeckStep())
        {
            DebugRoute("HOLD Fallen Angel: complete available Great Pumpking/Pumpking action first");
            return false;
        }
        if (!HasEldlichRouteExtraDeck() || !HasEldlichLinkSeedOnField())
            return false;

        ClientCard eldlich = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup()
            && c.IsCode(CardId.EldlichTheGoldenLord));
        if (eldlich == null)
            return false;

        AI.SelectMaterials(new List<ClientCard> { eldlich }, HintMsg.Release);
        eldlichRouteActive = true;
        SetStrategicPlan(StrategicGoal.CompleteEldlichRoute,
            ComboRoute.EldlichRank10, "Fallen Angel accepted");
        DebugRoute("ACCEPT Fallen Angel: reserve board for Flying Mary Rank 10 route");
        return true;
    }

    private int GetProjectedOpenMainMonsterZonesAfterFlyingMary(
        IList<ClientCard> materials)
    {
        int projected = GetOpenMainMonsterZoneCount();
        if (materials != null)
        {
            projected += materials.Count(c => c != null
                && c.Location == CardLocation.MonsterZone
                && c.Sequence < 5);
        }

        ClientCard emzOccupant = Bot.GetMonsters().FirstOrDefault(IsInExtraMonsterZone);
        bool maryCanUseEmz = emzOccupant == null
            || (materials != null && materials.Contains(emzOccupant));
        if (!maryCanUseEmz)
            projected--;

        return projected;
    }

    private bool HasFlyingMaryRank10FollowupZoneCapacity(
        IList<ClientCard> materials)
    {
        int projected = GetProjectedOpenMainMonsterZonesAfterFlyingMary(materials);
        if (projected >= 2)
            return true;

        DebugRoute("HOLD Flying Mary Rank 10 commit: projected free MZ="
            + projected + " need=2 for Mad Golden + Eldlich");
        return false;
    }

    private bool FlyingMaryEldlichRouteSummon()
    {

        if (!eldlichRouteActive || !HasRecoverableEldlichForFlyingMary())
            return false;

        List<ClientCard> materials = GetFlyingMaryEldlichMaterials();
        if (materials.Count != 2
            || !HasFlyingMaryRank10FollowupZoneCapacity(materials)
            || HasConfirmedOpenStateBattleLethal())
        {
            return false;
        }

        AI.SelectMaterials(materials);
        eldlichRouteRank10CommitPending = true;
        DebugRoute("ACCEPT Flying Mary Eldlich route: hard-lock Rank 10 finish");
        return true;
    }

    private List<ClientCard> GetFlyingMaryPumpkingResetMaterials()
    {

        if (Duel.Player != 0 || Duel.Turn <= 2
            || pumpkingSummonEffectAttempted || pumpkingSummonEffectResolved
            || !HasOpenSpellZone())
        {
            return new List<ClientCard>();
        }

        ClientCard pumpking = Bot.GetMonsters().FirstOrDefault(c => c != null
            && c.IsFaceup()
            && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
            && IsZombie(c));
        if (pumpking == null)
            return new List<ClientCard>();

        ClientCard spentPartner = Bot.GetMonsters()
            .Where(c => c != null && c != pumpking
                && IsAllowedZombieLinkMaterial(c)
                && (IsSpentZombieXyz(c) || IsDeltaToken(c)))
            .OrderBy(GetZombieLinkMaterialValue)
            .ThenBy(GetMaterialValue)
            .ThenBy(c => c.Attack)
            .FirstOrDefault();
        if (spentPartner == null)
            return new List<ClientCard>();

        return new List<ClientCard> { spentPartner, pumpking };
    }

    private bool FlyingMarySummon()
    {

        if (eldlichRouteRank10CommitPending)
        {
            DebugRoute("HOLD generic Flying Mary: finish committed Rank 10 first");
            return false;
        }

        if (HasConfirmedOpenStateBattleLethal())
            return false;

        if (!eldlichRouteRank10CommitPending
            && ShouldPreferVampireSuckerOverFlyingMary())
        {
            DebugRoute("HOLD Flying Mary: Vampire Sucker should precede Eldlich revival");
            return false;
        }

        List<ClientCard> pumpkingResetMaterials =
            GetFlyingMaryPumpkingResetMaterials();
        if (pumpkingResetMaterials.Count == 2)
        {
            AI.SelectMaterials(pumpkingResetMaterials);
            DebugRoute("ACCEPT Flying Mary board reset: spent Zombie Xyz + Pumpking");
            return true;
        }

        if (Bot.HasInGraveyard(CardId.EldlichTheGoldenLord))
        {
            List<ClientCard> eldlichMaterials = GetFlyingMaryEldlichMaterials();
            if (eldlichMaterials.Count == 2)
            {
                AI.SelectMaterials(eldlichMaterials);
                return true;
            }
        }

        if (Duel.Turn >= 2 && Bot.HasInGraveyard(CardId.PumpkingTheKingOfGraveGhosts))
        {
            List<ClientCard> materials = GetLinkZombieMaterials()
                .Take(2)
                .ToList();
            if (materials.Count == 2)
            {
                AI.SelectMaterials(materials);
                return true;
            }
        }

        return false;
    }

    private bool VampireSuckerSummon()
    {
        if (ShouldHoldRank6ForFlyingMaryRank10())
        {
            DebugRoute("HOLD Vampire Sucker: finish committed Flying Mary Rank 10 line");
            return false;
        }

        if (!ShouldPreferVampireSuckerOverFlyingMary())
        {
            DebugRoute("HOLD Vampire Sucker: no safe draw/recovery bridge");
            return false;
        }

        List<ClientCard> drawMaterials = GetVampireSuckerMaterialPlan();
        if (drawMaterials.Count != 2)
            return false;

        AI.SelectMaterials(drawMaterials);
        DebugRoute(IsLaterTurnRecoveryState()
            ? "ACCEPT Vampire Sucker: recovery draw bridge before generic Flying Mary"
            : "ACCEPT Vampire Sucker: protected board plus disposable materials");
        return true;
    }
}
