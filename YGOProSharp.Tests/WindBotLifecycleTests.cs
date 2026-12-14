using WindBot;

namespace YGOProSharp.Tests;

public sealed class WindBotLifecycleTests : IDisposable
{
    private readonly string _previous = Environment.CurrentDirectory;
    private readonly string _root = Directory.CreateTempSubdirectory("bot-lobby-").FullName;
    private readonly WindBotService _service;
    private readonly WindBotInfo _info = new() { Name = "ReadyBot", Deck = "AI_Yubel", Chat = false };

    public WindBotLifecycleTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Decks"));
        File.WriteAllLines(Path.Combine(_root, "Decks", "AI_Yubel.ydk"), ["1001", "1001", "1001"]);
        Environment.CurrentDirectory = _root;
        _service = new(new WindBotRuntimeOptions { CardRepository = TestNamedRepository(TestNamedCard(1001)), TickDelayMilliseconds = 1 });
    }

    [Fact]
    public void RepeatedRulesReadyAnAlreadySeatedBotOnly()
    {
        using var bot = _service.CreateDirectClient(_info);
        bot.Start(pumpInitialHandshake: true);
        bot.DrainCtosPackets();
        CtosMessage[] Drain() => bot.DrainCtosPackets().Select(p => (CtosMessage)p[0]).ToArray();
        byte[] rules = [0, 0, 0, 0, 0, 0, 5];
        bot.FeedStocPacket(StocMessage.JoinGame, rules);
        Assert.Equal([CtosMessage.UpdateDeck], Drain());
        bot.FeedStocPacket(StocMessage.TypeChange, [1]);
        Assert.Equal([CtosMessage.HsReady], Drain());
        bot.FeedStocPacket(StocMessage.HsPlayerChange, [0x10 | (byte)PlayerChange.NotReady]);
        bot.FeedStocPacket(StocMessage.JoinGame, rules);
        Assert.Equal([CtosMessage.UpdateDeck, CtosMessage.HsReady], Drain());
        bot.FeedStocPacket(StocMessage.TypeChange, [(byte)PlayerType.Observer]);
        bot.FeedStocPacket(StocMessage.JoinGame, rules);
        bot.FeedStocPacket(StocMessage.ChangeSide);
        Assert.Empty(Drain());
    }

    [Theory]
    [InlineData(false, 5)]
    [InlineData(true, 65541)]
    public void DuplicateActivationDescriptionsKeepOriginalWireIndices(bool skipFirst, int expected)
    {
        using var bot = _service.CreateDirectClient(_info);
        bot.Start(pumpInitialHandshake: true);
        bot.DrainCtosPackets();
        bot.FeedStocPacket(StocMessage.GameMsg, [(byte)GameMessage.Start, 0, 5, 0x40, 0x1f, 0, 0, 0x40, 0x1f, 0, 0, 3, 0, 0, 0, 3, 0, 0, 0]);
        using MemoryStream payload = new();
        using BinaryWriter w = new(payload);
        w.Write((byte)GameMessage.SelectIdleCmd);
        w.Write(new byte[6]);
        w.Write((byte)2);
        for (int i = 0; i < 2; i++)
        {
            w.Write(1001);
            w.Write((byte)0);
            w.Write((byte)CardLocation.Deck);
            w.Write((byte)(skipFirst && i == 0 ? 99 : 0));
            w.Write(0);
        }
        w.Write(new byte[3]);
        bot.FeedStocPacket(StocMessage.GameMsg, payload.ToArray());
        var packet = Assert.Single(bot.DrainCtosPackets(), p => p[0] == (byte)CtosMessage.Response);
        Assert.Equal(expected, BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(1)));
    }

    [Fact]
    public void IdleRetryUsesOnlyAdvertisedCommandsInLegacyOrder()
    {
        using var bot = _service.CreateDirectClient(_info);
        bot.Start(pumpInitialHandshake: true);
        bot.DrainCtosPackets();
        bot.FeedStocPacket(StocMessage.GameMsg, [(byte)GameMessage.Start, 0, 5, 0x40, 0x1f, 0, 0, 0x40, 0x1f, 0, 0, 3, 0, 0, 0, 3, 0, 0, 0]);

        int Respond(byte[] message)
        {
            bot.FeedStocPacket(StocMessage.GameMsg, message);
            var packet = Assert.Single(bot.DrainCtosPackets(), p => p[0] == (byte)CtosMessage.Response);
            return BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(1));
        }

        // 即便本地无法定位那张卡，也要保留协议给出的特召选项。
        Assert.Equal(7, Respond([(byte)GameMessage.SelectIdleCmd, 0, 0, 1,
            0xe9, 3, 0, 0, 0, (byte)CardLocation.Deck, 99, 0, 0, 0, 0, 1, 1, 1]));
        Assert.Equal(6, Respond([(byte)GameMessage.Retry]));
        Assert.Equal(1, Respond([(byte)GameMessage.Retry]));
        Assert.Equal(8, Respond([(byte)GameMessage.Retry]));
        Assert.Equal(8, Respond([(byte)GameMessage.SelectIdleCmd, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1]));
    }

    [Fact]
    public void EmptyAndTruncatedIdlePromptsNeverSendAnInventedEndPhase()
    {
        using var bot = _service.CreateDirectClient(_info);
        bot.Start(pumpInitialHandshake: true);
        bot.DrainCtosPackets();
        byte[] valid = [(byte)GameMessage.SelectIdleCmd, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0];
        bot.FeedStocPacket(StocMessage.GameMsg, valid[..^1]);
        bot.FeedStocPacket(StocMessage.GameMsg, [(byte)GameMessage.SelectIdleCmd, .. new byte[10]]);
        Assert.DoesNotContain(bot.DrainCtosPackets(), p => p[0] == (byte)CtosMessage.Response);
        bot.FeedStocPacket(StocMessage.GameMsg, valid);
        var reply = Assert.Single(bot.DrainCtosPackets(), p => p[0] == (byte)CtosMessage.Response);
        Assert.Equal(6, BinaryPrimitives.ReadInt32LittleEndian(reply.AsSpan(1)));
    }

    [Theory]
    [InlineData("error")]
    [InlineData("cancel")]
    [InlineData("close")]
    public async Task HostedBotReportsTransportErrorsSeparatelyFromNormalShutdown(string mode)
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        TaskCompletionSource handshake = new(TaskCreationOptions.RunContinuationsAsynchronously);
        server.DataReceived += data => { if (data[0] == (byte)CtosMessage.JoinGame) handshake.TrySetResult(); };
        server.BeginReceive();
        using var cts = new CancellationTokenSource();
        await using var session = _service.StartBot(_info, client, cts.Token);
        await handshake.Task.WaitAsync(TimeSpan.FromSeconds(5));
        IOException fault = new("test disconnect");
        if (mode == "cancel") cts.Cancel();
        else client.Close(mode == "error" ? fault : null);
        await session.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        if (mode == "error")
        {
            Assert.Same(fault, session.LastError);
            Assert.Same(fault, await Assert.ThrowsAsync<IOException>(() => session.WaitForCompletionAsync(true)));
        }
        else
        {
            Assert.Null(session.LastError);
            await session.WaitForCompletionAsync(true);
        }
        Assert.Empty(_service.GetActiveSessions());
    }

    public void Dispose()
    {
        _service.Dispose();
        Environment.CurrentDirectory = _previous;
        Directory.Delete(_root, true);
    }
}
