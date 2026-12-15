namespace WindBot.Game.AI.Decks;

[Deck("Chaos408", "AI_Chaos408")]
internal partial class Chaos408Executor : DefaultExecutor
{
    public Chaos408Executor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // 先清后场和干扰手牌；这两项不会改变电子龙的特召条件。
        AddExecutor(ExecutorType.Activate, CardId.HeavyStorm, HeavyStormActivate);
        AddExecutor(ExecutorType.Activate, CardId.Confiscation, ConfiscationActivate);

        // 先开天使的施舍过牌。
        AddExecutor(ExecutorType.Activate, CardId.GracefulCharity);

        // 电子龙必须先于除去、夺取和复活执行，否则这些动作可能让双方都有怪兽。
        AddExecutor(ExecutorType.SpSummon, CardId.CyberDragon);
        AddExecutor(ExecutorType.SpSummon, CardId.ChaosSorcerer, ChaosSorcererSummon);
        AddExecutor(ExecutorType.Activate, CardId.ChaosSorcerer, ChaosSorcererActivate);

        AddExecutor(ExecutorType.Activate, CardId.NoblemanOfCrossout, NoblemanActivate);
        AddExecutor(ExecutorType.Activate, CardId.SnatchSteal, SnatchStealActivate);
        AddExecutor(ExecutorType.Activate, CardId.PrematureBurial, PrematureBurialActivate);
        AddExecutor(ExecutorType.Activate, CardId.SmashingGround, DefaultSmashingGround);
        AddExecutor(ExecutorType.Activate, CardId.MysticalSpaceTyphoon, MysticalSpaceTyphoonActivate);
        AddExecutor(ExecutorType.Activate, CardId.BookOfMoon, BookOfMoonActivate);
        AddExecutor(ExecutorType.Activate, CardId.EnemyController, EnemyControllerActivate);
        AddExecutor(ExecutorType.Activate, CardId.CreatureSwap, CreatureSwapActivate);

        AddExecutor(ExecutorType.Activate, CardId.BottomlessTrapHole, DefaultBottomlessTrapHole);
        AddExecutor(ExecutorType.Activate, CardId.MirrorForce, MirrorForceActivate);
        AddExecutor(ExecutorType.Activate, CardId.TorrentialTribute, DefaultTorrentialTribute);
        AddExecutor(ExecutorType.Activate, CardId.CallOfTheHaunted, CallOfTheHauntedActivate);

        AddExecutor(ExecutorType.Activate, CardId.BreakerTheMagicalWarrior, BreakerActivate);
        AddExecutor(ExecutorType.Activate, CardId.ExiledForce, ExiledForceActivate);
        AddExecutor(ExecutorType.Activate, CardId.MysticTomato, MysticTomatoActivate);
        AddExecutor(ExecutorType.Activate, CardId.DDWarriorLady, DDWarriorLadyActivate);

        // 先只处理反转召唤，避免直接把尚未发动反转效果的怪兽解放掉。
        AddExecutor(ExecutorType.Repos, MonsterFlipSummon);

        // 针对性通常召唤必须先于通用打手。
        AddExecutor(ExecutorType.Summon, CardId.ZaborgTheThunderMonarch, ZaborgSummon);
        AddExecutor(ExecutorType.Summon, CardId.ExiledForce, ExiledForceSummon);
        AddExecutor(ExecutorType.Summon, CardId.Tsukuyomi, TsukuyomiSummon);
        AddExecutor(ExecutorType.Summon, CardId.SpiritReaper, SpiritReaperSummon);
        AddExecutor(ExecutorType.Summon, CardId.BreakerTheMagicalWarrior);
        AddExecutor(ExecutorType.SummonOrSet, CardId.DDWarriorLady);
        AddExecutor(ExecutorType.SummonOrSet, CardId.MysticTomato);

        // 等混沌召唤和复活判断结束后，再洗回墓地资源。
        AddExecutor(ExecutorType.Activate, CardId.PotOfAvarice, PotOfAvariceActivate);

        AddExecutor(ExecutorType.SpellSet, SpellSetForHandLimit);
        AddExecutor(ExecutorType.MonsterSet, CardId.MagicianOfFaith, MagicianOfFaithSet);
        AddExecutor(ExecutorType.MonsterSet, CardId.Sangan);
        AddExecutor(ExecutorType.MonsterSet, CardId.Marshmallon);
        AddExecutor(ExecutorType.MonsterSet, CardId.SpiritReaper);
        AddExecutor(ExecutorType.Repos, MonsterRepos);
        AddExecutor(ExecutorType.SpellSet, DefaultSpellSet);
    }
}
