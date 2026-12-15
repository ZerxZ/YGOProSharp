using System.Collections.Immutable;
using WindBot;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotContinuationTests
{
    private const int Reward = 1004;
    private static readonly YdkDeckData Deck = new("test", [Source, Other, Target, Reward, 1005], [], [], []);
    private static readonly BotEffectPlan Next = new(Other, CardLocation.Hand, 123, 80, BotEffectStep.Search(Reward));
    private static readonly BotSearchPlan Opener = new(Source, 100, Target);
    private static readonly WindBotPlayer Strategy = new WindBotPlayer().WithEffectPlans(Opener.Then(Next));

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

    [Fact]
    public void MissingResultDoesNotUnlockAnAlreadyAvailableCard()
    {
        using var match = new WindBotTestMatch(Strategy, deck: Deck);
        ResolveSearch(match);
        EndChain(match);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Idle(match, Other, CardLocation.Hand));
        ReceiveTarget(match);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Idle(match, Other, CardLocation.Hand));
    }

    [Fact]
    public void DrawingTheSameCodeDoesNotConfirmTheSearch()
    {
        using var match = new WindBotTestMatch(Strategy, deck: Deck);
        ResolveSearch(match);
        match.Feed([(byte)GameMessage.Draw, 0, 1, .. Code(Target)]);
        EndChain(match);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Idle(match, Other, CardLocation.Hand));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EverySelectedCopyMustMoveDuringResolution(bool bothArrived)
    {
        var step = BotEffectStep.Search(Target).TakeBetween(1, 3);
        var plan = new BotEffectPlan(Source, CardLocation.Hand, 123, 100, step).Then(Next);
        var deck = Deck with { Main = [Source, Other, Target, Target, Reward] };
        using var match = new WindBotTestMatch(new WindBotPlayer().WithEffectPlans(plan), deck: deck);
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match, Source, Other));
        MoveFromHand(match, Source, 0, CardLocation.SpellZone, 0);
        Activate(match, trigger: CardLocation.SpellZone);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(HintMsg.AddToHand)]);
        var choice = match.Ask([(byte)GameMessage.SelectCard, 0, 0, 1, 3, 3,
            .. Code(Target), 0, (byte)CardLocation.Deck, 0, 0,
            .. Code(Reward), 0, (byte)CardLocation.Deck, 2, 0,
            .. Code(Target), 0, (byte)CardLocation.Deck, 1, 0]);
        Assert.Equal([2, 0, 2], choice);
        ReceiveTarget(match);
        if (bothArrived)
            ReceiveTarget(match, 2);
        else
            match.Feed([(byte)GameMessage.Draw, 0, 1, .. Code(Target)]);
        EndChain(match);
        var expected = bothArrived ? ClassicIdleCommand.Activate : ClassicIdleCommand.EndPhase;
        Assert.Equal((int)expected, Idle(match, Other, CardLocation.Hand));
    }

    [Theory]
    [InlineData(GameMessage.ChainDisabled)]
    [InlineData(GameMessage.ChainNegated)]
    [InlineData(GameMessage.ChainEnd)]
    [InlineData(GameMessage.ChainSolved)]
    [InlineData(GameMessage.NewPhase)]
    [InlineData(GameMessage.NewTurn)]
    [InlineData(GameMessage.Retry)]
    public void InterruptedSequenceReplansFromRootActions(GameMessage interruption)
    {
        var fallback = new BotEffectPlan(Target, CardLocation.Hand, 123, 50, BotEffectStep.Search(Reward));
        using var match = new WindBotTestMatch(Strategy.WithEffectPlans(fallback), deck: Deck);
        ResolveSearch(match);
        ReceiveTarget(match);
        switch (interruption)
        {
            case GameMessage.ChainEnd: // 缺少本环 SOLVED
                match.Feed([(byte)GameMessage.ChainEnd]);
                break;
            case GameMessage.ChainSolved: // 缺少 CHAIN_END
                match.Feed([(byte)GameMessage.ChainSolved, 1]);
                break;
            case GameMessage.NewPhase:
                EndChain(match);
                match.Feed([(byte)GameMessage.NewPhase, .. Code((int)DuelPhase.Main2)[..2]]);
                break;
            case GameMessage.NewTurn:
                EndChain(match);
                match.Feed([(byte)GameMessage.NewTurn, 0]);
                match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
                break;
            case GameMessage.Retry:
                // 已收到入手移动，迟到的重试必须清空计划，不能再提交上一轮的选卡。
                match.Feed([(byte)GameMessage.Retry]);
                Assert.Empty(match.Bot.DrainCtosPackets());
                EndChain(match);
                break;
            default:
                match.Feed([(byte)interruption, 1]);
                EndChain(match);
                break;
        }
        byte[] answer = match.Ask([(byte)GameMessage.SelectIdleCmd, 0, 0, 0, 0, 0, 0, 2,
            .. Code(Other), 0, (byte)CardLocation.Hand, 0, .. Code(123),
            .. Code(Target), 0, (byte)CardLocation.Hand, 1, .. Code(123), 0, 1, 0]);
        Assert.Equal((1 << 16) | (int)ClassicIdleCommand.Activate, BinaryPrimitives.ReadInt32LittleEndian(answer));
    }

    [Fact]
    public void PreviewOrAnotherSessionCannotBorrowTheContinuation()
    {
        using var active = new WindBotTestMatch(Strategy, deck: Deck);
        using var preview = new WindBotTestMatch(Strategy, _ => { }, deck: Deck);
        using var separate = new WindBotTestMatch(Strategy, deck: Deck);
        ResolveSearch(active);
        ReceiveTarget(active);
        EndChain(active);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Open(preview, Source, Other));
        Activate(preview);
        preview.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(preview, Reward, Target));
        EndChain(preview);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Open(separate, Other, Target));
        Assert.Equal((int)ClassicIdleCommand.Activate, Idle(active, Other, CardLocation.Hand));
        MoveFromHand(active, Other, 0, CardLocation.SpellZone, 1);
        Activate(active, Other, trigger: CardLocation.SpellZone, slot: 1);
        active.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Search(active, 1005, Reward));
    }

    [Fact]
    public void StandaloneRevivalRequiresTheWholeGainAndCanYieldToAHigherScoredAction()
    {
        var monster = new BotMonster(Target, 0, 0, CardPosition.FaceUpAttack);
        var board = new BotObservation(1, DuelPhase.Main1, 8000, 8000, [Source, Other], 4, [monster], [])
        {
            IsMyTurn = true,
            Graveyard = [Target, Target],
            RemainingDeck = ImmutableDictionary<int, int>.Empty.Add(Reward, 1)
        };
        var revive = new BotEffectPlan(Source, CardLocation.Hand, 123, 100, BotEffectStep.Revive(Target).Take(2));
        var player = new WindBotPlayer((_, action) => action.Kind == BotActionKind.Summon ? 200 : null)
            .WithEffectPlans(revive.Then(Next));
        var start = new BotAction(BotActionKind.Activate, Source, Description: 123)
            { IsOpponent = false, Location = CardLocation.Hand };
        var intent = player.Decide(board, [start])!.Value.Effect;
        var card = new BotAction(BotActionKind.SelectCard, Target) { IsOpponent = false, Location = CardLocation.Grave };
        var selecting = board with { Selection = new(HintMsg.SpSummon, 2, 2) };
        Assert.Equal([0, 1], intent.PickResolution(selecting, [card, card], out var next)!.Value);

        var follow = start with { CardCode = Other };
        var partial = board with { Hand = [Other], Monsters = [monster, monster] };
        var complete = partial with { Monsters = [monster, monster, monster], Graveyard = [] };
        Assert.Null(player.Decide(partial, [follow], next));
        Assert.Null(player.Decide(complete with { Phase = DuelPhase.Main2 }, [follow], next));
        Assert.Null(player.Decide(complete with { Turn = 2 }, [follow], next));
        Assert.Null(player.Decide(complete with { RemainingDeck = ImmutableDictionary<int, int>.Empty }, [follow], next));
        Assert.Null(player.Decide(complete, [follow]));
        Assert.Equal(80, player.Decide(complete, [follow], next)!.Value.Score);
        Assert.Equal(1, player.Decide(complete, [follow, new(BotActionKind.Summon)], next)!.Value.ActionIndex);
        Assert.Throws<ArgumentException>(() => revive.Then());
        Assert.Throws<InvalidOperationException>(() =>
            new BotEffectPlan(Source, CardLocation.Hand, 123, 100, BotEffectStep.Discard(Other)).Then(Next));
    }
}
