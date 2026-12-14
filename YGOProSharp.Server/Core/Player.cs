using System.IO;
using Microsoft.Extensions.Logging;
using YGOProSharp.Core.Cards;
using YGOProSharp.Abstractions.Logging;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.Protocol.Utils;

namespace YGOProSharp.Server
{
    /// <summary>
    /// 每个连接对应的 protocol adapter，负责解析 CTOS packet 并调用 <see cref="Game"/> 领域操作。
    /// </summary>
    public class Player
    {
        public Game Game { get; private set; } = null!;
        public string Name { get; private set; } = null!;
        public bool IsAuthentified { get; private set; }
        public int Type { get; set; }
        public Deck Deck { get; private set; } = null!;
        public PlayerState State { get; set; }

        internal void SetServerDeck(Deck deck)
        {
            ArgumentNullException.ThrowIfNull(deck);
            Deck = deck;
        }
        public string JoinPassword { get; private set; } = string.Empty;
        public string RawPlayerInfoName { get; private set; } = string.Empty;
        public string? Vpass { get; private set; }
        public string SeatOrigin { get; set; } = "human";
        public string? RemoteAddress => _client.RemoteIPAddress?.ToString();
        private readonly CoreServer? _server;
        private readonly YGOClient _client;
        private readonly ILogger<Player> _logger;
        private bool _leftRoom;
        private const int MaxQueuedPackets = 4096;
        internal static readonly TimeSpan SendDrainTimeout = TimeSpan.FromSeconds(5);
        private readonly Queue<byte[]> _outgoing = new();
        private bool _sending;
        private bool _closed;
        private TaskCompletionSource? _drained;

        public Player(Game game, YGOClient client)
            : this(game, client, server: null)
        {
        }

        internal Player(Game game, YGOClient client, CoreServer? server)
        {
            Game = game;
            _server = server;
            Type = (int)PlayerType.Undefined;
            State = PlayerState.None;
            _client = client;
            _logger = AppLog.CreateLogger<Player>();
        }

        internal Player(CoreServer server, YGOClient client)
        {
            _server = server;
            Type = (int)PlayerType.Undefined;
            State = PlayerState.None;
            _client = client;
            _logger = AppLog.CreateLogger<Player>();
        }

        public void Send(BinaryWriter packet)
        {
            // 广播方会复用或释放 writer，入队时即固定本连接的内容。
            bool overflow;
            lock (_outgoing)
            {
                if (_closed || _drained is not null)
                    return;
                overflow = _outgoing.Count >= MaxQueuedPackets;
                if (!overflow)
                {
                    _outgoing.Enqueue(((MemoryStream)packet.BaseStream).ToArray());
                    if (_sending)
                        return;
                    _sending = true;
                }
            }
            if (overflow)
                Disconnect(new IOException("Player send queue is full."));
            else
                _ = SendQueuedAsync();
        }

