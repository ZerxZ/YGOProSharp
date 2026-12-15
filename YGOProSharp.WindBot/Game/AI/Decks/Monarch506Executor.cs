namespace WindBot.Game.AI.Decks;

[Deck("Monarch506", "AI_Monarch506")]
internal partial class Monarch506Executor : DefaultExecutor
{
    public Monarch506Executor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        UseNerfedCardEffects = !WindBotRuntime.UsePreErrataEffects;

        // 光暗龙的无效效果是强制效果，必须先于所有可选响应处理。
        AddExecutor(ExecutorType.Activate, CardId.LightAndDarknessDragon);
        AddExecutor(ExecutorType.Activate, CardId.GorzTheEmissaryOfDarkness);
        AddExecutor(ExecutorType.Activate, CardId.DDCrow, DDCrowActivate);

        AddExecutor(ExecutorType.Activate, CardId.TrapDustshoot, TrapDustshootActivate);
        AddExecutor(ExecutorType.Activate, CardId.CrushCardVirus, CrushCardVirusActivate);
        AddExecutor(ExecutorType.Activate, CardId.PhoenixWingWindBlast, PhoenixWingWindBlastActivate);
        AddExecutor(ExecutorType.Activate, CardId.MirrorForce, MirrorForceActivate);
        AddExecutor(ExecutorType.Activate, CardId.TorrentialTribute, TorrentialTributeActivate);
        AddExecutor(ExecutorType.Activate, CardId.CallOfTheHaunted, CallOfTheHauntedActivate);
        AddExecutor(ExecutorType.Activate, CardId.MysticalSpaceTyphoon, MysticalSpaceTyphoonActivate);
        AddExecutor(ExecutorType.Activate, CardId.BookOfMoon, BookOfMoonActivate);

        // 先完成过牌、检索和墓地准备，再把场面交给光暗龙封锁。
        AddExecutor(ExecutorType.Activate, CardId.HeavyStorm, HeavyStormActivate);
        AddExecutor(ExecutorType.Activate, CardId.DestinyDraw, DestinyDrawActivate);
        AddExecutor(ExecutorType.Activate, CardId.ReinforcementOfTheArmy, ReinforcementOfTheArmyActivate);
        AddExecutor(ExecutorType.Activate, CardId.FoolishBurial, FoolishBurialActivate);
        AddExecutor(ExecutorType.Activate, CardId.SoulExchange, SoulExchangeActivate);
        AddExecutor(ExecutorType.Activate, CardId.BrainControl, BrainControlActivate);
        AddExecutor(ExecutorType.Activate, CardId.PrematureBurial, PrematureBurialActivate);

        AddExecutor(ExecutorType.Activate, CardId.TreebornFrog, TreebornFrogActivate);
        AddExecutor(ExecutorType.Activate, CardId.DestinyHEROMalicious, DestinyHEROMaliciousActivate);
        AddExecutor(ExecutorType.Activate, CardId.DestinyHERODiskCommander, DestinyHERODiskCommanderActivate);

        // 先只反转侦察者赚取解放素材，避免通用上级召唤直接解放里侧怪兽。
        AddExecutor(ExecutorType.Repos, MonsterFlipSummon);

        AddExecutor(ExecutorType.Summon, CardId.LightAndDarknessDragon, LightAndDarknessDragonSummon);
        AddExecutor(ExecutorType.Summon, CardId.RaizaTheStormMonarch, RaizaTheStormMonarchSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.CyberDragon);

        AddExecutor(ExecutorType.Summon, CardId.ElementalHEROStratos, ElementalHEROStratosSummon);
        AddExecutor(ExecutorType.Summon, CardId.BreakerTheMagicalWarrior, BreakerTheMagicalWarriorSummon);
        AddExecutor(ExecutorType.Summon, CardId.NeoSpacianGrandMole, NeoSpacianGrandMoleSummon);
        AddExecutor(ExecutorType.Summon, CardId.DDWarriorLady, DDWarriorLadySummon);
        AddExecutor(ExecutorType.Summon, CardId.SpiritReaper, SpiritReaperSummon);

        AddExecutor(ExecutorType.Activate, CardId.ElementalHEROStratos, ElementalHEROStratosActivate);
        AddExecutor(ExecutorType.Activate, CardId.BreakerTheMagicalWarrior, BreakerTheMagicalWarriorActivate);
        AddExecutor(ExecutorType.Activate, CardId.DDWarriorLady, DDWarriorLadyActivate);
        AddExecutor(ExecutorType.Activate, CardId.NeoSpacianGrandMole, NeoSpacianGrandMoleActivate);
        AddExecutor(ExecutorType.Activate, CardId.SpiritReaper);

        AddExecutor(ExecutorType.SpellSet, SpellSetForHandLimit);
        AddExecutor(ExecutorType.MonsterSet, CardId.GravekeepersSpy);
        AddExecutor(ExecutorType.MonsterSet, CardId.Sangan);
        AddExecutor(ExecutorType.MonsterSet, CardId.DestinyHEROFearMonger);
        AddExecutor(ExecutorType.MonsterSet, CardId.SpiritReaper);
        AddExecutor(ExecutorType.MonsterSet, CardId.DDWarriorLady);
        AddExecutor(ExecutorType.MonsterSet, CardId.DestinyHERODiskCommander);
        AddExecutor(ExecutorType.MonsterSet, CardId.TreebornFrog);
        AddExecutor(ExecutorType.Repos, MonsterRepos);
        AddExecutor(ExecutorType.SpellSet, SpellSet);
    }
}
