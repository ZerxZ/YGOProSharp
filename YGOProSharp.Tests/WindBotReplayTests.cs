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
    public void PlacementReplayUsesRequesterCoordinatesAndRetainsOnlyCurrentFallbacks()
    {
        using var match = new WindBotTestMatch(null);
        match.Feed([(byte)GameMessage.Start, 1, 5, .. Code(8000), .. Code(8000), 2, 0, 0, 0, 2, 0, 0, 0]);
        const byte monster = (byte)CardLocation.MonsterZone, spell = (byte)CardLocation.SpellZone;
        byte[] retry = [(byte)GameMessage.Retry];
        byte[] place = [(byte)GameMessage.SelectPlace, 1, 1, .. Code(~0x1f)];
        Assert.Equal([1, monster, 2], match.Ask(place));
        match.Feed([(byte)GameMessage.Waiting]);
        Assert.Equal([1, monster, 0], match.Ask(retry));

        // 对方 6 和我方 5 指向同一额外怪兽区，第二格必须选对方的魔陷区。
        const int zones = (1 << 5) | (1 << 22) | (1 << 26);
        Assert.Equal([0, monster, 6, 0, spell, 2],
            match.Ask([(byte)GameMessage.SelectDisfield, 1, 2, .. Code(~zones)]));
        Assert.Equal([1, monster, 5, 0, spell, 2], match.Ask(retry));

        byte[] position = [(byte)GameMessage.SelectPosition, 1, .. Code(Source), 5];
        match.Legacy.AI.SelectPosition(CardPosition.FaceUpDefence);
        Assert.Equal(Code(4), match.Ask(position));
        Assert.Equal(Code(1), match.Ask(retry));
        foreach (var frame in new[] { place, position })
        {
            for (int length = 1; length < frame.Length; ++length)
            {
                match.Feed(frame[..length]);
                match.Feed(retry);
                Assert.Empty(match.Bot.DrainCtosPackets());
            }
        }
        // 两个坐标实际只有一格，必选两格时不能发送补零的答案。
        match.Feed([(byte)GameMessage.SelectDisfield, 1, 2, .. Code(~((1 << 5) | (1 << 22)))]);
        match.Feed([(byte)GameMessage.SelectPosition, 1, .. Code(Source), 0]);
        match.Feed(retry);
        Assert.Empty(match.Bot.DrainCtosPackets());
        Assert.Equal([1, 0, 0xff], match.Ask([(byte)GameMessage.SelectPlace, 1, 0, .. Code(-1)]));
        Assert.True(match.Bot.IsConnected);
    }

    [Fact]
    public void RetryNeverResubmitsAnEarlierRejectedResponse()
    {
        using var match = new WindBotTestMatch(new WindBotPlayer(BotSkills.SummonStrongest));
        DrawHand(match);
        byte[] idle = [(byte)GameMessage.SelectIdleCmd, 0, 1, .. Code(Source), 0, (byte)CardLocation.Hand, 0,
            0, 0, 0, 0, 0, 1, 1, 1];
        match.Legacy.AI.SelectCard(Target);
        match.Legacy.AI.SelectPosition(CardPosition.FaceUpDefence);
        Assert.Equal(Code((int)ClassicIdleCommand.Summon), match.Ask(idle));
        Assert.True(match.Legacy.AI.HaveSelectedCards());
        foreach (var fallback in new[] { ClassicIdleCommand.EndPhase, ClassicIdleCommand.BattlePhase, ClassicIdleCommand.ShuffleHand })
            Assert.Equal(Code((int)fallback), match.Ask([(byte)GameMessage.Retry]));
        Assert.False(match.Legacy.AI.HaveSelectedCards());
        Assert.False(match.Legacy.AI.HaveSelectedPosition());
        Assert.Equal(Code((int)ClassicIdleCommand.Summon), match.Ask(idle));

        // 同一位置也可能出现在多个条目中。连续窗口用完后仍有非连续的合法组合。
        using var cards = new WindBotTestMatch(null);
        DrawHand(cards);
        byte[] entry = [.. Code(Source), 0, (byte)CardLocation.Hand, 0, 0];
        Assert.Equal([2, 0, 1], cards.Ask([(byte)GameMessage.SelectCard, 0, 0, 2, 2, 3,
            .. entry, .. entry, .. Code(Target), 0, (byte)CardLocation.Hand, 1, 0]));
        Assert.Equal([2, 1, 2], cards.Ask([(byte)GameMessage.Retry]));
        Assert.Equal([2, 0, 2], cards.Ask([(byte)GameMessage.Retry]));
        Assert.True(cards.Bot.IsConnected);

        // 重排同一组下标不能占用重试机会，三张选择恰好占四个字节。
        var hand = cards.Legacy.Duel.Fields[0].Hand;
        cards.Legacy.AI.SelectCard(new[] { hand[1], hand[0] });
        Assert.Equal([3, 1, 0, 2], cards.Ask([(byte)GameMessage.SelectCard, 0, 0, 3, 3, 4,
            .. entry, .. Code(Target), 0, (byte)CardLocation.Hand, 1, 0, .. entry, .. entry]));
        Assert.Equal([3, 1, 2, 3], cards.Ask([(byte)GameMessage.Retry]));
    }

    [Fact]
    public void FourByteSelectionsUseDistinctOriginalIndicesAndRespectTheRetryBudget()
    {
        using var match = new WindBotTestMatch(new WindBotPlayer(static (_, a) => a.CardCode));
        byte[] group = [.. Enumerable.Range(0, 7).SelectMany(i =>
            new byte[] { (byte)(i < 4 ? 0xe9 : 0xea), 3, 0, 0, 0, (byte)CardLocation.Deck, (byte)i, 0 })];
        byte[] select = [(byte)GameMessage.SelectCard, 0, 0, 3, 3, 7, .. group];
        Assert.Equal(new byte[] { 3, 4, 5, 6 }, match.Ask(select));
        // 重试选卡仍在处理同一效果，不丢弃下一步的预选。
        match.Legacy.AI.SelectCard(Source);
        for (byte i = 0; i < 3; i++)
        {
            match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(506)]);
            Assert.Equal(new byte[] { 3, i, (byte)(i + 1), (byte)(i + 2) }, match.Ask([(byte)GameMessage.Retry]));
        }
        Assert.True(match.Legacy.AI.HaveSelectedCards());
        // 还有第 4 个备选，但提示不能重置预算。允许断线前发送既有的错误通知。
        match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(506)]);
        match.Feed([(byte)GameMessage.Retry]);
        Assert.DoesNotContain(match.Bot.DrainCtosPackets(), packet => packet[0] == (byte)CtosMessage.Response);
        Assert.False(match.Bot.IsConnected);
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

        // 同一对象有两项可执行指令。即使第一项未找到场上对象，也要返回命中项的原包下标。
        using var repeated = new WindBotTestMatch(new WindBotPlayer((_, action) => action.CardCode == Source ? 10 : null));
        DrawHand(repeated);
        byte[] source = [.. Code(Source), 0, (byte)CardLocation.Hand, 0];
        byte[] missing = [.. Code(Other), 0, (byte)CardLocation.MonsterZone, 4];
        foreach (var command in new[] { ClassicIdleCommand.Summon, ClassicIdleCommand.SpecialSummon,
            ClassicIdleCommand.Reposition, ClassicIdleCommand.SetMonster, ClassicIdleCommand.SetSpell })
        {
            var packet = new List<byte> { (byte)GameMessage.SelectIdleCmd, 0 };
            for (int group = 0; group < 6; group++)
            {
                if (group == (int)command)
                    packet.AddRange([3, .. missing, .. source, .. source]);
                else
                    packet.Add(0);
            }
            packet.AddRange([0, 1, 0]);
            Assert.Equal(Code(1 << 16 | (int)command), repeated.Ask([.. packet]));
        }
        // 上一轮的发动描述不能泄漏到下一次菜单。
        var target = match.Legacy.Duel.Fields[0].Hand[1];
        Assert.Contains(123, target.ActionActivateIndex.Keys);
        Assert.Equal(Code(7), match.Ask([(byte)GameMessage.SelectIdleCmd, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0]));
        Assert.Empty(target.ActionActivateIndex);
        Assert.Equal(0, target.ActionIndex[(int)ClassicIdleCommand.Activate]);
    }

    [Fact]
    public void SelectionReplaysInScoreOrder()
    {
        Assert.All(new[] { 1, 3 }, min =>
        {
            var player = new WindBotPlayer(static (_, action) => action.CardCode);
            var board = new BotObservation(1, DuelPhase.Main1, 8000, 8000, [], 0, [], [])
                { IsMyTurn = true, Selection = new(506, min, 5) };
            BotAction[] cards = [.. Enumerable.Range(1, 48).Select(id => new BotAction(BotActionKind.SelectCard, id))];
            int[] expected = [.. Enumerable.Range(48 - min, min).Reverse()];
            Replay($"select-{min}", 200, 100, () =>
                player.DecideCards(board, cards) is { } result && result.AsSpan().SequenceEqual(expected));
        });
    }

    [Fact]
    public void BattleReplaysKeepTheFirstEqualScoringRoute()
    {
        Assert.All(new[] { 3, 7 }, count =>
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
        });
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
