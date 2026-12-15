namespace WindBot.Game.AI.Decks;

internal partial class OrcustExecutor
{
    private static readonly int[] PreferredPhoenixMaterials =
    [
        CardId.JetSynchron, CardId.CrystronNeedlefiber, CardId.SkyStrikerMechaHornetDronesToken,
        CardId.ThePhantomKnightsofShadeBrigandine, CardId.ScrapRecycler, CardId.SkyStrikerAceKagari,
        CardId.ArmageddonKnight, CardId.TrickstarCandina, CardId.TrickstarCarobein
    ];

    private static readonly int[] AllPhoenixMaterials =
    [
        .. PreferredPhoenixMaterials,
        CardId.OrcustCymbalSkeleton, CardId.OrcustHarpHorror, CardId.DestrudoTheLostDragonsFrisson,
        CardId.AshBlossomJoyousSpring, CardId.GhostBelleHauntedMansion,
        CardId.ThePhantomKnightsofSilentBoots, CardId.ThePhantomKnightsofAncientCloak,
        CardId.MaxxC, CardId.SalamangreatAlmiraj
    ];

    private bool KnightmarePhoenixSummon()
    {
        if (!CanSummonMermaid() || !Bot.HasInExtra(CardId.KnightmareMermaid)) return false;
        return TryUsePhoenixMaterials(PreferredPhoenixMaterials) || TryUsePhoenixMaterials(AllPhoenixMaterials);
    }

    private bool TryUsePhoenixMaterials(int[] priority)
    {
        if (Bot.MonsterZone.GetMatchingCardsCount(card => card.IsCode(priority)) < 2) return false;
        AI.SelectPlace(Zones.ExtraMonsterZones);
        AI.SelectMaterials(priority);
        return true;
    }

    private bool KnightmarePhoenixEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        int costcount = Bot.Hand.GetMatchingCardsCount(card => card.IsCode(HandCosts));
        ClientCard target = Enemy.SpellZone.GetFloodgate();
        ClientCard anytarget = Enemy.SpellZone.GetFirstMatchingCard(card => !card.OwnTargets.Any(cont => cont.IsCode(CardId.TrickstarLightStage)));
        if ((costcount > 1 && anytarget != null) || (Bot.GetHandCount() > 1 && target != null))
        {
            AI.SelectCard(HandCosts);
            if (target == null)
                target = anytarget;
            AI.SelectNextCard(target);
            return true;
        }
        return false;
    }

    private bool CanSummonMermaid() => Bot.GetHandCount() > 0 && Bot.HasInDeck(CardId.OrcustKnightmare);

    private bool KnightmareMermaidSummon()
    {
        if (!CanSummonMermaid()) return false;
        AI.SelectPlace(Zones.ExtraMonsterZones);
        return true;
    }

    private bool KnightmareMermaidEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        AI.SelectCard(HandCosts);
        return true;
    }
}
