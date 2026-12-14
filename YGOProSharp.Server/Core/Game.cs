using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using Microsoft.Extensions.Logging;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.Abstractions.Logging;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.Protocol.Utils;

namespace YGOProSharp.Server
{
    /// <summary>
    /// 房间与 duel 状态机（state machine）。网络 client 通过 <see cref="Player"/> 进入，native duel 工作留在 <see cref="IDuelSession"/> 后面。
    /// </summary>
    public class Game : IGame
    {
        public const int DEFAULT_LIFEPOINTS = 8000;
        public const int DEFAULT_TAG_LIFEPOINTS = DEFAULT_LIFEPOINTS * 2;
        public const int DEFAULT_START_HAND = 5;
        public const int DEFAULT_DRAW_COUNT = 1;
        public const int DEFAULT_TIMER = 240;
        public const int WIN_REASON_SUDDEN_DEATH = 0x11;

        public Banlist Banlist { get; private set; } = null!;
        public string RoomName { get; internal set; } = "default";
        public bool IsManagedRoom { get; internal set; }
        public int Mode { get; set; }
        public int Region { get; set; }
        public int MasterRule { get; set; }
        public int StartLp { get; set; }
        public int StartHand { get; set; }
        public int DrawCount { get; set; }
        public int Timer { get; set; }
        public bool IsTimerEnabled => Timer > 0;
        public bool EnablePriority { get; set; }
        public bool NoCheckDeck { get; set; }
        public bool NoShuffleDeck { get; set; }
        private int _matchWins = 2;
        public int MatchWins
        {
            get => _matchWins;
            set
            {
                _matchWins = Math.Max(1, value);
                EnsureMatchCapacity(_matchWins * 2 - 1);
            }
        }
        public RandomDeckMode RandomDeckMode { get; set; }
        public int ChaosMainDeckSize { get; set; } = 40;
        public bool IsSuddenDeath { get; private set; }
        public int SuddenDeathTargetTurn { get; private set; }
        public bool IsMatch { get; private set; }
        public bool IsTag { get; private set; }
        public bool IsDuelSwapped { get; private set; }
        public bool IsTpSelect { get; private set; }
        public CoreServer Server => _server;
        public IReadOnlyList<string> ExtraScripts => _extraScripts;
        public IReadOnlyDictionary<string, string> CustomTags => _customTags;

        public GameState State { get; private set; }
        public DateTime SideTimer { get; private set; }
        public DateTime TpTimer { get; private set; }
        public DateTime RpsTimer { get; private set; }
        public int TurnCount { get; set; }
        public int CurrentPlayer { get; set; }
        public int[] LifePoints { get; set; }

        public Player[] Players { get; private set; }
        public Player[] CurPlayers { get; private set; }
        public bool[] IsReady { get; private set; }
        public List<Player> Observers { get; private set; }
        public Player HostPlayer { get; private set; } = null!;

        public Replay Replay { get; private set; } = null!;
        public int Winner { get; private set; }
        public int[] MatchResults { get; private set; }
        public int[] MatchReasons { get; private set; }
        public int DuelCount;
        public ICardRepository CardRepository { get; }

        private CoreServer _server;
        private readonly IDuelFactory? _duelFactory;
        private readonly ILogger<Game> _logger;
        private readonly GameOptions _options;
        private readonly IDeckValidator _deckValidator;
        private readonly List<string> _extraScripts;
        private readonly Dictionary<string, string> _customTags;
        // Native session 生命周期从 lobby 进入 duel 时开始，并在 EndDuel/End 结束。
        private IDuelSession _duel = null!;
        private GameAnalyser _analyser;
        private int[] _handResult;
        private int _startplayer;
        private int _lastresponse;
        private long _lastReplayResponsePosition = -1;

        private int[] _timelimit;
        private DateTime? _time;
        private Player[] _duelPlayers = Array.Empty<Player>();
        private readonly HashSet<int> _pendingTagSurrenderSlots = new();
        private readonly Dictionary<Player, RandomDeckMode> _personalRandomModes = new();
        private Deck?[]? _matchInitialRandomDecks;

        private bool _matchKill;
        private int _forcedMatchWinner = -1;
        private int _luaErrorFileCount;

        private void EnsureMatchCapacity(int minSlots)
        {
            int targetLen = Math.Max(3, minSlots);
            if (MatchResults is not null && MatchResults.Length < targetLen)
            {
                int[] nextResults = new int[targetLen];
                Array.Copy(MatchResults, nextResults, MatchResults.Length);
                MatchResults = nextResults;
            }
            if (MatchReasons is not null && MatchReasons.Length < targetLen)
            {
                int[] nextReasons = new int[targetLen];
                Array.Copy(MatchReasons, nextReasons, MatchReasons.Length);
                MatchReasons = nextReasons;
            }
        }

        private void DisposeDuelSafely()
        {
            IDuelSession? duel = _duel;
            _duel = null!;
            if (duel is null)
                return;

            try
            {
                duel.End();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error while disposing native duel session for room '{RoomName}'.", RoomName);
            }
        }

        public event Action<object, EventArgs>? OnNetworkReady;
        public event Action<object, EventArgs>? OnNetworkEnd;
        public event Action<object, EventArgs>? OnGameStart;
        public event Action<object, EventArgs>? OnGameEnd;
        public event Action<object, EventArgs>? OnDuelEnd;
        public event Action<object, PlayerEventArgs>? OnPlayerJoin;
        public event Action<object, PlayerEventArgs>? OnPlayerLeave;
        public event Action<object, PlayerMoveEventArgs>? OnPlayerMove;
        public event Action<object, PlayerEventArgs>? OnPlayerReady;
        public event Action<object, PlayerChatInterceptEventArgs>? OnBeforePlayerChat;
        public event Action<object, PlayerChatEventArgs>? OnPlayerChat;
        public event Action<object, DuelStartContext>? OnBeforeDuelStart;
        public event Action<object, DuelPublicActionEventArgs>? OnPublicDuelEvent;

        internal void RaisePublicDuelEvent(
            string kind,
            int duelSide,
            int cardCode = 0,
            int location = 0,
            int sequence = 0,
            int value = 0)
        {
            Action<object, DuelPublicActionEventArgs>? handler = OnPublicDuelEvent;
            if (handler is null)
                return;

            int lobbyTeam = duelSide is 0 or 1 ? GetLobbyTeamFromDuelSide(duelSide) : -1;
            string? actor = duelSide is 0 or 1 && duelSide < CurPlayers.Length
                ? CurPlayers[duelSide]?.Name
                : null;
            int team0Lp = LifePoints[IsDuelSwapped ? 1 : 0];
            int team1Lp = LifePoints[IsDuelSwapped ? 0 : 1];

            handler(this, new DuelPublicActionEventArgs
            {
                Kind = kind,
                TurnCount = TurnCount,
                DuelSide = duelSide,
                LobbyTeamId = lobbyTeam,
                ActorName = actor,
                CardCode = cardCode,
                Location = location,
                Sequence = sequence,
                Value = value,
                Team0Lp = team0Lp,
                Team1Lp = team1Lp
            });
        }

        /// <summary>
        /// 使用领域依赖创建 game room；socket 和 native 实现细节留在本类之外。
        /// </summary>
        public Game(CoreServer server, IDuelFactory? duelFactory = null, ICardRepository? cardRepository = null, GameOptions? options = null)
        {
            _duelFactory = duelFactory;
            _logger = AppLog.CreateLogger<Game>();
            _options = options ?? new GameOptions();
            _deckValidator = _options.DeckValidator ?? DefaultDeckValidator.Instance;
            _extraScripts = new List<string>(_options.ExtraScripts);
            _customTags = _options.CustomTags is null
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(_options.CustomTags, StringComparer.OrdinalIgnoreCase);
            CardRepository = cardRepository ?? EmptyCardRepository.Instance;
            State = GameState.Lobby;
            Mode = _options.Mode;
            Region = _options.Region;
            MasterRule = _options.MasterRule;
            MatchWins = Math.Max(1, _options.MatchWins);

            IsMatch = Mode == 1;
            IsTag = Mode == 2;
            CurrentPlayer = 0;
            LifePoints = new int[2];
            Players = new Player[IsTag ? 4 : 2];
            CurPlayers = new Player[2];
            IsReady = new bool[IsTag ? 4 : 2];
            _handResult = new int[2];
            _timelimit = new int[2];
            Winner = -1;
            int maxMatchDuels = Math.Max(3, MatchWins * 2 - 1);
            MatchResults = new int[maxMatchDuels];
            MatchReasons = new int[maxMatchDuels];
            Observers = new List<Player>();

            int lfList = _options.Banlist;
            if (lfList >= 0 && server.Banlists.ElementAtOrDefault(lfList) is { } initialBanlist)
                Banlist = initialBanlist;

            StartLp = _options.StartLp;
            LifePoints[0] = StartLp;
            LifePoints[1] = StartLp;
            StartHand = _options.StartHand;
            DrawCount = _options.DrawCount;
            EnablePriority = _options.EnablePriority;
            NoCheckDeck = _options.NoCheckDeck;
            NoShuffleDeck = _options.NoShuffleDeck;
            Timer = Math.Max(0, _options.GameTimer);
            RandomDeckMode = _options.RandomDeck;
            ChaosMainDeckSize = Math.Clamp(_options.ChaosMainDeckSize, 1, 60);
            if (_options.SuddenDeath)
            {
                IsSuddenDeath = true;
                SuddenDeathTargetTurn = 5;
            }

            _server = server;
            _analyser = new GameAnalyser(this);
            _logger.LogInformation(
                "Game initialized. Room={RoomName}, Mode={Mode}, Region={Region}, MasterRule={MasterRule}, StartLp={StartLp}, StartHand={StartHand}, DrawCount={DrawCount}, Timer={Timer}.",
                RoomName,
                Mode,
                Region,
                MasterRule,
                StartLp,
                StartHand,
                DrawCount,
                Timer);
        }

        public bool IsEmpty
        {
            get
            {
                for (int i = 0; i < Players.Length; i++)
                {
                    if (Players[i] is not null)
                        return false;
                }

                return Observers.Count == 0;
            }
        }

        public RoomSnapshot CreateSnapshot()
        {
            List<string> playerNames = new(Players.Length);
            for (int i = 0; i < Players.Length; i++)
            {
                if (Players[i] is not null)
                    playerNames.Add(Players[i].Name ?? string.Empty);
            }

            return new RoomSnapshot(
                RoomName,
                State,
                Mode,
                Region,
                MasterRule,
                StartLp,
                playerNames.Count,
                Players.Length,
                Observers.Count,
                HostPlayer?.Name,
                playerNames,
                RandomDeckMode,
                IsSuddenDeath,
                TurnCount,
                LifePoints[0],
                LifePoints[1]);
        }

