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
            WindBot.WindBotService service = new(new WindBot.WindBotRuntimeOptions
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
        }
        finally
        {
            Environment.CurrentDirectory = previousDirectory;
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task WindBotServiceStartBotCapturesStartupErrorAsync()
    {
        await using WindBot.WindBotService service = new(new WindBot.WindBotRuntimeOptions
        {
            CardRepository = TestNamedRepository(),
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
    }
}
