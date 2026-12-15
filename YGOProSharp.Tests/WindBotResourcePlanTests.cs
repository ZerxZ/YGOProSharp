using System.Collections.Immutable;
using WindBot;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotResourcePlanTests
{
    private const int Reward = 1004;
    private const int Cost = 1005;
    private static readonly YdkDeckData Deck = new("test", [Source, Other, Target, Reward, Cost], [], [], []);
    private static readonly BotObservation Board = new(1, DuelPhase.Main1, 8000, 8000, [Source], 0, [], [])
    {
        IsMyTurn = true,
        RemainingDeck = new[] { Other, Target, Reward, Cost }.ToImmutableDictionary(i => i, _ => 1)
    };

    private static BotAction Play(int code) => new(BotActionKind.Activate, code, Description: 123)
        { Location = CardLocation.Hand, IsOpponent = false };

    private static BotAction Pick(int code, CardLocation from = CardLocation.Deck) =>
        new(BotActionKind.SelectCard, code) { Location = from, IsOpponent = false };

    private static BotEffectPlan Next(int code, int score = 80) =>
        new(code, CardLocation.Hand, 123, score, BotEffectStep.Search(Reward));

    [Fact]
    public void SearchPlansForTheNextSourceWithoutRunningConditionsOrOverridingTheLiveMenu()
    {
        int calls = 0;
        var preferred = new BotEffectPlan(Other, CardLocation.Hand, 123, 80, BotEffectStep.Search(Reward))
        {
            CanStart = _ => { calls++; return false; }
        };
        var route = new BotSearchPlan(Source, 100, Target, Other).Then(preferred);
        var board = Board with { Selection = new(HintMsg.AddToHand, 1, 1) };
        BotAction[] cards = [Pick(Target), Pick(Other)];
        Assert.Equal(0, new WindBotPlayer().WithEffectPlans(route).Decide(Board, [Play(Source)])!.Value.Search.Pick(board, cards));
        var player = new WindBotPlayer().WithEffectPlans(route.PlanAhead());
        var decision = player.Decide(Board, [Play(Source)])!.Value;
        Assert.Equal(1, decision.Search.Pick(board, cards));
        Assert.Equal([1], decision.Effect.PickResolution(board, cards, out var next)!.Value);
        Assert.Equal(0, calls);
        Assert.Null(player.Decide(Board with { Hand = [Other] }, [Play(Other)], next));
        Assert.Equal(1, calls);
        Assert.Throws<InvalidOperationException>(() => Next(Source).PlanAhead());
    }

    [Fact]
    public void LateInvalidationCannotReplaceAnAlreadyResolvedContinuation()
    {
        var route = new BotSearchPlan(Source, 100, Target).Then(Next(Target)).OnInterrupted(Next(Other));
        using var match = new WindBotTestMatch(new WindBotPlayer().WithEffectPlans(route), deck: Deck);
        Open(match, Source, Other);
        MoveFromHand(match, Source, 0, CardLocation.SpellZone, 0);
        Activate(match, trigger: CardLocation.SpellZone);
        match.Feed([(byte)GameMessage.Chained, 1]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Search(match, Cost, Target));
        match.Feed([(byte)GameMessage.Move, .. Code(Target), 0, (byte)CardLocation.Deck, 0, 0,
            0, (byte)CardLocation.Hand, 1, (byte)CardPosition.FaceDownDefence, .. Code(0x40)]);
        match.Feed([(byte)GameMessage.ChainSolved, 1]);
        match.Feed([(byte)GameMessage.ChainDisabled, 1]);
        match.Feed([(byte)GameMessage.ChainEnd]);
        byte[] menu = [(byte)GameMessage.SelectIdleCmd, 0, 0, 0, 0, 0, 0, 2,
            .. Code(Other), 0, (byte)CardLocation.Hand, 0, .. Code(123),
            .. Code(Target), 0, (byte)CardLocation.Hand, 1, .. Code(123), 0, 1, 0];
        Assert.Equal((1 << 16) | (int)ClassicIdleCommand.Activate, BinaryPrimitives.ReadInt32LittleEndian(match.Ask(menu)));
    }
}
