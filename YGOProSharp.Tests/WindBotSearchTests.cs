using WindBot;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotSearchTests
{
    private static readonly YdkDeckData Deck = new("test", [Source, Other, Target], [], [], []);
    private static readonly WindBotPlayer Strategy = new WindBotPlayer()
        .WithSearchPlans(new BotSearchPlan(Source, 1500, Target) { Description = 123 });

    [Fact]
    public void OnlyTheConfirmedLinkCanUseItsPlanAndOnlyOnce()
    {
        using var match = new WindBotTestMatch(Strategy, deck: Deck);
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match));
        var duel = match.Legacy.Duel;
        Activate(match);
        var first = Assert.Single(duel.CurrentChainInfo);
        Assert.Equal(CardLocation.Hand, first.ActivateLocation);
        byte[] target = [(byte)GameMessage.BecomeTarget, 1, 0, (byte)CardLocation.Hand, 0, 0];
        match.Feed(target);
        match.Feed(target);
        Assert.Same(duel.Fields[0].Hand[0], Assert.Single(first.Targets));
        Assert.Single(duel.ChainTargetOnly);
        match.Feed([(byte)GameMessage.BecomeTarget, 2, 0, (byte)CardLocation.Hand, 0, 0]);
        Assert.Single(duel.LastChainTargets);
        Activate(match, Other, side: 1, link: 2);
        Assert.Empty(duel.LastChainTargets);
        Assert.Empty(duel.ChainTargetOnly);
        match.Feed([(byte)GameMessage.ChainSolving, 2]);
        match.Feed([(byte)GameMessage.ChainSolving, 99]);
        Assert.Same(duel.CurrentChainInfo[1], duel.GetCurrentSolvingChainInfo());
        Assert.Equal(0, Search(match));
        match.Feed([(byte)GameMessage.ChainSolved, 2]);
        match.Feed([(byte)GameMessage.ChainDisabled, 2]);
        Assert.Empty(duel.NegatedChainIndexList);
        Assert.Null(duel.GetCurrentSolvingChainCard());
        Assert.Null(duel.GetCurrentChainCard());
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Same(first, duel.GetCurrentSolvingChainInfo());
        Assert.Same(first.Targets[0], Assert.Single(duel.ChainTargetOnly));
        Assert.Equal(1, Search(match));
        Assert.Equal(0, Search(match));
        Assert.Equal(2, match.Legacy.Selections);
        match.Feed([(byte)GameMessage.ChainSolved, 1]);
        match.Feed([(byte)GameMessage.ChainEnd]);
        Assert.Empty(duel.CurrentChain);
        Assert.Empty(duel.CurrentChainInfo);
        Assert.Empty(duel.ChainTargets);
    }
}
