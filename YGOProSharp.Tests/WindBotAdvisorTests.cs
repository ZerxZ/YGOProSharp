using WindBot;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotAdvisorTests
{
    private sealed class Clock : TimeProvider
    {
        public long Seconds { get; set; }
        public override long TimestampFrequency => 1;
        public override long GetTimestamp() => Seconds;
    }

    private static void Draw(WindBotTestMatch match)
    {
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
        match.Feed([(byte)GameMessage.Draw, 0, 2, .. Code(Source), .. Code(Target)]);
    }

    private static int Summon(WindBotTestMatch match) =>
        BinaryPrimitives.ReadInt32LittleEndian(match.Ask([(byte)GameMessage.SelectIdleCmd, 0, 2,
            .. Code(Source), 0, (byte)CardLocation.Hand, 0, .. Code(Target), 0, (byte)CardLocation.Hand, 1,
            0, 0, 0, 0, 0, 0, 1, 0]));

    private static bool Suggest(BotAdvisor advisor, string tactic = "summon_strongest")
    {
        var view = advisor.GetContext();
        return advisor.TrySubmit(view.DuelId, view.Version, tactic);
    }

    [Fact]
    public void OneFutureLegalCommandUsesTheOriginalIndexAndCannotBeReplayed()
    {
        var advisor = new BotAdvisor(1);
        using var match = new WindBotTestMatch(null, advisor: advisor, seat: 1);
        var initial = advisor.GetContext();
        Assert.Equal(1, initial.Seat);
        Draw(match);
        var current = advisor.GetContext();
        Assert.True(current.Version > initial.Version);
        Assert.False(advisor.TrySubmit(initial.DuelId, initial.Version, "summon_strongest"));
        Assert.False(advisor.TrySubmit(Guid.NewGuid(), current.Version, "summon_strongest"));
        Assert.False(Suggest(advisor, "execute_lua"));
        Assert.True(Suggest(advisor));
        Assert.False(Suggest(advisor, "battle_plan"));
        Assert.Empty(match.Bot.DrainCtosPackets());
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Idle(match, Source, CardLocation.Hand));
        Assert.Equal("summon_strongest", advisor.GetContext().PendingTactic);
        Assert.Equal((1 << 16) | (int)ClassicIdleCommand.Summon, Summon(match));
        Assert.Null(advisor.GetContext().PendingTactic);
        Assert.False(advisor.TrySubmit(current.DuelId, current.Version, "summon_strongest"));
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Summon(match));
    }

    [Fact]
    public void StaleConcurrentExpiredAndRetriedAdviceCannotApply()
    {
        var clock = new Clock();
        var advisor = new BotAdvisor(0, clock);
        using var match = new WindBotTestMatch(null, advisor: advisor, seat: 0);
        Draw(match);
        var view = advisor.GetContext();
        int submitted = 0;
        Parallel.For(0, 16, _ =>
        {
            if (advisor.TrySubmit(view.DuelId, view.Version, "summon_strongest"))
                Interlocked.Increment(ref submitted);
        });
        Assert.Equal(1, submitted);
        clock.Seconds = BotAdvisor.LifetimeSeconds;
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Summon(match));
        Assert.Null(advisor.GetContext().PendingTactic);
        Assert.True(Suggest(advisor));
        var before = advisor.GetContext();
        match.Feed([(byte)GameMessage.Retry]);
        match.Bot.DrainCtosPackets();
        Assert.Null(advisor.GetContext().PendingTactic);
        Assert.True(advisor.GetContext().Version > before.Version);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Summon(match));
    }

    [Fact]
    public void AdviceArrivingDuringScoringWaitsAndLocalRecommendationsWin()
    {
        var advisor = new BotAdvisor(0);
        bool submitted = false;
        bool chooseLocal = false;
        var player = new WindBotPlayer((_, action) =>
        {
            if (!submitted)
                submitted = Suggest(advisor);
            return chooseLocal && action.Kind == BotActionKind.Summon && action.CardCode == Source ? 1 : null;
        });
        using var match = new WindBotTestMatch(player, advisor: advisor, seat: 0);
        Draw(match);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Summon(match));
        Assert.True(submitted);
        chooseLocal = true;
        Assert.Equal((int)ClassicIdleCommand.Summon, Summon(match));
        chooseLocal = false;
        Assert.Equal(1 << 16, Summon(match));
    }

    [Fact]
    public void WrongSeatObserverUnknownSeatPreviewAndTagCannotOpenOrCloseTheChannel()
    {
        var advisor = new BotAdvisor(1);
        using var tag = new WindBotTestMatch(null, tag: true, advisor: advisor, seat: 1);
        using var wrong = new WindBotTestMatch(null, advisor: advisor, seat: 0);
        using var observer = new WindBotTestMatch(null, advisor: advisor, seat: (byte)PlayerType.Observer);
        using var unknown = new WindBotTestMatch(null, advisor: advisor);
        using var preview = new WindBotTestMatch(new WindBotPlayer(), _ => { }, advisor: advisor, seat: 1);
        Assert.Null(advisor.GetContext());
        using var active = new WindBotTestMatch(null, advisor: advisor, seat: 1);
        var view = advisor.GetContext();
        wrong.Dispose();
        tag.Dispose();
        Assert.Equal(view, advisor.GetContext());
        Draw(active);
        Assert.True(Suggest(advisor));
        using var second = new WindBotTestMatch(null, advisor: advisor, seat: 1);
        Draw(second);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Summon(second));
        Assert.Equal(1 << 16, Summon(active));
        active.Dispose();
        Assert.Null(advisor.GetContext());
        using var next = new WindBotTestMatch(null, advisor: advisor, seat: 1);
        Assert.Null(advisor.GetContext());
        Assert.False(advisor.TrySubmit(view.DuelId, view.Version, "direct_attack"));
    }

    [Fact]
    public void DisconnectRevokesBeforeTheNextChoice()
    {
        var advisor = new BotAdvisor(0);
        using var match = new WindBotTestMatch(null, advisor: advisor, seat: 0);
        Assert.True(Suggest(advisor));
        match.Bot.Client.Connection.Close();
        match.Bot.Tick();
        Assert.Null(advisor.GetContext());
    }

    [Theory]
    [InlineData(GameMessage.Win)]
    [InlineData(GameMessage.Start)]
    [InlineData(GameMessage.TagSwap)]
    public void EndAndRestartInvalidateTheGrant(GameMessage message)
    {
        var advisor = new BotAdvisor(0);
        using var match = new WindBotTestMatch(null, advisor: advisor, seat: 0);
        Assert.True(Suggest(advisor));
        if (message == GameMessage.Start)
            match.Feed([(byte)message, 0, 5, .. Code(8000), .. Code(8000), 2, 0, 0, 0, 2, 0, 0, 0]);
        else if (message == GameMessage.Win)
            match.Feed([(byte)message, 0, 0]);
        else
            match.Feed([(byte)message, 0, 0, 0, 0, 0, .. Code(0)]);
        Assert.Null(advisor.GetContext());
    }

    [Theory]
    [InlineData("direct_attack")]
    [InlineData("battle_plan")]
    public void BattleAdviceIsConsumedOnlyInBattle(string tactic)
    {
        var advisor = new BotAdvisor(0);
        using var match = new WindBotTestMatch(null, advisor: advisor, seat: 0);
        Draw(match);
        Assert.True(Suggest(advisor, tactic));
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Summon(match));
        const byte zone = (byte)CardLocation.MonsterZone;
        MoveFromHand(match, Source, 0, CardLocation.MonsterZone, 0);
        match.Feed([(byte)GameMessage.UpdateCard, 0, zone, 0, .. Code(16),
            .. Code((int)(Query.Attack | Query.Defence)), .. Code(1800), .. Code(1200)]);
        match.Feed([(byte)GameMessage.NewPhase, .. Code((int)DuelPhase.BattleStep)[..2]]);
        Assert.Equal(1800, advisor.GetContext().Self.StrongestAttack);
        int action = BinaryPrimitives.ReadInt32LittleEndian(match.Ask([(byte)GameMessage.SelectBattleCmd, 0, 0, 1,
            .. Code(Source), 0, zone, 0, 1, 1, 1]));
        Assert.Equal(1, action);
        Assert.Null(advisor.GetContext().PendingTactic);
    }

    [Fact]
    public void HiddenCardsAreOnlyCountedEvenIfTheirNumbersWereReceived()
    {
        var advisor = new BotAdvisor(0);
        using var match = new WindBotTestMatch(null, advisor: advisor, seat: 0);
        Draw(match);
        match.Feed([(byte)GameMessage.Draw, 1, 1, .. Code(98765431)]);
        const byte zone = (byte)CardLocation.MonsterZone;
        match.Feed([(byte)GameMessage.Move, .. Code(98765432), 0, 0, 0, 0, 1, zone, 0,
            (byte)CardPosition.FaceDownDefence, .. Code(0)]);
        match.Feed([(byte)GameMessage.UpdateCard, 1, zone, 0, .. Code(16),
            .. Code((int)(Query.Attack | Query.Defence)), .. Code(98765433), .. Code(98765434)]);
        var context = advisor.GetContext();
        Assert.Equal(2, context.Self.HandCount);
        Assert.Equal(1, context.Opponent.HandCount);
        Assert.Equal(1, context.Opponent.FaceDownMonsters);
        Assert.Null(context.Opponent.StrongestDefense);
        string json = JsonSerializer.Serialize(context);
        Assert.DoesNotContain("9876543", json);
        Assert.DoesNotContain("RemainingDeck", json);
        Assert.DoesNotContain("CardCode", json);
    }
}
