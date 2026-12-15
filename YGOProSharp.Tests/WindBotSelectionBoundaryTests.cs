using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using ClientCard = WindBot.Game.ClientCard;
using Q = WindBot.Game.AI.Decks.QliphortExecutor.CardId;
using N = WindBot.Game.AI.Decks.GravekeeperExecutor.CardId;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotSelectionBoundaryTests
{
    [Theory]
    [InlineData("Lucky")]
    [InlineData("Test")]
    public void RandomAndLastCardStrategiesRespectShortCandidateLists(string deck)
    {
        using var match = new WindBotRuleMatch(deck, "AI_Test");
        var only = new ClientCard(Source, CardLocation.Hand, 0);
        Assert.Same(only, Assert.Single(match.Rules.OnSelectCard([only], 1, 3, HintMsg.AddToHand, false)));
        Assert.Null(match.Rules.OnSelectCard([only], 2, 3, HintMsg.AddToHand, false));
        Assert.Empty(match.Rules.OnSelectCard([], 0, 0, HintMsg.AddToHand, true));
    }

    [Fact]
    public void LuckyUsesEnemyMaterialsThenTheLeastValuableAlly()
    {
        using var match = new WindBotRuleMatch("Lucky", "AI_Test");
        var enemy = new ClientCard(Other, CardLocation.MonsterZone, 0) { Controller = 1 };
        var strong = new ClientCard(Source, CardLocation.MonsterZone, 0);
        var weak = new ClientCard(Target, CardLocation.MonsterZone, 1);
        using var attack = new BinaryReader(new MemoryStream([.. Code((int)Query.Attack), .. Code(2800)]));
        strong.Update(attack, match.Duel);
        ClientCard[] candidates = [strong, weak, enemy];

        var picked = match.Rules.OnSelectCard(candidates, 2, 3, HintMsg.LinkMaterial, false);
        Assert.Collection(picked, c => Assert.Same(enemy, c), c => Assert.Same(weak, c));
        Assert.Same(strong, candidates[0]);
    }

    [Fact]
    public void ScoutDeclinesAtExactCostWithoutLeavingASelection()
    {
        using var match = new WindBotRuleMatch("Qliphort");
        var scout = new ClientCard(Q.Scout, CardLocation.SpellZone, 0, (int)CardPosition.FaceUpAttack);
        match.Bot.LifePoints = 800;
        Assert.False(match.Activate(scout));
        Assert.False(match.AI.HaveSelectedCards());
        match.Bot.LifePoints++;
        Assert.True(match.Activate(scout));
        Assert.True(match.AI.HaveSelectedCards());
    }

    [Fact]
    public void PendulumSummonKeepsScoutUnlessNeededForTheMinimum()
    {
        using var match = new WindBotRuleMatch("Qliphort");
        var scout = new ClientCard(Q.Scout, CardLocation.Hand, 1);
        var other = new ClientCard(Q.Shell, CardLocation.Hand, 0);
        Assert.Same(other, Assert.Single(match.Rules.OnSelectPendulumSummon([other, scout], 1, 1)));
        var both = match.Rules.OnSelectPendulumSummon([other, scout], 2, 4);
        Assert.Contains(scout, both);
        Assert.Equal(2, both.Distinct().Count());
        Assert.Empty(match.Rules.OnSelectPendulumSummon([], 0, 0));
    }

    [Theory]
    [InlineData(N.GravekeepersSpy, HintMsg.SpSummon)]
    [InlineData(N.GravekeepersRecruiter, HintMsg.AddToHand)]
    public void GravekeepersPrioritizeDescendantOnlyForTheirOwnEffect(int trigger, int hint)
    {
        using var match = new WindBotRuleMatch("Gravekeeper");
        var source = new ClientCard(trigger, CardLocation.MonsterZone, 0);
        var preferred = new ClientCard(N.GravekeepersDescendant, CardLocation.Deck, 1);
        var other = new ClientCard(Other, CardLocation.Deck, 0);
        match.Duel.CurrentChainInfo = [new ChainInfo(source, 1, 0), new ChainInfo(source, 0, 0)];
        match.Duel.SolvingChainIndex = 1;
        Assert.Null(match.Rules.OnSelectCard([other, preferred], 1, 1, hint, false));
        match.Duel.SolvingChainIndex = 2;
        Assert.Same(preferred, match.Pick(hint, other, preferred));
    }

    [Fact]
    public void GravekeeperDeclinesRemovalWithoutAnEligibleMonster()
    {
        using var match = new WindBotRuleMatch("Gravekeeper");
        Assert.False(match.Activate(new ClientCard(N.GravekeepersDescendant, CardLocation.MonsterZone, 1)));
        Assert.False(match.AI.HaveSelectedCards());
    }

    [Theory]
    [InlineData("MokeyMokey")]
    [InlineData("MokeyMokeyKing")]
    public void OpeningHandSignsAreLocalToEachExecutor(string deck)
    {
        using var match = new WindBotRuleMatch(deck);
        for (int i = 0; i < 3; i++) Assert.Equal(2, match.Rules.OnRockPaperScissors());
        Assert.InRange(match.Rules.OnRockPaperScissors(), 1, 3);
        using var next = new WindBotRuleMatch(deck);
        Assert.Equal(2, next.Rules.OnRockPaperScissors());
    }

    [Theory]
    [InlineData("Graydle", ExecutorType.MonsterSet)]
    [InlineData("Evilswarm", ExecutorType.SpellSet)]
    public void StarterRulesRunBeforeTheDeckSpecificSetRule(string deck, ExecutorType setType)
    {
        using var match = new WindBotRuleMatch(deck);
        var rules = match.Rules.Executors.SkipWhile(r => r.CardId != GraydleExecutor.CardId.DarkHole).ToList();
        Assert.Equal(new[] { GraydleExecutor.CardId.DarkHole, GraydleExecutor.CardId.CosmicCyclone,
            GraydleExecutor.CardId.SolemnJudgment, GraydleExecutor.CardId.SolemnWarning, GraydleExecutor.CardId.SolemnStrike },
            rules.Take(5).Select(rule => rule.CardId));
        // 各卡组可以在通用解场和盖放之间插入自己的展开规则。
        Assert.Equal(setType, rules.First(r => r.Type is ExecutorType.MonsterSet or ExecutorType.SpellSet).Type);
    }

    [Fact]
    public void OldSchoolRevealsFacedownMonsters()
    {
        using var match = new WindBotRuleMatch("OldSchool");
        match.Duel.Fields[1].MonsterZone[0] = new ClientCard(0, CardLocation.MonsterZone, 0,
            (int)CardPosition.FaceDownDefence)
        { Controller = 1 };
        Assert.True(match.Activate(new ClientCard(OldSchoolExecutor.CardId.SwordsOfRevealingLight, CardLocation.Hand, 0)));
    }
}
