using System.Collections.Immutable;
using WindBot;
using WindBot.Game.AI;
using CardId = WindBot.Game.AI.Decks.YubelExecutor.CardId;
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

    [Theory]
    [InlineData(CardLocation.Hand)]
    [InlineData(CardLocation.Grave)]
    [InlineData(CardLocation.Extra)]
    public void SpecialSummonRequiresAnExplicitMatchingSource(CardLocation from)
    {
        var special = new BotSummonPlan(Source, 100, kind: BotActionKind.SpecialSummon, from: from);
        var player = new WindBotPlayer().WithSummonPlans(special);
        var board = Board with { Graveyard = [Source] };
        var action = Summon with { Kind = BotActionKind.SpecialSummon, Location = from };
        Assert.Same(special, player.Decide(board, [action])!.Value.Summon);
        Assert.Null(player.Decide(board, [Summon, action with { Location = CardLocation.Deck }]));
        if (from != CardLocation.Extra)
            Assert.Null(player.Decide(board with { Hand = [], Graveyard = [] }, [action]));
    }

    [Fact]
    public void YubelStarterIsOptInAndSearchesForTheMissingPiece()
    {
        const int monster = CardId.DARK_BECKONING_BEAST;
        var board = Board with
        {
            Hand = [monster],
            RemainingDeck = ImmutableDictionary<int, int>.Empty
                .Add(CardId.SPIRIT_GATES, 1).Add(CardId.CHAOS_SUMMONING_BEAST, 1)
        };
        var summon = Summon with { CardCode = monster };
        var original = YubelStrategy.Create();
        Assert.Null(original.Decide(board, [summon]));
        var player = original.WithSummonPlans(YubelStrategy.DarkBeckoningBeast(456));
        var plan = player.Decide(board, [summon])!.Value.Summon;
        var field = board with { Hand = [], Monsters = [new(monster, 0, 0, CardPosition.FaceUpAttack)],
            Chain = new(0, true, 0, null) };
        var effect = new BotAction(BotActionKind.Chain, monster, Description: 456)
            { Location = CardLocation.MonsterZone, IsOpponent = false, MonsterSlot = 1 };
        Assert.Equal(CardId.SPIRIT_GATES, Pick(field));
        Assert.Equal(CardId.CHAOS_SUMMONING_BEAST, Pick(field with { SpellsAndTraps = [CardId.SPIRIT_GATES] }));

        int Pick(BotObservation current) =>
            player.DecideTrigger(current, [effect], plan, 1)!.Value.Effect.Steps[0].Targets[0];
    }

    [Fact]
    public void InvalidSourcesAndUnboundTriggerDescriptionsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BotSummonPlan(Source, 0, from: CardLocation.Extra));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BotSummonPlan(Source, 0, kind: BotActionKind.Activate));
        Assert.Throws<ArgumentException>(() => new BotSummonPlan(Other, 0, Trigger));
        Assert.Throws<ArgumentException>(() =>
            new BotEffectPlan(Source, CardLocation.MonsterZone, null, 90, BotEffectStep.Search(Target)));
        Assert.Throws<ArgumentException>(() => Trigger.ThenSummon());
        Assert.Throws<ArgumentOutOfRangeException>(() => new BotInterruptionRisk(handPenalty: -1));
        Assert.Throws<ArgumentException>(() => new BotInterruptionRisk(visiblePenalty: 5));
        Assert.Throws<ArgumentException>(() => new WindBotPlayer().DecideTrigger(
            Board with { Chain = new(0, false, 1, true) }, [new(BotActionKind.PassChain)], new(Source, 100, Trigger), 0));
    }

    [Fact]
    public void PenaltiesApplyOncePerSignalAndCanChangeTheBestLine()
    {
        var risk = new BotInterruptionRisk(5, 10, 30, Other, Target);
        var plan = new BotSummonPlan(Source, 100) { Risk = risk };
        var alternative = new BotSearchPlan(Other, 70, Target);
        var player = new WindBotPlayer().WithSummonPlans(plan).WithSearchPlans(alternative);
        var activate = new BotAction(BotActionKind.Activate, Other, Description: 123)
            { Location = CardLocation.Hand, IsOpponent = false };
        var monster = new BotMonster(Other, 500, 300, CardPosition.FaceUpDefence);
        var board = Board with { OpponentHandCount = 4, OpponentSetSpellCount = 2,
            OpponentMonsters = [monster with { IsDisabled = true }, monster with { Position = CardPosition.FaceDownDefence }] };
        Assert.Equal(85, player.Decide(board, [Summon, activate])!.Value.Score);
        var danger = board with { OpponentMonsters = [monster, monster], OpponentActiveSpells = [Target] };
        Assert.Equal(55, player.Decide(danger, [Summon])!.Value.Score);
        Assert.Equal(1, player.Decide(danger, [Summon, activate])!.Value.ActionIndex);
        Assert.Equal(int.MinValue, risk.Adjust(danger, int.MinValue));
        var opener = new BotSearchPlan(Other, 100, Target) { Risk = risk }.ThenSummon(plan);
        Assert.Equal(55, new WindBotPlayer().WithEffectPlans(opener).Decide(danger, [activate])!.Value.Score);
        Assert.Equal(100, player.Decide(Board, [Summon])!.Value.Score);
    }

    [Fact]
    public void HiddenBackRowOnlyContributesItsCountEvenWithALocallyKnownId()
    {
        BotObservation? view = null;
        using var match = new WindBotTestMatch(new WindBotPlayer((board, _) => { view = board; return null; }));
        match.Feed([(byte)GameMessage.Move, .. Code(Other), 1, 0, 0, 0, 1, (byte)CardLocation.SpellZone,
            1, (byte)CardPosition.FaceDownDefence, .. Code(0)]);
        match.Feed([(byte)GameMessage.Move, .. Code(Target), 1, 0, 0, 0, 1, (byte)CardLocation.SpellZone,
            2, (byte)CardPosition.FaceUpAttack, .. Code(0)]);
        Open(match);
        Assert.NotNull(view);
        Assert.Equal(2, view.OpponentSpellCount);
        Assert.Equal(1, view.OpponentSetSpellCount);
        Assert.Equal([Target], view.OpponentActiveSpells);
        Assert.Equal(100, new BotInterruptionRisk(0, 0, 50, Other).Adjust(view, 100));
        Assert.Equal(50, new BotInterruptionRisk(0, 0, 50, Target).Adjust(view, 100));
    }

    [Fact]
    public void ScriptScoringReceivesOnlyHandAndSetCountsAsTrailingArguments()
    {
        var board = Board with { OpponentHandCount = 3, OpponentSetSpellCount = 2 };
        using var lua = new LuaBotSkill(NLuaRuntime.Instance, """
            function score(kind, code, atk, direct, desc, lp, opponentLp, turn, phase, enemyCount, hand, sets)
                return hand * 10 + sets
            end
            """);
        Assert.Equal(32, lua.Score(board, Summon));
        if (!NLuaRuntime.Instance.IsEraScriptAvailable)
            return;
        using var ers = new LuaBotSkill(NLuaRuntime.Instance, """
            export function score(kind, code, atk, direct, desc, lp, opponentLp, turn, phase, enemyCount, hand, sets) {
                return hand * 10 + sets
            }
            """, "risk.ers");
        Assert.Equal(32, ers.Score(board, Summon));
    }
}
