namespace WindBot.Game.AI.Decks;

internal partial class OrcustExecutor
{
    private static readonly int[] HandCosts =
    {
        CardId.OrcustCymbalSkeleton,
        CardId.OrcustKnightmare,
        CardId.DestrudoTheLostDragonsFrisson,
        CardId.WorldLegacyWorldWand,
        CardId.OrcustHarpHorror,
        CardId.ThePhantomKnightsofAncientCloak,
        CardId.ThePhantomKnightsofSilentBoots,
        CardId.JetSynchron,
        CardId.TrickstarLightStage,
        CardId.SkyStrikerMobilizeEngage,
        CardId.Terraforming,
        CardId.ReinforcementofTheArmy,
        CardId.MaxxC,
        CardId.GhostBelleHauntedMansion
    };

    private bool TerraformingEffect()
    {
        AI.SelectCard(CardId.TrickstarLightStage);
        return true;
    }

    private bool ReinforcementofTheArmyEffect()
    {
        AI.SelectCard(CardId.ArmageddonKnight);
        return true;
    }

    private bool FoolishBurialEffect()
    {
        int[] targets = new[] {
            CardId.DestrudoTheLostDragonsFrisson,
            CardId.JetSynchron,
            CardId.OrcustHarpHorror,
            CardId.OrcustCymbalSkeleton
        };
        AI.SelectCard(targets.OrderBy(id =>
            id == CardId.OrcustHarpHorror && HarpHorrorUsed
            || id == CardId.OrcustCymbalSkeleton && CymbalSkeletonUsed).ToArray());
        return true;
    }

    private bool ArmageddonKnightSummon() => OtherSummon();

    private bool ArmageddonKnightEffect()
    {
        AI.SelectCard(new[] {
            CardId.DestrudoTheLostDragonsFrisson,
            CardId.OrcustHarpHorror
        });
        return true;
    }

    private bool ScrapRecyclerSummon() => OtherSummon();

    private bool ScrapRecyclerEffect()
    {
        AI.SelectCard(new[] {
            CardId.JetSynchron,
            CardId.OrcustHarpHorror
        });
        return true;
    }

    private bool JetSynchronSummon() => Bot.GetMonsterCount() > 0 && OtherSummon();

    private bool JetSynchronEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        AI.SelectCard(HandCosts);
        return true;
    }

    private bool AlmirajSummon()
    {
        if (Bot.GetMonsterCount() != 1)
            return false;
        ClientCard mat = Bot.GetMonsters().First();
        if (mat.IsCode(new[] {
            CardId.JetSynchron,
            CardId.ThePhantomKnightsofAncientCloak,
            CardId.ThePhantomKnightsofSilentBoots
        }))
        {
            AI.SelectMaterials(mat);
            return true;
        }
        return false;
    }

    private bool DestrudoSummon()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return Bot.GetMonsterCount() < 3 && Bot.HasInExtra(new[] { CardId.CrystronNeedlefiber, CardId.KnightmarePhoenix });
    }

    private bool OneCardComboSummon() =>
        Bot.HasInExtra(CardId.SalamangreatAlmiraj) && HasLinkStarter() && Bot.GetMonsterCount() < 3 && OtherSummon();

    private bool HasLinkStarter() => Bot.HasInExtra(new[] { CardId.CrystronNeedlefiber, CardId.KnightmarePhoenix });
    private bool LinkMaterialSummon() =>
        Bot.HasInExtra(CardId.KnightmarePhoenix) && Bot.GetMonsterCount() is 1 or 2 && OtherSummon();
    private bool TunerSummon() => HasLinkStarter() && Bot.GetMonsterCount() is 1 or 2 && OtherSummon();

    private bool OtherSummon()
    {
        NormalSummoned = true;
        return true;
    }
}
