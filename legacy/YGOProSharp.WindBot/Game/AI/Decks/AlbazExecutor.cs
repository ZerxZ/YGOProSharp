namespace WindBot.Game.AI.Decks;

[Deck("Albaz", "AI_Albaz")]
public partial class AlbazExecutor : DefaultExecutor
{
    public AlbazExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, _CardId.MaxxC, MaxxCActivate);

        //
        AddExecutor(ExecutorType.Summon, AdvanceSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.AlbaLenatusTheAbyssDragon, AlbaLenatusTheAbyssDragonSpSummon);
        AddExecutor(ExecutorType.MonsterSet, CardId.FallenOfAlbaz, FallenOfAlbazSet);
        AddExecutor(ExecutorType.Activate, CardId.BlazingCartesiaTheVirtuous, BlazingCartesiaTheVirtuousActivateInGrave);

        // quick effect
        AddExecutor(ExecutorType.Activate, CardId.BrandedRetribution, BrandedRetributionActivate);
        AddExecutor(ExecutorType.Activate, _CardId.CalledByTheGrave, CalledbytheGraveActivate);
        AddExecutor(ExecutorType.Activate, _CardId.CrossoutDesignator, CrossoutDesignatorActivate);
        AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence, InfiniteImpermanenceActivate);
        AddExecutor(ExecutorType.Activate, _CardId.AshBlossom, AshBlossomActivate);
        AddExecutor(ExecutorType.Activate, CardId.BrandedBeast, BrandedBeastActivate);
        AddExecutor(ExecutorType.Activate, CardId.BrightestBlazingBrandedKing, BrightestBlazingBrandedKingActivate);
        AddExecutor(ExecutorType.Activate, CardId.BrandedOpening, BrandedOpeningActivate);
        AddExecutor(ExecutorType.Activate, CardId.BrandedInHighSpirits, BrandedInHighSpiritsActivate);
        AddExecutor(ExecutorType.Activate, CardId.RindbrummTheStrikingDragon, RindbrummTheStrikingDragonActivate);

        // remove
        AddExecutor(ExecutorType.Activate, CardId.GuardianChimera, GuardianChimeraActivate);
        AddExecutor(ExecutorType.Activate, CardId.BorreloadFuriousDragon, BorreloadFuriousDragonActivate);
        AddExecutor(ExecutorType.Activate, CardId.TriBrigadeMercourier, TriBrigadeMercourierActivate);
        AddExecutor(ExecutorType.Activate, CardId.DespianQuaeritis, DespianQuaeritisActivate);
        AddExecutor(ExecutorType.Activate, CardId.MirrorjadeTheIcebladeDragon, MirrorjadeTheIcebladeDragonActivate);

        // search
        AddExecutor(ExecutorType.Activate, CardId.TheBystialLubellion, TheBystialLubellionActivate);
        AddExecutor(ExecutorType.SpSummon, CardId.TheBystialLubellion, TheBystialLubellionSpSummon);
        AddExecutor(ExecutorType.Activate, CardId.FoolishBurial, FoolishBurialActivate);
        AddExecutor(ExecutorType.Activate, CardId.GoldSarcophagus, GoldSarcophagusActivate);
        AddExecutor(ExecutorType.Activate, CardId.AluberTheJesterOfDespia, AluberTheJesterOfDespiaActivate);

        AddExecutor(ExecutorType.Activate, CardId.AlbionTheSanctifireDragon, AlbionTheSanctifireDragonActivate);

        // blazing
        AddExecutor(ExecutorType.Activate, CardId.FusionDeployment, FusionDeploymentActivate);

        AddExecutor(ExecutorType.Activate, CardId.AlbionTheShroudedDragon, AlbionTheShroudedDragonActivate);
        AddExecutor(ExecutorType.Activate, CardId.BystialSaronir, BystialSaronirActivate);

        // summon for search
        AddExecutor(ExecutorType.Summon, CardId.AluberTheJesterOfDespia, AluberTheJesterOfDespiaSummon);
        AddExecutor(ExecutorType.Summon, CardId.GuidingQuemTheVirtuous, GuidingQuemTheVirtuousSummonForSearch);
        AddExecutor(ExecutorType.Activate, CardId.SpringansKitt, SpringansKittActivate);
        AddExecutor(ExecutorType.Summon, CardId.SpringansKitt, SpringansKittSummon);

        // fusion & lost
        AddExecutor(ExecutorType.Activate, CardId.BrandedLost, BrandedLostCardActivate);
        AddExecutor(ExecutorType.Activate, CardId.GranguignolTheDuskDragon, GranguignolTheDuskDragonActivate);
        AddExecutor(ExecutorType.Activate, CardId.AlbaLenatusTheAbyssDragon, AlbaLenatusTheAbyssDragonActivate);
        AddExecutor(ExecutorType.Activate, CardId.SprindTheIrondashDragon, SprindTheIrondashDragonActivate);
        AddExecutor(ExecutorType.Activate, CardId.TitanikladTheAshDragon, TitanikladTheAshDragonActivate);
        AddExecutor(ExecutorType.Activate, CardId.AlbionTheBrandedDragon, AlbionTheBrandedDragonActivate);
        AddExecutor(ExecutorType.Activate, CardId.LubellionTheSearingDragon, LubellionTheSearingDragonActivate);
        AddExecutor(ExecutorType.Summon, CardId.BlazingCartesiaTheVirtuous, BlazingCartesiaTheVirtuousSummon);
        AddExecutor(ExecutorType.Activate, CardId.FallenOfAlbaz, FallenOfAlbazActivate);
        AddExecutor(ExecutorType.Activate, CardId.BrandedFusion, BrandedFusionActivate);
        AddExecutor(ExecutorType.Activate, CardId.BlazingCartesiaTheVirtuous, BlazingCartesiaTheVirtuousActivate);
        AddExecutor(ExecutorType.Activate, CardId.BrandedInWhite, BrandedInWhiteActivate);
        AddExecutor(ExecutorType.Activate, CardId.BrandedInRed, BrandedInRedActivate);
        AddExecutor(ExecutorType.Activate, CardId.BrandedLost, BrandedLostActivate);

        // albaz summon
        AddExecutor(ExecutorType.Summon, CardId.FallenOfAlbaz, FallenOfAlbazSummon);
        AddExecutor(ExecutorType.Summon, CardId.GuidingQuemTheVirtuous, GuidingQuemTheVirtuousSummon);

        // delay
        AddExecutor(ExecutorType.Activate, CardId.DespianTragedy, DespianTragedyActivate);
        AddExecutor(ExecutorType.Activate, CardId.TriBrigadeMercourier, TriBrigadeMercourierActivateForSearch);
        AddExecutor(ExecutorType.Activate, CardId.NadirServant, NadirServantActivate);

        AddExecutor(ExecutorType.MonsterSet, SetForChimera);
        AddExecutor(ExecutorType.MonsterSet, CardId.DespianTragedy, DespianTragedySet);
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        AddExecutor(ExecutorType.SpellSet, SpellSetCheck);
        AddExecutor(ExecutorType.Activate, CardId.GuidingQuemTheVirtuous, GuidingQuemTheVirtuousActivate);
        AddExecutor(ExecutorType.Activate, CardId.DespianLuluwalilith, DespianLuluwalilithActivate);

        AddExecutor(ExecutorType.Activate, FloogateActivate);

    }
}
