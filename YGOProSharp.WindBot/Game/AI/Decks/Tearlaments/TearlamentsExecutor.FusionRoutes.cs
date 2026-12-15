namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private readonly record struct FusionRoute(int Target, bool UseWinda = false);

    private bool HasFusionTarget(int id) => fusionExtra.Any(c => c?.Id == id);

    private FusionRoute? ChooseOwnTurnFusion()
    {
        bool dragostapelia = HasFusionTarget(CardId.PredaplantDragostapelia);
        bool kitkallos = HasFusionTarget(CardId.TearlamentsKitkallos);
        bool rulkallos = HasFusionTarget(CardId.TearlamentsRulkallos);
        if (dragostapelia && Bot.HasInMonstersZone(CardId.ElShaddollWinda, true, false, true))
            return new FusionRoute(CardId.PredaplantDragostapelia, UseWinda: true);
        if (kitkallos && (Duel.Phase < DuelPhase.End && (!activate_TearlamentsKitkallos_1 || !activate_TearlamentsKitkallos_2)
            || Duel.Phase == DuelPhase.End && !activate_TearlamentsKitkallos_1 && !activate_TearlamentsKitkallos_2))
            return new FusionRoute(CardId.TearlamentsKitkallos);
        if (rulkallos && (Bot.HasInGraveyard(CardId.TearlamentsKitkallos)
            || Bot.GetMonsters().Count(c => c?.Id == CardId.TearlamentsKitkallos) > 1
            || Duel.CurrentChain.Any(c => c != null && c.Controller == 0 && c != Card && IsFusionTrigger(c.Id))))
            return new FusionRoute(CardId.TearlamentsRulkallos);
        if (HasFusionTarget(CardId.TearlamentsKaleidoHeart) && CanPlanFusion(flag: FusionOptions.TearlamentsKaleidoHeart))
            return new FusionRoute(CardId.TearlamentsKaleidoHeart);
        if (dragostapelia && CanPlanFusion(flag: FusionOptions.PredaplantDragostapelia))
            return new FusionRoute(CardId.PredaplantDragostapelia);
        if (rulkallos && IsLastFusionCard() && CanPlanFusion(flag: FusionOptions.TearlamentsRulkallos))
            return new FusionRoute(CardId.TearlamentsRulkallos);
        return kitkallos ? new FusionRoute(CardId.TearlamentsKitkallos) : null;
    }

    private FusionRoute? ChooseOpponentTurnFusion()
    {
        bool kitkallos = HasFusionTarget(CardId.TearlamentsKitkallos);
        bool winda = HasFusionTarget(CardId.ElShaddollWinda) && Bot.GetGraveyardMonsters().Any(c => c != null && c.HasSetcode(0x9d))
            && Card.HasAttribute(CardAttribute.Dark);
        if (winda && (!kitkallos || activate_TearlamentsKitkallos_1 || Bot.GetMonstersInMainZone().Count >= 4 || summonedKitkallos))
            return new FusionRoute(CardId.ElShaddollWinda);
        if (kitkallos && !activate_TearlamentsKitkallos_1) return new FusionRoute(CardId.TearlamentsKitkallos);
        if (winda) return new FusionRoute(CardId.ElShaddollWinda);
        if (HasFusionTarget(CardId.TearlamentsRulkallos) && (Bot.HasInGraveyard(CardId.TearlamentsKitkallos)
            || Bot.HasInMonstersZone(CardId.TearlamentsKitkallos, false, false, true)))
            return new FusionRoute(CardId.TearlamentsRulkallos);
        if (HasFusionTarget(CardId.TearlamentsKaleidoHeart) && ShouldRemoveWithKaleidoHeart())
            return new FusionRoute(CardId.TearlamentsKaleidoHeart);
        if (HasFusionTarget(CardId.PredaplantDragostapelia) && CanPlanFusion(flag: FusionOptions.PredaplantDragostapelia))
            return new FusionRoute(CardId.PredaplantDragostapelia);
        return kitkallos ? new FusionRoute(CardId.TearlamentsKitkallos) : null;
    }

    private bool ShouldRemoveWithKaleidoHeart() => !activate_TearlamentsKaleidoHeart_1
        && GetZoneCards(CardLocation.Onfield, Enemy).Any(c => c != null && !c.IsShouldNotBeTarget())
        && CanPlanFusion(flag: FusionOptions.TearlamentsKaleidoHeart)
        && (!Bot.HasInSpellZone(CardId.PrimevalPlanetPerlereino, true, true) || activate_PrimevalPlanetPerlereino_2);

    private bool MatchesFusionRoute(ClientCard card, FusionRoute route)
    {
        bool tear = card.HasType(CardType.Monster) && card.HasSetcode(TearlamentsSetcode);
        bool aquaOrTear = card.HasRace(CardRace.Aqua) || tear;
        if (Duel.Player == 0 && !aquaOrTear) return false;
        return route.Target switch
        {
            CardId.TearlamentsKitkallos => aquaOrTear,
            CardId.TearlamentsRulkallos => card.Id == CardId.TearlamentsKitkallos,
            CardId.TearlamentsKaleidoHeart => tear,
            CardId.ElShaddollWinda => card.HasType(CardType.Monster) && card.HasSetcode(0x9d),
            CardId.PredaplantDragostapelia when route.UseWinda => card.Id == CardId.ElShaddollWinda,
            CardId.PredaplantDragostapelia => (card.Id != CardId.TearlamentsRulkallos || card.IsDisabled()) && card.HasType(CardType.Fusion),
            _ => false
        };
    }
}
