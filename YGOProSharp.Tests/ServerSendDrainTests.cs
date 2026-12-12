namespace YGOProSharp.Tests;

public sealed class ServerSendDrainTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SlowPlayerReceivesWinReplayAndDuelEndBeforeClose(bool multiRoom)
    {
        CoreServer server = new(new ServerTestFakeDuelFactory(), TestRepository(TestCard(1)), new ServerOptions
        {
            EnableMultiRoom = multiRoom, EnableNetworkListener = false,
            Game = new GameOptions { Banlist = -1, StartHand = 1, DeckRules = new DeckRules(MainDeckMinSize: 1) }
        });
        server.StartEmbedded();
        var (peer, transport) = InMemoryNetworkTransport.CreatePair();
        using BlockingTransport blocked = new(transport);
        try
        {
            server.AddClient(new YGOClient(blocked));
            YGOClient slow = new(peer), other = server.ConnectLocalClient();
            SendPlayerJoin(slow, "slow", "finish");
            SendPlayerJoin(other, "other", "finish");
            server.Tick();
            foreach (var client in new[] { slow, other })
            {
                SendSingleCardDeck(client, 1);
                SendSimpleCtos(client, CtosMessage.HsReady);
            }
            server.Tick();
            SendSimpleCtos(slow, CtosMessage.HsStart);
            server.Tick();
            SendByteCtos(slow, CtosMessage.HandResult, 2);
            SendByteCtos(other, CtosMessage.HandResult, 1);
            server.Tick();
            SendByteCtos(slow, CtosMessage.TpResult, 1);
            PumpServerAndClients(server, slow, other);
            Assert.True(server.TryGetRoom("finish", out var room));
            Assert.Equal(GameState.Duel, room!.State);
            List<byte[]> received = [];
            slow.PacketReceivedRaw += msg => received.Add(msg.ToArray());
            blocked.Pause = true;
            SendSimpleCtos(other, CtosMessage.Surrender);
            SendChat(other, "终局后同一轮到达的旧消息");
            server.Tick();
            Assert.Equal(GameState.End, room.State);
            Assert.True(blocked.IsConnected);
            Assert.False(blocked.Closed.Task.IsCompleted);
            Assert.Equal(1, blocked.Started);
            if (multiRoom)
            {
                SendPlayerJoin(server.ConnectLocalClient(), "new", "finish");
                server.Tick();
                Assert.True(server.TryGetRoom("finish", out var next));
                Assert.NotSame(room, next);
                Assert.Equal("new", next!.HostPlayer.Name);
            }
            blocked.Release.TrySetResult();
            Assert.Null(await blocked.Closed.Task.WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken));
            slow.Update();
            Assert.False(slow.IsConnected);
            Assert.Collection(received,
                win => Assert.True(win is [(byte)StocMessage.GameMsg, (byte)GameMessage.Win, 0, 0]),
                replay => Assert.True(replay is [(byte)StocMessage.Replay, _, ..]),
                end => Assert.Equal([(byte)StocMessage.DuelEnd], end));
            server.Tick();
            Assert.Equal(multiRoom, server.IsRunning);
        }
        finally
        {
            blocked.Release.TrySetResult();
            server.Stop();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StalledSendTimesOutButForcedCloseDoesNotWait(bool graceful)
    {
        var (peer, transport) = InMemoryNetworkTransport.CreatePair();
        using BlockingTransport blocked = new(transport) { Pause = true };
        var player = new Player(new Game(new CoreServer()), new YGOClient(blocked));
        using var packet = new BinaryWriter(new MemoryStream());
        packet.Write((byte)StocMessage.DuelEnd);
        player.Send(packet);
        player.Send(packet);
        if (graceful)
            await player.DisconnectAfterFlushAsync(TimeSpan.FromMilliseconds(20));
        else
            player.Disconnect();
        Assert.False(peer.IsConnected);
        Assert.True(blocked.Closed.Task.IsCompleted);
        Assert.Equal(graceful, await blocked.Closed.Task is TimeoutException);
        blocked.Release.TrySetResult();
        Assert.Equal(1, blocked.Started);
    }

    [Fact]
    public async Task ReplayOnlyJoinAlsoFlushesBeforeDisconnect()
    {
        CoreServer server = new(options: new ServerOptions
        {
            EnableMultiRoom = true,
            JoinAccessValidator = context =>
            {
                using var replay = GamePacketFactory.Create(StocMessage.Replay);
                replay.Write((byte)42);
                context.Player.Send(replay);
                using var end = GamePacketFactory.Create(StocMessage.DuelEnd);
                context.Player.Send(end);
                return new PlayerJoinAccessDecision(false, null, HandledCustomSession: true);
            }
        });
        server.StartEmbedded();
        var (peer, transport) = InMemoryNetworkTransport.CreatePair();
        using BlockingTransport blocked = new(transport) { Pause = true };
        try
        {
            server.AddClient(new YGOClient(blocked));
            YGOClient client = new(peer);
            List<byte[]> received = [];
            client.PacketReceivedRaw += msg => received.Add(msg.ToArray());
            SendPlayerJoin(client, "download", "R#1");
            server.Tick();
            Assert.Equal(0, server.RoomCount);
            Assert.True(peer.IsConnected);
            blocked.Release.TrySetResult();
            Assert.Null(await blocked.Closed.Task.WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken));
            client.Update();
            Assert.Collection(received,
                replay => Assert.Equal([(byte)StocMessage.Replay, (byte)42], replay),
                end => Assert.Equal([(byte)StocMessage.DuelEnd], end));
        }
        finally
        {
            blocked.Release.TrySetResult();
            server.Stop();
        }
    }

    private sealed class BlockingTransport(INetworkTransport inner) : INetworkTransport
    {
        public bool Pause { get; set; }
        public int Started { get; private set; }
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<Exception?> Closed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public event Action? Connected { add => inner.Connected += value; remove => inner.Connected -= value; }
        public event Action<Exception?>? Disconnected { add => inner.Disconnected += value; remove => inner.Disconnected -= value; }
        public event Action<byte[]>? DataReceived { add => inner.DataReceived += value; remove => inner.DataReceived -= value; }
        public bool IsConnected => inner.IsConnected;
        public IPAddress RemoteIPAddress => inner.RemoteIPAddress;
        public bool IsMessageFramed => inner.IsMessageFramed;
        public void BeginReceive() => inner.BeginReceive();
        public void BeginSend(byte[] data) => _ = SendAsync(data);
        public async Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            if (Pause)
            {
                Started++;
                await Release.Task.WaitAsync(cancellationToken);
            }
            if (inner.IsConnected)
                await inner.SendAsync(data, cancellationToken);
        }
        public void Close(Exception? error = null)
        {
            inner.Close(error);
            Closed.TrySetResult(error);
        }
        public void Dispose() => inner.Dispose();
    }
}
