namespace WindBot.Game;

/// <summary>单个 Bot 的配置与本地调用入口。一次连接的可变状态由 ClientConnection 持有。</summary>
public class GameClient : IDisposable
{
    private static long _nextInstanceId;
    private readonly ClientEndpoint _endpoint;
    private ClientConnection _link;
    private bool _ticking;
    private bool _disposed;

    public YGOClient Connection => _link.Client;
    public long InstanceId { get; }
    public string ExecutorName { get; private set; }
    public string CurrentSTOCMessage { get; private set; }
    public bool IsConnected => _link.IsConnected;
    public event Action<Exception> Disconnected;
    public string Username;
    public string Deck;
    public string DeckFile;
    public string Dialog;
    public string Locale;
    public int Hand;
    public bool Debug;
    public bool _chat;

    public string RoomInfo => _endpoint.RoomInfo;
    internal bool IsInMemoryTransport => _link.Transport is InMemoryNetworkTransport;
    // 建连中和断线通知尚未派发时仍需推进协议队列。
    internal bool CanTick => Connection != null;

    /// <summary>连续聊天的最小间隔，单位为毫秒。设为 0 时不节流。</summary>
    public int ChatIntervalMilliseconds { get; }
    public int DuelStartChatDelayMilliseconds { get; }
    public int MaxQueuedChatMessages { get; }
    public int PendingChatCount => _link.Chat?.Count ?? 0;

    public GameClient(WindBotInfo Info)
        : this(Info, CardDatabase.Repository, null)
    {
    }

    public GameClient(WindBotInfo Info, INetworkTransport customTransport)
        : this(Info, CardDatabase.Repository, customTransport)
    {
    }

    public GameClient(WindBotInfo Info, INamedCardRepository cardRepository)
        : this(Info, cardRepository, null)
    {
    }

    public GameClient(WindBotInfo Info, INamedCardRepository cardRepository, INetworkTransport customTransport)
        : this(Info, cardRepository, customTransport, BotRuntime.Default) { }

    internal BotRuntime Runtime { get; }
    internal bool IsLocalDuel { get; }
    internal WindBotPlayer Strategy { get; }
    internal BotAdvisor Advisor { get; }
    internal Action<BotSuggestion> StrategyPreview { get; }
    internal YGOProSharp.Core.YdkDeckData DeckData { get; }

    internal GameClient(WindBotInfo Info, INamedCardRepository cardRepository, INetworkTransport customTransport, BotRuntime runtime)
    {
        Runtime = runtime;
        ArgumentNullException.ThrowIfNull(Info);
        InstanceId = Interlocked.Increment(ref _nextInstanceId);
        IsLocalDuel = Info.IsLocalDuel;
        Strategy = Info.Strategy;
        StrategyPreview = Info.StrategyPreview;
        Advisor = StrategyPreview == null ? Info.Advisor : null;
        Username = Info.Name;
        Deck = Info.Deck;
        DeckFile = Info.DeckFile;
        if (Info.DeckData is { } data)
            DeckData = data with { Main = data.Main.ToArray(), Extra = data.Extra.ToArray(), Side = data.Side.ToArray() };
        Dialog = Info.Dialog;
        Locale = string.IsNullOrWhiteSpace(Info.Locale) ? Runtime.Locale : Info.Locale.Trim();
        Hand = Info.Hand;
        Debug = Info.Debug;
        _chat = Info.Chat;

        _endpoint = new ClientEndpoint(Info);
        _link = new ClientConnection(this, customTransport);
        CardRepository = cardRepository ?? EmptyNamedCardRepository.Instance;
        ChatIntervalMilliseconds = Math.Max(0, Info.ChatIntervalMilliseconds ?? Runtime.ChatIntervalMilliseconds);
        DuelStartChatDelayMilliseconds = Math.Max(0, Info.DuelStartChatDelayMilliseconds ?? Runtime.DuelStartChatDelayMilliseconds);
        MaxQueuedChatMessages = Math.Max(1, Info.MaxQueuedChatMessages ?? Runtime.MaxQueuedChatMessages);
    }

