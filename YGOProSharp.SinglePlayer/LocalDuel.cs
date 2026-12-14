using WindBot;
using WindBot.Game;
using YGOProSharp.AgentBridge;
using YGOProSharp.Core;
using YGOProSharp.Server;

namespace YGOProSharp.SinglePlayer;

/// <summary>单局 1v1。由同一宿主线程推进，所有对局操作都通过双方各自的内存连接。</summary>
public sealed class LocalDuel : IDisposable
{
    private readonly LocalDuelResources _resources;
    private readonly ServerOptions _options;
    private readonly WindBotService _bots;
    private readonly YGOProSharpServerHost _host;
    private AgentDuelSession? _player;
    private GameClient? _bot;
    private AgentObservation? _view;
    private bool _disposed;

    private LocalDuel(LocalDuelResources resources, GameOptions rules)
    {
        ArgumentNullException.ThrowIfNull(resources.DuelFactory);
        ArgumentNullException.ThrowIfNull(resources.Cards);
        ArgumentNullException.ThrowIfNull(resources.BotOptions);
        ArgumentNullException.ThrowIfNull(resources.BotOptions.CardRepository);
        if (rules.Mode != 0 || rules.RandomDeck != RandomDeckMode.None)
            throw new ArgumentException("本地单局仅支持 1v1 自选卡组。", nameof(rules));

        _resources = resources;
        _options = new ServerOptions { EnableNetworkListener = false, Game = rules with { GameTimer = 0 } };
        _bots = new WindBotService(resources.BotOptions);
        _host = new YGOProSharpServerHost(resources.DuelFactory, resources.Cards, _options);
    }

    public static LocalDuel Create(LocalDuelResources resources, GameOptions? rules = null) =>
        new(resources ?? throw new ArgumentNullException(nameof(resources)), rules ?? new GameOptions());

    public bool IsPaused { get; private set; }
    public bool IsEnded => _view?.State is AgentSessionState.DuelEnded or AgentSessionState.Disconnected;
    public AgentObservation View => _view ?? throw new InvalidOperationException("请先调用 Start。");

    /// <summary>先让玩家入座，收到房间规则后自动交牌、准备并接入对手。</summary>
    public void Start(YdkDeckData playerDeck, WindBotInfo opponent, string playerName = "Player")
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(playerDeck);
        ArgumentNullException.ThrowIfNull(opponent);
        if (_player != null)
            throw new InvalidOperationException("每个 LocalDuel 只能启动一局。");
        if (string.IsNullOrWhiteSpace(opponent.Deck))
            throw new ArgumentException("请指定对手卡组执行器。", nameof(opponent));

        try
        {
            _host.StartEmbedded();
            _player = AgentDuelSession.CreateManual(playerName, _host.CreateLocalTransport(),
                _resources.BotOptions.CardRepository, _options.ClientVersion);
            _player.Tick();
            _host.Tick();
            _player.Tick();
            var joined = _player.GetObservation();
            if (joined.State != AgentSessionState.Lobby || !joined.IsHost)
                throw new InvalidOperationException(joined.LastError ?? "本地玩家入座失败。");

            RequireSuccess(_player.SubmitDeck(playerDeck));
            RequireSuccess(_player.SetReady(true, startIfHost: true));

            // 先处理玩家的卡组校验结果，校验失败时无需创建对手。
            _host.Tick();
            _player.Tick();
            if (_player.LastError is { } error)
                throw new InvalidOperationException(error);

            _bot = _bots.CreateLocalClient(opponent, _host.CreateLocalTransport(), (int)_options.ClientVersion);
            _view = _player.GetObservation();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>每次推进一轮。没有新消息时返回上一个快照，宿主可按引用去重。</summary>
    public AgentObservation Tick()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsPaused || IsEnded)
            return View;
        if (_player == null || _bot == null)
            throw new InvalidOperationException("请先调用 Start。");

        _bot.Tick();
        _host.Tick();
        if (_player.Tick() || _player.IsEnded)
            _view = _player.GetObservation(AgentObservationDetail.Full);
        if (!IsEnded && !_bot.IsConnected)
            throw new InvalidOperationException("本地对手已断开，请检查卡组与引擎配置。");
        if (View.State == AgentSessionState.Lobby && View.LastError != null)
            throw new InvalidOperationException(View.LastError);
        return View;
    }

    public AgentActionResult SubmitAction(long promptId, int actionIndex) =>
        Submit(promptId, actionIndex, null);

    public AgentActionResult SubmitCards(long promptId, IReadOnlyList<int> indices) =>
        Submit(promptId, null, indices ?? throw new ArgumentNullException(nameof(indices)));

    private AgentActionResult Submit(long promptId, int? action, IReadOnlyList<int>? indices)
    {
        var player = ActivePlayer();
        var result = player.SubmitAction(action, indices, promptId, detail: AgentObservationDetail.Full);
        if (result.Observation != null)
            _view = result.Observation;
        return result;
    }

    public void Surrender() => RequireSuccess(ActivePlayer().Surrender());

    public void Pause()
    {
        ActivePlayer();
        IsPaused = true;
    }

    public void Resume()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        IsPaused = false;
    }

    private AgentDuelSession ActivePlayer()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_player == null || IsPaused || IsEnded)
            throw new InvalidOperationException("对局未开始、已暂停或已结束。");
        return _player;
    }

    private static void RequireSuccess((bool Ok, string Message) result)
    {
        if (!result.Ok)
            throw new InvalidOperationException(result.Message);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _bot?.Dispose();
        _player?.Dispose();
        _bots.Dispose();
        _host.Dispose();
    }
}