        private async Task SendQueuedAsync()
        {
            try
            {
                while (true)
                {
                    byte[]? packet;
                    lock (_outgoing)
                    {
                        if (!_outgoing.TryDequeue(out packet))
                        {
                            _sending = false;
                            _drained?.TrySetResult();
                            return;
                        }
                    }
                    await _client.SendAsync(packet).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                Disconnect(ex);
            }
        }

        public void Disconnect() => Disconnect(null);

        private void Disconnect(Exception? error)
        {
            if (CloseQueue())
                _client.Close(error);
        }

        private bool CloseQueue()
        {
            lock (_outgoing)
            {
                if (_closed)
                    return false;
                _closed = true;
                _outgoing.Clear();
                _drained?.TrySetResult();
                return true;
            }
        }

        // 正常终局仅等待该玩家的最后一批消息，不阻塞其他连接或房间的 Tick。
        internal async Task DisconnectAfterFlushAsync(TimeSpan timeout)
        {
            TryLeaveRoom();
            Task pending;
            lock (_outgoing)
            {
                if (_closed || _drained is not null)
                    return;
                _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
                pending = _sending ? _drained.Task : Task.CompletedTask;
            }
            try
            {
                await pending.WaitAsync(timeout).ConfigureAwait(false);
                Disconnect();
            }
            catch (TimeoutException ex)
            {
                Disconnect(ex);
            }
        }

        internal bool TryLeaveRoom()
        {
            if (_leftRoom)
                return false;
            _leftRoom = true;
            return true;
        }

        public void OnDisconnected()
        {
            CloseQueue();
            _logger.LogInformation("Player {PlayerName} disconnected. Authenticated={Authenticated}, Type={PlayerType}.", Name, IsAuthentified, Type);
            if (IsAuthentified && Game is not null)
                Game.RemovePlayer(this);
        }

        public void SendTypeChange()
        {
            BinaryWriter packet = GamePacketFactory.Create(StocMessage.TypeChange);
            packet.Write((byte)(Type + (Game.HostPlayer.Equals(this) ? (int)PlayerType.Host : 0)));
            Send(packet);
        }

        public bool Equals(Player player)
        {
            return ReferenceEquals(this, player);
        }

        public void Parse(BinaryReader packet)
        {
            Parse(packet.ReadBytes((int)(packet.BaseStream.Length - packet.BaseStream.Position)));
        }

        public void Parse(ReadOnlySpan<byte> packet)
        {
            // 断开事件在下一轮 Update 才到达，离场前排队的请求不再属于当前座位。
            if (_leftRoom || (IsAuthentified && Game.State == GameState.End))
                return;
            try
            {
                PacketReader reader = new(packet);
                CtosMessage msg = (CtosMessage)reader.ReadByte();
                if (_logger.IsEnabled(LogLevel.Debug))
                    _logger.LogDebug("Received CTOS {CtosMessage} from {PlayerName}. Length={PacketLength}.", msg, Name, packet.Length);
                // 认证消息（authentication messages）先处理，因为玩家加入房间前大多数 CTOS command 都会被忽略。
                switch (msg)
                {
                    case CtosMessage.PlayerInfo:
                        OnPlayerInfo(ref reader);
                        break;
                    case CtosMessage.JoinGame:
                        OnJoinGame(ref reader);
                        break;
                    case CtosMessage.CreateGame:
                        OnCreateGame(ref reader);
                        break;
                }
                if (!IsAuthentified)
                {
                    _logger.LogDebug("Ignoring unauthenticated CTOS {CtosMessage} from {PlayerName}.", msg, Name);
                    return;
                }
                switch (msg)
                {
                    case CtosMessage.Chat:
                        OnChat(ref reader);
                        break;
                    case CtosMessage.HsToDuelist:
                        Game.MoveToDuelist(this);
                        break;
                    case CtosMessage.HsToObserver:
                        Game.MoveToObserver(this);
                        break;
                    case CtosMessage.LeaveGame:
                        Game.RemovePlayer(this);
                        break;
                    case CtosMessage.HsReady:
                        Game.SetReady(this, true);
                        break;
                    case CtosMessage.HsNotReady:
                        Game.SetReady(this, false);
                        break;
                    case CtosMessage.HsKick:
                        OnKick(ref reader);
                        break;
                    case CtosMessage.HsStart:
                        Game.StartDuel(this);
                        break;
                    case CtosMessage.HandResult:
                        OnHandResult(ref reader);
                        break;
                    case CtosMessage.TpResult:
                        OnTpResult(ref reader);
                        break;
                    case CtosMessage.UpdateDeck:
                        OnUpdateDeck(ref reader);
                        break;
                    case CtosMessage.Response:
                        OnResponse(ref reader);
                        break;
                    case CtosMessage.Surrender:
                        Game.Surrender(this, 0);
                        break;
                    case CtosMessage.RequestField:
                        Game.RequestField(this);
                        break;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to parse packet from {PlayerName}. Length={PacketLength}.", Name, packet.Length);
                throw;
            }
        }

        private void OnPlayerInfo(ref PacketReader packet)
        {
            if (Name != null)
                return;
            string rawName = packet.ReadUnicode(20);
            int dollarIndex = rawName.IndexOf('$');
            if (dollarIndex > 0)
            {
                Name = rawName[..dollarIndex].Trim();
                Vpass = rawName[(dollarIndex + 1)..];
            }
            else
            {
                Name = rawName;
                Vpass = null;
            }
            // 严禁将 $vpass 明文口令保留在可被落库/展示的姓名属性中。
            RawPlayerInfoName = Name;
            _logger.LogInformation("Player identified as {PlayerName}.", Name);
        }

        private void OnCreateGame(ref PacketReader packet)
        {
            if (Name == null || Type != (int)PlayerType.Undefined)
                return;

            HostInfo hostInfo = HostInfo.ReadFrom(ref packet);
            string hostName = packet.Remaining >= 40
                ? packet.ReadUnicode(20)
                : packet.ReadUnicodeAutoLength(20);
            string password = packet.Remaining >= 60
                ? packet.ReadUnicode(30)
                : packet.ReadUnicodeAutoLength(30);
            JoinPassword = password;

            if (_server is not null)
            {
                Game? target = _server.ResolveGameForCreate(this, hostInfo, hostName, password);
                if (target is null)
                {
                    _ = DisconnectAfterFlushAsync(SendDrainTimeout);
                    return;
                }
                Game = target;
            }
            else
            {
                Game.SetRules(hostInfo);
            }

            Game.AddPlayer(this);
            IsAuthentified = true;
            _logger.LogInformation("Player {PlayerName} created game in room '{RoomName}' and authenticated.", Name, Game.RoomName);
        }

        private void OnJoinGame(ref PacketReader packet)
        {
            if (Name == null || Type != (int)PlayerType.Undefined)
                return;

            int version = packet.ReadInt16();
            // if (version != YGOProSharpServer.ClientVersion)
            //     return;

            packet.ReadInt32();//gameid
            packet.ReadInt16();

            if (!JoinGamePacket.TryReadJoinSpec(packet.ReadRemainingBytes(), out string password))
            {
                CoreServer.SendJoinRejection(this, "房间参数过长或 UTF-16 编码无效。");
                _ = DisconnectAfterFlushAsync(SendDrainTimeout);
                return;
            }
            JoinPassword = password;

            if (_server is not null)
            {
                Game? target = _server.ResolveGameForJoin(this, password);
                if (target is null)
                {
                    // 特殊会话（例如直接下载录像）以已排队的最后一个包结束。
                    _ = DisconnectAfterFlushAsync(SendDrainTimeout);
                    return;
                }
                Game = target;
            }

            Game.AddPlayer(this);
            IsAuthentified = true;
            _logger.LogInformation("Player {PlayerName} joined room '{RoomName}'. ClientVersion={ClientVersion}.", Name, Game.RoomName, version);
        }

        private void OnChat(ref PacketReader packet)
        {
            string msg = packet.ReadUnicodeAutoLength(256);
            _logger.LogInformation("Player {PlayerName} sent chat message.", Name);
            Game.Chat(this, msg);
        }

        private void OnKick(ref PacketReader packet)
        {
            int pos = packet.ReadByte();
            _logger.LogInformation("Player {PlayerName} requested kick for position {PlayerSlot}.", Name, pos);
            Game.KickPlayer(this, pos);
        }

        private void OnHandResult(ref PacketReader packet)
        {
            int res = packet.ReadByte();
            _logger.LogInformation("Player {PlayerName} selected hand result {HandResult}.", Name, res);
            Game.HandResult(this, res);
        }

        private void OnTpResult(ref PacketReader packet)
        {
            bool tp = packet.ReadByte() != 0;
            _logger.LogInformation("Player {PlayerName} selected TP result {TpResult}.", Name, tp);
            Game.TpResult(this, tp);
        }

        private void OnUpdateDeck(ref PacketReader packet)
        {
            if (Type == (int)PlayerType.Observer)
                return;
            Deck deck = new Deck(Game.CardRepository);
            int main = packet.ReadInt32();
            int side = packet.ReadInt32();
            if (main < 0 || main > 120 || side < 0 || side > 30 || packet.Remaining < (main + side) * sizeof(int))
            {
                _logger.LogWarning("Rejected malformed deck packet from {PlayerName}. Main={MainCount}, Side={SideCount}.", Name, main, side);
                Disconnect();
                return;
            }
            _logger.LogInformation("Player {PlayerName} updated deck. Main={MainCount}, Side={SideCount}.", Name, main, side);

            for (int i = 0; i < main; i++)
                deck.AddMain(packet.ReadInt32());
            for (int i = 0; i < side; i++)
                deck.AddSide(packet.ReadInt32());
            if (Game.State == GameState.Lobby)
            {
                Deck = deck;
                Game.IsReady[Type] = false;
            }
            else if (Game.State == GameState.Side)
            {
                if (Game.IsReady[Type])
                    return;
                if (!Game.HasServerAssignedRandomDeck(this))
                {
                    if (Deck == null || !Deck.Check(deck))
                    {
                        BinaryWriter error = GamePacketFactory.Create(StocMessage.ErrorMsg);
                        error.Write((byte)3);
                        error.Write(0);
                        Send(error);
                        return;
                    }
                    Deck = deck;
                }
                Game.IsReady[Type] = true;
                Send(GamePacketFactory.Create(StocMessage.DuelStart));
                Game.MatchSide();
            }
        }

        private void OnResponse(ref PacketReader packet)
        {
            if (Game.State != GameState.Duel)
            {
                _logger.LogDebug("Ignoring response from {PlayerName}: game state is {GameState}.", Name, Game.State);
                return;
            }
            if (State != PlayerState.Response)
            {
                _logger.LogDebug("Ignoring response from {PlayerName}: player state is {PlayerState}.", Name, State);
                return;
            }
            ReadOnlySpan<byte> resp = packet.ReadRemainingBytes();
            if (resp.Length > 64)
            {
                _logger.LogWarning("Ignoring oversized response from {PlayerName}. Length={ResponseLength}.", Name, resp.Length);
                return;
            }
            State = PlayerState.None;
            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("Player {PlayerName} submitted response. Length={ResponseLength}.", Name, resp.Length);
            Game.SetResponse(resp);
        }
    }
}
