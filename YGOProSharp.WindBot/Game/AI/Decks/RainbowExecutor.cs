namespace WindBot.Game.AI.Decks;

[Deck("Rainbow", "AI_Rainbow")]
internal partial class RainbowExecutor : DefaultExecutor
{
    public RainbowExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster);

        AddExecutor(ExecutorType.Activate, CardId.UnexpectedDai, UnexpectedDaiEffect);

        AddExecutor(ExecutorType.Summon, CardId.RescueRabbit, RescueRabbitSummon);
        AddExecutor(ExecutorType.Activate, CardId.RescueRabbit, RescueRabbitEffect);

        AddExecutor(ExecutorType.Activate, CardId.PotOfDesires, DefaultPotOfDesires);

        AddExecutor(ExecutorType.Summon, CardId.AngelTrumpeter, AngelTrumpeterSummon);
        AddExecutor(ExecutorType.Summon, CardId.MegalosmasherX, MegalosmasherXSummon);
        AddExecutor(ExecutorType.Summon, CardId.MasterPendulumTheDracoslayer, MasterPendulumTheDracoslayerSummon);
        AddExecutor(ExecutorType.Summon, CardId.MysteryShellDragon, MysteryShellDragonSummon);
        AddExecutor(ExecutorType.Summon, CardId.PhantomGryphon, PhantomGryphonSummon);
        AddExecutor(ExecutorType.Summon, CardId.MetalfoesGoldriver, MetalfoesGoldriverSummon);

        AddExecutor(ExecutorType.Summon, NormalSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.IgnisterProminenceTheBlastingDracoslayer, IgnisterProminenceTheBlastingDracoslayerSummon);
        AddExecutor(ExecutorType.Activate, CardId.IgnisterProminenceTheBlastingDracoslayer, IgnisterProminenceTheBlastingDracoslayerEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.GagagaCowboy, GagagaCowboySummon);
        AddExecutor(ExecutorType.Activate, CardId.GagagaCowboy);
        AddExecutor(ExecutorType.SpSummon, CardId.EvilswarmExcitonKnight, DefaultEvilswarmExcitonKnightSummon);
        AddExecutor(ExecutorType.Activate, CardId.EvilswarmExcitonKnight, DefaultEvilswarmExcitonKnightEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.EvolzarLaggia, EvolzarLaggiaSummon);
        AddExecutor(ExecutorType.Activate, CardId.EvolzarLaggia, EvolzarLaggiaEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.EvilswarmNightmare, EvilswarmNightmareSummon);
        AddExecutor(ExecutorType.Activate, CardId.EvilswarmNightmare);
        AddExecutor(ExecutorType.SpSummon, CardId.StarliegePaladynamo, StarliegePaladynamoSummon);
        AddExecutor(ExecutorType.Activate, CardId.StarliegePaladynamo, StarliegePaladynamoEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.LightningChidori, LightningChidoriSummon);
        AddExecutor(ExecutorType.Activate, CardId.LightningChidori, LightningChidoriEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.Number37HopeWovenDragonSpiderShark, Number37HopeWovenDragonSpiderSharkSummon);
        AddExecutor(ExecutorType.Activate, CardId.Number37HopeWovenDragonSpiderShark);
        AddExecutor(ExecutorType.SpSummon, CardId.TraptrixRafflesia, TraptrixRafflesiaSummon);
        AddExecutor(ExecutorType.Activate, CardId.TraptrixRafflesia);

        AddExecutor(ExecutorType.Activate, CardId.SmashingGround, DefaultSmashingGround);

        AddExecutor(ExecutorType.SpSummon, CardId.CastelTheSkyblasterMusketeer, DefaultCastelTheSkyblasterMusketeerSummon);
        AddExecutor(ExecutorType.Activate, CardId.CastelTheSkyblasterMusketeer, DefaultCastelTheSkyblasterMusketeerEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.IgnisterProminenceTheBlastingDracoslayer, IgnisterProminenceTheBlastingDracoslayerSummon);
        AddExecutor(ExecutorType.Activate, CardId.IgnisterProminenceTheBlastingDracoslayer, IgnisterProminenceTheBlastingDracoslayerEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.ScarlightRedDragonArchfiend, DefaultScarlightRedDragonArchfiendSummon);
        AddExecutor(ExecutorType.Activate, CardId.ScarlightRedDragonArchfiend, DefaultScarlightRedDragonArchfiendEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.Number39Utopia, DefaultNumberS39UtopiaTheLightningSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.NumberS39UtopiatheLightning);
        AddExecutor(ExecutorType.Activate, CardId.NumberS39UtopiatheLightning, DefaultNumberS39UtopiaTheLightningEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.StardustDragon, DefaultStardustDragonSummon);
        AddExecutor(ExecutorType.Activate, CardId.StardustDragon, DefaultStardustDragonEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.Number59CrookedCook, Number59CrookedCookSummon);
        AddExecutor(ExecutorType.Activate, CardId.Number59CrookedCook, Number59CrookedCookEffect);

        AddExecutor(ExecutorType.SpellSet, CardId.StarlightRoad, TrapSet);
        AddExecutor(ExecutorType.SpellSet, CardId.QuakingMirrorForce, TrapSet);
        AddExecutor(ExecutorType.SpellSet, CardId.DrowningMirrorForce, TrapSet);
        AddExecutor(ExecutorType.SpellSet, CardId.BlazingMirrorForce, TrapSet);
        AddExecutor(ExecutorType.SpellSet, CardId.StormingMirrorForce, TrapSet);
        AddExecutor(ExecutorType.SpellSet, CardId.MirrorForce, TrapSet);
        AddExecutor(ExecutorType.SpellSet, CardId.DarkMirrorForce, TrapSet);
        AddExecutor(ExecutorType.SpellSet, CardId.BottomlessTrapHole, TrapSet);
        AddExecutor(ExecutorType.SpellSet, CardId.TraptrixTrapHoleNightmare, TrapSet);

        AddExecutor(ExecutorType.Activate, CardId.StarlightRoad, DefaultTrap);
        AddExecutor(ExecutorType.Activate, CardId.QuakingMirrorForce, DefaultUniqueTrap);
        AddExecutor(ExecutorType.Activate, CardId.DrowningMirrorForce, DefaultUniqueTrap);
        AddExecutor(ExecutorType.Activate, CardId.BlazingMirrorForce, DefaultUniqueTrap);
        AddExecutor(ExecutorType.Activate, CardId.StormingMirrorForce, DefaultUniqueTrap);
        AddExecutor(ExecutorType.Activate, CardId.MirrorForce, DefaultUniqueTrap);
        AddExecutor(ExecutorType.Activate, CardId.DarkMirrorForce, DefaultUniqueTrap);
        AddExecutor(ExecutorType.Activate, CardId.BottomlessTrapHole, DefaultBottomlessTrapHole);
        AddExecutor(ExecutorType.Activate, CardId.TraptrixTrapHoleNightmare, DefaultUniqueTrap);

        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
    }
}
