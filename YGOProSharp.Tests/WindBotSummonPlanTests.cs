using System.Collections.Immutable;
using WindBot;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotSummonPlanTests
{
    private static readonly BotObservation Board = new(1, DuelPhase.Main1, 8000, 8000, [Source, Other], 0, [], [])
    {
        IsMyTurn = true,
        RemainingDeck = ImmutableDictionary<int, int>.Empty.Add(Target, 1)
    };

    private static readonly BotAction Summon = new(BotActionKind.Summon, Source)
        { Location = CardLocation.Hand, IsOpponent = false };
    private static readonly BotEffectPlan Trigger = new(Source, CardLocation.MonsterZone, 456, 90,
        BotEffectStep.Search(Target));

    [Fact]
    public void StandaloneSummonAndTriggerUseTheLiveMenuAndOnlyTheCorrectSlot()
    {
        var plan = new BotSummonPlan(Source, 80, Trigger) { CanStart = board => board.Hand.Contains(Other) };
        var original = new WindBotPlayer();
        var player = original.WithSummonPlans(plan);
        Assert.Null(original.Decide(Board, [Summon]));
        Assert.Null(player.Decide(Board with { IsMyTurn = false }, [Summon]));
        Assert.Null(player.Decide(Board with { Hand = [Source] }, [Summon]));
        Assert.Null(player.Decide(Board with { Hand = [Other] }, [Summon]));
        Assert.Null(player.Decide(Board with { Phase = DuelPhase.End }, [Summon]));
        Assert.Null(player.Decide(Board, [Summon with { IsOpponent = true }, Summon with { Location = CardLocation.Grave }]));
        var choice = player.Decide(Board, [Summon with { Kind = BotActionKind.SpecialSummon }, Summon])!.Value;
        Assert.Equal(1, choice.ActionIndex);
        Assert.Same(plan, choice.Summon);
        Assert.Null(choice.Effect);

        var monster = new BotMonster(Source, 1200, 0, CardPosition.FaceUpAttack);
        var board = Board with { Hand = [Other], Monsters = [monster, monster], Chain = new(0, true, 0, null) };
        var action = new BotAction(BotActionKind.Chain, Source, Description: 456)
            { Location = CardLocation.MonsterZone, IsOpponent = false, MonsterSlot = 2 };
        Assert.Null(player.Decide(board, [action]));
        var decision = player.DecideTrigger(board, [
            action with { MonsterSlot = 1 }, action with { Description = 123 }, action], choice.Summon, 2)!.Value;
        Assert.Equal(2, decision.ActionIndex);
        Assert.Equal(456, decision.Effect.Description);
        Assert.Null(player.DecideTrigger(board with { RemainingDeck = ImmutableDictionary<int, int>.Empty },
            [action], plan, 2));
        Assert.Null(player.DecideTrigger(board, [action with { IsOpponent = true }], plan, 2));
        Assert.Null(player.DecideTrigger(board, [action with { Description = 221 }], plan, 2));
        var selection = board with { Selection = new(HintMsg.AddToHand, 1, 1) };
        var card = new BotAction(BotActionKind.SelectCard, Target) { IsOpponent = false, Location = CardLocation.Deck };
        Assert.Equal([1], decision.Effect.PickResolution(selection, [card with { CardCode = Other }, card], out _)!.Value);
    }
}
