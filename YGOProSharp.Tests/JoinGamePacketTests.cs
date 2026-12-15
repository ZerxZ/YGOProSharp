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
    [InlineData("01234567890123456🐉", 49)]
    [InlineData("012345678901234567🐉", 69)]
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
