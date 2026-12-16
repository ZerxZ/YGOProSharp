using WindBot;
using static YGOProSharp.Tests.TestSupport.RealDeckDuel;
using B = WindBot.Game.AI.Decks.BlackwingExecutor.CardId;
using C = WindBot.Game.AI.Decks.CyberDragonExecutor.CardId;
using E = WindBot.Game.AI.Decks.EvilswarmExecutor.CardId;
using G = WindBot.Game.AI.Decks.GraydleExecutor.CardId;
using K = WindBot.Game.AI.Decks.GravekeeperExecutor.CardId;
using N = WindBot.Game.AI.Decks.NekrozExecutor.CardId;
using OldSchool = WindBot.Game.AI.Decks.OldSchoolExecutor.CardId;
using V = WindBot.Game.AI.Decks.VoicelessExecutor.CardId;

namespace YGOProSharp.Tests;

public sealed partial class WindBotRealDeckTests
{
    private static WindBotInfo RabbitOpening() =>
        Challenger("Evilswarm", E.RescueRabbit, E.SolemnWarning, E.AntiSpellFragrance,
            E.SolemnStrike, E.SolemnStrike, E.SolemnStrike, E.SolemnJudgment);

    private static WindBotInfo OldSchoolStarter(params int[] opening) => new()
    {
        Name = "OldSchool", Deck = "AI_OldSchool", Hand = 2, Chat = false,
        DeckData = FixedOrder("OldSchool", opening)
    };

    [Fact]
    public void RabbitMakesOphionAndKeepsItsLastMaterialAndProtection()
    {
        var events = Compare(RabbitOpening(), BurnStarter(), finalTurn: 6);
        Assert.Equal([E.Heliotrope, E.Heliotrope, E.Ophion],
            events.Where(e => e is { Turn: 2, Kind: GameMessage.SpSummoning, Player: 1 }).Select(e => e.Value));
        Assert.Single(events, e => e is { Kind: GameMessage.Chaining, Player: 1, Value: E.Ophion });
        Assert.DoesNotContain(events, e => e is { Kind: GameMessage.Chaining, Value: E.InfestationPandemic });
    }

    [Fact]
    public void OphionProtectsItselfAgainstBothTargetedAndMassRemoval()
    {
        // 次元幽闭只靠当前连锁的取对象消息识别威胁，镜反则是全场破坏。
        foreach (int trap in new[] { OldSchool.MirrorForce, OldSchool.DimensionalPrison })
        {
            var opponent = OldSchoolStarter(trap, OldSchool.Frostosaurus, OldSchool.Frostosaurus,
                OldSchool.Frostosaurus, OldSchool.DoubleSummon, OldSchool.DoubleSummon, OldSchool.DoubleSummon);
            var events = Compare(RabbitOpening(), opponent, finalTurn: 6);
            Assert.Contains(new PublicEvent(2, GameMessage.Chaining, 0, trap), events);
            Assert.Contains(new PublicEvent(2, GameMessage.Chaining, 1, E.InfestationPandemic), events);
            Assert.Contains(new PublicEvent(2, GameMessage.Damage, 0, 2550), events);
        }
    }

    [Fact]
    public void SlimeRevivesEagleAndSplitAddsFiveHundredToGraydleDragon()
    {
        var deck = Challenger("Graydle", G.Eagle, G.Slime, G.Impact, G.StarlightRoad, G.SolemnJudgment, G.Split, G.Parasite);
        var events = Compare(deck, BurnStarter(), finalTurn: 4);
        Assert.Equal([G.Slime, G.Eagle, G.Dragon],
            events.Where(e => e is { Turn: 2, Kind: GameMessage.SpSummoning, Player: 1 }).Select(e => e.Value));
        Assert.Contains(new PublicEvent(3, GameMessage.Chaining, 1, G.Split), events);
        Assert.Equal([3000, 3500], events.Where(e => e is { Kind: GameMessage.Damage, Player: 0, Turn: > 1 }).Select(e => e.Value));
    }

    [Fact]
    public void GravekeepersKeepLethalInsteadOfTributingTheirAttackersForOracle()
    {
        var deck = Challenger("Gravekeeper", K.GravekeepersCommandant, K.GravekeepersDescendant,
            K.GravekeepersDescendant, K.GravekeepersDescendant, K.GravekeepersAssailant,
            K.HiddenTemplesOfNecrovalley, K.HiddenTemplesOfNecrovalley);
        var events = Compare(deck, BurnStarter(), finalTurn: 6);
        Assert.Contains(new PublicEvent(2, GameMessage.Chaining, 1, K.GravekeepersCommandant), events);
        Assert.Contains(new PublicEvent(2, GameMessage.Chaining, 1, K.Necrovalley), events);
        Assert.Contains(new PublicEvent(6, GameMessage.Damage, 0, 2000), events);
        Assert.DoesNotContain(events, e => e is { Kind: GameMessage.Summoning, Value: K.GravekeepersOracle });
    }

