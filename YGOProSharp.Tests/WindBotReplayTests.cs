using System.Diagnostics;
using WindBot;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotReplayTests(ITestOutputHelper output)
{
    private static void DrawHand(WindBotTestMatch match)
    {
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
        match.Feed([(byte)GameMessage.Draw, 0, 2, .. Code(Source), .. Code(Target)]);
    }

    [Fact]
    public void RetryNeverResubmitsAnEarlierRejectedResponse()
    {
        using var match = new WindBotTestMatch(new WindBotPlayer(BotSkills.SummonStrongest));
        DrawHand(match);
        byte[] idle = [(byte)GameMessage.SelectIdleCmd, 0, 1, .. Code(Source), 0, (byte)CardLocation.Hand, 0,
            0, 0, 0, 0, 0, 1, 1, 1];
        Assert.Equal(Code((int)ClassicIdleCommand.Summon), match.Ask(idle));
        foreach (var fallback in new[] { ClassicIdleCommand.EndPhase, ClassicIdleCommand.BattlePhase, ClassicIdleCommand.ShuffleHand })
            Assert.Equal(Code((int)fallback), match.Ask([(byte)GameMessage.Retry]));
        Assert.Equal(Code((int)ClassicIdleCommand.Summon), match.Ask(idle));
    }

    [Fact]
    public void RetryUsesOtherIndicesInTheSameGroupAndExpiresOnProgress()
    {
        using var match = new WindBotTestMatch(new WindBotPlayer(BotSkills.SummonStrongest));
        DrawHand(match);
        byte[] idle = [(byte)GameMessage.SelectIdleCmd, 0, 2,
            .. Code(Target), 0, (byte)CardLocation.Hand, 1, .. Code(Source), 0, (byte)CardLocation.Hand, 0,
            0, 0, 0, 0, 0, 0, 0, 0];
        Assert.Equal(Code(0), match.Ask(idle));
        match.Feed([(byte)GameMessage.Waiting]);
        Assert.Equal(Code(1 << 16), match.Ask([(byte)GameMessage.Retry]));
        Assert.Equal(Code(0), match.Ask(idle));
        match.Feed([(byte)GameMessage.NewPhase, .. Code((int)DuelPhase.Main2)[..2]]);
        match.Feed([(byte)GameMessage.Retry]);
        Assert.Empty(match.Bot.DrainCtosPackets());
        Assert.True(match.Bot.IsConnected);
    }

    [Fact]
    public void FourByteSelectionsUseDistinctOriginalIndicesAndRespectTheRetryBudget()
    {
        using var match = new WindBotTestMatch(new WindBotPlayer(static (_, a) => a.CardCode));
        byte[] group = [.. Enumerable.Range(0, 7).SelectMany(i =>
            new byte[] { (byte)(i < 4 ? 0xe9 : 0xea), 3, 0, 0, 0, (byte)CardLocation.Deck, (byte)i, 0 })];
        byte[] select = [(byte)GameMessage.SelectCard, 0, 0, 3, 3, 7, .. group];
        Assert.Equal(new byte[] { 3, 4, 5, 6 }, match.Ask(select));
        for (byte i = 0; i < 3; i++)
        {
            match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(506)]);
            Assert.Equal(new byte[] { 3, i, (byte)(i + 1), (byte)(i + 2) }, match.Ask([(byte)GameMessage.Retry]));
        }
        // 还有第 4 个备选，但提示不能重置预算。允许断线前发送既有的错误通知。
        match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(506)]);
        match.Feed([(byte)GameMessage.Retry]);
        Assert.DoesNotContain(match.Bot.DrainCtosPackets(), packet => packet[0] == (byte)CtosMessage.Response);
        Assert.False(match.Bot.IsConnected);
    }

    [Fact]
    public void BattleRetryPreservesTheGroupIndexAndDoesNotCrossClients()
    {
        var strategy = new WindBotPlayer(static (_, a) => a.Kind == BotActionKind.Activate ? 1 : null);
        using var first = new WindBotTestMatch(strategy);
        using var second = new WindBotTestMatch(strategy);
        byte[] effect = [.. Code(Source), 0, (byte)CardLocation.Hand, 0, .. Code(123)];
        byte[] battle = [(byte)GameMessage.SelectBattleCmd, 0, 2, .. effect, .. effect, 0, 0, 0];
        Assert.Equal(Code(0), first.Ask(battle));
        Assert.Equal(Code(0), second.Ask(battle));
        Assert.Equal(Code(1 << 16), first.Ask([(byte)GameMessage.Retry]));
        first.Feed([(byte)GameMessage.SelectBattleCmd, 0, 1]);
        first.Feed([(byte)GameMessage.Retry]);
        Assert.Empty(first.Bot.DrainCtosPackets());
        Assert.Equal(Code(1 << 16), second.Ask([(byte)GameMessage.Retry]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void DecisionsScoreEachCandidateAndStopOnceEvenAtIntegerLimits(int min)
    {
        var calls = new List<int?>();
        var player = new WindBotPlayer((_, a) =>
        {
            calls.Add(a.CardCode);
            return a.CardCode switch { null or 129 or 130 => int.MaxValue, 128 => int.MinValue, _ => null };
        });
        var board = new BotObservation(1, DuelPhase.Main1, 8000, 8000, [], 0, [], [])
            { Selection = new(0, min, 5, CanCancel: true) };
        BotAction[] cards = [.. Enumerable.Range(1, 130).Select(id => new BotAction(BotActionKind.SelectCard, id))];
        int[] expected = [128, 129, 127];
        Assert.Equal(expected.Take(min), player.DecideCards(board, cards)!.Value);
        Assert.Equal(Enumerable.Range(1, 130).Select(id => (int?)id).Append(null), calls);
    }

    [Fact]
    public void RepeatedIdleCommandsPreserveTheWireIndex()
    {
        using var match = new WindBotTestMatch(new WindBotPlayer(BotSkills.SummonStrongest));
        DrawHand(match);
        byte[] effect = [.. Code(Target), 0, (byte)CardLocation.Hand, 1, .. Code(123)];
        byte[] idle = [(byte)GameMessage.SelectIdleCmd, 0, 2,
            .. Code(Source), 0, (byte)CardLocation.Hand, 0, .. Code(Target), 0, (byte)CardLocation.Hand, 1,
            0, 0, 0, 0, 8, .. Enumerable.Repeat(effect, 8).SelectMany(x => x), 0, 1, 0];
        Replay("idle", 200, 50, () =>
        {
            match.Feed(idle);
            var packets = match.Bot.DrainCtosPackets();
            return packets.Count == 1 && packets[0].Length == 5 && packets[0][0] == (byte)CtosMessage.Response
                && BinaryPrimitives.ReadInt32LittleEndian(packets[0].AsSpan(1)) == ((1 << 16) | (int)ClassicIdleCommand.Summon);
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void SelectionReplaysInScoreOrder(int min)
    {
        var player = new WindBotPlayer(static (_, action) => action.CardCode);
        var board = new BotObservation(1, DuelPhase.Main1, 8000, 8000, [], 0, [], [])
            { IsMyTurn = true, Selection = new(506, min, 5) };
        BotAction[] cards = [.. Enumerable.Range(1, 48).Select(id => new BotAction(BotActionKind.SelectCard, id))];
        int[] expected = [.. Enumerable.Range(48 - min, min).Reverse()];
        Replay($"select-{min}", 200, 100, () =>
            player.DecideCards(board, cards) is { } result && result.AsSpan().SequenceEqual(expected));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public void BattleReplaysKeepTheFirstEqualScoringRoute(int count)
    {
        var player = new WindBotPlayer().WithBattlePlan(new BotBattlePlan());
        var board = new BotObservation(2, DuelPhase.BattleStep, 8000, 8000, [], 0, [],
            [.. Enumerable.Range(0, count).Select(i => new BotMonster(Target, 1000, 0, CardPosition.FaceUpAttack) { Slot = i })])
            { IsMyTurn = true };
        BotAction[] actions = [.. Enumerable.Range(0, count).Select(i =>
            new BotAction(BotActionKind.Attack, Source, 2000) { MonsterSlot = i })];
        Replay($"battle-{count}", 100, count == 3 ? 50 : 1, () =>
            player.Decide(board, actions) is { ActionIndex: 0, Attack: { TargetIndex: 0, Damage: 1000 } attack }
            && attack.ProjectedDamage == count * 1000 && attack.MonstersDefeated == count);
    }

    // 日常测试只验证结果。手动采样时预热并按批计时，避免将机器负载变成 CI 通过条件。
    private void Replay(string name, int batches, int batchSize, Func<bool> step)
    {
        for (int i = 0; i < 8; i++)
            Assert.True(step());
        if (Environment.GetEnvironmentVariable("YGOPROSHARP_BENCH") != "1")
            return;

        var elapsed = new long[batches];
        long startBytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < batches; i++)
        {
            long start = Stopwatch.GetTimestamp();
            for (int j = 0; j < batchSize; j++)
                if (!step())
                    throw new InvalidOperationException($"{name} 回放结果变化，批次 {i}，序号 {j}");
            elapsed[i] = Stopwatch.GetTimestamp() - start;
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - startBytes;
        Array.Sort(elapsed);
        double Micros(int percentile) => elapsed[(batches * percentile - 1) / 100] * 1e6 / Stopwatch.Frequency / batchSize;
        output.WriteLine($"{name} n={batches * batchSize} median-us={Micros(50):F3} p95-us={Micros(95):F3} B/op={bytes / (batches * batchSize)}");
    }
}
