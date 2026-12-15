namespace WindBot.Game.AI.Decks;

[Deck("Dragun", "AI_Dragun")]
internal partial class DragunExecutor : DefaultExecutor
{
    public DragunExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // counter
        AddExecutor(ExecutorType.Activate, CardId.AshBlossomJoyousSpring, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.CalledbyTheGrave, DefaultCalledByTheGrave);
        AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, DefaultInfiniteImpermanence);
        AddExecutor(ExecutorType.Activate, CardId.SolemnStrike, DefaultSolemnStrike);
        AddExecutor(ExecutorType.Activate, CardId.DragunofRedEyes, DragunofRedEyesCounter);

        AddExecutor(ExecutorType.Activate, CardId.MaxxC, DefaultMaxxC);
        AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster);

        AddExecutor(ExecutorType.Activate, CardId.DragunofRedEyes, DragunofRedEyesDestroy);
        AddExecutor(ExecutorType.Activate, CardId.ThousandEyesRestrict, ThousandEyesRestrictEffect);

        AddExecutor(ExecutorType.Activate, CardId.RedEyesInsight, RedEyesInsightEffect);

        AddExecutor(ExecutorType.Activate, CardId.RedEyesFusion, RedEyesFusionEffect);

        AddExecutor(ExecutorType.Repos, MonsterRepos);

        AddExecutor(ExecutorType.Summon, CardId.TourGuideFromTheUnderworld, TourGuideFromTheUnderworldSummon);
        AddExecutor(ExecutorType.Activate, CardId.TourGuideFromTheUnderworld, TourGuideFromTheUnderworldEffect);
        AddExecutor(ExecutorType.Summon, CardId.Sangan, SanganSummon);

        AddExecutor(ExecutorType.Summon, CardId.MechaPhantomBeastOLion);
        AddExecutor(ExecutorType.Activate, CardId.MechaPhantomBeastOLion, MechaPhantomBeastOLionEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.SalamangreatAlmiraj, SalamangreatAlmirajSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.ImdukTheWorldChaliceDragon, ImdukTheWorldChaliceDragonSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider, LinkSpiderSummon);

        AddExecutor(ExecutorType.SpSummon, CardId.CrusadiaArboria);

        AddExecutor(ExecutorType.Activate, CardId.InstantFusion, InstantFusionEffect);

        AddExecutor(ExecutorType.Summon, CardId.RedEyesWyvern);
        AddExecutor(ExecutorType.Summon, CardId.CrusadiaArboria, SummonForMaterial);
        AddExecutor(ExecutorType.Summon, CardId.AshBlossomJoyousSpring, SummonForMaterial);
        AddExecutor(ExecutorType.Summon, CardId.MaxxC, SummonForMaterial);

        AddExecutor(ExecutorType.Activate, CardId.FoolishBurial, FoolishBurialEffect);
        AddExecutor(ExecutorType.Activate, CardId.MonsterReborn, MonsterRebornEffect);

        AddExecutor(ExecutorType.Activate, CardId.MagiciansSouls, MagiciansSoulsEffect);
        AddExecutor(ExecutorType.Summon, CardId.MagiciansSouls, SummonForMaterial);

        AddExecutor(ExecutorType.SpSummon, CardId.CrystronHalqifibrax, CrystronNeedlefiberSummon);
        AddExecutor(ExecutorType.Activate, CardId.CrystronHalqifibrax, CrystronNeedlefiberEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.PredaplantVerteAnaconda, PredaplantVerteAnacondaSummon);

        AddExecutor(ExecutorType.Activate, CardId.MagicalizedFusion, MagicalizedFusionEffect);

        AddExecutor(ExecutorType.Activate, CardId.PredaplantVerteAnaconda, PredaplantVerteAnacondaEffect);

        AddExecutor(ExecutorType.SpellSet, CardId.InfiniteImpermanence, TrapSet);
        AddExecutor(ExecutorType.SpellSet, CardId.SolemnStrike, TrapSet);

        AddExecutor(ExecutorType.MonsterSet, CardId.Sangan);
    }
}
