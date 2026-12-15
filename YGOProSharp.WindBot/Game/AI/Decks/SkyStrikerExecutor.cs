namespace WindBot.Game.AI.Decks;

[Deck("SkyStriker", "AI_SkyStriker")]
public partial class SkyStrikerExecutor : DefaultExecutor
{
    public SkyStrikerExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, CardId.AshBlossom, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.GhostOgre, DefaultGhostOgreAndSnowRabbit);
        AddExecutor(ExecutorType.Activate, CardId.EffectVeiler, DefaultEffectVeiler);
        AddExecutor(ExecutorType.Activate, CardId.MaxxC, DefaultMaxxC);
        AddExecutor(ExecutorType.Activate, CardId.SolemnWarning, DefaultSolemnWarning);
        AddExecutor(ExecutorType.Activate, CardId.SolemnJudgment, DefaultSolemnJudgment);

        AddExecutor(ExecutorType.Activate, CardId.Raye, RayeEffect);
        AddExecutor(ExecutorType.Activate, CardId.TwinTwisters, TwinTwistersEffect);

        AddExecutor(ExecutorType.Activate, CardId.ReinforcementOfTheArmy, ReinforcementOfTheArmyEffect);
        AddExecutor(ExecutorType.Activate, CardId.FoolishBurialGoods, FoolishBurialGoodsEffect);
        AddExecutor(ExecutorType.Activate, CardId.UpstartGoblin);

        AddExecutor(ExecutorType.Activate, CardId.Multirole, MultiroleActivation);
        AddExecutor(ExecutorType.Activate, CardId.WidowAnchor, WidowAnchorEffectFirst);
        AddExecutor(ExecutorType.Activate, CardId.Afterburners, AfterburnersEffect);
        AddExecutor(ExecutorType.Activate, CardId.JammingWaves, JammingWavesEffect);
        AddExecutor(ExecutorType.SpellSet, CardId.AreaZero, AreaZeroSetForJammingWaves);

        AddExecutor(ExecutorType.Activate, CardId.WidowAnchor, WidowAnchorEffect);
        AddExecutor(ExecutorType.Activate, CardId.SharkCannon, SharkCannonEffect);
        AddExecutor(ExecutorType.Activate, CardId.Multirole, MultiroleIgnitionEffect);

        AddExecutor(ExecutorType.Activate, CardId.Engage, EngageEffect);
        AddExecutor(ExecutorType.Activate, CardId.HornetDrones, HornetDronesEffect);

        AddExecutor(ExecutorType.Activate, CardId.MetalfoesFusion, MetalfoesFusionEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, LinkuribohSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.Kagari, KagariSummon);
        AddExecutor(ExecutorType.Activate, CardId.Kagari, KagariEffect);

        AddExecutor(ExecutorType.Summon, CardId.GlowUpBulb, TunerSummon);
        AddExecutor(ExecutorType.Summon, CardId.EffectVeiler, TunerSummon);
        AddExecutor(ExecutorType.Summon, CardId.GhostOgre, TunerSummon);
        AddExecutor(ExecutorType.Summon, CardId.AshBlossom, TunerSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.CrystronHalqifibrax, CrystronHalqifibraxSummon);
        AddExecutor(ExecutorType.Activate, CardId.CrystronHalqifibrax, CrystronHalqifibraxEffect);
        AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, LinkuribohEffect);
        AddExecutor(ExecutorType.Activate, CardId.GlowUpBulb, GlowUpBulbEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.BorrelswordDragon, BorrelswordDragonSummon);
        AddExecutor(ExecutorType.Activate, CardId.BorrelswordDragon, BorrelswordDragonEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.KnightmarePhoenix, KnightmarePhoenixSummon);
        AddExecutor(ExecutorType.Activate, CardId.KnightmarePhoenix, KnightmarePhoenixEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.KnightmareCerberus, KnightmareCerberusSummon);
        AddExecutor(ExecutorType.Activate, CardId.KnightmareCerberus, KnightmareCerberusEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.KnightmareUnicorn, KnightmareUnicornSummon);
        AddExecutor(ExecutorType.Activate, CardId.KnightmareUnicorn, KnightmareUnicornEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.TopologicBomberDragon, TopologicBomberDragonSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.KnightmarePhoenix, KnightmarePhoenixUnlockSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.KnightmareCerberus, KnightmareCerberusUnlockSummon);

        AddExecutor(ExecutorType.SpSummon, CardId.Hayate, HayateSummon);
        AddExecutor(ExecutorType.Activate, CardId.Hayate, HayateEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.Shizuku, ShizukuSummon);
        AddExecutor(ExecutorType.Activate, CardId.AreaZero, AreaZeroEffect);
        AddExecutor(ExecutorType.Summon, CardId.Raye, RayeSummon);

        AddExecutor(ExecutorType.Activate, CardId.HerculesBase, HerculesBaseEffect);

        // When Widow Anchor is absent from the GY, Shizuku can search it first,
        // use it on Shizuku, and let Multirole set it immediately afterwards.
        AddExecutor(ExecutorType.Activate, CardId.Shizuku, ShizukuFirstEndPhaseEffect);
        AddExecutor(ExecutorType.Activate, CardId.WidowAnchor, WidowAnchorEndPhaseEffect);
        AddExecutor(ExecutorType.Activate, CardId.Multirole, MultiroleEndPhaseEffect);
        AddExecutor(ExecutorType.Activate, CardId.Shizuku, ShizukuEffect);

        AddExecutor(ExecutorType.SpellSet, CardId.HornetDrones, SetHornetDrones);
        AddExecutor(ExecutorType.SpellSet, CardId.SolemnWarning, Util.IsTurn1OrMain2);
        AddExecutor(ExecutorType.SpellSet, CardId.SolemnJudgment, Util.IsTurn1OrMain2);
        AddExecutor(ExecutorType.SpellSet, CardId.WidowAnchor, Util.IsTurn1OrMain2);
        AddExecutor(ExecutorType.SpellSet, CardId.SharkCannon, Util.IsTurn1OrMain2);
        AddExecutor(ExecutorType.SpellSet, CardId.TwinTwisters, Util.IsTurn1OrMain2);
        AddExecutor(ExecutorType.SpellSet, CardId.MetalfoesFusion, Util.IsTurn1OrMain2);
        AddExecutor(ExecutorType.SpellSet, CardId.HerculesBase, SetWhenHandIsFull);

        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
    }
}
