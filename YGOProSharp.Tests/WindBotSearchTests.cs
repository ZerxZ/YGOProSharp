using System.Collections.Immutable;
using WindBot;
using WindBot.Game.AI;
using CardId = WindBot.Game.AI.Decks.YubelExecutor.CardId;

namespace YGOProSharp.Tests;

public sealed class WindBotSearchTests
{
    private const int Source = 1001;
    private const int Target = 1002;
    private const int Other = 1003;
    private static readonly YdkDeckData Deck = new("test", [Source, Other, Target], [], [], []);
    private static readonly WindBotPlayer Strategy = new WindBotPlayer()
        .WithSearchPlans(new BotSearchPlan(Source, 1500, Target) { Description = 123 });

    private static byte[] Code(int code)
    {
        byte[] bytes = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, code);
        return bytes;
    }

    private static int Open(WindBotTestMatch match, int source = Source)
    {
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
        match.Feed([(byte)GameMessage.Draw, 0, 1, .. Code(source)]);
        byte[] action = match.Ask([(byte)GameMessage.SelectIdleCmd, 0,
            0, 0, 0, 0, 0, 1, .. Code(source), 0, (byte)CardLocation.Hand, 0, .. Code(123), 0, 1, 0]);
        return BinaryPrimitives.ReadInt32LittleEndian(action);
    }

    private static void Activate(WindBotTestMatch match, int code = Source, byte side = 0, byte link = 1, int desc = 123)
    {
        match.Feed([(byte)GameMessage.Chaining, .. Code(code), side, (byte)CardLocation.SpellZone, 0,
            (byte)CardPosition.FaceUpAttack, side, (byte)CardLocation.Hand, 0, .. Code(desc), link]);
    }

    private static byte Search(WindBotTestMatch match, int first = Other, int second = Target, int hint = HintMsg.AddToHand)
    {
        match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(hint)]);
        var choice = match.Ask([(byte)GameMessage.SelectCard, 0, 0, 1, 1, 2,
            .. Code(first), 0, (byte)CardLocation.Deck, 0, 0,
            .. Code(second), 0, (byte)CardLocation.Deck, 1, 0]);
        Assert.Equal(2, choice.Length);
        Assert.Equal(1, choice[0]);
        return choice[1];
    }

    [Fact]
    public void EvaluationUsesBattlePositionAndTreatsFacedownDefenseAsUnknown()
    {
        var board = new BotObservation(2, DuelPhase.Main1, 8000, 8000, [1001, 1002], 3,
            [new(1003, 1500, 800, CardPosition.FaceUpAttack)],
            [new(1004, 3000, 1200, CardPosition.FaceUpDefence)])
        { SpellsAndTraps = [1005], OpponentSpellCount = 1 };
        Assert.Equal(new BotEvaluation(-1, 1500, 0, 1200, 0), BotEvaluation.From(board));
        var summon = new BotAction(BotActionKind.Summon, 1001, 1300);
        Assert.Equal(1300, BotSkills.SummonOverOpponent(board, summon));
        var unknown = board with { OpponentMonsters = [new(null, null, null, CardPosition.FaceDownDefence)] };
        Assert.Null(BotEvaluation.From(unknown).StrongestOpponent);
        Assert.Null(BotSkills.SummonOverOpponent(unknown, summon));
    }

    [Fact]
    public void StandalonePlanRequiresAvailableTargetAndDoesNotMutateSharedPlayer()
    {
        var board = new BotObservation(1, DuelPhase.Main1, 8000, 8000, [Source], 5, [], []) { IsMyTurn = true };
        var source = new BotAction(BotActionKind.Activate, Source, Description: 123)
            { Location = CardLocation.Hand, IsOpponent = false };
        Assert.Null(Strategy.Decide(board, [source]));
        board = board with { RemainingDeck = ImmutableDictionary<int, int>.Empty.Add(Target, 1) };
        Assert.Null(Strategy.Decide(board, [source with { Description = 456 }]));
        Assert.Null(Strategy.Decide(board with { Hand = [Source, Target] }, [source]));
        Assert.Null(Strategy.Decide(board with { IsMyTurn = false }, [source]));
        var choice = Strategy.Decide(board, [source])!.Value;
        Assert.Equal([Target], choice.Search.Targets);
        var target = new BotAction(BotActionKind.SelectCard, Target) { Location = CardLocation.Deck, IsOpponent = false };
        var resolving = board with { Selection = new(HintMsg.AddToHand, 1, 1) };
        Assert.Null(choice.Search.Pick(resolving, [target with { IsOpponent = true }]));
        Assert.Null(choice.Search.Pick(resolving with { Hand = [Target] }, [target]));
        Assert.Equal(1, choice.Search.Pick(resolving, [target with { Location = CardLocation.Grave }, target]));
        var plain = new WindBotPlayer((_, _) => 2000);
        var stronger = plain.WithSearchPlans(new BotSearchPlan(Source, 1500, Target));
        Assert.Null(stronger.Decide(board, [source])!.Value.Search);
        Assert.Null(plain.Decide(board, [source])!.Value.Search);
    }

    [Fact]
    public void SpiritGatesFallsBackToNextLegalTargetAndSkipsExistingCopies()
    {
        const int source = CardId.SPIRIT_GATES;
        const int first = CardId.DARK_BECKONING_BEAST;
        const int second = CardId.CHAOS_SUMMONING_BEAST;
        var board = new BotObservation(2, DuelPhase.Main1, 8000, 8000, [source], 4, [], [])
        {
            IsMyTurn = true,
            RemainingDeck = ImmutableDictionary<int, int>.Empty.Add(first, 1).Add(second, 2)
        };
        var player = YubelStrategy.Create();
        var action = new BotAction(BotActionKind.Activate, source) { Location = CardLocation.Hand, IsOpponent = false };
        var search = player.Decide(board, [action])!.Value.Search;
        Assert.Equal([first, second], search.Targets);
        var available = new BotAction(BotActionKind.SelectCard, second) { Location = CardLocation.Deck, IsOpponent = false };
        Assert.Equal(0, search.Pick(board with { Selection = new(HintMsg.AddToHand, 1, 1) }, [available]));
        Assert.Null(search.Pick(board with { Selection = new(HintMsg.Discard, 1, 1) }, [available]));
        Assert.Null(player.Decide(board with { SpellsAndTraps = [source] }, [action]));
        var existing = board with { Monsters = [new(first, 0, 0, CardPosition.FaceUpAttack)] };
        Assert.Equal([second], player.Decide(existing, [action])!.Value.Search.Targets);
    }

    [Fact]
    public void NewIdlePromptDiscardsUnconfirmedActivation()
    {
        using var match = new WindBotTestMatch(Strategy, deck: Deck);
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match));
        byte[] response = match.Ask([(byte)GameMessage.SelectIdleCmd, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0]);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, BinaryPrimitives.ReadInt32LittleEndian(response));
        Activate(match);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(match));
    }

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

    [Theory]
    [InlineData(GameMessage.Retry)]
    [InlineData(GameMessage.ChainNegated)]
    [InlineData(GameMessage.ChainDisabled)]
    [InlineData(GameMessage.ChainEnd)]
    [InlineData(GameMessage.ChainSolved)]
    [InlineData(GameMessage.NewTurn)]
    [InlineData(GameMessage.NewPhase)]
    public void InterruptedSearchCannotBeUsedLater(GameMessage interruption)
    {
        using var match = new WindBotTestMatch(Strategy, deck: Deck);
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match));
        if (interruption == GameMessage.Retry)
        {
            var fallback = match.Ask([(byte)GameMessage.Retry]);
            Assert.Equal((int)ClassicIdleCommand.EndPhase, BinaryPrimitives.ReadInt32LittleEndian(fallback));
        }
        Activate(match);
        if (interruption == GameMessage.NewPhase)
            match.Feed([(byte)interruption, .. Code((int)DuelPhase.End)[..2]]);
        else if (interruption != GameMessage.Retry)
            match.Feed([(byte)interruption, 1]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(match));
    }

    [Fact]
    public void PreviewAndUnrelatedActivationsNeverArmAPlan()
    {
        var previews = new List<BotSuggestion>();
        using var preview = new WindBotTestMatch(Strategy, previews.Add, deck: Deck);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Open(preview));
        var suggestion = Assert.Single(previews);
        Assert.Equal([Target], suggestion.Search.Targets);
        Assert.False(suggestion.Board.RemainingDeck.ContainsKey(Source));
        Activate(preview);
        preview.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(preview));

        using var wrongEffect = new WindBotTestMatch(Strategy, deck: Deck);
        Open(wrongEffect);
        Activate(wrongEffect, desc: 456);
        wrongEffect.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(wrongEffect));
    }

    [Fact]
    public void TwoClientsCanShareStrategyWithoutSharingPendingSearches()
    {
        using var a = new WindBotTestMatch(Strategy, deck: Deck);
        using var b = new WindBotTestMatch(Strategy, deck: Deck);
        Open(a);
        Activate(b);
        b.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(b));
        Activate(a);
        a.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Search(a));
    }

    [Fact]
    public void MissingTargetAndQueuedSelectionBothYieldToLegacy()
    {
        using var match = new WindBotTestMatch(Strategy, deck: Deck);
        Open(match);
        Activate(match);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(match, Other, 1004));
        Assert.Equal(0, Search(match));

        using var queued = new WindBotTestMatch(Strategy, deck: Deck);
        Open(queued);
        Activate(queued);
        queued.Feed([(byte)GameMessage.ChainSolving, 1]);
        queued.Legacy.AI.SelectCard(Other);
        Assert.Equal(0, Search(queued));
        Assert.False(queued.Legacy.AI.HaveSelectedCards());
        Assert.Equal(0, Search(queued));
    }

    [Theory]
    [InlineData(CardId.TERRAFORMING, CardId.NIGHTMARE_THRONE, CardId.NIGHTMARE_PAIN)]
    [InlineData(CardId.SPIRIT_GATES, CardId.DARK_BECKONING_BEAST, CardId.CHAOS_SUMMONING_BEAST)]
    public void YubelSearchesUseRegisteredExecutorAndDeckList(int source, int target, int other)
    {
        var deck = YdkSerializer.LoadFile(Path.Combine(FindRepositoryRoot(), "YGOProSharp.WindBot", "Decks", "AI_Yubel.ydk"));
        Assert.Contains(source, deck.Main);
        Assert.Contains(target, deck.Main);
        using var match = new WindBotTestMatch(YubelStrategy.Create(), deck: deck, executor: "AI_Yubel");
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match, source));
        Activate(match, source);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Search(match, other, target));
    }
}