    public INamedCardRepository CardRepository { get; }

    /// <summary>
    /// 按当前 Bot 的 <see cref="Locale"/> 与绑定卡库解析本地化卡名。
    /// </summary>
    public string ResolveCardName(int cardId, string fallbackName = null) =>
        ResolveCardName(cardId, fallbackName, string.IsNullOrWhiteSpace(Locale) ? Runtime.Locale : Locale);

    internal string ResolveCardName(int cardId, string fallbackName, string effectiveLocale)
    {
        if (cardId <= 0)
            return !string.IsNullOrEmpty(fallbackName) ? fallbackName : AI.WindBotLocalization.GetFacedownMonsterName(effectiveLocale);

        // 1. 若在 CardDatabase 中为该 Locale 注册了专属多语种卡库，优先命中对应语种卡名
        if (!string.IsNullOrWhiteSpace(effectiveLocale) &&
            Runtime.Cards.TryGetLocaleRepository(effectiveLocale, out INamedCardRepository localeRepo) &&
            localeRepo.TryGetCard(cardId, out NamedCard localized) &&
            !string.IsNullOrEmpty(localized.Name))
        {
            return localized.Name;
        }

        // 2. 退回当前客户端显式持有的卡库
        if (CardRepository.TryGetCard(cardId, out NamedCard directCard) &&
            !string.IsNullOrEmpty(directCard.Name))
        {
            return directCard.Name;
        }

        // 3. 退回当前实例的默认卡库
        return Runtime.Cards.GetLocalizedName(cardId, effectiveLocale, fallbackName);
    }

    internal void SetDeckContext(string executorName) => ExecutorName = executorName;
    internal void SetCurrentSTOCMessage(string message) => CurrentSTOCMessage = message;
    internal void NotifyDisconnected(Exception error) => Disconnected?.Invoke(error);

    public string GetLogContext()
    {
        return "Instance=" + InstanceId
            + ", Bot=" + (Username ?? "<null>")
            + ", Executor=" + (ExecutorName ?? "<not initialized>")
            + ", STOCMessage=" + (CurrentSTOCMessage ?? "<none>");
    }

    internal void PrepareJoinPacket() => _link.PrepareJoinPacket(_endpoint);

    /// <summary>接管指定通道。重复传入当前活动通道时保持原连接。</summary>
    public void Start(INetworkTransport transport)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var scope = Runtime.Enter();
        if (!ReferenceEquals(_link.Transport, transport))
        {
            _link.Dispose();
            _link = new ClientConnection(this, transport);
        }
        Start();
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var scope = Runtime.Enter();
        if (_link.IsClosed)
        {
            if (_link.IsCustom)
                throw new InvalidOperationException("通道已关闭，请调用 Start(transport) 提供新的通道。");
            _link = new ClientConnection(this, null);
        }
        if (Connection != null)
            return;

        ExecutorName = CurrentSTOCMessage = null;
        _link.Start(_endpoint);
    }

    /// <summary>推进一次收发。同步回调内喂入的数据由外层 Tick 顺序处理。</summary>
    public void Tick()
    {
        if (_ticking || !CanTick)
            return;
        using var scope = Runtime.Enter();
        _ticking = true;
        try
        {
            _link.Tick();
        }
        finally
        {
            _ticking = false;
        }
    }

    public void Chat(string message) => _link.Chat?.Send(message);
    public void ChatImmediate(string message) => _link.Chat?.SendImmediate(message);
    public void DelayChat(int delayMilliseconds) => _link.Chat?.Delay(delayMilliseconds);
    public void ClearPendingChats() => _link.Chat?.Clear();
    public bool FlushPendingChats() => IsConnected && _link.Chat?.Flush() == true;
    public void Surrender() => Connection?.Send(CtosMessage.Surrender);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        using var scope = Runtime.Enter();
        _link.Dispose();
    }
}
