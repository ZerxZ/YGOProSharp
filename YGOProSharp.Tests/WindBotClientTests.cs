namespace YGOProSharp.Tests;

public sealed class WindBotClientTests
{
    [Fact]
    public void WindBotDirectClientProducesCtosPacketsSynchronously()
    {
        string previousDirectory = Environment.CurrentDirectory;
        string temporaryDirectory = Path.Combine(Path.GetTempPath(), "YGOProSharpDirectBot_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(temporaryDirectory, "Decks"));

        try
        {
            File.WriteAllLines(Path.Combine(temporaryDirectory, "Decks", "AI_Yubel.ydk"),
            [
                "1",
                "!side",
                "2"
            ]);
            Environment.CurrentDirectory = temporaryDirectory;

            INamedCardRepository botCards = TestNamedRepository(TestNamedCard(1), TestNamedCard(2));
            using WindBot.WindBotService service = new(new WindBot.WindBotRuntimeOptions
            {
                CardRepository = botCards
            });

            List<CtosMessage> producedEvents = new();
            using WindBot.WindBotDirectClient directClient = service.CreateDirectClient(new WindBot.WindBotInfo
            {
                Name = "DirectBot",
                Deck = "AI_Yubel",
                Chat = false
            });
            directClient.CtosPacketProduced += pkt => producedEvents.Add((CtosMessage)pkt.Span[0]);

            directClient.Start(pumpInitialHandshake: true);
            AssertTrue(directClient.IsStarted);
            AssertTrue(directClient.IsConnected);

            IReadOnlyList<byte[]> handshakePackets = directClient.DrainCtosPackets();
            AssertEqual(3, handshakePackets.Count);
            AssertEqual((byte)CtosMessage.ExternalAddress, handshakePackets[0][0]);
            AssertEqual((byte)CtosMessage.PlayerInfo, handshakePackets[1][0]);
            AssertEqual((byte)CtosMessage.JoinGame, handshakePackets[2][0]);
            AssertEqual(3, producedEvents.Count);

            // 同步喂入 JoinGame + TypeChange（Host），无需后台线程即可立刻拿到 UpdateDeck + HsReady
            using (MemoryStream joinPayload = new())
            using (BinaryWriter writer = new(joinPayload, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(0U);
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write((byte)5);
                directClient.FeedStocPacket(StocMessage.JoinGame, joinPayload.ToArray());
            }
            directClient.FeedStocPacket(StocMessage.TypeChange, [(byte)PlayerType.Host]);

            IReadOnlyList<byte[]> readyPackets = directClient.DrainCtosPackets();
            AssertTrue(readyPackets.Any(p => p[0] == (byte)CtosMessage.UpdateDeck));
            AssertTrue(readyPackets.Any(p => p[0] == (byte)CtosMessage.HsReady));

            // 喂入 SelectHand，验证同步产出 HandResult
            directClient.FeedStocPacket(StocMessage.SelectHand);
            AssertTrue(directClient.TryDequeueCtosPacket(out byte[] handPacket));
            AssertEqual((byte)CtosMessage.HandResult, handPacket[0]);

            // 直接发起聊天与投降
            directClient.Chat("gg");
            directClient.Surrender();
            IReadOnlyList<byte[]> controlPackets = directClient.DrainCtosPackets();
            AssertEqual(2, controlPackets.Count);
            AssertEqual((byte)CtosMessage.Chat, controlPackets[0][0]);
            AssertEqual((byte)CtosMessage.Surrender, controlPackets[1][0]);
            VerifyHandshakeOrder(service);
            VerifyConnectionLifetime(service);
        }
        finally
        {
            Environment.CurrentDirectory = previousDirectory;
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }

    private static WindBot.WindBotInfo LocalBot() => new()
    {
        Name = "Local", Deck = "AI_Yubel", Chat = false,
        DeckData = new("local", [1], [], [2], []),
        ChatIntervalMilliseconds = 0, MaxQueuedChatMessages = 2
    };

    private static void VerifyHandshakeOrder(WindBot.WindBotService service)
    {
        using var bot = service.CreateDirectClient(LocalBot());
        bot.CtosPacketProduced += packet =>
        {
            // 同步宿主可在收到首包时立即回包。内层 Tick 不能打断握手。
            if (packet.Span[0] == (byte)CtosMessage.ExternalAddress)
                bot.FeedStocPacket(StocMessage.SelectHand);
        };
        bot.Start(pumpInitialHandshake: false);
        Assert.Empty(bot.DrainCtosPackets());
        bot.Tick();
        bot.Tick();
        Assert.Equal([CtosMessage.ExternalAddress, CtosMessage.PlayerInfo, CtosMessage.JoinGame, CtosMessage.HandResult],
            bot.DrainCtosPackets().Select(p => (CtosMessage)p[0]));
    }

    private static void VerifyConnectionLifetime(WindBot.WindBotService service)
    {
        var (transport, peer) = InMemoryNetworkTransport.CreatePair(connected: false);
        using var client = service.CreateLocalClient(LocalBot(), transport);
        var packets = new List<byte[]>();
        peer.DataReceived += packets.Add;
        peer.BeginReceive();
        client.Tick();
        Assert.Equal(3, packets.Count);
        client.Start(transport);
        client.Tick();
        Assert.True(peer.IsConnected);
        Assert.Equal(3, packets.Count);

        client.DelayChat(60_000);
        client.Chat("drop");
        client.Chat("old");
        client.Chat("older");
        Assert.Equal(2, client.PendingChatCount);
        Assert.False(client.FlushPendingChats());
        client.ChatImmediate("now");
        Assert.Equal((byte)CtosMessage.Chat, packets[^1][0]);
        Assert.Equal("now", Encoding.Unicode.GetString(packets[^1], 1, packets[^1].Length - 1).TrimEnd('\0'));

        peer.BeginSend([(byte)StocMessage.SelectHand]);
        client.Tick();
        Assert.Equal(nameof(StocMessage.SelectHand), client.CurrentSTOCMessage);
        int disconnected = 0;
        client.Disconnected += _ => disconnected++;
        peer.Close();
        client.Tick();
        client.Tick();
        Assert.Equal(1, disconnected);
        Assert.Equal(0, client.PendingChatCount);

        var (second, other) = InMemoryNetworkTransport.CreatePair();
        packets.Clear();
        other.DataReceived += packets.Add;
        other.BeginReceive();
        client.Start(second);
        Assert.Null(client.CurrentSTOCMessage);
        client.Tick();
        client.Chat("new");
        Assert.Equal([CtosMessage.ExternalAddress, CtosMessage.PlayerInfo, CtosMessage.JoinGame, CtosMessage.Chat],
            packets.Select(p => (CtosMessage)p[0]));
        client.Dispose();
        Assert.False(other.IsConnected);
        Assert.Throws<ObjectDisposedException>(() => client.Start());

        // 在宿主回调中关闭连接时，不能再发送握手余下的包，也不能漏掉释放。
        using var early = service.CreateDirectClient(LocalBot());
        early.CtosPacketProduced += _ => early.Close();
        early.Start();
        Assert.False(early.IsConnected);
        Assert.Equal((byte)CtosMessage.ExternalAddress, Assert.Single(early.DrainCtosPackets())[0]);
        Assert.Throws<ObjectDisposedException>(() => early.Start());

        using var failed = service.CreateDirectClient(LocalBot());
        failed.CtosPacketProduced += _ => throw new IOException("test handshake");
        Assert.Throws<IOException>(() => failed.Start());
        Assert.False(failed.IsStarted);
        Assert.False(failed.IsConnected);
    }

    [Fact]
    public async Task WindBotServiceStartBotCapturesStartupErrorAsync()
    {
        await using WindBot.WindBotService service = new(new WindBot.WindBotRuntimeOptions
        {
            CardRepository = TestNamedRepository(TestNamedCard(1), TestNamedCard(2)),
            TickDelayMilliseconds = 5
        });

        (InMemoryNetworkTransport clientTransport, InMemoryNetworkTransport serverTransport) = InMemoryNetworkTransport.CreatePair();
        using WindBot.WindBotSession session = service.StartBot(
            new WindBot.WindBotInfo
            {
                Name = "BrokenDeckBot",
                Deck = "Yubel",
                DeckFile = "missing_deck_" + Guid.NewGuid().ToString("N")
            },
            clientTransport);

        await WaitAsync(session.Completion.ContinueWith(_ => true));
        AssertFalse(session.IsRunning);
        AssertTrue(session.LastError is InvalidOperationException);
        AssertEqual(0, service.GetActiveSessions().Count);
        AssertFalse(serverTransport.IsConnected);

        bool threw = false;
        try
        {
            await session.WaitForCompletionAsync(throwOnError: true);
        }
        catch (InvalidOperationException)
        {
            threw = true;
        }
        AssertTrue(threw);

        // 任务尚未运行就被取消也要释放移交给服务的通道。
        var (pending, peer) = InMemoryNetworkTransport.CreatePair();
        await using var cancelled = service.StartBot(LocalBot(), pending, new CancellationToken(canceled: true));
        await cancelled.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Null(cancelled.LastError);
        Assert.False(peer.IsConnected);
        Assert.Empty(service.GetActiveSessions());
        await VerifyStoppedCallbacks(service);
    }

    private static async Task VerifyStoppedCallbacks(WindBot.WindBotService service)
    {
        var (transport, peer) = InMemoryNetworkTransport.CreatePair();
        var joined = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        peer.DataReceived += data =>
        {
            if (data[0] == (byte)CtosMessage.JoinGame)
                joined.TrySetResult();
        };
        peer.BeginReceive();

        var session = service.StartBot(LocalBot(), transport);
        int notifications = 0;
        session.Stopped += (_, _) => throw new InvalidOperationException("test observer");
        session.Stopped += (stopped, _) =>
        {
            stopped.Dispose();
            notifications++;
        };
        await joined.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var error = new IOException("test disconnect");
        transport.Close(error);
        await session.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Same(error, session.LastError);
        Assert.Equal(1, notifications);
        Assert.Empty(service.GetActiveSessions());
    }
}