        public bool IsHost(Player player)
        {
            return HostPlayer is not null && HostPlayer.Equals(player);
        }

        public void SetBanlist(Banlist? banlist)
        {
            Banlist = banlist!;
        }

        public bool AddExtraScript(string scriptName)
        {
            if (string.IsNullOrWhiteSpace(scriptName))
                return false;

            string trimmed = scriptName.Trim();
            if (_extraScripts.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
                return false;

            _extraScripts.Add(trimmed);
            return true;
        }

        public bool RemoveExtraScript(string scriptName)
        {
            if (string.IsNullOrWhiteSpace(scriptName))
                return false;

            int removed = _extraScripts.RemoveAll(s => string.Equals(s, scriptName.Trim(), StringComparison.OrdinalIgnoreCase));
            return removed > 0;
        }

        public void ClearExtraScripts()
        {
            _extraScripts.Clear();
        }

        /// <summary>
        /// 在大厅中安全切换 Single / Match / Tag 模式，保留当前已在房间内的玩家。
        /// </summary>
        public bool TrySetModeInLobby(int mode)
        {
            if (State != GameState.Lobby || mode < 0 || mode > 2)
                return false;

            bool targetTag = mode == 2;
            if (targetTag != IsTag)
            {
                if (targetTag)
                {
                    Player[] expandedPlayers = new Player[4];
                    bool[] expandedReady = new bool[4];
                    for (int i = 0; i < Players.Length; i++)
                    {
                        expandedPlayers[i] = Players[i];
                        expandedReady[i] = IsReady[i];
                    }
                    Players = expandedPlayers;
                    IsReady = expandedReady;
                    if (StartLp == DEFAULT_LIFEPOINTS)
                    {
                        StartLp = DEFAULT_TAG_LIFEPOINTS;
                        LifePoints[0] = StartLp;
                        LifePoints[1] = StartLp;
                    }
                }
                else
                {
                    if (Players.Length > 2 && (Players[2] is not null || Players[3] is not null))
                        return false;

                    Player[] shrunkPlayers = new Player[2];
                    bool[] shrunkReady = new bool[2];
                    for (int i = 0; i < 2 && i < Players.Length; i++)
                    {
                        shrunkPlayers[i] = Players[i];
                        shrunkReady[i] = IsReady[i];
                    }
                    Players = shrunkPlayers;
                    IsReady = shrunkReady;
                    if (StartLp == DEFAULT_TAG_LIFEPOINTS)
                    {
                        StartLp = DEFAULT_LIFEPOINTS;
                        LifePoints[0] = StartLp;
                        LifePoints[1] = StartLp;
                    }
                }
            }

            Mode = mode;
            IsMatch = mode == 1;
            IsTag = targetTag;
            int maxMatchDuels = Math.Max(3, MatchWins * 2 - 1);
            if (MatchResults.Length < maxMatchDuels)
            {
                MatchResults = new int[maxMatchDuels];
                MatchReasons = new int[maxMatchDuels];
            }
            return true;
        }

        /// <summary>
        /// 将当前大厅规则实时同步给房间内所有玩家与观战者，并重置已准备状态以按新规则重新校验卡组。
        /// </summary>
        public void SyncLobbyRulesToClients()
        {
            if (State != GameState.Lobby)
                return;

            for (int i = 0; i < Players.Length; i++)
            {
                if (Players[i] is not null && IsReady[i])
                {
                    IsReady[i] = false;
                    BinaryWriter change = GamePacketFactory.Create(StocMessage.HsPlayerChange);
                    change.Write((byte)((i << 4) + (int)PlayerChange.NotReady));
                    SendToAll(change);
                }
            }

            for (int i = 0; i < Players.Length; i++)
            {
                if (Players[i] is not null)
                    SendJoinGame(Players[i]);
            }

            for (int i = 0; i < Observers.Count; i++)
                SendJoinGame(Observers[i]);
        }

        /// <summary>
        /// 在大厅中（允许已有玩家时）应用房号规则覆写，并立即同步到所有客户端。
        /// </summary>
        public bool ApplyLobbyRuleOverrides(RoomRuleOverrides overrides)
        {
            ArgumentNullException.ThrowIfNull(overrides);
            if (State != GameState.Lobby)
                return false;

            if (overrides.Mode.HasValue && !TrySetModeInLobby(overrides.Mode.Value))
                return false;

            if (overrides.Region.HasValue)
                Region = overrides.Region.Value;
            if (overrides.MasterRule.HasValue)
                MasterRule = overrides.MasterRule.Value;
            if (overrides.MatchWins.HasValue)
            {
                MatchWins = Math.Max(1, overrides.MatchWins.Value);
                int maxMatchDuels = Math.Max(3, MatchWins * 2 - 1);
                if (MatchResults.Length < maxMatchDuels)
                {
                    MatchResults = new int[maxMatchDuels];
                    MatchReasons = new int[maxMatchDuels];
                }
            }
            if (overrides.StartLp.HasValue)
            {
                StartLp = overrides.StartLp.Value;
                LifePoints[0] = StartLp;
                LifePoints[1] = StartLp;
            }
            else if (overrides.Mode == 2 && StartLp == DEFAULT_LIFEPOINTS)
            {
                StartLp = DEFAULT_LIFEPOINTS * 2;
                LifePoints[0] = StartLp;
                LifePoints[1] = StartLp;
            }
            if (overrides.StartHand.HasValue)
                StartHand = overrides.StartHand.Value;
            if (overrides.DrawCount.HasValue)
                DrawCount = overrides.DrawCount.Value;
            if (overrides.GameTimer.HasValue)
                Timer = Math.Max(0, overrides.GameTimer.Value);
            if (overrides.EnablePriority.HasValue)
                EnablePriority = overrides.EnablePriority.Value;
            if (overrides.NoCheckDeck.HasValue)
                NoCheckDeck = overrides.NoCheckDeck.Value;
            if (overrides.NoShuffleDeck.HasValue)
                NoShuffleDeck = overrides.NoShuffleDeck.Value;
            if (overrides.NoBanlist == true)
                Banlist = null!;
            else if (overrides.BanlistIndex.HasValue && _server.Banlists.ElementAtOrDefault(overrides.BanlistIndex.Value) is { } overrideBanlist)
                Banlist = overrideBanlist;

            if (overrides.RandomDeck.HasValue)
                RandomDeckMode = overrides.RandomDeck.Value;
            if (overrides.ChaosMainDeckSize.HasValue)
                ChaosMainDeckSize = Math.Clamp(overrides.ChaosMainDeckSize.Value, 1, 60);
            if (overrides.SuddenDeath.HasValue)
            {
                if (overrides.SuddenDeath.Value)
                    StartSuddenDeath();
                else
                    CancelSuddenDeath();
            }

            foreach (string script in overrides.ExtraScripts)
                AddExtraScript(script);
            foreach (KeyValuePair<string, string> pair in overrides.CustomTags)
                _customTags[pair.Key] = pair.Value;

            SyncLobbyRulesToClients();
            return true;
        }

        /// <summary>
        /// 在大厅且尚未有玩家加入时应用由房间密码解析出的规则覆写。
        /// </summary>
        public void ApplyRuleOverrides(RoomRuleOverrides overrides)
        {
            ArgumentNullException.ThrowIfNull(overrides);
            if (State != GameState.Lobby || !IsEmpty)
                return;

            GameOptions merged = overrides.ApplyTo(_options with
            {
                Mode = Mode,
                Region = Region,
                MasterRule = MasterRule,
                StartLp = StartLp,
                StartHand = StartHand,
                DrawCount = DrawCount,
                GameTimer = Timer,
                EnablePriority = EnablePriority,
                NoCheckDeck = NoCheckDeck,
                NoShuffleDeck = NoShuffleDeck,
                MatchWins = MatchWins,
                RandomDeck = RandomDeckMode,
                ChaosMainDeckSize = ChaosMainDeckSize,
                SuddenDeath = IsSuddenDeath,
                ExtraScripts = _extraScripts,
                CustomTags = _customTags
            });

            Mode = merged.Mode;
            Region = merged.Region;
            MasterRule = merged.MasterRule;
            MatchWins = Math.Max(1, merged.MatchWins);
            IsMatch = Mode == 1;
            IsTag = Mode == 2;
            Players = new Player[IsTag ? 4 : 2];
            IsReady = new bool[IsTag ? 4 : 2];
            int maxMatchDuels = Math.Max(3, MatchWins * 2 - 1);
            MatchResults = new int[maxMatchDuels];
            MatchReasons = new int[maxMatchDuels];
            EnablePriority = merged.EnablePriority;
            NoCheckDeck = merged.NoCheckDeck;
            NoShuffleDeck = merged.NoShuffleDeck;
            StartLp = merged.StartLp;
            LifePoints[0] = StartLp;
            LifePoints[1] = StartLp;
            StartHand = merged.StartHand;
            DrawCount = merged.DrawCount;
            Timer = Math.Max(0, merged.GameTimer);
            RandomDeckMode = merged.RandomDeck;
            ChaosMainDeckSize = Math.Clamp(merged.ChaosMainDeckSize, 1, 60);
            if (overrides.SuddenDeath.HasValue)
            {
                IsSuddenDeath = merged.SuddenDeath;
                SuddenDeathTargetTurn = merged.SuddenDeath ? 5 : 0;
            }

            if (overrides.NoBanlist == true || overrides.BanlistIndex < 0)
                Banlist = null!;
            else if (overrides.BanlistIndex.HasValue && _server.Banlists.ElementAtOrDefault(merged.Banlist) is { } mergedBanlist)
                Banlist = mergedBanlist;

            _extraScripts.Clear();
            _extraScripts.AddRange(merged.ExtraScripts);

            _customTags.Clear();
            if (merged.CustomTags is not null)
            {
                foreach (KeyValuePair<string, string> pair in merged.CustomTags)
                    _customTags[pair.Key] = pair.Value;
            }
        }

        public void SetRules(BinaryReader packet)
        {
            ApplyHostInfo(HostInfo.ReadFrom(packet));
            // C++ 填充（padding）：5 bytes + 3 bytes = 8 bytes
        }

        public void SetRules(ref PacketReader packet)
        {
            ApplyHostInfo(HostInfo.ReadFrom(ref packet));
        }

        public void SetRules(HostInfo hostInfo)
        {
            ApplyHostInfo(hostInfo);
        }

        private void ApplyHostInfo(HostInfo hostInfo)
        {
            var banlists = _server.Banlists;
            if (banlists.Count > 0)
                Banlist = banlists.FirstOrDefault(b => b.Hash == hostInfo.LfList) ?? banlists[0];
            Region = hostInfo.Region;
            MasterRule = hostInfo.MasterRule;
            Mode = hostInfo.Mode;
            IsMatch = Mode == 1;
            IsTag = Mode == 2;
            IsReady = new bool[IsTag ? 4 : 2];
            Players = new Player[IsTag ? 4 : 2];
            EnablePriority = hostInfo.EnablePriority;
            NoCheckDeck = hostInfo.NoCheckDeck;
            NoShuffleDeck = hostInfo.NoShuffleDeck;
            StartLp = hostInfo.StartLp > 0 ? hostInfo.StartLp : (IsTag ? DEFAULT_TAG_LIFEPOINTS : DEFAULT_LIFEPOINTS);
            LifePoints[0] = StartLp;
            LifePoints[1] = StartLp;
            StartHand = hostInfo.StartHand;
            DrawCount = hostInfo.DrawCount;
            Timer = Math.Max(0, hostInfo.TimeLimit);
        }

        public void Start()
        {
            _logger.LogInformation("Game network is ready.");
            if (OnNetworkReady != null)
            {
                OnNetworkReady(this, EventArgs.Empty);
            }
        }

        public void Stop()
        {
            _logger.LogInformation("Game network is stopping.");
            DisposeDuelSafely();
            if (OnNetworkEnd != null)
            {
                OnNetworkEnd(this, EventArgs.Empty);
            }
        }
        
        public void SendToAll(BinaryWriter packet)
        {
            SendToPlayers(packet);
            SendToObservers(packet);
        }

        public void SendToAllBut(BinaryWriter packet, Player except)
        {
            foreach (Player player in Players)
                if (player != null && !player.Equals(except))
                    player.Send(packet);
            foreach (Player player in Observers)
                if (!player.Equals(except))
                    player.Send(packet);
        }

        public void SendToAllBut(BinaryWriter packet, int except)
        {
            if(except < CurPlayers.Length)
                SendToAllBut(packet, CurPlayers[except]);
            else
                SendToAll(packet);
        }

        public void SendToPlayers(BinaryWriter packet)
        {
            foreach (Player player in Players)
                if (player != null)
                    player.Send(packet);
        }

        public void SendToObservers(BinaryWriter packet)
        {
            foreach (Player player in Observers)
                player.Send(packet);
        }

        public int GetLobbyTeam(Player player)
        {
            if (player is null || player.Type < 0 || player.Type >= Players.Length)
                return -1;

            return IsTag ? (player.Type >= 2 ? 1 : 0) : player.Type;
        }

        public int GetDuelSide(Player player) => GetCurrentSide(GetLobbyTeam(player));

        // 换备和选先手期间的换边标记属于上一局，只有正在决斗时才映射侧号。
        private int GetCurrentSide(int lobbyTeam) =>
            State == GameState.Duel && IsDuelSwapped && lobbyTeam is 0 or 1 ? 1 - lobbyTeam : lobbyTeam;

        public int GetLobbyTeamFromDuelSide(int duelSide)
        {
            return (IsDuelSwapped && (duelSide == 0 || duelSide == 1)) ? (1 - duelSide) : duelSide;
        }

        public Player? GetTeammate(Player player)
        {
            if (!IsTag || player is null || player.Type < 0 || player.Type >= 4)
                return null;

            return Players[player.Type ^ 1];
        }

        public void ToggleTagPlayer(int duelSide)
        {
            if (!IsTag || (duelSide != 0 && duelSide != 1) || _duelPlayers.Length < 4)
                return;

            Player first = _duelPlayers[duelSide * 2];
            Player second = _duelPlayers[duelSide * 2 + 1];
            CurPlayers[duelSide] = ReferenceEquals(CurPlayers[duelSide], first) ? second : first;
        }

        public void ClearPendingTagSurrender()
        {
            _pendingTagSurrenderSlots.Clear();
        }

        public bool HasPendingTagSurrender(int playerSlot) => _pendingTagSurrenderSlots.Contains(playerSlot);

        public void SetPlayerPersonalRandomDeck(Player player, RandomDeckMode mode)
        {
            ArgumentNullException.ThrowIfNull(player);
            if (mode == RandomDeckMode.None)
                _personalRandomModes.Remove(player);
            else
                _personalRandomModes[player] = mode;
        }

        public RandomDeckMode GetEffectiveRandomDeckMode(Player player)
        {
            if (RandomDeckMode != RandomDeckMode.None)
                return RandomDeckMode;

            return player is not null && _personalRandomModes.TryGetValue(player, out RandomDeckMode personal)
                ? personal
                : RandomDeckMode.None;
        }

        public bool HasServerAssignedRandomDeck(Player player) => GetEffectiveRandomDeckMode(player) != RandomDeckMode.None;

        /// <summary>
        /// 开启额外回合猝死规则（ED，对齐 srvpro2 <c>RoomDeathService</c>）。
        /// </summary>
        public bool StartSuddenDeath(int extraTurns = 4)
        {
            if (State == GameState.End)
                return false;

            int clampedTurns = Math.Clamp(extraTurns, 1, 20);
            IsSuddenDeath = true;
            if (State == GameState.Duel)
            {
                SuddenDeathTargetTurn = TurnCount > 0 ? TurnCount + clampedTurns : clampedTurns + 1;
                BroadcastSystemMessage($"[Death] 已开启额外回合猝死规则（ED）：将在第 {SuddenDeathTargetTurn} 回合开始时按双方 LP 高低结算胜负。");
            }
            else
            {
                SuddenDeathTargetTurn = clampedTurns + 1;
            }
            return true;
        }

        public void CancelSuddenDeath()
        {
            if (!IsSuddenDeath)
                return;

            IsSuddenDeath = false;
            SuddenDeathTargetTurn = 0;
            if (State == GameState.Duel)
                BroadcastSystemMessage("[Death] 已取消额外回合猝死规则（ED）。");
        }

        internal bool TrySettleSuddenDeathOnNewTurn()
        {
            if (!IsSuddenDeath || SuddenDeathTargetTurn == 0 || State != GameState.Duel)
                return false;

            if (SuddenDeathTargetTurn == -1 || TurnCount >= SuddenDeathTargetTurn)
            {
                if (LifePoints[0] != LifePoints[1] && TurnCount > 1)
                {
                    int winSide = LifePoints[0] > LifePoints[1] ? 0 : 1;
                    BroadcastSystemMessage($"[Death] 额外回合结算完成（LP {LifePoints[0]} vs {LifePoints[1]}），LP 较高一方获胜！");
                    using BinaryWriter win = GamePacketFactory.Create(GameMessage.Win);
                    win.Write((byte)winSide);
                    win.Write((byte)WIN_REASON_SUDDEN_DEATH);
                    SendToAll(win);
                    MatchSaveResult(GetLobbyTeamFromDuelSide(winSide), WIN_REASON_SUDDEN_DEATH);
                    return true;
                }

                SuddenDeathTargetTurn = -1;
                BroadcastSystemMessage("[Death] 当前双方 LP 相同，进入猝死决胜回合（后续回合开始时一旦存在 LP 差立即判胜）！");
                return false;
            }

            BroadcastSystemMessage($"[Death] 距离额外回合 LP 结算还剩 {SuddenDeathTargetTurn - TurnCount} 回合。");
            return false;
        }

        public void SendToTeam(BinaryWriter packet, int team)
        {
            if (team != 0 && team != 1)
                return;

            Player[] roster = (State == GameState.Duel && _duelPlayers.Length == (IsTag ? 4 : 2))
                ? _duelPlayers
                : Players;

            if (!IsTag)
            {
                roster[team]?.Send(packet);
            }
            else
            {
                roster[team * 2]?.Send(packet);
                roster[team * 2 + 1]?.Send(packet);
            }
        }

        /// <summary>
        /// 按大厅固定队伍席位（0 队 = 槽位 0..1，1 队 = 槽位 2..3）投递同队私密消息，不受决斗先后手换边（<see cref="IsDuelSwapped"/>）影响。
        /// </summary>
        public void SendToLobbyTeam(BinaryWriter packet, int lobbyTeam)
        {
            if (lobbyTeam != 0 && lobbyTeam != 1)
                return;

            if (!IsTag)
            {
                if (lobbyTeam < Players.Length)
                    Players[lobbyTeam]?.Send(packet);
            }
            else
            {
                int baseSlot = lobbyTeam * 2;
                if (baseSlot + 1 < Players.Length)
                {
                    Players[baseSlot]?.Send(packet);
                    Players[baseSlot + 1]?.Send(packet);
                }
            }
        }

        public void AddPlayer(Player player)
        {
            if (State != GameState.Lobby)
            {
                player.Type = (int)PlayerType.Observer;
                if (State != GameState.End)
                {
                    SendJoinGame(player);
                    player.SendTypeChange();
                    player.Send(GamePacketFactory.Create(StocMessage.DuelStart));
                    Observers.Add(player);
                    if (State == GameState.Duel)
                        InitNewSpectator(player);
                }
                if (OnPlayerJoin != null)
                {
                    OnPlayerJoin(this, new PlayerEventArgs(player));
                }
                _logger.LogInformation("Player {PlayerName} joined as observer while game state is {GameState}.", player.Name, State);
                return;
            }

            if (HostPlayer == null)
                HostPlayer = player;

            int pos = GetAvailablePlayerPos();
            if (pos != -1)
            {
                BinaryWriter enter = GamePacketFactory.Create(StocMessage.HsPlayerEnter);
                enter.WriteUnicode(player.Name, 20);
                enter.Write((byte)pos);
                // 填充（padding）
                enter.Write((byte)0);
                SendToAll(enter);

                Players[pos] = player;
                IsReady[pos] = false;
                player.Type = pos;
                _logger.LogInformation("Player {PlayerName} joined player slot {PlayerSlot}.", player.Name, pos);
            }
            else
            {
                BinaryWriter watch = GamePacketFactory.Create(StocMessage.HsWatchChange);
                watch.Write((short)(Observers.Count + 1));
                SendToAll(watch);

                player.Type = (int)PlayerType.Observer;
                Observers.Add(player);
                _logger.LogWarning("No player slot available for {PlayerName}; joined as observer. ObserverCount={ObserverCount}.", player.Name, Observers.Count);
            }

            SendJoinGame(player);
            player.SendTypeChange();

            for (int i = 0; i < Players.Length; i++)
            {
                if (Players[i] != null)
                {
                    BinaryWriter enter = GamePacketFactory.Create(StocMessage.HsPlayerEnter);
                    enter.WriteUnicode(Players[i].Name, 20);
                    enter.Write((byte)i);
                    // 填充（padding）
                    enter.Write((byte)0);
                    player.Send(enter);

                    if (IsReady[i])
                    {
                        BinaryWriter change = GamePacketFactory.Create(StocMessage.HsPlayerChange);
                        change.Write((byte)((i << 4) + (int)PlayerChange.Ready));
                        player.Send(change);
                    }
                }
            }

            if (Observers.Count > 0)
            {
                BinaryWriter nwatch = GamePacketFactory.Create(StocMessage.HsWatchChange);
                nwatch.Write((short)Observers.Count);
                player.Send(nwatch);
            }

            if (OnPlayerJoin != null)
            {
                OnPlayerJoin(this, new PlayerEventArgs(player));
            }
        }

        public void RemovePlayer(Player player)
        {
            // 踢人、主动离开和断线回调可能跨越多个 Tick，不能仅按旧席位号清空补位者。
            bool occupied = player.Type == (int)PlayerType.Observer
                ? Observers.Contains(player)
                : (uint)player.Type < (uint)Players.Length && ReferenceEquals(Players[player.Type], player);
            if (!occupied || !player.TryLeaveRoom())
                return;
            _logger.LogInformation("Removing player {PlayerName} from type {PlayerType} while game state is {GameState}.", player.Name, player.Type, State);
            if (player.Equals(HostPlayer) && State == GameState.Lobby)
            {
                if (IsManagedRoom)
                {
                    _logger.LogInformation("Host player {PlayerName} left lobby of room {RoomName}; closing room.", player.Name, RoomName);
                    _server.CloseRoom(this);
                }
                else
                {
                    _logger.LogInformation("Host player {PlayerName} left lobby; stopping server.", player.Name);
                    _server.Stop();
                }
                return;
            }

            if (player.Type == (int)PlayerType.Observer)
            {
                Observers.Remove(player);
                if (State == GameState.Lobby)
                {
                    BinaryWriter nwatch = GamePacketFactory.Create(StocMessage.HsWatchChange);
                    nwatch.Write((short) Observers.Count);
                    SendToAll(nwatch);
                }
                player.Disconnect();
            }
            else if (State == GameState.Lobby)
            {
                Players[player.Type] = null!;
                IsReady[player.Type] = false;
                BinaryWriter change = GamePacketFactory.Create(StocMessage.HsPlayerChange);
                change.Write((byte)((player.Type << 4) + (int) PlayerChange.Leave));
                SendToAll(change);
                player.Disconnect();
            }
            else
            {
                if (IsTag && State == GameState.Duel)
                {
                    Player? teammate = GetTeammate(player);
                    if (teammate is not null && _pendingTagSurrenderSlots.Contains(teammate.Type) && !_pendingTagSurrenderSlots.Contains(player.Type))
                    {
                        _pendingTagSurrenderSlots.Clear();
                        Surrender(teammate, 0, true);
                        player.Disconnect();
                        if (OnPlayerLeave != null)
                            OnPlayerLeave(this, new PlayerEventArgs(player));
                        return;
                    }
                }

                _pendingTagSurrenderSlots.Remove(player.Type);
                Surrender(player, 4, true);
            }

            if (OnPlayerLeave != null)
            {
                OnPlayerLeave(this, new PlayerEventArgs(player));
            }
        }

        public void MoveToDuelist(Player player)
        {
            if (State != GameState.Lobby)
            {
                _logger.LogDebug("Ignoring MoveToDuelist for {PlayerName}: game state is {GameState}.", player.Name, State);
                return;
            }
            int pos = GetAvailablePlayerPos();
            if (pos == -1)
            {
                _logger.LogWarning("No duelist slot available for {PlayerName}.", player.Name);
                return;
            }

            int oldType = player.Type;

            if (player.Type != (int)PlayerType.Observer)
            {
                if (!IsTag || IsReady[player.Type])
                    return;

                pos = (player.Type + 1) % 4;
                while (Players[pos] != null)
                    pos = (pos + 1) % 4;

                BinaryWriter change = GamePacketFactory.Create(StocMessage.HsPlayerChange);
                change.Write((byte)((player.Type << 4) + pos));
                SendToAll(change);

                Players[player.Type] = null!;
                Players[pos] = player;
                player.Type = pos;
                player.SendTypeChange();
            }
            else
            {
                Observers.Remove(player);
                Players[pos] = player;
                player.Type = pos;

                BinaryWriter enter = GamePacketFactory.Create(StocMessage.HsPlayerEnter);
                enter.WriteUnicode(player.Name, 20);
                enter.Write((byte)pos);
                // 填充（padding）
                enter.Write((byte)0);
                SendToAll(enter);

                BinaryWriter nwatch = GamePacketFactory.Create(StocMessage.HsWatchChange);
                nwatch.Write((short)Observers.Count);
                SendToAll(nwatch);

                player.SendTypeChange();
            }
            if (OnPlayerMove != null)
            {
                OnPlayerMove(this, new PlayerMoveEventArgs(player, oldType));
            }
            _logger.LogInformation("Player {PlayerName} moved from {OldType} to duelist slot {PlayerType}.", player.Name, oldType, player.Type);
        }

        public void MoveToObserver(Player player)
        {
            if (State != GameState.Lobby)
            {
                _logger.LogDebug("Ignoring MoveToObserver for {PlayerName}: game state is {GameState}.", player.Name, State);
                return;
            }
            if (player.Type == (int)PlayerType.Observer)
                return;
            if (IsReady[player.Type])
            {
                _logger.LogDebug("Ignoring MoveToObserver for ready player {PlayerName}.", player.Name);
                return;
            }

            int oldType = player.Type;

            Players[player.Type] = null!;
            IsReady[player.Type] = false;
            Observers.Add(player);

            BinaryWriter change = GamePacketFactory.Create(StocMessage.HsPlayerChange);
            change.Write((byte)((player.Type << 4) + (int)PlayerChange.Observe));
            SendToAll(change);

            player.Type = (int)PlayerType.Observer;
            player.SendTypeChange();

            if (OnPlayerMove != null)
            {
                OnPlayerMove(this, new PlayerMoveEventArgs(player, oldType));
            }
            _logger.LogInformation("Player {PlayerName} moved from {OldType} to observer. ObserverCount={ObserverCount}.", player.Name, oldType, Observers.Count);
        }

        public void Chat(Player player, string msg)
        {
            string outgoing = msg;
            if (OnBeforePlayerChat != null)
            {
                PlayerChatInterceptEventArgs interceptArgs = new(player, outgoing);
                OnBeforePlayerChat(this, interceptArgs);
                if (interceptArgs.Handled)
                    return;

                outgoing = interceptArgs.Message;
            }

            BinaryWriter packet = GamePacketFactory.Create(StocMessage.Chat);
            int chatPlayerType = player.Type;
            if (State == GameState.Duel && IsDuelSwapped && chatPlayerType >= 0 && chatPlayerType < Players.Length)
                chatPlayerType = IsTag ? (chatPlayerType ^ 2) : (1 - chatPlayerType);

            packet.Write((short)chatPlayerType);
            if (player.Type == (int)PlayerType.Observer)
            {
                string fullmsg = "[" + player.Name + "]: " + outgoing;
                CustomMessage(player, fullmsg);
            }
            else
            {
                packet.WriteUnicode(outgoing, outgoing.Length + 1);
                // 标准 YGOPro / MDPro3 客户端依赖服务端将 STOC_CHAT 广播给全体客户端（含发送者自身）以显示聊天内容。
                SendToAll(packet);
            }
            if (OnPlayerChat != null)
            {
                OnPlayerChat(this, new PlayerChatEventArgs(player, outgoing));
            }
        }

        public void CustomMessage(Player player, string msg)
        {
            BroadcastSystemMessage(msg);
        }

        /// <summary>
        /// 向房间内所有客户端广播黄色系统消息。
        /// </summary>
        public void BroadcastSystemMessage(string msg)
        {
            BinaryWriter packet = GamePacketFactory.Create(StocMessage.Chat);
            packet.Write((short)PlayerType.Yellow);
            packet.WriteUnicode(msg, msg.Length + 1);
            SendToAll(packet);
        }

        /// <summary>
        /// 仅向指定玩家发送黄色系统消息（例如聊天命令回执或规则提示）。
        /// </summary>
        public void SendSystemMessage(Player player, string msg)
        {
            ArgumentNullException.ThrowIfNull(player);
            BinaryWriter packet = GamePacketFactory.Create(StocMessage.Chat);
            packet.Write((short)PlayerType.Yellow);
            packet.WriteUnicode(msg, msg.Length + 1);
            player.Send(packet);
        }

        public void SetReady(Player player, bool ready)
        {
            if (State != GameState.Lobby)
            {
                _logger.LogDebug("Ignoring ready change for {PlayerName}: game state is {GameState}.", player.Name, State);
                return;
            }
            if (player.Type == (int)PlayerType.Observer)
                return;
            if (IsReady[player.Type] == ready)
                return;

            if (ready)
            {
                int result = HasServerAssignedRandomDeck(player) ? 0 : 1;

                if (result != 0 && player.Deck != null)
                {
                    DeckValidationContext validationContext = new(
                        this,
                        player,
                        player.Deck,
                        Banlist,
                        Region,
                        NoCheckDeck,
                        _options.DeckRules);
                    result = _deckValidator.Validate(validationContext);
                }
                if (result != 0)
                {
                    _logger.LogWarning("Deck check failed for {PlayerName}. Result={DeckCheckResult}.", player.Name, result);
                    BinaryWriter rechange = GamePacketFactory.Create(StocMessage.HsPlayerChange);
                    rechange.Write((byte)((player.Type << 4) + (int)(PlayerChange.NotReady)));
                    player.Send(rechange);
                    BinaryWriter error = GamePacketFactory.Create(StocMessage.ErrorMsg);
                    error.Write((byte)2); // ErrorMsg.DeckError
                    // C++ 填充（padding）：1 byte + 3 bytes = 4 bytes
                    for (int i = 0; i < 3; i++)
                        error.Write((byte)0);
                    error.Write(result);
                    player.Send(error);
                    return;
                }
            }

            IsReady[player.Type] = ready;

            BinaryWriter change = GamePacketFactory.Create(StocMessage.HsPlayerChange);
            change.Write((byte)((player.Type << 4) + (int)(ready ? PlayerChange.Ready : PlayerChange.NotReady)));
            SendToAll(change);

            if (OnPlayerReady != null)
            {
                OnPlayerReady(this, new PlayerEventArgs(player));
            }
            _logger.LogInformation("Player {PlayerName} readiness changed to {Ready}.", player.Name, ready);
        }

        public void KickPlayer(Player player, int pos)
        {
            if (State != GameState.Lobby)
                return;
            if ((uint)pos >= (uint)Players.Length || !player.Equals(HostPlayer) || player.Equals(Players[pos]) || Players[pos] == null)
                return;
            RemovePlayer(Players[pos]);
        }

        public void StartDuel(Player player)
        {
            if (State != GameState.Lobby)
            {
                _logger.LogDebug("Ignoring StartDuel from {PlayerName}: game state is {GameState}.", player.Name, State);
                return;
            }
            if (!player.Equals(HostPlayer))
            {
                _logger.LogWarning("Ignoring StartDuel from non-host player {PlayerName}.", player.Name);
                return;
            }
            for (int i = 0; i < Players.Length; i++)
            {
                if (!IsReady[i])
                {
                    _logger.LogDebug("Ignoring StartDuel because slot {PlayerSlot} is not ready.", i);
                    return;
                }
                if (Players[i] == null)
                {
                    _logger.LogDebug("Ignoring StartDuel because slot {PlayerSlot} is empty.", i);
                    return;
                }
            }

            State = GameState.Hand;
            _logger.LogInformation("Game starting. Mode={Mode}, IsTag={IsTag}, IsMatch={IsMatch}.", Mode, IsTag, IsMatch);
            SendToAll(GamePacketFactory.Create(StocMessage.DuelStart));

            SendHand();

            if (OnGameStart != null)
            {
                OnGameStart(this, EventArgs.Empty);
            }
        }

        public void HandResult(Player player, int result)
        {
            if (State != GameState.Hand)
            {
                _logger.LogDebug("Ignoring hand result from {PlayerName}: game state is {GameState}.", player.Name, State);
                return;
            }
            if (player.Type == (int)PlayerType.Observer)
                return;
            if (result < 1 || result > 3)
                return;
            if (IsTag && player.Type != 0 && player.Type != 2)
                return;
            int type = player.Type;
            if (IsTag && player.Type == 2)
                type = 1;
            if (_handResult[type] != 0)
                return;
            _handResult[type] = result;
            _logger.LogInformation("Player {PlayerName} submitted hand result {HandResult}.", player.Name, result);
            if (_handResult[0] != 0 && _handResult[1] != 0)
            {
                BinaryWriter packet = GamePacketFactory.Create(StocMessage.HandResult);
                packet.Write((byte)_handResult[0]);
                packet.Write((byte)_handResult[1]);
                SendToTeam(packet, 0);
                SendToObservers(packet);

                packet = GamePacketFactory.Create(StocMessage.HandResult);
                packet.Write((byte)_handResult[1]);
                packet.Write((byte)_handResult[0]);
                SendToTeam(packet, 1);

                if (_handResult[0] == _handResult[1])
                {
                    _handResult[0] = 0;
                    _handResult[1] = 0;
                    SendHand();
                    return;
                }
                if ((_handResult[0] == 1 && _handResult[1] == 2) ||
                    (_handResult[0] == 2 && _handResult[1] == 3) ||
                    (_handResult[0] == 3 && _handResult[1] == 1))
                    _startplayer = IsTag ? 2 : 1;
                else
                    _startplayer = 0;
                State = GameState.Starting;
                IsTpSelect = true;
                Players[_startplayer].Send(GamePacketFactory.Create(StocMessage.SelectTp));
                TpTimer = DateTime.UtcNow;
                _logger.LogInformation("Hand result decided start player slot {StartPlayer}.", _startplayer);
            }
        }

        public void TpResult(Player player, bool result)
        {
            if (State != GameState.Starting)
            {
                _logger.LogDebug("Ignoring TP result from {PlayerName}: game state is {GameState}.", player.Name, State);
                return;
            }
            if (player.Type != _startplayer)
            {
                _logger.LogDebug("Ignoring TP result from {PlayerName}: expected player slot {StartPlayer}.", player.Name, _startplayer);
                return;
            }

            IsTpSelect = false;
            _pendingTagSurrenderSlots.Clear();

            int opt = MasterRule << 16;
            if (EnablePriority)
                opt += 0x08;
            if (NoShuffleDeck)
                opt += 0x10;
            if (IsTag)
                opt += 0x20;

            bool isLobbyTeam0 = IsTag ? player.Type < 2 : player.Type == 0;
            IsDuelSwapped = result != isLobbyTeam0;

            if (IsTag)
            {
                _duelPlayers = IsDuelSwapped
                    ? [Players[2], Players[3], Players[0], Players[1]]
                    : [Players[0], Players[1], Players[2], Players[3]];
                // 对齐 YGOPro tag_duel.cpp 与 ocgcore：先攻方由槽位 0 首发；后攻方在 Turn 1 由槽位 3 持手牌待命，
                // Turn 2 开始时 ocgcore 自动触发 MSG_TAG_SWAP(1) 将槽位 2 换入首发，实现 0 -> 2 -> 1 -> 3 标准轮转。
                CurPlayers[0] = _duelPlayers[0];
                CurPlayers[1] = _duelPlayers[3];
            }
            else
            {
                _duelPlayers = IsDuelSwapped
                    ? [Players[1], Players[0]]
                    : [Players[0], Players[1]];
                CurPlayers[0] = _duelPlayers[0];
                CurPlayers[1] = _duelPlayers[1];
            }

            State = GameState.Duel;
            int seed = Environment.TickCount;
            if (_duelFactory is null)
            {
                _logger.LogError("Cannot start duel because no duel factory is configured.");
                throw new InvalidOperationException("A duel factory is required to start a duel.");
            }

            // 从这里开始 Game 只与 IDuelSession 通信；NativeApi 负责 ocgapi.h binding 和 handle 安全。
            _duel = _duelFactory.Create((uint)seed);
            _logger.LogInformation("Duel created. Seed={Seed}, Options={Options}, StartPlayer={StartPlayer}, Swapped={Swapped}.", seed, opt, _startplayer, IsDuelSwapped);
            Random rand = new Random(seed);

            _duel.SetAnalyzer(_analyser.Analyse);
            _duel.SetErrorHandler(HandleError);

            _duel.InitPlayers(StartLp, StartHand, DrawCount);

            AssignRandomDecksBeforeDuelStart(rand);
            if (IsSuddenDeath && DuelCount > 0 && SuddenDeathTargetTurn != -1)
                SuddenDeathTargetTurn = 5;

            Replay = new Replay((uint)seed, IsTag);
            Replay.Writer.WriteUnicode(_duelPlayers[0].Name, 20);
            Replay.Writer.WriteUnicode(_duelPlayers[1].Name, 20);
            if (IsTag)
            {
                Replay.Writer.WriteUnicode(_duelPlayers[2].Name, 20);
                Replay.Writer.WriteUnicode(_duelPlayers[3].Name, 20);
            }
            Replay.Writer.Write(StartLp);
            Replay.Writer.Write(StartHand);
            Replay.Writer.Write(DrawCount);
            long replayOptionsPosition = Replay.Writer.BaseStream.Position;
            Replay.Writer.Write(opt);

            // 标准 YGOPro .yrp 与 ocgcore 装填顺序：单局 [0, 1]；2v2 Tag [0(main0), 1(tag0), 3(main1), 2(tag1)]。
            ReadOnlySpan<int> deckLoadOrder = IsTag ? [0, 1, 3, 2] : [0, 1];
            for (int idx = 0; idx < deckLoadOrder.Length; idx++)
            {
                int duelSlot = deckLoadOrder[idx];
                Player dplayer = _duelPlayers[duelSlot];
                int pid = IsTag ? (duelSlot >= 2 ? 1 : 0) : duelSlot;
                bool useTagCard = IsTag && (duelSlot == 1 || duelSlot == 2);

                if (!NoShuffleDeck)
                {
                    List<int> cards = ShuffleCards(rand, dplayer.Deck.Main);
                    Replay.Writer.Write(cards.Count);
                    foreach (int id in cards)
                    {
                        if (useTagCard)
                            _duel.AddTagCard(id, pid, CardLocation.Deck);
                        else
                            _duel.AddCard(id, pid, CardLocation.Deck);
                        Replay.Writer.Write(id);
                    }
                }
                else
                {
                    Replay.Writer.Write(dplayer.Deck.Main.Count);
                    for (int j = dplayer.Deck.Main.Count - 1; j >= 0; j--)
                    {
                        int id = dplayer.Deck.Main[j];
                        if (useTagCard)
                            _duel.AddTagCard(id, pid, CardLocation.Deck);
                        else
                            _duel.AddCard(id, pid, CardLocation.Deck);
                        Replay.Writer.Write(id);
                    }
                }
                Replay.Writer.Write(dplayer.Deck.Extra.Count);
                foreach (int id in dplayer.Deck.Extra)
                {
                    if (useTagCard)
                        _duel.AddTagCard(id, pid, CardLocation.Extra);
                    else
                        _duel.AddCard(id, pid, CardLocation.Extra);
                    Replay.Writer.Write(id);
                }
            }

            for (int i = 0; i < _extraScripts.Count; i++)
            {
                string scriptName = _extraScripts[i];
                if (string.IsNullOrWhiteSpace(scriptName))
                    continue;

                int preloadResult = _duel.PreloadScript(scriptName);
                _logger.LogInformation("Preloaded extra duel script {ScriptName} with result {PreloadResult}.", scriptName, preloadResult);
            }

            if (OnBeforeDuelStart != null)
            {
                DuelStartContext duelStartContext = new(this, _duel, opt, (uint)seed);
                OnBeforeDuelStart(this, duelStartContext);
                if (opt != duelStartContext.DuelOptions)
                {
                    // 插件需在装载卡组后执行。回填录像中卡组之前的规则位，并恢复响应写入位置。
                    opt = duelStartContext.DuelOptions;
                    long endPosition = Replay.Writer.BaseStream.Position;
                    Replay.Writer.BaseStream.Position = replayOptionsPosition;
                    Replay.Writer.Write(opt);
                    Replay.Writer.BaseStream.Position = endPosition;
                }
            }

            BinaryWriter packet = GamePacketFactory.Create(GameMessage.Start);
            packet.Write((byte)0);
            packet.Write((byte)MasterRule);
            packet.Write(StartLp);
            packet.Write(StartLp);
            packet.Write((short)_duel.QueryFieldCount(0, CardLocation.Deck));
            packet.Write((short)_duel.QueryFieldCount(0, CardLocation.Extra));
            packet.Write((short)_duel.QueryFieldCount(1, CardLocation.Deck));
            packet.Write((short)_duel.QueryFieldCount(1, CardLocation.Extra));
            SendToTeam(packet, 0);

            packet.BaseStream.Position = 2;
            packet.Write((byte)1);
            SendToTeam(packet, 1);

            packet.BaseStream.Position = 2;
            packet.Write((byte)(IsDuelSwapped ? 0x11 : 0x10));
            SendToObservers(packet);

            RefreshExtra(0);
            RefreshExtra(1);

            _duel.Start(opt);
            _logger.LogInformation("Duel started. Options={Options}, Team0Deck={Team0DeckCount}, Team1Deck={Team1DeckCount}.", opt,
                _duel.QueryFieldCount(0, CardLocation.Deck),
                _duel.QueryFieldCount(1, CardLocation.Deck));

            TurnCount = 0;
            LifePoints[0] = StartLp;
            LifePoints[1] = StartLp;
            TimeReset();

            Process();
        }

        public void Surrender(Player player, int reason, bool force = false)
        {
            if (State == GameState.End)
                return;
            if (!force && State != GameState.Duel)
            {
                _logger.LogDebug("Ignoring surrender from {PlayerName}: game state is {GameState}, force={Force}.", player.Name, State, force);
                return;
            }
            if (player.Type == (int)PlayerType.Observer)
                return;

            if (IsTag && !force && reason == 0 && State == GameState.Duel)
            {
                Player? teammate = GetTeammate(player);
                if (teammate is not null)
                {
                    if (_pendingTagSurrenderSlots.Contains(player.Type))
                        return;

                    if (!_pendingTagSurrenderSlots.Contains(teammate.Type))
                    {
                        _pendingTagSurrenderSlots.Add(player.Type);
                        using BinaryWriter confirm = GamePacketFactory.Create(StocMessage.TeammateSurrender);
                        player.Send(confirm);
                        teammate.Send(confirm);
                        _logger.LogInformation("Player {PlayerName} requested tag surrender; waiting for teammate {TeammateName}.", player.Name, teammate.Name);
                        return;
                    }
                }
            }

            _pendingTagSurrenderSlots.Clear();
            _logger.LogInformation("Player {PlayerName} surrendered. Reason={Reason}, Force={Force}.", player.Name, reason, force);
            int losingTeam = GetLobbyTeam(player);
            if (losingTeam < 0)
                return;

            int winLobbyTeam = 1 - losingTeam;
            using BinaryWriter win = GamePacketFactory.Create(GameMessage.Win);
            win.Write((byte)GetCurrentSide(winLobbyTeam));
            win.Write((byte)reason);
            SendToAll(win);

            bool abortMatch = reason == 4 || force;
            if (abortMatch)
                _forcedMatchWinner = winLobbyTeam;

            MatchSaveResult(winLobbyTeam, reason);

            EndDuel(abortMatch);
        }

        internal static bool TryReadCardPosition(ReadOnlySpan<byte> rawWithoutLength, out byte position)
        {
            position = 0;
            if (rawWithoutLength.Length < sizeof(int))
                return false;

            int flag = BinaryPrimitives.ReadInt32LittleEndian(rawWithoutLength[..sizeof(int)]);
            if ((flag & (int)Query.Position) == 0)
                return false;

            int posOffset = sizeof(int) + ((flag & (int)Query.Code) != 0 ? sizeof(int) : 0);
            if (rawWithoutLength.Length < posOffset + sizeof(int))
                return false;

            position = rawWithoutLength[posOffset + 3];
            return true;
        }

        internal bool IsCardHiddenFromPlayer(int viewerSide, int controler, int location, int sequence)
        {
            if (controler == viewerSide)
                return false;
            if ((location & (int)CardLocation.Overlay) != 0 || location == (int)CardLocation.Grave)
                return false;
            if (location == (int)CardLocation.Deck)
                return true;
            if (_duel is null)
                return location == (int)CardLocation.Hand;

            Span<byte> posBuf = stackalloc byte[32];
            try
            {
                int len = _duel.QueryCard(controler, location, sequence, posBuf, (int)Query.Position);
                if (len < 12 || len > posBuf.Length)
                    return location == (int)CardLocation.Hand;

                if (!TryReadCardPosition(posBuf.Slice(sizeof(int), len - sizeof(int)), out byte pos))
                    return location == (int)CardLocation.Hand;

                return (pos & (int)CardPosition.FaceUp) == 0;
            }
            catch
            {
                return true;
            }
        }

        public void RefreshAll()
        {
            RefreshMonsters(0);
            RefreshMonsters(1);
            RefreshSpells(0);
            RefreshSpells(1);
            RefreshHand(0);
            RefreshHand(1);
        }

        public void RequestField(Player player)
        {
            if (State != GameState.Duel || _duel is null)
            {
                _logger.LogDebug("Ignoring field request from {PlayerName}: game state is {GameState}.", player.Name, State);
                return;
            }

            try
            {
                _logger.LogDebug("Synchronizing current field for {PlayerName}.", player.Name);
                int activeSide = player.Type == (int)PlayerType.Observer ? -1 : GetDuelSide(player);
                if (activeSide is 0 or 1)
                    SyncFieldForActivePlayer(player, activeSide);
                else
                    InitNewSpectator(player);

                player.Send(GamePacketFactory.CreateFieldFinish());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to synchronize current field for {PlayerName}.", player.Name);
                throw;
            }
        }

        private void SyncFieldForActivePlayer(Player player, int duelSide)
        {
            BinaryWriter reload = GamePacketFactory.Create(GameMessage.ReloadField);
            byte[] fieldInfo = ArrayPool<byte>.Shared.Rent(OcgCoreConstants.FieldInfoLength);
            try
            {
                int fieldInfoLength = _duel.QueryFieldInfo(fieldInfo);
                if (fieldInfoLength > 1)
                    reload.Write(fieldInfo.AsSpan(1, fieldInfoLength - 1));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(fieldInfo);
            }
            player.Send(reload);

            byte[] buffer = ArrayPool<byte>.Shared.Rent(OcgCoreConstants.MaxQueryResultLength);
            try
            {
                ReadOnlySpan<CardLocation> zones =
                [
                    CardLocation.MonsterZone,
                    CardLocation.SpellZone,
                    CardLocation.Hand,
                    CardLocation.Grave,
                    CardLocation.Extra,
                    CardLocation.Removed
                ];

                for (int p = 0; p < 2; p++)
                {
                    foreach (CardLocation loc in zones)
                    {
                        int length = _duel.QueryFieldCard(p, loc, buffer);
                        ReadOnlySpan<byte> result = buffer.AsSpan(0, length);
                        bool fullVisible = p == duelSide && (!IsTag || ReferenceEquals(CurPlayers[duelSide], player) || (loc != CardLocation.Hand && loc != CardLocation.Extra));

                        using BinaryWriter update = GamePacketFactory.Create(GameMessage.UpdateData);
                        update.Write((byte)p);
                        update.Write((byte)loc);
                        if (fullVisible)
                            update.Write(result);
                        else
                            WritePublicCards(update, result);
                        player.Send(update);
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        public void RefreshAllObserver(Player observer)
        {
            RefreshMonsters(0, observer);
            RefreshMonsters(1, observer);
            RefreshSpells(0, observer);
            RefreshSpells(1, observer);
            RefreshHand(0, observer);
            RefreshHand(1, observer);
            RefreshGrave(0, observer);
            RefreshGrave(1, observer);
            RefreshExtra(0, observer);
            RefreshExtra(1, observer);
            RefreshRemoved(0, observer);
            RefreshRemoved(1, observer);
        }

        public void RefreshMonsters(int player, Player? observer = null)
        {
            RefreshLocation(player, CardLocation.MonsterZone, observer);
        }

        public void RefreshSpells(int player, Player? observer = null)
        {
            RefreshLocation(player, CardLocation.SpellZone, observer);
        }

        public void RefreshHand(int player, Player? observer = null)
        {
            RefreshLocation(player, CardLocation.Hand, observer);
        }

        public void RefreshGrave(int player, Player? observer = null)
        {
            RefreshLocation(player, CardLocation.Grave, observer);
        }

        public void RefreshRemoved(int player, Player? observer = null)
        {
            RefreshLocation(player, CardLocation.Removed, observer);
        }

        public void RefreshExtra(int player, Player? observer = null)
        {
            RefreshLocation(player, CardLocation.Extra, observer);
        }

        private void RefreshLocation(int player, CardLocation location, Player? observer)
        {
            byte[] buffer = ArrayPool<byte>.Shared.Rent(OcgCoreConstants.MaxQueryResultLength);
            try
            {
                int length = _duel.QueryFieldCard(player, location, buffer);
                SendToCorrectDestination(player, location, buffer.AsSpan(0, length), observer);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to refresh location {Location} for player {Player}.", location, player);
                throw;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        private void SendToCorrectDestination(int player, CardLocation location, ReadOnlySpan<byte> result, Player? observer)
        {
            if (observer == null)
            {
                using BinaryWriter fullUpdate = GamePacketFactory.Create(GameMessage.UpdateData);
                fullUpdate.Write((byte)player);
                fullUpdate.Write((byte)location);
                fullUpdate.Write(result);

                // 对齐 tag_duel.cpp：2v2 双打中队友可见己方场上暗牌，但不可见队友未公开手牌与里侧额外卡组。
                if (IsTag && (location == CardLocation.Hand || location == CardLocation.Extra))
                {
                    CurPlayers[player]?.Send(fullUpdate);

                    using BinaryWriter publicForRest = GamePacketFactory.Create(GameMessage.UpdateData);
                    publicForRest.Write((byte)player);
                    publicForRest.Write((byte)location);
                    WritePublicCards(publicForRest, result);
                    SendToAllBut(publicForRest, player);
                    return;
                }

                SendToTeam(fullUpdate, player);
            }

            using BinaryWriter publicUpdate = GamePacketFactory.Create(GameMessage.UpdateData);
            publicUpdate.Write((byte)player);
            publicUpdate.Write((byte)location);
            WritePublicCards(publicUpdate, result);

            if (observer == null)
            {
                SendToTeam(publicUpdate, 1 - player);
                SendToObservers(publicUpdate);
            }
            else
            {
                observer.Send(publicUpdate);
            }
        }

        private void WritePublicCards(BinaryWriter update, ReadOnlySpan<byte> result)
        {
            int offset = 0;
            while (offset < result.Length)
            {
                if (result.Length - offset < sizeof(int))
                {
                    _logger.LogWarning("Card query result ended with {RemainingBytes} trailing bytes; stopping public card masking.", result.Length - offset);
                    break;
                }

                int len = BinaryPrimitives.ReadInt32LittleEndian(result.Slice(offset, sizeof(int)));
                offset += sizeof(int);

                if (len <= 0)
                    break;

                if (len == 4)
                {
                    update.Write(4);
                    continue;
                }

                int rawLength = len - sizeof(int);
                if (rawLength < 0 || result.Length - offset < rawLength)
                {
                    _logger.LogWarning("Card query record declared {DeclaredLength} bytes with only {RemainingBytes} remaining; stopping public card masking.", len, result.Length - offset);
                    break;
                }

                ReadOnlySpan<byte> raw = result.Slice(offset, rawLength);
                offset += rawLength;

                bool isFaceup = TryReadCardPosition(raw, out byte pos) && (pos & (int)CardPosition.FaceUp) != 0;
                if (isFaceup)
                {
                    update.Write(len);
                    update.Write(raw);
                }
                else
                {
                    update.Write(8);
                    update.Write(0);
                }
            }
        }

        public void RefreshSingle(int player, int location, int sequence)
        {
            byte[] buffer = ArrayPool<byte>.Shared.Rent(OcgCoreConstants.MaxQueryResultLength);
            try
            {
                int length = _duel.QueryCard(player, location, sequence, buffer);
                // 空槽返回 4 字节 QUERY_EMPTY（不含 flag）时跳过下发，防止向客户端发出截断的 MSG_UPDATE_CARD
                if (length <= sizeof(int))
                    return;

                ReadOnlySpan<byte> result = buffer.AsSpan(0, length);
                bool hasPos = TryReadCardPosition(result[sizeof(int)..], out byte cardPos);

                if (location == (int)CardLocation.Removed && hasPos && (cardPos & (int)CardPosition.FaceDown) != 0)
                {
                    using BinaryWriter ownerUpdate = GamePacketFactory.Create(GameMessage.UpdateCard);
                    ownerUpdate.Write((byte)player);
                    ownerUpdate.Write((byte)location);
                    ownerUpdate.Write((byte)sequence);
                    ownerUpdate.Write(result);
                    CurPlayers[player]?.Send(ownerUpdate);

                    using BinaryWriter maskedUpdate = GamePacketFactory.Create(GameMessage.UpdateCard);
                    maskedUpdate.Write((byte)player);
                    maskedUpdate.Write((byte)location);
                    maskedUpdate.Write((byte)sequence);
                    maskedUpdate.Write(8);
                    maskedUpdate.Write(0);
                    SendToAllBut(maskedUpdate, player);
                    return;
                }

                using BinaryWriter update = GamePacketFactory.Create(GameMessage.UpdateCard);
                update.Write((byte)player);
                update.Write((byte)location);
                update.Write((byte)sequence);
                update.Write(result);

                if (IsTag)
                {
                    if ((location & (int)CardLocation.Onfield) != 0)
                    {
                        SendToTeam(update, player);
                        if (hasPos && (cardPos & (int)CardPosition.FaceUp) != 0)
                        {
                            SendToTeam(update, 1 - player);
                            SendToObservers(update);
                        }
                    }
                    else
                    {
                        CurPlayers[player]?.Send(update);
                        if ((location & 0x90) != 0)
                            SendToAllBut(update, player);
                    }
                }
                else
                {
                    CurPlayers[player]?.Send(update);
                    if ((location & 0x90) != 0 || ((location & 0x2c) != 0 && hasPos && (cardPos & (int)CardPosition.FaceUp) != 0))
                        SendToAllBut(update, player);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to refresh card at player={Player}, location={Location}, sequence={Sequence}.", player, location, sequence);
                throw;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        public int WaitForResponse()
        {
            WaitForResponse(_lastresponse);
            return _lastresponse;
        }

        public void WaitForResponse(int player)
        {
            if ((uint)player >= (uint)CurPlayers.Length)
                return;

            _lastresponse = player;
            if (CurPlayers[player] is not null)
                CurPlayers[player].State = PlayerState.Response;
            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("Waiting for response from player slot {Player}.", player);
            using (BinaryWriter waiting = GamePacketFactory.Create(GameMessage.Waiting))
                SendToAllBut(waiting, player);
            if (!IsTimerEnabled)
                return;
            TimeStart();
            using BinaryWriter packet = GamePacketFactory.Create(StocMessage.TimeLimit);
            packet.Write((byte)player);
            packet.Write((byte)0); // C++ padding
            packet.Write((short)_timelimit[player]);
            SendToPlayers(packet);
        }

        internal void RewindLastReplayResponse()
        {
            if (Replay is null || Replay.Disabled || _lastReplayResponsePosition < 0)
                return;

            try
            {
                Stream stream = Replay.Writer.BaseStream;
                if (stream.CanSeek && _lastReplayResponsePosition <= stream.Length)
                {
                    Replay.Writer.Flush();
                    stream.SetLength(_lastReplayResponsePosition);
                    stream.Position = _lastReplayResponsePosition;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to rewind rejected response in replay stream; finalizing replay.");
                Replay.End();
            }
            finally
            {
                _lastReplayResponsePosition = -1;
            }
        }

        public void SetResponse(int resp)
        {
            if (!Replay.Disabled)
            {
                _lastReplayResponsePosition = Replay.Writer.BaseStream.Position;
                Replay.Writer.Write((byte)4);
                Replay.Writer.Write(resp);
                Replay.Check();
            }
            else
            {
                _lastReplayResponsePosition = -1;
            }

            TimeStop();
            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("Setting integer response for player slot {Player}.", _lastresponse);
            _duel.SetResponse(resp);
        }

        public void SetResponse(ReadOnlySpan<byte> resp)
        {
            if (!Replay.Disabled)
            {
                _lastReplayResponsePosition = Replay.Writer.BaseStream.Position;
                Replay.Writer.Write((byte)resp.Length);
                Replay.Writer.Write(resp);
                Replay.Check();
            }
            else
            {
                _lastReplayResponsePosition = -1;
            }

            TimeStop();
            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("Setting binary response for player slot {Player}. Length={ResponseLength}.", _lastresponse, resp.Length);
            _duel.SetResponse(resp);
            Process();
        }

        public void EndDuel(bool force)
        {
            if (State == GameState.End)
            {
                return;
            }

            if (State == GameState.Duel)
            {
                _logger.LogInformation("Ending duel. Force={Force}.", force);
                if (!Replay.Disabled)
                {
                    Replay.End();
                    byte[] replayData = Replay.GetContent();
                    BinaryWriter packet = GamePacketFactory.Create(StocMessage.Replay);
                    packet.Write(replayData);
                    SendToAll(packet);
                }

                DisposeDuelSafely();
            }

            if (IsMatch && !force && !MatchIsEnd())
            {
                IsReady[0] = false;
                IsReady[1] = false;
                State = GameState.Side;
                SideTimer = DateTime.UtcNow;
                _logger.LogInformation("Entering side state for match. DuelCount={DuelCount}.", DuelCount);
                int p0Main = Players[0]?.Deck?.Main.Count ?? 0;
                int p0Extra = Players[0]?.Deck?.Extra.Count ?? 0;
                int p0Side = Players[0]?.Deck?.Side.Count ?? 0;
                int p1Main = Players[1]?.Deck?.Main.Count ?? 0;
                int p1Extra = Players[1]?.Deck?.Extra.Count ?? 0;
                int p1Side = Players[1]?.Deck?.Side.Count ?? 0;
                Players[0]?.Send(GamePacketFactory.CreateDeckCount(p0Main, p0Extra, p0Side, p1Main, p1Extra, p1Side));
                Players[1]?.Send(GamePacketFactory.CreateDeckCount(p1Main, p1Extra, p1Side, p0Main, p0Extra, p0Side));
                SendToPlayers(GamePacketFactory.Create(StocMessage.ChangeSide));
                SendToObservers(GamePacketFactory.Create(StocMessage.WaitingSide));
            }
            else
            {
                CalculateWinner();
                End();
            }
        }

        public void End()
        {
            if (State == GameState.End)
                return;

            DisposeDuelSafely();
            State = GameState.End;
            _logger.LogInformation("Game ended. Room={RoomName}, Winner={Winner}, DuelCount={DuelCount}.", RoomName, Winner, DuelCount);

            SendToAll(GamePacketFactory.Create(StocMessage.DuelEnd));
            _server.OnRoomEnded(this);

            if (OnGameEnd != null)
            {
                OnGameEnd(this, EventArgs.Empty);
            }
        }

        public void TimeReset()
        {
            int limit = Math.Max(0, Timer);
            _timelimit[0] = limit;
            _timelimit[1] = limit;
            if (!IsTimerEnabled)
                _time = null;
        }

        public void TimeStart()
        {
            if (!IsTimerEnabled)
            {
                _time = null;
                return;
            }

            _time = DateTime.UtcNow;
        }

        public void TimeStop()
        {
            if (!IsTimerEnabled)
            {
                _time = null;
                return;
            }

            if (_time != null)
            {
                TimeSpan elapsed = DateTime.UtcNow - _time.Value;
                _timelimit[_lastresponse] -= (int)elapsed.TotalSeconds;
                if (_timelimit[_lastresponse] < 0)
                    _timelimit[_lastresponse] = 0;
                _time = null;
            }
        }

        public void TimeTick() => TimeTick(DateTime.UtcNow);

        internal void TimeTick(DateTime utcNow)
        {
            if (!IsTimerEnabled)
                return;

            if (State == GameState.Duel)
            {
                if (_time != null)
                {
                    TimeSpan elapsed = utcNow - _time.Value;
                    if ((int)elapsed.TotalSeconds > _timelimit[_lastresponse])
                    {
                        _logger.LogWarning("Player slot {Player} timed out during duel.", _lastresponse);
                        Surrender(CurPlayers[_lastresponse], 3);
                    }
                }
            }

            if (State == GameState.Side)
            {
                TimeSpan elapsed = utcNow - SideTimer;

                if (elapsed.TotalMilliseconds >= 120000)
                {
                    _logger.LogWarning("Side timer expired.");
                    if (!IsReady[0] && !IsReady[1])
                    {
                        EndDuel(true);
                        return;
                    }

                    Surrender(!IsReady[0] ? Players[0] : Players[1], 3, true);
                }
            }

            if (State == GameState.Starting)
            {
                if (IsTpSelect)
                {
                    TimeSpan elapsed = utcNow - TpTimer;

                    if (elapsed.TotalMilliseconds >= 30000)
                    {
                        _logger.LogWarning("TP selection timer expired for player slot {Player}.", _startplayer);
                        Surrender(Players[_startplayer], 3, true);
                    }

                }
            }
            if (State == GameState.Hand)
            {
                TimeSpan elapsed = utcNow - RpsTimer;

                if ((int)elapsed.TotalMilliseconds >= 60000)
                {
                    _logger.LogWarning("Hand selection timer expired.");
                    if (_handResult[0] != 0)
                        Surrender(Players[IsTag ? 2 : 1], 3, true);
                    else if (_handResult[1] != 0)
                        Surrender(Players[0], 3, true);
                    else
                        EndDuel(true);
                }
            }
        }

        public void MatchSaveResult(int player, int reason)
        {
            if (player < 2)
                _startplayer = IsTag ? (1 - player) * 2 : (1 - player);
            else
                _startplayer = IsTag ? (_startplayer == 0 ? 2 : 0) : (1 - _startplayer);

            EnsureMatchCapacity(DuelCount + 1);
            MatchResults[DuelCount] = Math.Clamp(player, 0, 2);
            MatchReasons[DuelCount++] = reason;
            _logger.LogInformation("Duel result saved. Winner={Winner}, Reason={Reason}, DuelCount={DuelCount}.", player, reason, DuelCount);
            
            if (OnDuelEnd != null)
            {
                OnDuelEnd(this, EventArgs.Empty);
            }
        }

        public void MatchKill()
        {
            _matchKill = true;
        }

        public bool MatchIsEnd()
        {
            if (_matchKill)
                return true;
            int[] wins = new int[3];
            for (int i = 0; i < DuelCount && i < MatchResults.Length; i++)
            {
                int res = MatchResults[i];
                if ((uint)res < 3u)
                    wins[res]++;
            }
            int safetyMaxDuels = Math.Max(9, MatchWins * 4);
            return wins[0] >= MatchWins || wins[1] >= MatchWins || DuelCount >= safetyMaxDuels;
        }

        public void MatchSide()
        {
            if (IsReady[0] && IsReady[1])
            {
                State = GameState.Starting;
                IsTpSelect = true;
                TpTimer = DateTime.UtcNow;
                TimeReset();
                _logger.LogInformation("Both players are ready after side. Selecting TP with start player {StartPlayer}.", _startplayer);
                Players[_startplayer].Send(GamePacketFactory.Create(StocMessage.SelectTp));
            }
        }

        private int GetAvailablePlayerPos()
        {
            for (int i = 0; i < Players.Length; i++)
            {
                if (Players[i] == null)
                    return i;
            }
            return -1;
        }

        private void SendHand()
        {
            RpsTimer = DateTime.UtcNow;
            BinaryWriter hand = GamePacketFactory.Create(StocMessage.SelectHand);
            if (IsTag)
            {
                Players[0].Send(hand);
                Players[2].Send(hand);
            }
            else
                SendToPlayers(hand);
        }

        private void Process()
        {
            int result;
            try
            {
                result = _duel.Process();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Native duel process failed.");
                throw;
            }

            _logger.LogTrace("Native duel process returned {ProcessResult}.", result);
            switch (result)
            {
                case -1:
                    _logger.LogInformation("Native duel requested forced end.");
                    EndDuel(true);
                    break;
                case 2: // Game finished
                    _logger.LogInformation("Native duel finished.");
                    EndDuel(false);
                    break;
            }
        }

        private void SendJoinGame(Player player)
        {
            BinaryWriter join = GamePacketFactory.Create(StocMessage.JoinGame);
            join.Write(Banlist == null ? 0U : Banlist.Hash);
            join.Write((byte)Region);
            join.Write((byte)Mode);
            join.Write((byte)MasterRule);
            join.Write(NoCheckDeck);
            join.Write(NoShuffleDeck);
            // C++ 填充（padding）：5 bytes + 3 bytes = 8 bytes
            for (int i = 0; i < 3; i++)
                join.Write((byte)0);
            join.Write(StartLp);
            join.Write((byte)StartHand);
            join.Write((byte)DrawCount);
            join.Write((short)Math.Clamp(Timer, 0, short.MaxValue));
            player.Send(join);

            if (State != GameState.Lobby)
                SendDuelingPlayers(player);
        }

        private void SendDuelingPlayers(Player player)
        {
            for (int i = 0; i < Players.Length; i++)
            {
                BinaryWriter enter = GamePacketFactory.Create(StocMessage.HsPlayerEnter);
                enter.WriteUnicode(Players[i].Name, 20);
                enter.Write((byte)i);
                // 填充（padding）
                enter.Write((byte)0);
                player.Send(enter);
            }
        }

        private void InitNewSpectator(Player player)
        {
            BinaryWriter packet = GamePacketFactory.Create(GameMessage.Start);
            packet.Write((byte)(IsDuelSwapped ? 0x11 : 0x10));
            packet.Write((byte)MasterRule);
            packet.Write(LifePoints[0]);
            packet.Write(LifePoints[1]);
            packet.Write((short)_duel.QueryFieldCount(0, CardLocation.Deck));
            packet.Write((short)_duel.QueryFieldCount(0, CardLocation.Extra));
            packet.Write((short)_duel.QueryFieldCount(1, CardLocation.Deck));
            packet.Write((short)_duel.QueryFieldCount(1, CardLocation.Extra));
            player.Send(packet);
            
            BinaryWriter turn = GamePacketFactory.Create(GameMessage.NewTurn);
            turn.Write((byte)0);
            player.Send(turn);
            if (CurrentPlayer == 1)
            {
                turn = GamePacketFactory.Create(GameMessage.NewTurn);
                turn.Write((byte)1);
                player.Send(turn);
            }

            BinaryWriter reload = GamePacketFactory.Create(GameMessage.ReloadField);
            byte[] fieldInfo = ArrayPool<byte>.Shared.Rent(OcgCoreConstants.FieldInfoLength);
            try
            {
                int fieldInfoLength = _duel.QueryFieldInfo(fieldInfo);
                if (fieldInfoLength > 1)
                    reload.Write(fieldInfo.AsSpan(1, fieldInfoLength - 1));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(fieldInfo);
            }
            player.Send(reload);

            RefreshAllObserver(player);
        }
        
        private void HandleError(string error)
        {
            string safeError = error ?? string.Empty;
            _logger.LogError("Native/Lua error: {NativeError}", safeError);
            string chatError = safeError.Length > 220 ? safeError[..220] + "..." : safeError;
            BinaryWriter packet = GamePacketFactory.Create(StocMessage.Chat);
            packet.Write((short)PlayerType.Observer);
            packet.WriteUnicode(chatError, chatError.Length + 1);
            SendToAll(packet);

            if (System.Threading.Interlocked.Increment(ref _luaErrorFileCount) <= 8)
            {
                try
                {
                    string errorFile = $"lua_{DateTime.UtcNow:yyyy-MM-dd_HH-mm-ss_fff}_{Guid.NewGuid().ToString("N")[..6]}.txt";
                    File.WriteAllText(errorFile, safeError);
                    _logger.LogError("Native/Lua error details were written to {ErrorFile}.", errorFile);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Unable to write Lua error dump file in current working directory.");
                }
            }
        }

        private void AssignRandomDecksBeforeDuelStart(Random rand)
        {
            (bool ocg, bool tcg, bool allowCustom) = DefaultDeckValidator.ResolveRegionFlags(Region);
            bool rerollPerDuel = _server.Options.RandomDeckRerollPerMatchDuel;

            if (RandomDeckMode != RandomDeckMode.None)
            {
                if (IsMatch && DuelCount > 0 && !rerollPerDuel && _matchInitialRandomDecks is not null && _matchInitialRandomDecks.Length == Players.Length)
                {
                    for (int i = 0; i < Players.Length; i++)
                    {
                        if (Players[i] is not null && _matchInitialRandomDecks[i] is not null)
                            Players[i].SetServerDeck(CloneDeck(_matchInitialRandomDecks[i]!));
                    }
                    return;
                }

                RandomDeckGenerator generator = new(CardRepository, _server.PresetDecks);
                IReadOnlyList<GeneratedRandomDeck> allocated = generator.AllocateDecksForDuel(
                    _duelPlayers.Length,
                    RandomDeckMode,
                    Banlist,
                    ocg,
                    tcg,
                    allowCustom,
                    _options.DeckRules,
                    skipDeckValidation: NoCheckDeck,
                    mainDeckSize: ChaosMainDeckSize,
                    random: rand);

                for (int k = 0; k < _duelPlayers.Length && k < allocated.Count; k++)
                    _duelPlayers[k].SetServerDeck(allocated[k].Deck);

                if (DuelCount == 0)
                {
                    _matchInitialRandomDecks = new Deck?[Players.Length];
                    for (int i = 0; i < Players.Length; i++)
                    {
                        if (Players[i]?.Deck is not null)
                            _matchInitialRandomDecks[i] = CloneDeck(Players[i].Deck);
                    }
                }

                if (RandomDeckMode == RandomDeckMode.MirrorRandom && allocated.Count >= 2)
                {
                    string mirrorDesc = IsTag && allocated.Count >= 4
                        ? $"{allocated[0].Label} + {allocated[1].Label}"
                        : allocated[0].Label;
                    BroadcastSystemMessage($"[RandomDeck] 本局镜像随机卡组：{mirrorDesc}");
                }
                else
                {
                    for (int k = 0; k < _duelPlayers.Length && k < allocated.Count; k++)
                    {
                        SendSystemMessage(
                            _duelPlayers[k],
                            $"[RandomDeck] 本局随机卡组：{allocated[k].Label}（Main {allocated[k].Deck.Main.Count} / Extra {allocated[k].Deck.Extra.Count}）");
                    }
                }
                return;
            }

            if (_personalRandomModes.Count == 0)
                return;

            RandomDeckGenerator personalGen = new(CardRepository, _server.PresetDecks);
            for (int k = 0; k < _duelPlayers.Length; k++)
            {
                Player p = _duelPlayers[k];
                if (!_personalRandomModes.TryGetValue(p, out RandomDeckMode pMode) || pMode == RandomDeckMode.None)
                    continue;

                if (IsMatch && DuelCount > 0 && !rerollPerDuel && p.Deck is not null && p.Deck.Main.Count > 0)
                    continue;

                GeneratedRandomDeck generated = personalGen.GenerateSingle(
                    pMode,
                    Banlist,
                    ocg,
                    tcg,
                    allowCustom,
                    _options.DeckRules,
                    skipDeckValidation: NoCheckDeck,
                    mainDeckSize: ChaosMainDeckSize,
                    random: rand);
                p.SetServerDeck(generated.Deck);
                SendSystemMessage(p, $"[RandomDeck] 个人随机卡组已就绪：{generated.Label}（Main {generated.Deck.Main.Count} / Extra {generated.Deck.Extra.Count}）");
            }
        }

        private Deck CloneDeck(Deck source)
        {
            Deck copy = new(CardRepository);
            foreach (int id in source.Main)
                copy.AddMain(id);
            foreach (int id in source.Extra)
                copy.AddMain(id);
            foreach (int id in source.Side)
                copy.AddSide(id);
            return copy;
        }

        private static List<int> ShuffleCards(Random rand, IEnumerable<int> cards)
        {
            List<int> shuffled = new List<int>(cards);
            for (int i = shuffled.Count-1 ; i > 0; --i)
            {
                int pos = rand.Next(i+1);
                int tmp = shuffled[i];
                shuffled[i] = shuffled[pos];
                shuffled[pos] = tmp;
            }
            return shuffled;
        }

        private void CalculateWinner()
        {
            if (_forcedMatchWinner >= 0)
            {
                Winner = _forcedMatchWinner;
                return;
            }

            int winner = -1;
            if (DuelCount > 0)
            {
                if (!_matchKill && DuelCount != 1)
                {
                    int[] wins = new int[3];
                    for (int i = 0; i < DuelCount && i < MatchResults.Length; i++)
                    {
                        int res = MatchResults[i];
                        if ((uint)res < 3u)
                            wins[res]++;
                    }
                    if (wins[0] > wins[1])
                        winner = 0;
                    else if (wins[1] > wins[0])
                        winner = 1;
                    else
                        winner = 2;
                }
                else
                    winner = MatchResults[DuelCount - 1];
            }

            Winner = winner;
        }

    }
}
