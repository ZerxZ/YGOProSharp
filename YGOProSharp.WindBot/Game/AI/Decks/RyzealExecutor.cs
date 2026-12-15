namespace WindBot.Game.AI.Decks;

[Deck("Ryzeal", "AI_Ryzeal")]
public partial class RyzealExecutor : DefaultExecutor
{
    public RyzealExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // counter
        AddExecutor(ExecutorType.Activate, _CardId.CalledByTheGrave, CalledbytheGraveActivate);
        AddExecutor(ExecutorType.Activate, _CardId.CrossoutDesignator, CrossoutDesignatorActivate);
        AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence, InfiniteImpermanenceActivate);
        AddExecutor(ExecutorType.Activate, _CardId.EffectVeiler, EffectVeilerActivate);
        AddExecutor(ExecutorType.Activate, _CardId.GhostOgreAndSnowRabbit, GhostOgreAndSnowRabbitActivate);
        AddExecutor(ExecutorType.Activate, _CardId.AshBlossom, AshBlossomActivate);

        AddExecutor(ExecutorType.Activate, CardId.RyzealCross, RyzealCrossActivateCard);
        AddExecutor(ExecutorType.Activate, _CardId.EvilswarmExcitonKnight, EvilswarmExcitonKnightActivate);
        AddExecutor(ExecutorType.Activate, CardId.RyzealDeadnader, RyzealDeadnaderActivate);
        AddExecutor(ExecutorType.Activate, CardId.RyzealDuodrive, RyzealDuodriveActivate);
        AddExecutor(ExecutorType.Activate, CardId.TwinsOfTheEclipse, TwinsOfTheEclipseActivate);
        AddExecutor(ExecutorType.Activate, CardId.AbyssDweller, AbyssDwellerActivate);
        AddExecutor(ExecutorType.Activate, CardId.TornadoDragon, TornadoDragonActivate);

        // hand effect
        AddExecutor(ExecutorType.Activate, _CardId.LockBird, LockBirdActivate);
        AddExecutor(ExecutorType.Activate, _CardId.MulcharmyPurulia, MulcharmyPuruliaActivate);
        AddExecutor(ExecutorType.Activate, _CardId.MulcharmyNyalus, MulcharmyNyalusActivate);
        AddExecutor(ExecutorType.Activate, _CardId.MulcharmyFuwalos, MulcharmyFuwalosActivate);
        AddExecutor(ExecutorType.Activate, _CardId.MaxxC, MaxxCActivate);

        // pre-action activate
        AddExecutor(ExecutorType.Activate, CardId.Bonfire, BonfireActivate);
        AddExecutor(ExecutorType.Activate, CardId.DonnerDaggerFurHire, DonnerDaggerFurHireActivate);
        AddExecutor(ExecutorType.Activate, CardId.Number60DugaresTheTimeless, Number60DugaresTheTimelessActivate);
        AddExecutor(ExecutorType.Activate, CardId.TripleTacticsTalent, TripleTacticsTalentActivate);
        AddExecutor(ExecutorType.Activate, CardId.Bonfire, BonfireActivateToSearchNecessary);
        AddExecutor(ExecutorType.Activate, CardId.SeventhTachyon, SeventhTachyonActivate);

        AddExecutor(ExecutorType.Repos, ChangePositionFirst);

        // xyz summon
        AddExecutor(ExecutorType.SpSummon, _CardId.EvilswarmExcitonKnight, EvilswarmExcitonKnightSpSummon);
        AddExecutor(ExecutorType.SpSummon, LessSpSummonExtra);
        AddExecutor(ExecutorType.SpSummon, CardId.RyzealDuodrive, FirstRyzealDuodriveSpSummon);
        AddExecutor(ExecutorType.SpSummon, SecondXyzSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.TwinsOfTheEclipse, TwinsOfTheEclipseSpSummon);
        AddExecutor(ExecutorType.SpSummon, FinalXyzSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.DonnerDaggerFurHire, DonnerDaggerFurHireSpSummon);

        AddExecutor(ExecutorType.Activate, _CardId.PotOfDesires, PotOfDesireActivateForContinue);

        AddExecutor(ExecutorType.Activate, CardId.RyzealPlugIn, RyzealPlugInActivateFirst);
        AddExecutor(ExecutorType.Activate, CardId.NodeRyzeal, NodeRyzealActivateFirst);
        AddExecutor(ExecutorType.Activate, CardId.RyzealCross, RyzealCrossActivateRecycleFirst);

        // summon/spsummon
        AddExecutor(ExecutorType.SpSummon, CardId.IceRyzeal, IceRyzealSpSummonFirst);
        AddExecutor(ExecutorType.SpSummon, CardId.NodeRyzeal, NodeRyzealSpSummonFirst);

        AddExecutor(ExecutorType.Summon, CardId.ExRyzeal, ExRyzealSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.ExRyzeal, ExRyzealSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.ThodeRyzeal, ThodeRyzealSpSummon);
        AddExecutor(ExecutorType.Summon, CardId.IceRyzeal, IceRyzealSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.ExRyzeal, ExRyzealSpSummonLater);
        AddExecutor(ExecutorType.Summon, CardId.ThodeRyzeal, ThodeRyzealSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.NodeRyzeal, NodeRyzealSpSummon);
        AddExecutor(ExecutorType.Summon, Level4Summon);

        AddExecutor(ExecutorType.Activate, CardId.NodeRyzeal, NodeRyzealActivate);
        AddExecutor(ExecutorType.Activate, CardId.RyzealPlugIn, RyzealPlugInActivate);
        AddExecutor(ExecutorType.SpSummon, CardId.IceRyzeal, IceRyzealSpSummon);

        // activate
        AddExecutor(ExecutorType.Activate, CardId.MereologicAggregator, MereologicAggregatorActivateFirst);
        AddExecutor(ExecutorType.Activate, CardId.IceRyzeal, IceRyzealActivate);
        AddExecutor(ExecutorType.Activate, CardId.ThodeRyzeal, ThodeRyzealActivate);
        AddExecutor(ExecutorType.Activate, CardId.ExRyzeal, ExRyzealActivate);
        AddExecutor(ExecutorType.Activate, CardId.MereologicAggregator, MereologicAggregatorActivateLater);

        // after summon
        AddExecutor(ExecutorType.Activate, CardId.RyzealCross, RyzealCrossActivateRecycleLater);
        AddExecutor(ExecutorType.Activate, _CardId.PotOfDesires, PotOfDesiresActivate);

        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        AddExecutor(ExecutorType.SpellSet, SpellSetCheck);

    }
}
