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
        private YGOClient _client;
        private readonly ILogger<Player> _logger;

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
            _client.Send(packet);
        }

        public void Disconnect()
        {
            _client.Close();
        }

        public void OnDisconnected()
        {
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
                    Disconnect();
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

            string password = packet.Remaining >= 2
                ? packet.ReadUnicodeAutoLength(30)
                : string.Empty;
            JoinPassword = password;

            if (_server is not null)
            {
                Game? target = _server.ResolveGameForJoin(this, password);
                if (target is null)
                {
                    Disconnect();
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
