using System.Collections.Immutable;
using WindBot;
using WindBot.Game.AI;
using CardId = WindBot.Game.AI.Decks.YubelExecutor.CardId;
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
    public void PreflightReservesTheSourceAndRequiresBothCostAndPayoff()
    {
        var board = new BotObservation(2, DuelPhase.Main1, 8000, 8000, [Source], 5, [], [])
        {
            IsMyTurn = true,
            RemainingDeck = ImmutableDictionary<int, int>.Empty.Add(Target, 1)
        };
        var action = new BotAction(BotActionKind.Activate, Source, Description: 123)
            { Location = CardLocation.Hand, IsOpponent = false };
        var strategy = new WindBotPlayer().WithEffectPlans(new BotEffectPlan(Source, CardLocation.Hand, 123,
            300, BotEffectStep.Discard(Source, Cost), BotEffectStep.Search(Target)) { CanStart = b => b.Turn > 1 });
        Assert.Null(strategy.Decide(board, [action]));
        board = board with { Hand = [Source, Source] };
        Assert.Null(strategy.Decide(board with { Turn = 1 }, [action]));
        Assert.Null(strategy.Decide(board with { RemainingDeck = ImmutableDictionary<int, int>.Empty }, [action]));
        Assert.Null(strategy.Decide(board with { Hand = [Source, Cost, Target] }, [action]));
        Assert.Null(strategy.Decide(board, [action with { Description = 124 }]));
        Assert.Null(strategy.Decide(board, [action with { IsOpponent = true }]));
        var choice = strategy.Decide(board, [action])!.Value;
        Assert.Null(choice.Search);
        Assert.Equal([Source], choice.Effect.Steps[0].Targets);
        Assert.Equal([Target], choice.Effect.Steps[1].Targets);
        var candidate = new BotAction(BotActionKind.SelectCard, Source) { IsOpponent = false, Location = CardLocation.Hand };
        var step = choice.Effect.Steps[0];
        var paying = board with { Selection = new(HintMsg.Discard, 1, 1) };
        Assert.Null(step.Pick(paying with { Selection = new(HintMsg.Discard, 1, 2) }, [candidate]));
        Assert.Null(step.Pick(paying with { Selection = new(HintMsg.Discard, 1, 1, Stepwise: true) }, [candidate]));
        Assert.Null(step.Pick(paying, [candidate with { IsOpponent = true }]));
        Assert.Equal(1, step.Pick(paying, [candidate with { CardCode = null }, candidate]));
    }

    [Fact]
    public void InvalidStepOrderOrAmbiguousFieldEffectIsRejected()
    {
        var cost = BotEffectStep.Discard(Cost);
        var target = BotEffectStep.TargetInGrave(Target);
        var search = BotEffectStep.Search(Other);
        Assert.Throws<ArgumentException>(() => new BotEffectPlan(Source, CardLocation.SpellZone, null, 1, cost));
        Assert.Throws<ArgumentException>(() => new BotEffectPlan(Source, CardLocation.Hand, 123, 1, search, cost));
        Assert.Throws<ArgumentException>(() => new BotEffectPlan(Source, CardLocation.Hand, 123, 1, target, target));
        Assert.Throws<ArgumentException>(() => BotEffectStep.Revive());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ActivationStepsStaySeparateFromResolutionAcrossAnotherChainLink(bool costBeforeChain)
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
        match.Feed([(byte)GameMessage.ChainSolving, 2]);
        Assert.Equal(0, Search(match));
        match.Feed([(byte)GameMessage.ChainSolved, 2]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Search(match));
        Assert.Equal(0, Search(match));
        Assert.Equal(2, match.Legacy.Selections);
    }

    [Theory]
    [InlineData(CardLocation.Hand, HintMsg.ToGrave, Cost)]
    [InlineData(CardLocation.Grave, HintMsg.Discard, Cost)]
    [InlineData(CardLocation.Hand, HintMsg.Discard, Target)]
    public void WrongCostPromptAbandonsAllRemainingSteps(CardLocation zone, int hint, int second)
    {
        using var match = new WindBotTestMatch(Strategy, deck: Deck);
        Start(match);
        Activate(match);
        Assert.Equal(0, Select(match, zone, hint, Other, second));
        Assert.Equal(0, Discard(match));
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(match));
        Assert.Equal(3, match.Legacy.Selections);
    }

    [Fact]
    public void MissingCostOrLegacyPreselectionPreventsPlannedResolution()
    {
        using var missing = new WindBotTestMatch(Strategy, deck: Deck);
        Start(missing);
        Activate(missing);
        missing.Feed([(byte)GameMessage.Chained, 1]);
        Assert.Equal(0, Discard(missing));
        missing.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(missing));

        using var queued = new WindBotTestMatch(Strategy, deck: Deck);
        Start(queued);
        Activate(queued);
        queued.Legacy.AI.SelectCard(Other);
        Assert.Equal(0, Discard(queued));
        Assert.False(queued.Legacy.AI.HaveSelectedCards());
        queued.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(queued));
    }

    [Theory]
    [InlineData(0, 123, 1)]
    [InlineData(0, 124, 0)]
    [InlineData(1, 123, 0)]
    public void PreChainPaymentDoesNotBypassConfirmation(byte side, int description, byte slot)
    {
        using var match = new WindBotTestMatch(Strategy, deck: Deck);
        Start(match);
        Assert.Equal(1, Discard(match));
        Activate(match, side: side, desc: description, trigger: CardLocation.SpellZone, slot: slot);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(match));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(1, 2)]
    public void InconsistentLinkNumbersCancelThePlan(byte chaining, byte chained)
    {
        using var match = new WindBotTestMatch(Strategy, deck: Deck);
        Start(match);
        Assert.Equal(1, Discard(match));
        Activate(match, link: chaining);
        match.Feed([(byte)GameMessage.Chained, chained]);
        match.Feed([(byte)GameMessage.ChainSolving, chaining]);
        Assert.Equal(0, Search(match));
    }

    [Fact]
    public void MissingPayoffAfterPaymentCannotBeUsedOnALaterSelection()
    {
        using var match = new WindBotTestMatch(Strategy, deck: Deck);
        Start(match);
        Activate(match);
        Assert.Equal(1, Discard(match));
        match.Feed([(byte)GameMessage.Chained, 1]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(match, Other, Cost));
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

    [Fact]
    public void SpiritGatesOnlyDiscardsARevivalTargetWhenTheGraveIsEmpty()
    {
        const int gates = CardId.SPIRIT_GATES, spirit = CardId.SPIRIT_OF_YUBEL, other = CardId.FIENDSMITHS_PARADISE;
        var player = YubelStrategy.Create().WithEffectPlans(YubelStrategy.SpiritGatesRevival(123));
        var board = new BotObservation(1, DuelPhase.Main1, 8000, 8000, [other], 5, [], [])
            { IsMyTurn = true, SpellsAndTraps = [gates] };
        var action = new BotAction(BotActionKind.Activate, gates, Description: 123)
            { Location = CardLocation.SpellZone, IsOpponent = false };
        Assert.Null(player.Decide(board, [action]));
        Assert.Null(player.Decide(board with { Graveyard = [spirit] }, [action with { Description = 124 }]));
        Assert.Equal([other], player.Decide(board with { Graveyard = [spirit] }, [action])!.Value.Effect.Steps[0].Targets);
        var intent = player.Decide(board with { Hand = [other, spirit] }, [action])!.Value.Effect;
        Assert.Equal([spirit], intent.Steps[0].Targets);

        var deck = new YdkDeckData("test", [gates, other, spirit, Other], [], [], []);
        using var match = new WindBotTestMatch(player, deck: deck);
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
        match.Feed([(byte)GameMessage.Draw, 0, 4, .. Code(gates), .. Code(other), .. Code(spirit), .. Code(Other)]);
        MoveFromHand(match, gates, 0, CardLocation.SpellZone, 0);
        MoveFromHand(match, Other, 2, CardLocation.Grave, 0);
        Assert.Equal((int)ClassicIdleCommand.Activate, Idle(match, gates, CardLocation.SpellZone));
        Activate(match, gates, trigger: CardLocation.SpellZone);
        Assert.Equal(1, Select(match, CardLocation.Hand, HintMsg.Discard, other, spirit));
        MoveFromHand(match, spirit, 1, CardLocation.Grave, 1);
        match.Feed([(byte)GameMessage.Chained, 1]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Select(match, CardLocation.Grave, HintMsg.SpSummon, Other, spirit));
        Assert.Equal(0, match.Legacy.Selections);
    }
}
