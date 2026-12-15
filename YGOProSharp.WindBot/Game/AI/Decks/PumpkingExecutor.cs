namespace WindBot.Game.AI.Decks;

[Deck("Pumpking", "AI_Pumpking")]
public partial class PumpkingExecutor : DefaultExecutor
{
    public PumpkingExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, CardId.GhostBelle, GhostBelleActivate);
        AddExecutor(ExecutorType.Activate, CardId.MaxxC, MaxxCActivate);
        AddExecutor(ExecutorType.Activate, CardId.AshBlossom, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, InfiniteImpermanenceActivate);
        AddExecutor(ExecutorType.Activate, CardId.DominusImpulse, DominusImpulseActivate);
        AddExecutor(ExecutorType.Activate, CardId.VortexOfTime, VortexOfTimeActivate);
        AddExecutor(ExecutorType.Activate, CardId.DoomkingBalerdroch, DoomkingBalerdrochActivate);

        AddExecutor(ExecutorType.Activate, CardId.OfficiatorOfDoomSamuel, OfficiatorOfDoomSamuelActivate);
        AddExecutor(ExecutorType.Activate, CardId.Varudras, VarudrasActivate);
        AddExecutor(ExecutorType.Activate, CardId.EvolzarLars, EvolzarLarsActivate);
        AddExecutor(ExecutorType.Activate, CardId.TheUndyingLegion, TheUndyingLegionActivate);
        AddExecutor(ExecutorType.Activate, CardId.PumpkingTheGreatGhostKing, PumpkingGreatGhostKingActivate);

        AddExecutor(ExecutorType.Activate, CardId.Terraforming, TerraformingActivate);
        AddExecutor(ExecutorType.Activate, CardId.StareOfTheSnakeHair, StareOfTheSnakeHairHandActivate);
        AddExecutor(ExecutorType.Activate, CardId.EctoplasmicFortification, EctoplasmicFortificationActivate);

        AddExecutor(ExecutorType.Summon, CardId.Hublot, HublotSummon);

        AddExecutor(ExecutorType.Summon, CardId.Mezuki, BrickZombieNormalSummon);
        AddExecutor(ExecutorType.Summon, CardId.AshBlossom, BrickZombieNormalSummon);
        AddExecutor(ExecutorType.Activate, CardId.Hublot, HublotActivate);
        AddExecutor(ExecutorType.Activate, CardId.PumpkingTheKingOfGraveGhosts, PumpkingHandActivate);
        AddExecutor(ExecutorType.Activate, CardId.CallOfTheHaunted, CallOfTheHauntedActivate);
        AddExecutor(ExecutorType.Activate, CardId.PumpkingTheKingOfGraveGhosts, PumpkingSummonActivate);
        AddExecutor(ExecutorType.Activate, CardId.ChangshiTheSpiridao, ChangshiTheSpiridaoActivate);

        AddExecutor(ExecutorType.Activate, CardId.OfficiatingReverie, OfficiatingReverieActivate);

        AddExecutor(ExecutorType.Activate, CardId.DeltaOfInvitation, DeltaOfInvitationActivate);

        AddExecutor(ExecutorType.Activate, CardId.EldlichTheGoldenLord, EldlichTheGoldenLordActivate);
        AddExecutor(ExecutorType.Activate, CardId.ArmyOfTheHaunted, ArmyOfTheHauntedActivate);
        AddExecutor(ExecutorType.Activate, CardId.Mezuki, MezukiActivate);
        AddExecutor(ExecutorType.Activate, CardId.VampireGrace, VampireGraceActivate);
        AddExecutor(ExecutorType.Activate, CardId.FoolishBurial, FoolishBurialActivate);
        AddExecutor(ExecutorType.Activate, CardId.GreatMammothOfTheNetherworld, GreatMammothActivate);
        AddExecutor(ExecutorType.Activate, CardId.StareOfTheSnakeHair, StareOfTheSnakeHairFieldActivate);

        AddExecutor(ExecutorType.SpSummon, CardId.Varudras, VarudrasSummon);

        AddExecutor(ExecutorType.SpSummon, CardId.FallenAngelOfTheGoldenLand, FallenAngelSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.FlyingMary, FlyingMaryEldlichRouteSummon);

        AddExecutor(ExecutorType.SpSummon, CardId.OfficiatorOfDoomSamuel, OfficiatorOfDoomSamuelSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.PumpkingTheGreatGhostKing, PumpkingGreatGhostKingSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.DhampirVampireSheridan, DhampirVampireSheridanSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.EvolzarLars, EvolzarLarsSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.WollowFounderOfTheDrudgeDragons, WollowSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.TheUndyingLegion, TheUndyingLegionSummon);

        AddExecutor(ExecutorType.SpSummon, CardId.FlyingMary, FlyingMarySummon);

        AddExecutor(ExecutorType.Activate, CardId.DhampirVampireSheridan, DhampirVampireSheridanActivate);
        AddExecutor(ExecutorType.Activate, CardId.WollowFounderOfTheDrudgeDragons, WollowActivate);
        AddExecutor(ExecutorType.Activate, CardId.FallenAngelOfTheGoldenLand, FallenAngelActivate);
        AddExecutor(ExecutorType.Activate, CardId.EldlichTheMadGoldenLord, EldlichTheMadGoldenLordActivate);
        AddExecutor(ExecutorType.Activate, CardId.FlyingMary, FlyingMaryActivate);

        AddExecutor(ExecutorType.Repos, MonsterRepos);
        AddExecutor(ExecutorType.SpellSet, SpellSet);
    }
}
