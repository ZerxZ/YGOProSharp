using System.Collections.Immutable;
using WindBot;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotMultiSelectionTests
{
    private const int Cost = 1004;
    private static readonly BotObservation Board = new(1, DuelPhase.Main1, 8000, 8000,
        [Source], 5, [], []) { IsMyTurn = true };
    private static readonly BotAction ActivateSpell = new(BotActionKind.Activate, Source, Description: 123)
        { Location = CardLocation.Hand, IsOpponent = false };

    private static BotAction Card(int code, CardLocation location) =>
        new(BotActionKind.SelectCard, code) { Location = location, IsOpponent = false };

    private static WindBotPlayer Plan(params BotEffectStep[] steps) =>
        new WindBotPlayer().WithEffectPlans(new BotEffectPlan(Source, CardLocation.Hand, 123, 100, steps));

    [Fact]
    public void MultipleCopiesUseDifferentIndicesAndRespectTheOriginalPrompt()
    {
        var two = BotEffectStep.Search(Target, Other).Take(2);
        var board = Board with { Selection = new(HintMsg.AddToHand, 2, 2) };
        var target = Card(Target, CardLocation.Deck);
        BotAction[] cards =
        [
            target with { IsOpponent = true }, Card(Other, CardLocation.Deck),
            target with { CardCode = null }, target, target with { Location = CardLocation.Hand }, target
        ];
        Assert.Equal([3, 5], two.PickMany(board, cards)!.Value);
        Assert.Equal([3, 1], two.Take(2, distinctCodes: true).PickMany(board, cards)!.Value);
        Assert.Null(two.Pick(board, cards));
        Assert.Null(two.PickMany(board with { Hand = [Target] }, cards));
        Assert.Null(two.PickMany(board with { Selection = new(HintMsg.AddToHand, 1, 2) }, cards));
        Assert.Null(two.PickMany(board with { Selection = new(HintMsg.AddToHand, 2, 2, Stepwise: true) }, cards));
        Assert.Throws<ArgumentOutOfRangeException>(() => two.Take(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => two.Take(64));
        Assert.Throws<InvalidOperationException>(() => BotEffectStep.Discard(Cost).Optional(456));
        Assert.Throws<ArgumentOutOfRangeException>(() => two.Optional(30));
    }

    [Fact]
    public void PreflightCountsCopiesReservesTheActivationAndHonorsDifferentNames()
    {
        var board = Board with { Hand = [Source, Cost], RemainingDeck = ImmutableDictionary<int, int>.Empty.Add(Target, 2) };
        var two = BotEffectStep.Search(Target, Other).Take(2);
        Assert.Null(Plan(two.Take(2, distinctCodes: true)).Decide(board, [ActivateSpell]));
        var choice = Plan(two).Decide(board, [ActivateSpell])!.Value;
        Assert.Null(choice.Search);
        Assert.Equal(2, Assert.Single(choice.Effect.Steps).Count);
        var plan = Plan(BotEffectStep.Discard(Source, Cost).Take(2), two);
        Assert.Null(plan.Decide(board, [ActivateSpell]));
        Assert.NotNull(plan.Decide(board with { Hand = [Source, Cost, Source] }, [ActivateSpell]));
        Assert.Null(plan.Decide(board with { Hand = [Source, Cost, Cost], RemainingDeck = board.RemainingDeck.SetItem(Target, 1) },
            [ActivateSpell]));
    }

    [Fact]
    public void DiscardLeavesEnoughTargetsForBothGraveStepsEvenWhenTheMenuChanges()
    {
        // 需要两种不同的对象与两张可苏生卡。单纯取优先级前两张不能同时满足两项条件。
        var discard = BotEffectStep.Discard(Other, Target, Cost).Take(2);
        var target = BotEffectStep.TargetInGrave(Other, Target, Cost).Take(2, distinctCodes: true);
        var revive = BotEffectStep.Revive(Target, Cost).Take(2);
        var player = Plan(discard, target, revive);
        var board = Board with { Hand = [Source, Other, Target, Target, Cost] };
        var step = player.Decide(board, [ActivateSpell])!.Value.Effect.Steps[0];
        var paying = board with { Selection = new(HintMsg.Discard, 2, 2) };
        var cards = new[] { Other, Target, Cost, Target }.Select(id => Card(id, CardLocation.Hand)).ToArray();
        Assert.Equal([1, 2], step.PickMany(paying, cards)!.Value);
        Assert.Null(step.PickMany(paying, [cards[0], cards[1], cards[3]]));
        Assert.Null(player.Decide(board with { Hand = [Source, Other, Target, Target] }, [ActivateSpell]));
        var existing = player.Decide(board with { Graveyard = [Target] }, [ActivateSpell])!.Value.Effect.Steps[0];
        Assert.Equal([0, 1], existing.PickMany(paying with { Graveyard = [Target] }, cards)!.Value);
    }

    [Fact]
    public void MultiDiscardCanServeOverlappingRequirementsWithoutCountingTheSameCopyTwice()
    {
        var cost = BotEffectStep.Discard(Other, Cost, Target).Take(2, distinctCodes: true);
        var player = Plan(cost, BotEffectStep.TargetInGrave(Target, Other).Take(2), BotEffectStep.Revive(Target, Cost).Take(2));
        var board = Board with { Hand = [Source, Other, Target, Cost] };
        Assert.Null(player.Decide(board, [ActivateSpell]));
        board = board with { Graveyard = [Other] };
        var step = player.Decide(board, [ActivateSpell])!.Value.Effect.Steps[0];
        var cards = new[] { Target, Other, Cost }.Select(id => Card(id, CardLocation.Hand)).ToArray();
        Assert.Equal([2, 0], step.PickMany(board with { Selection = new(HintMsg.Discard, 2, 2) }, cards)!.Value);
    }

    [Fact]
    public void PriorityChoiceMatchesExhaustivePairsForDuplicateAndOverlappingCodes()
    {
        // 小手牌直接枚举合法组合，独立校验正式算法的可行性判断和优先级。
        int[] hand = [Other, Other, Cost, Cost, Target, Target];
        var cards = hand.Select(code => Card(code, CardLocation.Hand)).ToArray();
        for (int mask = 0; mask < 8; mask++)
        {
            bool distinctCost = (mask & 1) != 0;
            bool distinctTarget = (mask & 2) != 0;
            bool distinctRevive = (mask & 4) != 0;
            var player = Plan(BotEffectStep.Discard(Other, Cost, Target).Take(2, distinctCost),
                BotEffectStep.TargetInGrave(Other, Cost).Take(2, distinctTarget),
                BotEffectStep.Revive(Cost, Target).Take(2, distinctRevive));

            foreach (int[] grave in new int[][] { [], [Other], [Cost], [Target], [Cost, Cost], [Other, Target] })
            {
                var board = Board with { Hand = [Source, .. hand], Graveyard = [.. grave] };
                int[]? expected = (from i in Enumerable.Range(0, hand.Length)
                                   from j in Enumerable.Range(i + 1, hand.Length - i - 1)
                                   where !distinctCost || hand[i] != hand[j]
                                   let after = grave.Append(hand[i]).Append(hand[j])
                                   where (distinctTarget ? after.Distinct() : after).Count(id => id != Target) >= 2
                                   where (distinctRevive ? after.Distinct() : after).Count(id => id != Other) >= 2
                                   select new[] { i, j }).FirstOrDefault();
                var result = player.Decide(board, [ActivateSpell]);
                if (expected == null)
                {
                    Assert.Null(result);
                    continue;
                }
                var step = result!.Value.Effect.Steps[0];
                var paying = board with { Selection = new(HintMsg.Discard, 2, 2) };
                Assert.Equal(expected, step.PickMany(paying, cards)!.Value);
            }
        }
    }

    [Theory]
    [InlineData(0, 3, 3)]
    [InlineData(1, 2, 2)]
    [InlineData(2, 2, 2)]
    [InlineData(3, 5, 3)]
    public void RangeRespectsPromptAndActualTargets(int min, int max, int expected)
    {
        var step = BotEffectStep.Search(Target, Other).TakeBetween(1, 4);
        var board = Board with { Selection = new(HintMsg.AddToHand, min, max) };
        var target = Card(Target, CardLocation.Deck);
        BotAction[] cards = [Card(Other, CardLocation.Deck), target, target, target with { IsOpponent = true }];
        Assert.Equal(new[] { 1, 2, 0 }.Take(expected), step.PickMany(board, cards)!.Value);
    }

    [Fact]
    public void RangeNeverMakesFixedOrStepwisePromptsAmbiguous()
    {
        var fixedStep = BotEffectStep.Search(Target, Other).Take(2);
        var step = fixedStep.TakeBetween(1, 3, preferred: 2, distinctCodes: true);
        var target = Card(Target, CardLocation.Deck);
        BotAction[] cards = [target, target, Card(Other, CardLocation.Deck)];
        var board = Board with { Selection = new(HintMsg.AddToHand, 1, 3) };
        Assert.Null(fixedStep.PickMany(board, cards));
        Assert.Equal([0, 2], step.PickMany(board, cards)!.Value);
        Assert.Equal([0], step.PickMany(board, [target, target])!.Value);
        Assert.Null(step.PickMany(board with { Selection = new(HintMsg.AddToHand, 3, 3) }, cards));
        Assert.Null(step.PickMany(board with { Selection = new(HintMsg.AddToHand, 4, 5) }, cards));
        Assert.Null(step.PickMany(board with { Selection = new(HintMsg.AddToHand, 1, 3, Stepwise: true) }, cards));
        Assert.Throws<ArgumentOutOfRangeException>(() => step.TakeBetween(2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => step.TakeBetween(0, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => step.TakeBetween(1, 64));
        Assert.Throws<ArgumentOutOfRangeException>(() => step.TakeBetween(1, 2, preferred: 3));
    }

    [Fact]
    public void RangePreflightUsesMinimumForOptionalSearchAndRequiresAnAvailableCopy()
    {
        var player = Plan(BotEffectStep.Search(Target).TakeBetween(1, 3).Optional(456));
        var board = Board with { RemainingDeck = ImmutableDictionary<int, int>.Empty.Add(Target, 1) };
        var choice = player.Decide(board, [ActivateSpell])!.Value;
        Assert.Null(choice.Search);
        Assert.True(player.DecideOptional(board, choice.Effect, 456));
        Assert.False(player.DecideOptional(Board, choice.Effect, 456));
        Assert.Null(player.Decide(Board, [ActivateSpell]));
    }

    [Fact]
    public void FlexibleDiscardPaysOnlyWhatTheLaterStepsRequire()
    {
        var discard = BotEffectStep.Discard(Other, Cost, Target).TakeBetween(1, 3);
        var player = Plan(discard, BotEffectStep.TargetInGrave(Cost, Target).Take(2, distinctCodes: true),
            BotEffectStep.Revive(Target).TakeBetween(1, 2));
        var board = Board with { Hand = [Source, Other, Target, Cost] };
        var step = player.Decide(board, [ActivateSpell])!.Value.Effect.Steps[0];
        var paying = board with { Selection = new(HintMsg.Discard, 1, 3) };
        var cards = new[] { Other, Target, Cost }.Select(code => Card(code, CardLocation.Hand)).ToArray();
        Assert.Equal([2, 1], step.PickMany(paying, cards)!.Value);
        Assert.Null(step.PickMany(paying with { Selection = new(HintMsg.Discard, 1, 1) }, cards));
        Assert.Null(step.PickMany(paying, [cards[0], cards[2]]));
        var cheaper = player.Decide(board with { Graveyard = [Cost] }, [ActivateSpell])!.Value.Effect.Steps[0];
        Assert.Equal([1], cheaper.PickMany(paying, cards)!.Value);
        Assert.Equal([0, 2, 1], cheaper.PickMany(paying with { Selection = new(HintMsg.Discard, 3, 3) }, cards)!.Value);
    }

    [Fact]
    public void SelectionLimitFitsOneClassicResponse()
    {
        var cards = Enumerable.Repeat(Card(Other, CardLocation.Grave), 63).ToArray();
        var board = Board with { Selection = new(HintMsg.SpSummon, 63, 63) };
        Assert.Equal(Enumerable.Range(0, 63), BotEffectStep.Revive(Other).Take(63).PickMany(board, cards)!.Value);
    }
}
