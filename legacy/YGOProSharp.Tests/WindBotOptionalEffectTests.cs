using WindBot;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotOptionalEffectTests
{
    private static readonly YdkDeckData Deck = new("test", [Source, Other, Target, Target], [], [], []);
    private static readonly BotEffectPlan Plan = new(Source, CardLocation.Hand, 123, 200,
        BotEffectStep.Search(Target).Take(2).Optional(456));

    private static WindBotPlayer Strategy(params BotSkill[] skills) => new WindBotPlayer(skills).WithEffectPlans(Plan);

    private static void Start(WindBotTestMatch match)
    {
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match));
        Activate(match);
        match.Feed([(byte)GameMessage.Chained, 1]);
    }

    private static int Ask(WindBotTestMatch match, int description = 456) =>
        BinaryPrimitives.ReadInt32LittleEndian(match.Ask([(byte)GameMessage.SelectYesNo, 0, .. Code(description)]));

    private static byte[] SelectPair(WindBotTestMatch match)
    {
        match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(HintMsg.AddToHand)]);
        return match.Ask([(byte)GameMessage.SelectCard, 0, 0, 2, 2, 3,
            .. Code(Other), 0, (byte)CardLocation.Deck, 0, 0,
            .. Code(Target), 0, (byte)CardLocation.Deck, 1, 0,
            .. Code(Target), 0, (byte)CardLocation.Deck, 2, 0]);
    }

    [Fact]
    public void QuestionBelongsToTheResolvingLinkAndRestoresOriginalIndicesOnce()
    {
        var scored = new List<BotAction>();
        using var match = new WindBotTestMatch(Strategy((_, action) =>
        {
            if (action.Kind is BotActionKind.AcceptEffect or BotActionKind.DeclineEffect)
                scored.Add(action);
            return null;
        }), deck: Deck);
        Start(match);
        Activate(match, Other, side: 1, link: 2);
        match.Feed([(byte)GameMessage.ChainSolving, 2]);
        Assert.Equal(1, Ask(match));
        Assert.Empty(scored);
        match.Feed([(byte)GameMessage.ChainSolved, 2]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Ask(match));
        Assert.Equal([BotActionKind.AcceptEffect, BotActionKind.DeclineEffect], scored.Select(a => a.Kind));
        Assert.All(scored, action => Assert.Equal((Source, 456), (action.CardCode, action.Description)));
        Assert.Equal([2, 1, 2], SelectPair(match));
        Assert.Equal([2, 0, 1], SelectPair(match));
        Assert.Equal(1, match.Legacy.Selections);
    }
}
