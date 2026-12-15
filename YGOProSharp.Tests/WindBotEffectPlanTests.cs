using WindBot;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotEffectPlanTests
{
    private const int Cost = 1004;
    private static readonly YdkDeckData Deck = new("test", [Source, Other, Cost, Target, Other], [], [], []);
    private static readonly WindBotPlayer Strategy = new WindBotPlayer().WithEffectPlans(
        new BotEffectPlan(Source, CardLocation.Hand, 123, 200,
            BotEffectStep.Discard(Cost), BotEffectStep.Search(Target)));

    private static void Start(WindBotTestMatch match)
    {
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match, Source, Other, Cost));
        MoveFromHand(match, Source, 0, CardLocation.SpellZone, 0);
    }

    private static byte Discard(WindBotTestMatch match) =>
        Select(match, CardLocation.Hand, HintMsg.Discard, Other, Cost);

    [Fact]
    public void ActivationStepsStaySeparateFromResolutionAcrossAnotherChainLink() =>
        Assert.All(new[] { true, false }, CheckActivation);

    private static void CheckActivation(bool costBeforeChain)
    {
        var player = new WindBotPlayer().WithEffectPlans(new BotEffectPlan(Source, CardLocation.Hand, 123, 200,
            BotEffectStep.Discard(Cost), BotEffectStep.TargetInGrave(Cost), BotEffectStep.Search(Target)));
        using var match = new WindBotTestMatch(player, deck: Deck);
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match, Source, Other, Cost, Other));
        MoveFromHand(match, Source, 0, CardLocation.SpellZone, 0);
        MoveFromHand(match, Other, 2, CardLocation.Grave, 0);
        if (!costBeforeChain)
            Activate(match, trigger: CardLocation.SpellZone);
        Assert.Equal(1, Discard(match));
        MoveFromHand(match, Cost, 1, CardLocation.Grave, 1);
        Assert.Equal(1, Select(match, CardLocation.Grave, HintMsg.Target, Other, Cost));
        if (costBeforeChain)
            Activate(match, trigger: CardLocation.SpellZone);
        match.Feed([(byte)GameMessage.Chained, 1]);
        Activate(match, Other, side: 1, link: 2);
        match.Feed([(byte)GameMessage.Chained, 2]);

        // 发动后控制权和当前卡号改变，第二环仍应归属于原来的对手。
        var util = match.Legacy.AI.Executor.Util;
        var source = util.GetLastChainCard();
        source.Controller = 0;
        source.SetId(0);
        Assert.True(util.ChainContainsCard(Other));
        Assert.True(util.ChainContainsCard(Other, 1));
        Assert.False(util.ChainContainsCard(Other, 0));
        Assert.False(util.ChainContainsCard(0));
        Assert.True(util.ChainContainPlayer(1));
        Assert.Equal(1, util.ChainCountPlayer(0));
        Assert.Same(source, util.GetLastChainCard());

        match.Feed([(byte)GameMessage.ChainSolving, 2]);
        Assert.Equal(0, Search(match));
        match.Feed([(byte)GameMessage.ChainSolved, 2]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Search(match));
        Assert.Equal(0, Search(match));
        Assert.Equal(2, match.Legacy.Selections);
    }

    [Fact]
    public void PreviewCannotArmACostAndSharedClientsDoNotShareProgress()
    {
        var suggestions = new List<BotSuggestion>();
        using var preview = new WindBotTestMatch(Strategy, suggestions.Add, deck: Deck);
        using var active = new WindBotTestMatch(Strategy, deck: Deck);
        Start(active);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Open(preview, Source, Other, Cost));
        Assert.Equal(2, Assert.Single(suggestions).Effect.Steps.Length);
        MoveFromHand(preview, Source, 0, CardLocation.SpellZone, 0);
        Assert.Equal(0, Discard(preview));
        Assert.Equal(1, Discard(active));
        Activate(active);
        active.Feed([(byte)GameMessage.ChainNegated, 1]);
        active.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(active));
    }
}
