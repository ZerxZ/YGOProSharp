namespace WindBot.Game;

/// <summary>一次连接独占握手、执行器、收包订阅和聊天队列。连接结束时一起释放。</summary>
internal sealed class ClientConnection(GameClient game, INetworkTransport supplied) : IDisposable
{
    private GameBehavior _behavior;
    private byte[] _joinPacket;
    private string _host;
    private bool _handshakeSent;

    internal INetworkTransport Transport { get; private set; } = supplied;
    internal bool IsCustom { get; } = supplied != null;
    internal bool IsClosed { get; private set; }
    internal YGOClient Client { get; private set; }
    internal ClientChat Chat { get; private set; }
    internal bool IsConnected => Client != null && Transport?.IsConnected == true;

    internal void PrepareJoinPacket(ClientEndpoint endpoint) =>
        _joinPacket ??= endpoint.JoinPacket(Transport is InMemoryNetworkTransport);

    internal void Start(ClientEndpoint endpoint)
    {
        try
        {
            PrepareJoinPacket(endpoint);
            var target = endpoint.Resolve(Transport);
            Transport = target.Transport;
            _host = target.Host;
            Client = new YGOClient(Transport);
            Chat = new ClientChat(Client, game.ChatIntervalMilliseconds, game.MaxQueuedChatMessages);
            _behavior = new GameBehavior(game, game.CardRepository);
            Client.Connected += SendHandshake;
            Client.PacketReceived += OnPacket;
            Client.Disconnected += OnDisconnected;

            if (Transport is InMemoryNetworkTransport memory)
            {
                memory.Connect();
                if (!memory.IsConnected)
                    throw new InvalidOperationException("内存通道已经关闭，请使用新的通道连接。");
            }
            else
                target.Connect?.Invoke(Client);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal void Tick()
    {
        // 已连接的外部通道可能没有 Connected 通知，也可能在首次 Update 时补发。
        if (!_handshakeSent && IsConnected)
            SendHandshake();

        Client?.Update();
        if (IsConnected)
            Chat.Flush();
    }

    private void SendHandshake()
    {
        if (_handshakeSent || !IsConnected)
            return;
        _handshakeSent = true;

        using (var packet = GamePacketFactory.Create(CtosMessage.ExternalAddress))
        {
            packet.Write(0U);
            packet.WriteUnicodeAutoLength(_host, 255);
            Client.Send(packet);
        }
        if (!IsConnected)
            return;

        using (var packet = GamePacketFactory.Create(CtosMessage.PlayerInfo))
        {
            packet.WriteUnicode(game.Username ?? "WindBot", 20);
            Client.Send(packet);
        }
        if (IsConnected)
            Client.Send(_joinPacket);
    }

    private void OnPacket(BinaryReader reader)
    {
        using var scope = game.Runtime.Enter();
        _behavior.OnPacket(reader);
    }

    private void OnDisconnected(Exception error)
    {
        Dispose();
        game.NotifyDisconnected(error);
    }

    public void Dispose()
    {
        if (IsClosed)
            return;
        IsClosed = true;
        if (Client != null)
        {
            Client.Connected -= SendHandshake;
            Client.PacketReceived -= OnPacket;
            Client.Disconnected -= OnDisconnected;
            Client = null;
        }
        var transport = Transport;
        Transport = null;
        Chat = null;
        game.Advisor?.Close(game.InstanceId);
        try
        {
            _behavior?.Dispose();
        }
        finally
        {
            _behavior = null;
            transport?.Dispose();
        }
    }
}
