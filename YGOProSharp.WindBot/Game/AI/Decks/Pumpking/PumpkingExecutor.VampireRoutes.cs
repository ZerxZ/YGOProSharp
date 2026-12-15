namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private bool CanPlanVampireSuckerBridge()
    {
        if (Duel.Player != 0 || Duel.Turn <= 1
            || !Bot.HasInExtra(CardId.VampireSucker)
            || !Bot.HasInGraveyard(CardId.EldlichTheGoldenLord))
        {
            return false;
        }

        if (Bot.HasInMonstersZone(CardId.FallenAngelOfTheGoldenLand, faceUp: true))
            return false;

        return Bot.Hand.Any(c => c.IsSpell() || c.IsTrap())
            || Bot.GetSpells().Any(c => c.IsSpell() || c.IsTrap());
    }

    private bool IsSpentZombieXyz(ClientCard card)
    {
        return card != null && card.IsFaceup() && IsZombie(card)
            && card.HasType(CardType.Xyz)
            && (card.Overlays == null || card.Overlays.Count == 0);
    }

    private bool IsExpendableZombieLinkMaterial(ClientCard card)
    {
        return IsDeltaToken(card) || IsSpentZombieXyz(card);
    }

    private bool IsInExtraMonsterZone(ClientCard card)
    {
        return card != null && card.Location == CardLocation.MonsterZone
            && card.Sequence >= 5;
    }

    private bool IsVampireSuckerCandidateMaterial(ClientCard card)
    {
        return card != null && card.IsFaceup() && IsZombie(card)
            && !card.HasType(CardType.Link);
    }

    private ClientCard GetNonLinkEmzOccupant()
    {
        return Bot.GetMonsters().FirstOrDefault(c => c != null
            && c.IsFaceup() && IsInExtraMonsterZone(c)
            && !c.HasType(CardType.Link));
    }

    private ClientCard GetMandatoryVampireSuckerEmzMaterial()
    {

        bool existingLink = Bot.GetMonsters().Any(c => c != null
            && c.IsFaceup() && c.HasType(CardType.Link));
        if (existingLink)
            return null;

        ClientCard occupant = GetNonLinkEmzOccupant();
        return IsVampireSuckerCandidateMaterial(occupant) ? occupant : null;
    }

    private bool HasUnusableVampireSuckerEmzBlocker()
    {
        bool existingLink = Bot.GetMonsters().Any(c => c != null
            && c.IsFaceup() && c.HasType(CardType.Link));
        if (existingLink)
            return false;

        ClientCard occupant = GetNonLinkEmzOccupant();
        return occupant != null && !IsVampireSuckerCandidateMaterial(occupant);
    }

    private int GetVampireSuckerMaterialLoss(ClientCard card)
    {
        if (card == null)
            return 9999;
        if (IsDeltaToken(card))
            return 0;

        if (card.HasType(CardType.Xyz))
        {
            int overlays = card.Overlays == null ? 0 : card.Overlays.Count;
            if (overlays == 0)
                return 2;

            int baseLoss;
            if (card.IsCode(CardId.TheUndyingLegion))
                baseLoss = 260;
            else if (card.IsCode(CardId.OfficiatorOfDoomSamuel))
                baseLoss = 220;
            else if (card.IsCode(CardId.PumpkingTheGreatGhostKing))
                baseLoss = 210;
            else if (card.IsCode(CardId.DhampirVampireSheridan))
                baseLoss = GetEnemyFieldPriority().Count > 0 ? 210 : 170;
            else if (card.IsCode(CardId.WollowFounderOfTheDrudgeDragons))
                baseLoss = 140 + Enemy.Graveyard.Count * 10;
            else
                baseLoss = 170;

            return baseLoss + overlays * 45;
        }

        return 45 + GetZombieLinkMaterialValue(card) * 4;
    }

    private int GetVampireSuckerBridgeValue(ClientCard mandatoryEmz)
    {

        int value = 150;
        if (Bot.HasInGraveyard(CardId.EldlichTheGoldenLord))
            value += 45;
        if (GetOpenMainMonsterZoneCount() <= 1)
            value += 35;
        if (mandatoryEmz != null && IsSpentZombieXyz(mandatoryEmz))
            value += 35;
        return value;
    }

    private List<ClientCard> GetVampireSuckerMaterialPlan()
    {
        if (HasUnusableVampireSuckerEmzBlocker())
        {
            DebugRoute("HOLD Sucker: non-Zombie/non-material monster blocks the EMZ");
            return new List<ClientCard>();
        }

        List<ClientCard> candidates = Bot.GetMonsters()
            .Where(IsVampireSuckerCandidateMaterial)
            .OrderBy(GetVampireSuckerMaterialLoss)
            .ThenBy(GetZombieLinkMaterialValue)
            .ThenBy(c => c.Attack)
            .ToList();
        if (candidates.Count < 2)
            return new List<ClientCard>();

        ClientCard mandatoryEmz = GetMandatoryVampireSuckerEmzMaterial();
        List<ClientCard> plan = new List<ClientCard>();
        if (mandatoryEmz != null)
        {
            plan.Add(mandatoryEmz);
            ClientCard partner = candidates.FirstOrDefault(c => c != mandatoryEmz);
            if (partner == null)
                return new List<ClientCard>();
            plan.Add(partner);
        }
        else
        {
            plan.AddRange(candidates.Take(2));
        }

        int loss = plan.Sum(GetVampireSuckerMaterialLoss);
        int bridgeValue = GetVampireSuckerBridgeValue(mandatoryEmz);
        string planLog = "SUCKER material plan="
            + string.Join(",", plan.Select(c => c.Id + "#" + c.Sequence
                + "(mat=" + (c.Overlays == null ? 0 : c.Overlays.Count) + ")").ToArray())
            + " loss=" + loss + " value=" + bridgeValue
            + " mandatoryEmz=" + (mandatoryEmz == null ? 0 : mandatoryEmz.Id);
        if (planLog != lastSuckerMaterialPlanLog)
        {
            DebugRoute(planLog);
            lastSuckerMaterialPlanLog = planLog;
        }

        return loss <= bridgeValue ? plan : new List<ClientCard>();
    }

    private ClientCard GetVampireSuckerTokenPartner()
    {
        if (HasUnusableVampireSuckerEmzBlocker())
            return null;

        List<ClientCard> candidates = Bot.GetMonsters()
            .Where(IsVampireSuckerCandidateMaterial)
            .OrderBy(GetVampireSuckerMaterialLoss)
            .ThenBy(GetZombieLinkMaterialValue)
            .ThenBy(c => c.Attack)
            .ToList();
        if (candidates.Count == 0)
            return null;

        ClientCard mandatoryEmz = GetMandatoryVampireSuckerEmzMaterial();
        return mandatoryEmz ?? candidates.First();
    }

    private bool IsVampireSuckerTokenPlanWorthwhile(out int tokenLoss)
    {
        tokenLoss = int.MaxValue;
        ClientCard partner = GetVampireSuckerTokenPartner();
        if (partner == null)
            return false;

        ClientCard mandatoryEmz = GetMandatoryVampireSuckerEmzMaterial();
        tokenLoss = GetVampireSuckerMaterialLoss(partner);
        int bridgeValue = GetVampireSuckerBridgeValue(mandatoryEmz);
        DebugRoute("SUCKER token plan partner=" + partner.Id + "#" + partner.Sequence
            + " mat=" + (partner.Overlays == null ? 0 : partner.Overlays.Count)
            + " loss=" + tokenLoss + " value=" + bridgeValue
            + " mandatoryEmz=" + (mandatoryEmz == null ? 0 : mandatoryEmz.Id));
        return tokenLoss <= bridgeValue;
    }

    private bool HasFaceupFallenAngel()
    {
        return Bot.HasInMonstersZone(CardId.FallenAngelOfTheGoldenLand, faceUp: true);
    }

    private bool HasDedicatedFlyingMaryRank10ExtraDeck()
    {
        return Bot.HasInExtra(CardId.FlyingMary)
            && Bot.HasInExtra(CardId.Varudras);
    }

    private bool HasRecoverableEldlichForFlyingMary()
    {
        return Bot.HasInGraveyard(CardId.EldlichTheGoldenLord)
            || Bot.Banished.Any(c => c != null
                && c.IsCode(CardId.EldlichTheGoldenLord));
    }

    private int GetFlyingMaryPartnerLoss(ClientCard card)
    {
        if (card == null)
            return 9999;
        if (IsDeltaToken(card))
            return 0;
        if (IsSpentZombieXyz(card))
            return 5;
        if (card.HasType(CardType.Xyz))
            return GetVampireSuckerMaterialLoss(card);

        if (card.Level < 5)
            return 35;
        if (card.IsCode(CardId.Hublot))
            return 95;
        if (card.IsCode(CardId.PumpkingTheKingOfGraveGhosts))
            return 150;
        return 110 + GetZombieLinkMaterialValue(card) * 2;
    }

    private bool ShouldCreateDeltaTokenForFlyingMaryRank10()
    {
        if (!HasDedicatedFlyingMaryRank10ExtraDeck()
            || Bot.GetMonsters().Any(IsDeltaToken))
        {
            return false;
        }

        bool routeAvailable = eldlichRouteActive
            || eldlichRouteMarySummoned
            || currentComboRoute == ComboRoute.EldlichRank10
            || currentComboRoute == ComboRoute.BrickEldlich;
        if (!routeAvailable)
            return false;

        bool fallenAlreadyPresent = HasFaceupFallenAngel();
        if (!fallenAlreadyPresent
            && !Bot.HasInExtra(CardId.FallenAngelOfTheGoldenLand))
        {
            return false;
        }

        bool eldlichOnField = Bot.HasInMonstersZone(
            CardId.EldlichTheGoldenLord, faceUp: true);
        bool eldlichReady = HasRecoverableEldlichForFlyingMary()
            || eldlichOnField;
        if (!eldlichReady)
            return false;

        int requiredOpenZones = (fallenAlreadyPresent || eldlichOnField) ? 1 : 2;
        if (GetOpenMainMonsterZoneCount() < requiredOpenZones)
            return false;

        List<ClientCard> partners = Bot.GetMonsters()
            .Where(c => c != null
                && c.IsFaceup()
                && !c.IsCode(CardId.EldlichTheGoldenLord)
                && !c.IsCode(CardId.FallenAngelOfTheGoldenLand)
                && IsAllowedZombieLinkMaterial(c))
            .OrderBy(GetFlyingMaryPartnerLoss)
            .ThenBy(GetZombieLinkMaterialValue)
            .ToList();

        if (partners.Count == 0)
        {
            DebugRoute("Delta Token value: supplies missing Flying Mary partner");
            return true;
        }

        ClientCard cheapest = partners[0];
        int loss = GetFlyingMaryPartnerLoss(cheapest);
        if (loss >= 80)
        {
            DebugRoute("Delta Token value: preserve Flying Mary partner="
                + cheapest.Id + " loss=" + loss);
            return true;
        }

        DebugRoute("HOLD Delta Token: cheap Flying Mary partner already exists id="
            + cheapest.Id + " loss=" + loss);
        return false;
    }

    private bool CanAssemblePersistentFlyingMaryRoute()
    {
        if (Bot.HasInMonstersZone(CardId.FlyingMary, faceUp: true))
            return HasRecoverableEldlichForFlyingMary();
        if (!HasFaceupFallenAngel()
            || !HasRecoverableEldlichForFlyingMary()
            || !Bot.HasInExtra(CardId.FlyingMary))
        {
            return false;
        }

        List<ClientCard> materials = GetFlyingMaryEldlichMaterials();
        if (materials.Count == 2)
            return HasFlyingMaryRank10FollowupZoneCapacity(materials);

        return Bot.HasInSpellZone(CardId.DeltaOfInvitation, faceUp: true)
            && HasOpenMainMonsterZone();
    }

    private void RestorePersistentEldlichRouteState()
    {
        bool rank10AlreadyMade = Bot.HasInMonstersZone(CardId.Varudras, faceUp: true);
        if (rank10AlreadyMade)
            return;

        bool maryOnField = Bot.HasInMonstersZone(CardId.FlyingMary, faceUp: true);
        bool fallenOnField = HasFaceupFallenAngel();
        bool eldlichRecoverable = HasRecoverableEldlichForFlyingMary();

        if (maryOnField && eldlichRecoverable)
        {
            eldlichRouteActive = true;
            eldlichRouteMarySummoned = true;
            eldlichRouteRank10CommitPending = true;
            DebugRoute("RESTORE Flying Mary Rank 10 commit from persistent board");
            return;
        }

        if (fallenOnField && eldlichRecoverable
            && Bot.HasInExtra(CardId.FlyingMary)
            && CanAssemblePersistentFlyingMaryRoute())
        {
            eldlichRouteActive = true;
            eldlichRouteRank10CommitPending = true;
            DebugRoute("RESTORE Fallen Angel -> Flying Mary Rank 10 commit");
        }
    }

    private bool ShouldCreateDeltaTokenNow()
    {
        if (Duel.Player != 0 || !HasOpenMainMonsterZone())
            return false;

        if (HasImmediatePumpkingActionPending()
            || IsPumpkingComboInProgress()
            || currentComboRoute == ComboRoute.NormalPumpking
            || currentComboRoute == ComboRoute.UraraRecovery
            || currentStrategicGoal == StrategicGoal.SecurePumpking
            || currentStrategicGoal == StrategicGoal.ProduceLevel6Bodies
            || currentStrategicGoal == StrategicGoal.CompleteNormalPumpkingRoute
            || currentStrategicGoal == StrategicGoal.CompleteUraraRoute)
        {
            return false;
        }

        bool eldlichLinkRoute = currentComboRoute == ComboRoute.EldlichRank10
            || currentComboRoute == ComboRoute.BrickEldlich
            || eldlichRouteActive;
        if (!eldlichLinkRoute || Bot.GetMonsters().Any(IsDeltaToken))
            return false;

        if (ShouldCreateDeltaTokenForFlyingMaryRank10())
            return true;

        if (!CanPlanVampireSuckerBridge())
            return false;

        int tokenLoss;
        if (!IsVampireSuckerTokenPlanWorthwhile(out tokenLoss))
        {
            DebugRoute("HOLD Delta Token: mandatory EMZ/live material costs more than Sucker draw");
            return false;
        }

        List<ClientCard> noTokenPlan = GetVampireSuckerMaterialPlan();
        if (noTokenPlan.Count < 2)
        {
            DebugRoute("Delta Token value: creates the only profitable legal Sucker pair");
            return true;
        }

        int noTokenLoss = noTokenPlan.Sum(GetVampireSuckerMaterialLoss);

        if (tokenLoss + 30 < noTokenLoss)
        {
            DebugRoute("Delta Token value: lowers Sucker material loss from "
                + noTokenLoss + " to " + tokenLoss);
            return true;
        }

        DebugRoute("HOLD Delta Token: existing Sucker pair is already efficient");
        return false;
    }

    private bool ShouldPreferVampireSuckerOverFlyingMary()
    {
        if (!Bot.HasInExtra(CardId.VampireSucker))
            return false;

        if (eldlichRouteRank10CommitPending
            || eldlichRouteMarySummoned
            || (eldlichRouteActive && HasFaceupFallenAngel()))
        {
            return false;
        }

        List<ClientCard> plan = GetVampireSuckerMaterialPlan();
        if (!CanPlanVampireSuckerBridge() || plan.Count != 2)
            return false;

        bool surplusDrawBridge = HasCorePumpkingEndboard()
            && plan.All(c => IsDeltaToken(c) || IsSpentZombieXyz(c))
            && plan.Sum(GetVampireSuckerMaterialLoss) <= 10;

        bool recoveryDrawBridge = IsLaterTurnRecoveryState()
            && GetFlyingMaryPumpkingResetMaterials().Count == 2
            && plan.Sum(GetVampireSuckerMaterialLoss) <= 400;

        return surplusDrawBridge || recoveryDrawBridge;
    }

    private bool ShouldFlyingMaryRevivePumpkingForComeback()
    {

        if (Duel.Player != 0 || Duel.Turn <= 2
            || pumpkingSummonEffectAttempted
            || pumpkingSummonEffectResolved)
        {
            return false;
        }

        return Bot.Graveyard.Any(c => c != null
                && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                && IsZombie(c)
                && c.Level >= 5
                && c.IsCanRevive())
            || Bot.Banished.Any(c => c != null
                && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                && IsZombie(c)
                && c.Level >= 5);
    }
}
