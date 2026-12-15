using WindBot;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotContinuationTests
{
    private const int Reward = 1004;
    private static readonly YdkDeckData Deck = new("test", [Source, Other, Target, Reward, 1005], [], [], []);
    private static readonly BotEffectPlan Next = new(Other, CardLocation.Hand, 123, 80, BotEffectStep.Search(Reward));
    private static readonly BotSearchPlan Opener = new(Source, 100, Target);
    private static void ResolveSearch(WindBotTestMatch match)
    {
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match, Source, Other));
        MoveFromHand(match, Source, 0, CardLocation.SpellZone, 0);
        Activate(match, trigger: CardLocation.SpellZone);
        match.Feed([(byte)GameMessage.Chained, 1]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Search(match, Reward, Target));
    }

    private static void ReceiveTarget(WindBotTestMatch match, byte slot = 1) =>
        match.Feed([(byte)GameMessage.Move, .. Code(Target), 0, (byte)CardLocation.Deck, 0, 0,
            0, (byte)CardLocation.Hand, slot, (byte)CardPosition.FaceDownDefence, .. Code(0x40)]);

    private static void EndChain(WindBotTestMatch match)
    {
        match.Feed([(byte)GameMessage.ChainSolved, 1]);
        match.Feed([(byte)GameMessage.ChainEnd]);
    }

    [Fact]
    public void RechecksLiveMenuAndAppliesFollowUpAtMostOnce()
    {
        int evaluations = 0;
        var preferred = new BotEffectPlan(Target, CardLocation.Hand, 456, 90, BotEffectStep.Search(Reward))
        {
            CanStart = board =>
            {
                evaluations++;
                return board.Hand.Contains(Other);
            }
        };
        var strategy = new WindBotPlayer().WithEffectPlans(Opener.Then(Next, preferred));
        using var match = new WindBotTestMatch(strategy, deck: Deck);
        ResolveSearch(match);
        ReceiveTarget(match);
        EndChain(match);
        Assert.Equal(0, evaluations);
        byte[] menu = [(byte)GameMessage.SelectIdleCmd, 0, 0, 0, 0, 0, 0, 3,
            .. Code(Other), 0, (byte)CardLocation.Hand, 0, .. Code(123),
            .. Code(Target), 0, (byte)CardLocation.Hand, 1, .. Code(123),
            .. Code(Target), 0, (byte)CardLocation.Hand, 1, .. Code(456), 0, 1, 0];
        Assert.Equal((2 << 16) | (int)ClassicIdleCommand.Activate, BinaryPrimitives.ReadInt32LittleEndian(match.Ask(menu)));
        Assert.Equal((int)ClassicIdleCommand.EndPhase, BinaryPrimitives.ReadInt32LittleEndian(match.Ask(menu)));
        Assert.Equal(1, evaluations);
    }
}
