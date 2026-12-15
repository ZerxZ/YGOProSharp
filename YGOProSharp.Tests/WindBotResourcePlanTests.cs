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
    public void DiscardPreservesBothTheNextSourceAndItsCostWhilePayingTheCurrentGraveRequirement()
    {
        var next = new BotEffectPlan(Other, CardLocation.Hand, 123, 90,
            BotEffectStep.Discard(Cost), BotEffectStep.Search(Reward));
        var plan = new BotEffectPlan(Source, CardLocation.Hand, 123, 100,
            BotEffectStep.Discard(Other, Cost, Target, 1006).Take(2),
            BotEffectStep.TargetInGrave(Target), BotEffectStep.Search(1007)).Then(next).PlanAhead();
        var board = Board with { Hand = [Source, Other, Cost, Target, 1006], RemainingDeck = Board.RemainingDeck.Add(1007, 1) };
        var intent = new WindBotPlayer().WithEffectPlans(plan).Decide(board, [Play(Source)])!.Value.Effect;
        var pay = board with { Hand = [Other, Cost, Target, 1006], Selection = new(HintMsg.Discard, 2, 2) };
        var pool = pay.Hand.Select(code => Pick(code, CardLocation.Hand)).ToArray();
        Assert.Equal([2, 3], intent.Steps[0].PickMany(pay, pool)!.Value);
        Assert.Equal([0, 2], intent.Steps[0].PickMany(pay, pool[..3])!.Value);
        Assert.Null(intent.Steps[0].PickMany(pay, pool[..2]));
    }

    [Fact]
    public void SearchScoresCompleteCombinationsAndReactsToPublicRisk()
    {
        var next = new BotEffectPlan(Other, CardLocation.Hand, 123, 90,
            BotEffectStep.Discard(Cost), BotEffectStep.Search(Reward)) { Risk = new BotInterruptionRisk(setPenalty: 20) };
        var plan = new BotEffectPlan(Source, CardLocation.Hand, 123, 100, BotEffectStep.Search(Target, Other, Cost).Take(2))
            .Then(next).ThenSummon(new BotSummonPlan(Target, 80)).PlanAhead();
        var step = new WindBotPlayer().WithEffectPlans(plan).Decide(Board, [Play(Source)])!.Value.Effect.Steps[0];
        var board = Board with { Selection = new(HintMsg.AddToHand, 2, 2) };
        BotAction[] pool = [Pick(Cost), Pick(Target), Pick(Other)];
        Assert.Equal([2, 0], step.PickMany(board, pool)!.Value);
        Assert.Equal([1, 2], step.PickMany(board with { OpponentSetSpellCount = 1 }, pool)!.Value);
        Assert.Equal([1, 2], step.PickMany(board with { RemainingDeck = Board.RemainingDeck.Remove(Reward) }, pool)!.Value);
    }

    [Fact]
    public void ReviveReservesTheOtherMonsterForAGraveSummon()
    {
        var plan = new BotEffectPlan(Source, CardLocation.Hand, 123, 100, BotEffectStep.Revive(Other, Target))
            .ThenSummon(new BotSummonPlan(Other, 70, kind: BotActionKind.SpecialSummon, from: CardLocation.Grave))
            .PlanAhead();
        var board = Board with { Graveyard = [Other, Target] };
        var step = new WindBotPlayer().WithEffectPlans(plan).Decide(board, [Play(Source)])!.Value.Effect.Steps[0];
        Assert.Equal(1, step.Pick(board with { Selection = new(HintMsg.SpSummon, 1, 1) },
            [Pick(Other, CardLocation.Grave), Pick(Target, CardLocation.Grave)]));
    }

    [Theory]
    [InlineData(GameMessage.ChainNegated)]
    [InlineData(GameMessage.ChainDisabled)]
    public void InterruptedLinkWaitsForTheRestOfTheChainAndOnlyOffersTheAlternativeOnce(GameMessage interruption)
    {
        var plan = new BotSearchPlan(Source, 100, Target).Then(Next(Target)).OnInterrupted(Next(Other));
        using var match = new WindBotTestMatch(new WindBotPlayer().WithEffectPlans(plan), deck: Deck);
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match, Source, Other));
        MoveFromHand(match, Source, 0, CardLocation.SpellZone, 0);
        Activate(match, trigger: CardLocation.SpellZone);
        match.Feed([(byte)GameMessage.Chained, 1]);
        Activate(match, Target, side: 1, link: 2);
        match.Feed([(byte)GameMessage.ChainSolving, 2]);
        match.Feed([(byte)interruption, 1]);
        Assert.Equal(0, Search(match, Cost, Target));
        match.Feed([(byte)GameMessage.ChainSolved, 2]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        match.Feed([(byte)GameMessage.ChainSolved, 1]);
        match.Feed([(byte)GameMessage.ChainEnd]);
        Assert.Equal((int)ClassicIdleCommand.Activate, Idle(match, Other, CardLocation.Hand));
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Idle(match, Other, CardLocation.Hand));
    }

    [Theory]
    [InlineData("different")]
    [InlineData("retry")]
    [InlineData("phase")]
    [InlineData("missing end")]
    [InlineData("source mismatch")]
    public void UnconfirmedOrExpiredInterruptionsDoNotStartAnAlternative(string reason)
    {
        var plan = new BotSearchPlan(Source, 100, Target).OnInterrupted(Next(Other));
        using var match = new WindBotTestMatch(new WindBotPlayer().WithEffectPlans(plan), deck: Deck);
        Open(match, Source, Other);
        MoveFromHand(match, Source, 0, CardLocation.SpellZone, 0);
        Activate(match, reason == "source mismatch" ? Cost : Source, trigger: CardLocation.SpellZone);
        match.Feed([(byte)GameMessage.Chained, 1]);
        match.Feed([(byte)GameMessage.ChainDisabled, (byte)(reason == "different" ? 2 : 1)]);
        if (reason != "missing end")
            match.Feed([(byte)GameMessage.ChainEnd]);
        if (reason == "retry")
        {
            match.Feed([(byte)GameMessage.Retry]);
            Assert.Empty(match.Bot.DrainCtosPackets());
        }
        if (reason == "phase")
            match.Feed([(byte)GameMessage.NewPhase, .. Code((int)DuelPhase.Main2)[..2]]);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Idle(match, Other, CardLocation.Hand));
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

    [Fact]
    public void StandaloneInterruptionOffersOnlyTheConfiguredBackupAndRequiresItsSource()
    {
        var plan = new BotSearchPlan(Source, 100, Target).SummonOnInterrupted(new BotSummonPlan(Other, 55));
        var player = new WindBotPlayer().WithEffectPlans(plan);
        var fallback = player.Decide(Board, [Play(Source)])!.Value.Effect.Interrupted;
        var action = new BotAction(BotActionKind.Summon, Other) { Location = CardLocation.Hand, IsOpponent = false };
        Assert.Null(player.Decide(Board, [action], fallback));
        var after = Board with { Hand = [Other] };
        Assert.Equal(55, player.Decide(after, [action], fallback)!.Value.Score);
        Assert.Null(player.Decide(after with { Turn = 2 }, [action], fallback));
    }
}
