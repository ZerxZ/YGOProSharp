using WindBot;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.SinglePlayer;

namespace YGOProSharp.Tests;

public sealed class SinglePlayerTests
{
    private static readonly YdkDeckData Deck = new("test", Enumerable.Repeat(1001, 40).ToArray(), [], [], []);
    private static readonly int Monster = (int)(CardType.Monster | CardType.Normal);

    private static LocalDuel Create(IOcgRuntime runtime, bool checkDeck = false)
    {
        var cards = TestRepository(TestCard(1001, Monster, level: 4, race: 1, attribute: 1, attack: 2000, defense: 1000));
        var names = TestNamedRepository(TestNamedCard(1001, Monster, level: 4, race: 1, attribute: 1,
            attack: 2000, defense: 1000, name: "测试怪兽"));
        var scripts = new InMemoryScriptProvider();
        foreach (var name in new[] { "constant.lua", "utility.lua", "procedure.lua" })
            scripts.RegisterText(name, "-- stub");
        runtime.Initialize(new OcgRuntimeOptions(".", "script", "cards.cdb", new RepositoryCardDataProvider(cards), scripts));
        return LocalDuel.Create(new LocalDuelResources(runtime.DuelFactory, cards, names),
            new GameOptions { NoCheckDeck = !checkDeck, StartLp = 2000 });
    }

    private static WindBotInfo Opponent(WindBotPlayer? strategy = null) =>
        new() { Deck = "AI_Yubel", DeckData = Deck, Hand = 1, Strategy = strategy };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ManualMatchPlaysThroughToResultWithBothClassicEngines(bool managed)
    {
        using IOcgRuntime runtime = managed ? new EgoOcgRuntime(() => null) : new NativeOcgRuntime();
        using var duel = Create(runtime);
        var observed = new List<BotObservation>();
        var bot = new WindBotPlayer((board, action) =>
        {
            observed.Add(board);
            return BotSkills.SummonStrongest(board, action);
        }, BotSkills.DirectAttack);
        duel.Start(Deck, Opponent(bot));
        bool testedPrompt = false;
        for (int i = 0; i < 500 && !duel.IsEnded; ++i)
        {
            var view = duel.Tick();
            Assert.DoesNotContain(view.OpponentSide.Hand, card => card.Code != 0);
            if (view.PendingPrompt is not { } prompt)
                continue;
            if (!testedPrompt)
            {
                duel.Pause();
                Assert.Same(view, duel.Tick());
                Assert.Throws<InvalidOperationException>(() => duel.SubmitAction(prompt.PromptId, 0));
                duel.Resume();
                Assert.False(duel.SubmitAction(prompt.PromptId - 1, 0).Success);
                Assert.False(duel.SubmitAction(prompt.PromptId, 99).Success);
                testedPrompt = true;
            }
            int pick = prompt.PromptType switch
            {
                "rock_paper_scissors" => 1,
                "select_turn_order" => 0,
                "select_idle_cmd" => prompt.Choices.Single(c => c.Kind == "to_end_phase").ActionIndex,
                _ => 0
            };
            var result = duel.SubmitAction(prompt.PromptId, pick);
            Assert.True(result.Success, result.Message);
            Assert.False(duel.SubmitAction(prompt.PromptId, pick).Success);
        }
        Assert.True(testedPrompt);
        Assert.True(duel.IsEnded, string.Join(" / ", duel.View.RecentEvents));
        Assert.Equal("Defeat", duel.View.DuelResult);
        Assert.Contains(observed, board => board.Hand.Contains(1001));
        Assert.Contains(observed, board => board.Phase == DuelPhase.BattleStep || board.Phase == DuelPhase.BattleStart);
    }

    [Fact]
    public void PlayerDeckRejectedByRoomStopsBeforeStartingBot()
    {
        using var runtime = new EgoOcgRuntime(() => null);
        using var duel = Create(runtime, checkDeck: true);
        var invalid = Deck with { Main = [1001] };
        var error = Assert.Throws<InvalidOperationException>(() => duel.Start(invalid, Opponent()));
        Assert.Contains("卡组", error.Message);
        Assert.Throws<ObjectDisposedException>(() => duel.Tick());
    }

    [Fact]
    public void UnknownExecutorAndMissingCardsFailDuringStart()
    {
        using var runtime = new EgoOcgRuntime(() => null);
        using var duel = Create(runtime);
        var bot = Opponent();
        bot.Deck = "not-registered";
        Assert.Throws<ArgumentException>(() => duel.Start(Deck, bot));
        Assert.Throws<ObjectDisposedException>(() => duel.Tick());

        using var otherRuntime = new EgoOcgRuntime(() => null);
        using var other = Create(otherRuntime);
        var invalid = Opponent();
        invalid.DeckData = Deck with { Main = [9999] };
        Assert.Throws<ArgumentException>(() => other.Start(Deck, invalid));
    }

    [Fact]
    public void ManualMatchCanSurrenderAndReleaseWithoutBackgroundLoop()
    {
        using var runtime = new EgoOcgRuntime(() => null);
        using var duel = Create(runtime);
        duel.Start(Deck, Opponent());
        for (int i = 0; i < 50 && duel.View.TurnCount == 0; ++i)
        {
            if (duel.Tick().PendingPrompt is { } prompt)
                duel.SubmitAction(prompt.PromptId, prompt.PromptType == "rock_paper_scissors" ? 1 : 0);
        }
        Assert.True(duel.View.TurnCount > 0);
        duel.Surrender();
        for (int i = 0; i < 20 && !duel.IsEnded; ++i)
            duel.Tick();
        Assert.True(duel.IsEnded);
        Assert.Equal("Defeat", duel.View.DuelResult);
        Assert.Same(duel.View, duel.Tick());
        duel.Dispose();
        Assert.Throws<ObjectDisposedException>(() => duel.Tick());
    }
}
