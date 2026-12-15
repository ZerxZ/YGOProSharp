namespace WindBot.Game.AI.Decks;

[Deck("Kashtira", "AI_Kashtira")]
internal partial class KashtiraExecutor : DefaultExecutor
{
    public KashtiraExecutor(GameAI ai, Duel duel)
      : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, CardId.ThunderDragonColossus);
        AddExecutor(ExecutorType.SpSummon, CardId.ThunderDragonColossus);
        AddExecutor(ExecutorType.Activate, CardId.Nibiru, NibiruEffect);
        AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, Impermanence_activate);
        AddExecutor(ExecutorType.Activate, CardId.DimensionShifter, DimensionShifterEffect);
        AddExecutor(ExecutorType.Activate, CardId.G, DefaultMaxxC);
        AddExecutor(ExecutorType.Activate, CardId.AshBlossom, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.CalledbytheGrave, CalledbytheGraveEffect);
        AddExecutor(ExecutorType.Activate, CardId.BorreloadSavageDragon, BorreloadSavageDragonEffect);
        AddExecutor(ExecutorType.Activate, CardId.CrossoutDesignator, CrossoutDesignatorEffect);
        AddExecutor(ExecutorType.Activate, CardId.Terraforming, TerraformingEffect);
        AddExecutor(ExecutorType.Activate, CardId.PotofProsperity, PotofProsperityEffect);
        AddExecutor(ExecutorType.Activate, CardId.KashtiraUnicorn, KashtiraUnicornEffect);
        AddExecutor(ExecutorType.Activate, CardId.KashtiraFenrir, KashtiraFenrirEffect);
        AddExecutor(ExecutorType.Activate, CardId.PrimePlanetParaisos, PrimePlanetParaisosEffect);
        AddExecutor(ExecutorType.Activate, CardId.KashtiraBirth, KashtiraBirthEffect);
        AddExecutor(ExecutorType.Activate, CardId.DiablosistheMindHacker, DiablosistheMindHackerEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.KashtiraFenrir, KashtiraFenrirSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.KashtiraUnicorn, () => { summon_KashtiraUnicorn = true; return true; });
        AddExecutor(ExecutorType.SpSummon, CardId.KashtiraFenrir, () => { summon_KashtiraFenrir = true; return true; });
        AddExecutor(ExecutorType.Summon, CardId.KashtiraUnicorn, DefaultSummon);
        AddExecutor(ExecutorType.Summon, CardId.KashtiraFenrir, DefaultSummon);
        AddExecutor(ExecutorType.Activate, CardId.KashtiraPapiyas, KashtiraPapiyasEffect);
        AddExecutor(ExecutorType.Activate, CardId.KashtiraTearlaments, KashtiraTearlamentsEffect);
        AddExecutor(ExecutorType.Activate, CardId.KashtiraScareclaw, KashtiraScareclawEffect);
        AddExecutor(ExecutorType.Activate, CardId.KashtiraBirth, KashtiraBirthEffect_2);
        AddExecutor(ExecutorType.Activate, CardId.GalaxyTomahawk);
        AddExecutor(ExecutorType.SpSummon, CardId.GalaxyTomahawk, GalaxyTomahawkSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.KashtiraShangriIra, KashtiraShangriIraSummon);
        AddExecutor(ExecutorType.Activate, CardId.KashtiraShangriIra, KashtiraShangriIraEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.KashtiraAriseHeart, KashtiraAriseHeartSummon_2);
        AddExecutor(ExecutorType.SpSummon, CardId.DiablosistheMindHacker, DiablosistheMindHackerSummon_2);
        AddExecutor(ExecutorType.Activate, CardId.KashtiraAriseHeart, KashtiraAriseHeartEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.KashtiraAriseHeart, KashtiraAriseHeartSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.DiablosistheMindHacker, DiablosistheMindHackerSummon);
        //link mode
        AddExecutor(ExecutorType.SpSummon, CardId.QliphortGenius, QliphortGeniusSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.IP, IPSummon);
        AddExecutor(ExecutorType.Activate, CardId.IP, IPEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.MechaPhantomBeastAuroradon, MechaPhantomBeastAuroradonSummon);
        AddExecutor(ExecutorType.Activate, CardId.MechaPhantomBeastAuroradon, MechaPhantomBeastAuroradonEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.CupidPitch, CupidPitchSummon);
        AddExecutor(ExecutorType.Activate, CardId.CupidPitch);
        AddExecutor(ExecutorType.SpSummon, CardId.BorreloadSavageDragon, BorreloadSavageDragonSummon);
        AddExecutor(ExecutorType.Activate, CardId.NemesesCorridor, NemesesCorridorEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.MekkKnightCrusadiaAvramax, MekkKnightCrusadiaAvramaxSummon);
        AddExecutor(ExecutorType.Activate, CardId.MekkKnightCrusadiaAvramax, MekkKnightCrusadiaAvramaxEffect);
        //link mode
        AddExecutor(ExecutorType.Activate, CardId.KashtiraRiseheart, KashtiraRiseheartEffect_2);
        AddExecutor(ExecutorType.Activate, CardId.KashtiraRiseheart, KashtiraRiseheartEffect);
        AddExecutor(ExecutorType.Activate, CardId.KashtiraBigBang, KashtiraBigBangEffect);
        AddExecutor(ExecutorType.Activate, CardId.KashtiraPapiyas, KashtiraPapiyasEffect_2);
        AddExecutor(ExecutorType.Activate, CardId.KashtiraBirth, KashtiraBirthEffect_3);
        AddExecutor(ExecutorType.Summon, CardId.KashtiraRiseheart, KashtiraRiseheartSummon);
        AddExecutor(ExecutorType.Summon, CardId.KashtiraTearlaments, DefaultSummon);
        AddExecutor(ExecutorType.SpellSet, SpellSet);
        AddExecutor(ExecutorType.Repos, DefaultRepos);
    }
}
