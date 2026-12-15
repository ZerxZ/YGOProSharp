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
        Activate(match);
        Activate(match, Other, side: 1, link: 2);
        match.Feed([(byte)GameMessage.ChainSolving, 2]);
        Assert.Equal(0, Search(match));
        match.Feed([(byte)GameMessage.ChainSolved, 2]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Search(match));
        Assert.Equal(0, Search(match));
        Assert.Equal(2, match.Legacy.Selections);
    }
}
