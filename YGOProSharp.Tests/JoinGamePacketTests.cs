using WindBot;

namespace YGOProSharp.Tests;

public sealed class JoinGamePacketTests
{
    private static IReadOnlyList<byte[]> CaptureBotHandshake(string room, string name)
    {
        string deck = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.ydk");
        try
        {
            File.WriteAllText(deck, "1001");
            using WindBotService service = new(new WindBotRuntimeOptions { CardRepository = TestNamedRepository(TestNamedCard(1001)) });
            using var bot = service.CreateDirectClient(new WindBotInfo
            {
                Name = name, Deck = "AI_Yubel", DeckFile = deck, Chat = false, HostInfo = room
            });
            bot.Start();
            return bot.DrainCtosPackets();
        }
        finally
        {
            File.Delete(deck);
        }
    }

    [Theory]
    [InlineData("", 49)]
    [InlineData("01234567890123456🐉", 49)]
    [InlineData("012345678901234567🐉", 69)]
    [InlineData("01234567890123456789x", 69)]
    [InlineData("RD#012345678901234567890123🐉", 69)]
    public async Task AgentAndBotUseTheSameLosslessJoinLayout(string spec, int length)
    {
        var (client, peer) = InMemoryNetworkTransport.CreatePair();
        TaskCompletionSource<byte[]> received = new(TaskCreationOptions.RunContinuationsAsynchronously);
        peer.DataReceived += data => { if (data[0] == (byte)CtosMessage.JoinGame) received.TrySetResult(data); };
        peer.BeginReceive();
        using AgentDuelSession session = new("id", Guid.NewGuid(), "test", "room", spec, client,
            () => EmptyNamedCardRepository.Instance);
        var packet = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(length, packet.Length);
        Assert.Equal(new byte[] { (byte)CtosMessage.JoinGame, 0x62, 0x13, 0xcc, 0xcc, 0, 0, 0, 0 }, packet[..9]);
        Assert.Equal(spec, Encoding.Unicode.GetString(packet, 9, spec.Length * 2));
        Assert.All(packet[(9 + spec.Length * 2)..], b => Assert.Equal(0, b));
        Assert.Equal(Assert.Single(CaptureBotHandshake(spec, "bot"), p => p[0] == (byte)CtosMessage.JoinGame), packet);
        if (length == 49)
            Assert.Equal(JoinGamePacket.Create(0x1362, spec, extended: false), packet);
    }

    [Fact]
    public void DirectBotsJoinDistinctLongRoomsWithoutCreatingTheTruncatedPrefix()
    {
        CoreServer server = new(options: new ServerOptions { EnableNetworkListener = false, EnableMultiRoom = true });
        server.StartEmbedded();
        try
        {
            string prefix = new('决', 19);
            foreach (string suffix in new[] { "甲🐉", "乙🐉" })
            {
                string room = prefix + suffix;
                Game expected = server.CreateRoom(room);
                YGOClient client = server.ConnectLocalClient();
                foreach (var packet in CaptureBotHandshake(room, suffix))
                    client.Send(packet);
                PumpServerAndClients(server, client);
                Assert.Equal(suffix, expected.Players[0]?.Name);
                Assert.Equal(room, expected.Players[0]?.JoinPassword);
            }
            Assert.Equal(2, server.RoomCount);
            Assert.False(server.TryGetRoom(prefix, out _));
        }
        finally
        {
            server.Stop();
        }
    }

    [Fact]
    public void ServerDoesNotCreateATruncatedRoomForAnOversizedJoin()
    {
        CoreServer server = new(options: new ServerOptions { EnableNetworkListener = false, EnableMultiRoom = true });
        server.StartEmbedded();
        try
        {
            YGOClient client = server.ConnectLocalClient();
            byte[] player = new byte[41];
            player[0] = (byte)CtosMessage.PlayerInfo;
            player[1] = (byte)'A';
            client.Send(player);
            byte[] header = JoinGamePacket.Create(0x1362, "", extended: false)[..9];
            byte[] oversized = [.. header, .. Encoding.Unicode.GetBytes(new string('决', 31) + "\0")];
            client.Send(oversized);
            PumpServerAndClients(server, client);
            Assert.Equal(0, server.RoomCount);
            Assert.False(client.IsConnected);
        }
        finally
        {
            server.Stop();
        }
    }

    [Fact]
    public void HttpBotCanOptInToExtendedJoin()
    {
        NameValueCollection query = new() { ["name"] = "bot", ["host"] = "127.0.0.1", ["port"] = "7911" };
        Assert.False(WindBotServerModeHost.CreateInfoFromQuery(query).ExtendedJoinGame);
        query["extendedjoingame"] = "true";
        Assert.True(WindBotServerModeHost.CreateInfoFromQuery(query).ExtendedJoinGame);
        query["extendedjoingame"] = "invalid";
        Assert.Null(WindBotServerModeHost.CreateInfoFromQuery(query));
    }

    [Fact]
    public async Task InvalidSpecsFailBeforeAJoinIsSentOrASessionIsRegistered()
    {
        using WindBotService service = new();
        using AgentSessionManager manager = new(() => throw new InvalidOperationException("unexpected transport"),
            () => EmptyNamedCardRepository.Instance);
        string longName = new('测', 20);
        var legacyError = Assert.Throws<ArgumentException>(() => service.StartBot(new WindBotInfo { HostInfo = longName }));
        Assert.Contains("19", legacyError.Message);
        foreach (var spec in new[] { "RD#" + new string('甲', 27), new string('甲', 28) + "🐉", "a\0b", "a\ud83d", "\udc09b" })
        {
            var (client, peer) = InMemoryNetworkTransport.CreatePair();
            Assert.Throws<ArgumentException>(() => service.StartBot(new WindBotInfo { HostInfo = spec }, client));
            Assert.False(peer.IsConnected);
            var result = await manager.CreateAndJoinSessionAsync(Guid.NewGuid(), [], 1, "name", spec);
            Assert.False(result.Ok);
            Assert.NotEmpty(result.Message);
        }
        Assert.Empty(service.GetActiveSessions());
    }

    [Fact]
    public void ServerAcceptsLegacyFieldsAndRejectsBrokenOrOversizedRoomNames()
    {
        var legacy = Encoding.Unicode.GetBytes(new string('决', 20));
        Assert.True(JoinGamePacket.TryReadJoinSpec(legacy, out string decoded));
        Assert.Equal(new string('决', 20), decoded);
        Assert.True(JoinGamePacket.TryReadJoinSpec([65, 0, 0, 0, 0xff], out decoded));
        Assert.Equal("A", decoded);
        Assert.False(JoinGamePacket.TryReadJoinSpec([65], out _));
        Assert.False(JoinGamePacket.TryReadJoinSpec([0x3d, 0xd8], out _));
        Assert.False(JoinGamePacket.TryReadJoinSpec(Encoding.Unicode.GetBytes(new string('决', 31)), out _));
        Assert.Equal("房#A", AgentSessionManager.ExtractTargetRoomName("RD#房#A"));
    }
}
