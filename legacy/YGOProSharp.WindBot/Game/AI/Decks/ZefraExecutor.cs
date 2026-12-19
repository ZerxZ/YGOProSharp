namespace WindBot.Game.AI.Decks;

[Deck("Zefra", "AI_Zefra")]
internal partial class ZefraExecutor : DefaultExecutor
{
    public ZefraExecutor(GameAI ai, Duel duel) : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, CardId.CalledbytheGrave, CalledbytheGraveEffect);
        AddExecutor(ExecutorType.Activate, CardId.BorreloadSavageDragon, BorreloadSavageDragonEffect_2);
        AddExecutor(ExecutorType.Activate, CardId.F_A_DawnDragster, ResetFlag);
        AddExecutor(ExecutorType.Activate, CardId.NinePillarsofYangZing, NinePillarsofYangZingEffect);
        AddExecutor(ExecutorType.Activate, CardId.ZefraDivineStrike, ZefraDivineStrikeEffect);
        AddExecutor(ExecutorType.Activate, CardId.HeraldoftheArcLight, HeraldoftheArcLightEffect);
        AddExecutor(ExecutorType.Activate, CardId.TruKingofAllCalamities, TruKingofAllCalamitiesEffect);
        AddExecutor(ExecutorType.Activate, CardId.PSY_FramegearGamma, ResetFlag);
        AddExecutor(ExecutorType.Activate, CardId.MaxxC, DefaultMaxxC);
        AddExecutor(ExecutorType.Activate, CardId.SupremeKingDragonDarkwurm, SupremeKingDragonDarkwurmEffect);
        AddExecutor(ExecutorType.Activate, CardId.ServantofEndymion, ServantofEndymionEffect);
        AddExecutor(ExecutorType.Activate, CardId.Terraforming, TerraformingEffect);
        AddExecutor(ExecutorType.Activate, CardId.SpellPowerMastery, ResetFlag);
        AddExecutor(ExecutorType.Activate, CardId.DragonShrine, DragonShrineEffect);
        AddExecutor(ExecutorType.Activate, CardId.FoolishBurial, FoolishBurialEffect);
        AddExecutor(ExecutorType.Activate, CardId.DarkContractwiththGate, DarkContractwiththGateEffect);
        AddExecutor(ExecutorType.Activate, CardId.Terraforming, ResetFlag);
        AddExecutor(ExecutorType.Activate, CardId.OracleofZefra, OracleofZefraEffect);
        AddExecutor(ExecutorType.Activate, CardId.ZefraProvidence, ZefraProvidenceEffect);
        AddExecutor(ExecutorType.Activate, CardId.AstrographSorcerer, AstrographSorcererEffect);
        AddExecutor(ExecutorType.Activate, CardId.HeavymetalfoesElectrumite, HeavymetalfoesElectrumiteEffect);
        AddExecutor(ExecutorType.Summon, CardId.SupremeKingDragonDarkwurm, SupremeKingDragonDarkwurmSummon);
        AddExecutor(ExecutorType.Activate, CardId.SupremeKingGateZero, SupremeKingGateZeroEffect);
        AddExecutor(ExecutorType.Activate, CardId.Zefraxi_TreasureoftheYangZing, Zefraxi_TreasureoftheYangZingEffect);
        AddExecutor(ExecutorType.Activate, CardId.SatellarknightZefrathuban, SatellarknightZefrathubanEffect);
        AddExecutor(ExecutorType.Activate, CardId.RitualBeastTamerZeframpilica, RitualBeastTamerZeframpilicaEffect);
        AddExecutor(ExecutorType.Activate, CardId.SecretoftheYangZing, SecretoftheYangZingEffect);
        AddExecutor(ExecutorType.Activate, CardId.FlameBeastoftheNekroz, FlameBeastoftheNekrozEffect);
        AddExecutor(ExecutorType.Activate, CardId.ShaddollZefracore, ShaddollZefracoreEffect);
        AddExecutor(ExecutorType.Activate, CardId.StellarknightZefraxciton, StellarknightZefraxcitonEffect);
        AddExecutor(ExecutorType.Activate, CardId.SupremeKingDragonDarkwurm, SupremeKingGateZeroEffect);
        AddExecutor(ExecutorType.Activate, CardId.AstrographSorcerer, SupremeKingGateZeroEffect);
        AddExecutor(ExecutorType.Activate, CardId.Zefraath, ZefraathEffect);
        AddExecutor(ExecutorType.Activate, CardId.DDSavantKepler, DDSavantKeplerEffect);
        AddExecutor(ExecutorType.Summon, CardId.DDSavantKepler, DDSavantKeplerSummon);
        AddExecutor(ExecutorType.Activate, CardId.ServantofEndymion, ServantofEndymionEffect_3);
        AddExecutor(ExecutorType.Activate, CardId.MythicalBeastJackalKing, MythicalBeastJackalKingEffect);
        AddExecutor(ExecutorType.SpSummon, Psummon);
        AddExecutor(ExecutorType.Activate, CardId.OneforOne, OneforOneEffect);
        AddExecutor(ExecutorType.Activate, CardId.ServantofEndymion, ServantofEndymionEffect_2);
        AddExecutor(ExecutorType.Activate, CardId.CrystronHalqifibrax, CrystronHalqifibraxEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.Raidraptor_ArsenalFalcon, Raidraptor_ArsenalFalconSummon);
        AddExecutor(ExecutorType.Activate, CardId.Raidraptor_ArsenalFalcon, Raidraptor_ArsenalFalconEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.HeavymetalfoesElectrumite, HeavymetalfoesElectrumiteSummon);
        //xyz mode
        AddExecutor(ExecutorType.SpSummon, CardId.Odd_EyesMeteorburstDragon, Odd_EyesMeteorburstDragonSummon);
        AddExecutor(ExecutorType.Activate, CardId.Odd_EyesMeteorburstDragon, Odd_EyesMeteorburstDragonEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.Raidraptor_WiseStrix, Raidraptor_WiseStrixSummon);
        AddExecutor(ExecutorType.Activate, CardId.Raidraptor_WiseStrix, Raidraptor_WiseStrixEffect);
        AddExecutor(ExecutorType.Activate, CardId.Blackwing_ZephyrostheElite, Blackwing_ZephyrostheEliteEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.Raidraptor_ForceStrix, Raidraptor_ForceStrixSummon);
        AddExecutor(ExecutorType.Activate, CardId.Raidraptor_ForceStrix, Raidraptor_ForceStrixEffect);
        AddExecutor(ExecutorType.Activate, CardId.Rank_Up_MagicSoulShaveForce, ResetFlag);
        AddExecutor(ExecutorType.Activate, CardId.Raider_Wing, Raider_WingEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.Raidraptor_SingingLanius);
        //xyz mode
        AddExecutor(ExecutorType.SpSummon, CardId.SaryujaSkullDread, SaryujaSkullDreadSummon);
        AddExecutor(ExecutorType.Activate, CardId.SaryujaSkullDread, SaryujaSkullDreadEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.Denglong_FirstoftheYangZing, Denglong_FirstoftheYangZingSummon_2);
        AddExecutor(ExecutorType.SpSummon, CardId.BorreloadSavageDragon, BorreloadSavageDragonSummon_2);
        AddExecutor(ExecutorType.SpSummon, CardId.CrystronHalqifibrax, CrystronHalqifibraxSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, LinkuribohSummon);
        AddExecutor(ExecutorType.Activate, CardId.DDLamia, DDLamiaEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.MechaPhantomBeastAuroradon, MechaPhantomBeastAuroradonSummon);
        AddExecutor(ExecutorType.Activate, CardId.MechaPhantomBeastAuroradon, MechaPhantomBeastAuroradonEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.Denglong_FirstoftheYangZing, Denglong_FirstoftheYangZingSummon);
        AddExecutor(ExecutorType.Activate, CardId.Denglong_FirstoftheYangZing, Denglong_FirstoftheYangZingEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.BorreloadSavageDragon, BorreloadSavageDragonSummon);
        AddExecutor(ExecutorType.Activate, CardId.BorreloadSavageDragon, BorreloadSavageDragonEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.HeraldoftheArcLight);
        AddExecutor(ExecutorType.SpSummon, CardId.F_A_DawnDragster, F_A_DawnDragsterSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.PSY_FramelordOmega, BorreloadSavageDragonSummon);
        AddExecutor(ExecutorType.Activate, CardId.PSY_FramelordOmega, PSY_FramelordOmegaEffect);
        AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, LinkuribohEffect);
        AddExecutor(ExecutorType.Activate, CardId.MechaPhantomBeastO_Lion);
        AddExecutor(ExecutorType.Activate, CardId.JetSynchron, JetSynchronEffect);
        AddExecutor(ExecutorType.Activate, CardId.Blackwing_ZephyrostheElite, Blackwing_ZephyrostheEliteEffect_2);
        AddExecutor(ExecutorType.Summon, CardId.JetSynchron, DDLamiaSummon);
        AddExecutor(ExecutorType.Summon, CardId.DDLamia, DDLamiaSummon);
        AddExecutor(ExecutorType.Summon, CardId.Deskbot001, DDLamiaSummon);
        AddExecutor(ExecutorType.Summon, CardId.LightoftheYangZing, DDLamiaSummon);
        List<int> p_summon_ids = new List<int>() {CardId.Zefraxi_TreasureoftheYangZing,CardId.SatellarknightZefrathuban,CardId.ServantofEndymion,CardId.RitualBeastTamerZeframpilica,
        CardId.DDSavantKepler,CardId.StellarknightZefraxciton,CardId.ShaddollZefracore,CardId.SupremeKingDragonDarkwurm};
        for (int i = 0; i < p_summon_ids.Count; ++i) AddExecutor(ExecutorType.Summon, p_summon_ids[i], DefaultSummon);
        AddExecutor(ExecutorType.Summon, DefaultSummon);
        AddExecutor(ExecutorType.Activate, CardId.Deskbot001, ResetFlag);
        AddExecutor(ExecutorType.Activate, CardId.TheMightyMasterofMagic, TheMightyMasterofMagicEffect);
        AddExecutor(ExecutorType.Activate, CardId.DestrudotheLostDragon_Frisson, DestrudotheLostDragon_FrissonEffect);
        AddExecutor(ExecutorType.Summon, CardId.Blackwing_ZephyrostheElite, DefaultSummon_2);
        AddExecutor(ExecutorType.Summon, DefaultSummon_2);
        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh);
        AddExecutor(ExecutorType.SpellSet, SpellSet);
        AddExecutor(ExecutorType.SpellSet, SpellSet_2);
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        AddExecutor(ExecutorType.Activate, DefaultPActivate);
        AddExecutor(ExecutorType.GoToEndPhase, GoToEndPhase);
    }
}