    [Fact]
    public void OracleChecksTributeLevelsBeforeTheyLeaveTheField()
    {
        var deck = Challenger("Gravekeeper", K.GravekeepersCommandant, K.GravekeepersOracle,
            K.GravekeepersAssailant, K.GravekeepersDescendant, K.GravekeepersDescendant, K.Necrovalley, K.GravekeepersSpy);
        var events = Compare(deck, BurnStarter(), finalTurn: 6);
        Assert.Contains(new PublicEvent(4, GameMessage.Chaining, 1, K.GravekeepersOracle), events);
        Assert.Contains(new PublicEvent(4, GameMessage.Damage, 0, 2900), events);
    }

    [Fact]
    public void BlackWhirlwindFindsGaleForArmorMaster()
    {
        var deck = Challenger("Blackwing", B.BlackWhirlwind, B.KrisTheCrackOfDawn, B.DeltaCrowAntiReverse,
            B.DeltaCrowAntiReverse, B.DeltaCrowAntiReverse, B.MirrorForce, B.MirrorForce);
        var events = Compare(deck, BurnStarter(), finalTurn: 6);
        Assert.Equal([B.GaleTheWhirlwind, B.ArmorMaster],
            events.Where(e => e is { Turn: 2, Kind: GameMessage.SpSummoning, Player: 1 }).Select(e => e.Value));
    }

    [Fact]
    public void LoStartsTheRitualAndReturnsFromGraveAfterSummoningSkullGuardian()
    {
        var deck = Challenger("Voiceless", V.Lo, V.EffectVeiler, V.EffectVeiler, V.EffectVeiler,
            V.SolemnStrike, V.SolemnStrike, V.SolemnStrike);
        var events = Compare(deck, BurnStarter(), finalTurn: 4);
        Assert.Contains(new PublicEvent(2, GameMessage.Summoning, 1, V.Lo), events);
        Assert.Contains(new PublicEvent(2, GameMessage.Chaining, 1, V.VVBarrier), events);
        Assert.Equal([V.VVSkullGuard, V.Lo],
            events.Where(e => e is { Turn: 2, Kind: GameMessage.SpSummoning, Player: 1 }).Select(e => e.Value));
        Assert.Contains(new PublicEvent(2, GameMessage.Damage, 0, 4100), events);
    }

    [Fact]
    public void ManjuFindsKaleidoscopeAndHeraldPaysForUnicore()
    {
        var deck = Challenger("Nekroz", N.TenThousandHands, N.Unicore, N.RoyalDecree, N.RoyalDecree,
            N.RoyalDecree, N.MysticalSpaceTyphoon, N.MysticalSpaceTyphoon);
        var events = Compare(deck, BurnStarter(), finalTurn: 4);
        Assert.Contains(new PublicEvent(2, GameMessage.Chaining, 1, N.Kaleidoscope), events);
        Assert.Contains(new PublicEvent(2, GameMessage.SpSummoning, 1, N.Unicore), events);
        Assert.Contains(new PublicEvent(2, GameMessage.Chaining, 1, N.HeraldOfTheArcLight), events);
        Assert.Contains(new PublicEvent(2, GameMessage.Damage, 0, 1400), events);
        Assert.Single(events, e => e is { Kind: GameMessage.Chaining, Value: N.RoyalDecree });
    }

    [Fact]
    public void InfinityOverlaysNovaAndAbsorbsTheOpposingAttacker()
    {
        var deck = Challenger("CyberDragon", C.CyberDragon, C.CyberDragonDrei, C.CyberLaserDragon,
            C.CyberBarrierDragon, C.MirrorForce, C.MirrorForce, C.AttackReflectorUnit);
        var opponent = OldSchoolStarter(OldSchool.AlexandriteDragon, OldSchool.GeneWarpedWarwolf,
            OldSchool.LusterDragon, OldSchool.Frostosaurus, OldSchool.Frostosaurus, OldSchool.InsectKnight);
        var events = Compare(deck, opponent, finalTurn: 12);
        Assert.Equal([C.CyberDragon, C.CyberDragonNova, C.CyberDragonInfinity],
            events.Where(e => e is { Turn: 2, Kind: GameMessage.SpSummoning, Player: 1 }).Select(e => e.Value));
        Assert.Contains(new PublicEvent(2, GameMessage.Chaining, 1, C.CyberDragonInfinity), events);
        // 新星与原本的两份素材、对面的攻击怪兽，共四份素材。
        Assert.Contains(new PublicEvent(2, GameMessage.Damage, 0, 2900), events);
    }
}
