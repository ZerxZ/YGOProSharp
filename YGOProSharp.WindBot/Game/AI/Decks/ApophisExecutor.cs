namespace WindBot.Game.AI.Decks;

[Deck("Apophis", "AI_Apophis")]
public partial class ApophisExecutor : DefaultExecutor
{
    public ApophisExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // counter
        AddExecutor(ExecutorType.Activate, CardId.SolemnReport, SolemnReportBanishActivate);
        AddExecutor(ExecutorType.Activate, CardId.ApophisTheSwampDeity, ApophisTheSwampDeityActivate);
        AddExecutor(ExecutorType.Activate, CardId.SongsOfTheDominators, SongsOfTheDominatorsActivateFirst);
        AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence, InfiniteImpermanenceActivate);
        AddExecutor(ExecutorType.Activate, CardId.SongsOfTheDominators, DominusNegateTrapActivate);
        AddExecutor(ExecutorType.Activate, CardId.DominusPurge, DominusNegateTrapActivate);
        AddExecutor(ExecutorType.Activate, CardId.DominusImpulse, DominusNegateTrapActivate);
        AddExecutor(ExecutorType.Activate, CardId.BaronneDeFleur, BaronneDeFleurNegateEffect);
        AddExecutor(ExecutorType.Activate, CardId.PrimiteDrillbeam, PrimiteDrillbeamActivate);
        AddExecutor(ExecutorType.Activate, CardId.VerdictOfAnubis, SpellNegateActivate);
        AddExecutor(ExecutorType.Activate, CardId.SolemnReport, SpellNegateActivate);
        AddExecutor(ExecutorType.Activate, CardId.SPLittleKnight, SPLittleKnightActivate);
        AddExecutor(ExecutorType.Activate, CardId.DominusSpark, DominusSparkActivate);

        // first in main phase
        AddExecutor(ExecutorType.Activate, _CardId.PotOfExtravagance, PotOfExtravaganceActivate);
        AddExecutor(ExecutorType.Repos, MonstetReposForImportantMonsters);

        // startup effect
        AddExecutor(ExecutorType.Activate, CardId.BaronneDeFleur, BaronneDeFleurActivate);
        AddExecutor(ExecutorType.Activate, CardId.SuperdreadnoughtRailCannonJuggernautLiebe, SuperdreadnoughtRailCannonJuggernautLiebeActivate);
        AddExecutor(ExecutorType.Activate, CardId.SuperdreadnoughtRailCannonFlyingLauncher, SuperdreadnoughtRailCannonFlyingLauncherActivate);
        AddExecutor(ExecutorType.Activate, CardId.EvilswarmExcitonKnight, DefaultEvilswarmExcitonKnightEffect);
        AddExecutor(ExecutorType.SpellSet, SpellSetFirst);
        AddExecutor(ExecutorType.Activate, CardId.SilhouhatteRabbit, SilhouhatteRabbitActivate);
        AddExecutor(ExecutorType.Activate, CardId.DivineSerpentApophis, DivineSerpentApophisActivate);
        AddExecutor(ExecutorType.Activate, CardId.SwordsoulSupremeSovereignChengying, SwordsoulSupremeSovereignChengyingActivate);
        AddExecutor(ExecutorType.Activate, CardId.TheManWithTheMark, TheManWithTheMarkActivate);

        // spsummon
        AddExecutor(ExecutorType.SpSummon, CardId.EvilswarmExcitonKnight, EvilswarmExcitonKnightSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.AnubisTheLastJudge, AnubisTheLastJudgeSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.SuperdreadnoughtRailCannonJuggernautLiebe, SuperdreadnoughtRailCannonJuggernautLiebeSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.SuperdreadnoughtRailCannonFlyingLauncher, SuperdreadnoughtRailCannonFlyingLauncherSpSummon);
        AddExecutor(ExecutorType.SpSummon, Level10SynchroSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.DivineSerpentApophis, DivineSerpentApophisSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider, LinkSpiderSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.SPLittleKnight, SPLittleKnightSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.SilhouhatteRabbit, SilhouhatteRabbitSummon);
        AddExecutor(ExecutorType.Activate, CardId.ApophisTheSerpent, ApophisTheSerpentActivate);

        // search
        AddExecutor(ExecutorType.Activate, CardId.Terraforming, TerraformingActivate);
        AddExecutor(ExecutorType.Activate, CardId.TreasuresOfTheKings, TreasuresOfTheKingsActivate);
        AddExecutor(ExecutorType.Activate, CardId.PrimiteLordlyLode, PrimiteLordlyLodeActivate);
        AddExecutor(ExecutorType.Summon, Level4MonsterSummon);
        AddExecutor(ExecutorType.Activate, CardId.AnubisTheLastJudge, AnubisTheLastJudgeActivate);
        AddExecutor(ExecutorType.Activate, CardId.PrimiteDragonEtherBeryl, PrimiteDragonEtherBerylActivate);
        AddExecutor(ExecutorType.Activate, CardId.PrimiteLordlyLode, PrimiteLordlyLodeSpSummon);
        AddExecutor(ExecutorType.Activate, CardId.ApophisTheSwampDeity, ApophisTheSwampDeityActivateForAttack);

        // next turn prepare
        AddExecutor(ExecutorType.Repos, MonsterRepos);
        AddExecutor(ExecutorType.SpellSet, SpellSet);
    }
}
