using WindBot.Game;
using WindBot.Game.AI;
using ClientCard = WindBot.Game.ClientCard;
using Mathmech = WindBot.Game.AI.Decks.MathmechExecutor.CardId;
using Rank5 = WindBot.Game.AI.Decks.Rank5Executor.CardId;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotCyberseRuleTests
{
    [Theory]
    [InlineData(5, Zones.z1)]
    [InlineData(6, Zones.z3)]
    public void SalamangreatUsesTheSingleSunlightWolfsLinkedZoneOnlyWhenAvailable(int sequence, int linked)
    {
        using var match = new WindBotRuleMatch("Salamangreat");
        const int wolf = 87871125;
        const int jaguar = 56003780;
        match.Bot.MonsterZone[sequence] = new(wolf, CardLocation.MonsterZone, sequence, (int)CardPosition.FaceUpAttack);
        Assert.Equal(linked, match.Rules.OnSelectPlace(jaguar, 0, CardLocation.MonsterZone, Zones.MainMonsterZones));
        Assert.Equal(0, match.Rules.OnSelectPlace(jaguar, 0, CardLocation.MonsterZone, Zones.MainMonsterZones & ~linked));
        Assert.Equal(0, match.Rules.OnSelectPlace(jaguar, 1, CardLocation.MonsterZone, Zones.MainMonsterZones));
        Assert.Equal(0, match.Rules.OnSelectPlace(jaguar, 0, CardLocation.SpellZone, Zones.SpellZones));
    }

    [Fact]
    public void SalamangreatRechecksStartersDrawnAfterTurnStart()
    {
        using var match = new WindBotRuleMatch("Salamangreat");
        const int spinny = 52277807;
        const int gazelle = 26889158;
        var source = new ClientCard(spinny, CardLocation.Hand, 0);
        match.Bot.Hand.Add(source);
        Assert.False(match.Activate(source));
        var starter = new ClientCard(gazelle, CardLocation.Hand, 1);
        match.Bot.Hand.Add(starter);
        Assert.True(match.Activate(source));
        match.Bot.Hand.Remove(starter);
        Assert.False(match.Activate(source));
    }

    [Fact]
    public void OrcustLightStageNeedsAnOpposingSetCardForItsFieldEffect()
    {
        using var match = new WindBotRuleMatch("Orcust");
        var stage = new ClientCard(35371948, CardLocation.SpellZone, 5, (int)CardPosition.FaceUpAttack);
        var faceup = new ClientCard(Other, CardLocation.SpellZone, 1, (int)CardPosition.FaceUpAttack) { Controller = 1 };
        var set = new ClientCard(0, CardLocation.SpellZone, 2, (int)CardPosition.FaceDownDefence) { Controller = 1 };
        match.Duel.Fields[1].SpellZone[1] = faceup;
        Assert.False(match.Activate(stage));
        Assert.False(match.AI.HaveSelectedCards());
        match.Duel.Fields[1].SpellZone[2] = set;
        Assert.True(match.Activate(stage));
        Assert.Same(set, Assert.Single(match.AI.OnSelectCard([faceup, set], 1, 1, HintMsg.Target, false)));
    }

    [Theory]
    [InlineData("Orcust", "AI_Orcust", Zones.z0)]
    [InlineData("Level VIII", "AI_Level8", Zones.z4)]
    public void SavageEquipUsesItsColumnBeforeTheDeckSpecificFallback(string deck, string file, int fallback)
    {
        using var match = new WindBotRuleMatch(deck, file);
        const int savage = 27548199;
        const int halqifibrax = 50588353;
        match.Bot.MonsterZone[2] = new(savage, CardLocation.MonsterZone, 2);
        Assert.Equal(Zones.z2, match.Rules.OnSelectPlace(halqifibrax, 0, CardLocation.SpellZone, Zones.SpellZones));
        Assert.Equal(fallback, match.Rules.OnSelectPlace(halqifibrax, 0, CardLocation.SpellZone, Zones.z0 | Zones.z4));
        match.Bot.MonsterZone[2] = null;
        Assert.Equal(fallback, match.Rules.OnSelectPlace(halqifibrax, 0, CardLocation.SpellZone, Zones.SpellZones));
    }

    [Fact]
    public void LevelEightRecyclerUsesOLionAfterJetSynchronUntilNextTurn()
    {
        using var match = new WindBotRuleMatch("Level VIII", "AI_Level8");
        const int recycler = 4334811, golem = 82012319, moonlight = 33698022, jet = 9742784, lion = 72291078;
        match.Bot.MonsterZone[0] = new(golem, CardLocation.MonsterZone, 0);
        match.Bot.MonsterZone[1] = new(moonlight, CardLocation.MonsterZone, 1);
        var source = new ClientCard(recycler, CardLocation.MonsterZone, 2);
        match.Bot.MonsterZone[2] = source;
        Assert.True(match.Activate(new ClientCard(jet, CardLocation.Grave, 0)));
        Assert.Equal(jet, match.Preselected(HintMsg.ToGrave, CardLocation.Hand, Other, jet));
        Assert.True(match.Activate(source));
        Assert.Equal(lion, match.Preselected(HintMsg.ToGrave, CardLocation.Deck, jet, lion));
        match.Rules.OnNewTurn();
        Assert.True(match.Activate(source));
        Assert.Equal(jet, match.Preselected(HintMsg.ToGrave, CardLocation.Deck, lion, jet));
    }

    [Fact]
    public void DragunUsesImdukToSupplyTheMissingDragonMaterial()
    {
        using var match = new WindBotRuleMatch("Dragun");
        const int verte = 70369116, imduk = 31226177, magician = 46986414, wyvern = 67300516;
        match.Bot.ExtraDeck.Add(new ClientCard(verte, CardLocation.Extra, 0));
        match.Bot.MonsterZone[0] = new(magician, CardLocation.MonsterZone, 0, (int)CardPosition.FaceUpAttack);
        var monster = new ClientCard(imduk, CardLocation.Extra, 1);
        match.Rules.SetCard(ExecutorType.SpSummon, monster, 0);
        var rule = match.Rules.Executors.Single(r => r.Type == ExecutorType.SpSummon && r.CardId == imduk);
        Assert.True(rule.Func());
        var dragon = new ClientCard(wyvern, CardLocation.Grave, 0);
        using var packet = new BinaryReader(new MemoryStream([.. Code((int)Query.Race), .. Code((int)CardRace.Dragon)]));
        dragon.Update(packet, match.Duel);
        match.Bot.Graveyard.Add(dragon);
        Assert.False(rule.Func());
    }

    [Fact]
    public void DragunSanganSearchDependsOnAlmirajAndTheResolvingChainLink()
    {
        using var match = new WindBotRuleMatch("Dragun");
        const int sangan = 26202165, almiraj = 60303245, arboria = 91646304, maxxC = 23434538;
        var monster = new ClientCard(sangan, CardLocation.Grave, 0);
        var extender = new ClientCard(arboria, CardLocation.Deck, 0);
        var handTrap = new ClientCard(maxxC, CardLocation.Deck, 1);
        match.Duel.CurrentChain = [monster];
        match.Duel.CurrentChainInfo = [new ChainInfo(monster)];
        Assert.Null(match.Rules.OnSelectCard([extender, handTrap], 1, 1, HintMsg.AddToHand, false));
        match.Duel.SolvingChainIndex = 1;
        Assert.Same(handTrap, match.Pick(HintMsg.AddToHand, extender, handTrap));
        match.Bot.MonsterZone[5] = new(almiraj, CardLocation.MonsterZone, 5);
        Assert.Same(extender, match.Pick(HintMsg.AddToHand, handTrap, extender));
    }

    [Fact]
    public void RankEightZombieVampireOnlySelectsOnOurOwnResolvingLink()
    {
        using var match = new WindBotRuleMatch("Rank8");
        const int vampire = 73082255;
        var ours = new ClientCard(vampire, CardLocation.MonsterZone, 0);
        var theirs = new ClientCard(vampire, CardLocation.MonsterZone, 0) { Controller = 1 };
        var ownMaterial = new ClientCard(Other, CardLocation.Grave, 0);
        var opposingMaterial = new ClientCard(Target, CardLocation.Grave, 0) { Controller = 1 };
        using var packet = new BinaryReader(new MemoryStream([.. Code((int)Query.Level), .. Code(4)]));
        opposingMaterial.Update(packet, match.Duel);
        match.Duel.CurrentChain = [ours, theirs];
        match.Duel.CurrentChainInfo = [new ChainInfo(ours), new ChainInfo(theirs)];
        match.Duel.SolvingChainIndex = 2;
        Assert.Null(match.Rules.OnSelectCard([ownMaterial, opposingMaterial], 1, 1, HintMsg.SpSummon, false));
        match.Duel.SolvingChainIndex = 1;
        Assert.Same(opposingMaterial, match.Pick(HintMsg.SpSummon, ownMaterial, opposingMaterial));
    }

    [Fact]
    public void RankFiveTirasUsesAnOfferedEnemyTargetWhenTheBestCardIsUnavailable()
    {
        using var match = new WindBotRuleMatch("Rank V", "AI_Rank5");
        var tiras = new ClientCard(Rank5.TirasKeeperOfGenesis, CardLocation.MonsterZone, 0);
        match.Duel.CurrentChain = [tiras];
        match.Duel.Fields[1].MonsterZone[0] = new(Other, CardLocation.MonsterZone, 0) { Controller = 1 };
        var legal = new ClientCard(Target, CardLocation.SpellZone, 0) { Controller = 1 };
        match.Duel.Fields[1].SpellZone[0] = legal;
        Assert.Same(legal, match.Pick(HintMsg.Destroy, tiras, legal));
        Assert.Null(match.Rules.OnSelectCard([tiras], 1, 1, HintMsg.Destroy, false));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(4, 0)]
    public void MathmechLightningStormCountsAttackersAndSelectsAnEffect(int attackers, int option)
    {
        using var match = new WindBotRuleMatch("MathMech", "AI_Mathmech");
        var enemy = match.Duel.Fields[1];
        enemy.SpellZone[0] = new(Other, CardLocation.SpellZone, 0) { Controller = 1 };
        for (int i = 0; i < 5; i++)
        {
            var position = i < attackers ? CardPosition.FaceUpAttack : CardPosition.FaceUpDefence;
            enemy.MonsterZone[i] = new(Target, CardLocation.MonsterZone, i, (int)position) { Controller = 1 };
        }
        Assert.True(match.Activate(new ClientCard(Mathmech.lightningStorm, CardLocation.Hand, 0)));
        Assert.Equal(option, match.AI.OnSelectOption([123, 456]));
    }

    [Fact]
    public void MathmechAlembertianWaitsForResolutionToSearchAndUsesTheFourthEffectForRevival()
    {
        using var match = new WindBotRuleMatch("MathMech", "AI_Mathmech");
        var xyz = new ClientCard(Mathmech.Mathmechalem, CardLocation.MonsterZone, 0);
        xyz.Overlays.Add(Mathmech.MathmechAddition);
        xyz.Overlays.Add(Mathmech.MathmechSubtra);
        var nabla = new ClientCard(Mathmech.MathmechNebla, CardLocation.Deck, 1);
        var sigma = new ClientCard(Mathmech.MathmechSigma, CardLocation.Deck, 0);
        Assert.False(match.Activate(xyz, match.Rules.Util.GetStringId(xyz.Id, 1)));
        Assert.True(match.Activate(xyz, match.Rules.Util.GetStringId(xyz.Id, 0)));
        Assert.False(match.AI.HaveSelectedCards());
        match.Duel.CurrentChain = [xyz];
        match.Duel.CurrentChainInfo = [new ChainInfo(xyz)];
        Assert.Null(match.Rules.OnSelectCard([sigma, nabla], 1, 1, HintMsg.AddToHand, false));
        match.Duel.SolvingChainIndex = 1;
        Assert.Same(nabla, match.Pick(HintMsg.AddToHand, sigma, nabla));
        match.Duel.SolvingChainIndex = 0;
        match.Duel.CurrentChain.Clear();
        match.Duel.CurrentChainInfo.Clear();
        xyz.Overlays.Clear();
        match.Bot.Hand.Add(new ClientCard(nabla.Id, CardLocation.Hand, 0));
        Assert.True(match.Activate(xyz, match.Rules.Util.GetStringId(xyz.Id, 3)));
        Assert.Equal(xyz.Id, match.Preselected(HintMsg.Release, CardLocation.MonsterZone, Other, xyz.Id));
        Assert.Equal(nabla.Id, match.Preselected(HintMsg.SpSummon, CardLocation.Hand, Other, nabla.Id));
    }

    [Fact]
    public void MathmechNablaTributesAnOfferedCyberseMonsterWhenThereIsNoToken()
    {
        using var match = new WindBotRuleMatch("MathMech", "AI_Mathmech");
        var nabla = new ClientCard(Mathmech.MathmechNebla, CardLocation.MonsterZone, 0, (int)CardPosition.FaceUpAttack);
        var sigma = new ClientCard(Mathmech.MathmechSigma, CardLocation.MonsterZone, 1, (int)CardPosition.FaceUpAttack);
        match.Bot.MonsterZone[0] = nabla;
        match.Bot.MonsterZone[1] = sigma;
        Assert.True(match.Activate(nabla));
        Assert.Same(sigma, Assert.Single(match.AI.OnSelectCard([nabla, sigma], 1, 1, HintMsg.Release, false)));
        Assert.Equal(Mathmech.Mathmechdouble, match.Preselected(HintMsg.SpSummon, CardLocation.Deck, Other, Mathmech.Mathmechdouble));
    }
}
