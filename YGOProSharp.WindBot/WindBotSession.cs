using WindBot.Game;

namespace WindBot;

/// <summary>
/// 由 <see cref="WindBotService.StartBot(WindBotInfo, CancellationToken)"/> 启动的单个 WindBot 托管会话句柄。
/// 允许 C# 宿主直接查看状态、发送聊天、投降或停止指定 Bot，无需通过 HTTP ServerMode。
/// </summary>
public sealed class WindBotSession : IDisposable, IAsyncDisposable
{
    private int _notificationThread;
    private readonly CancellationTokenSource _cts;
    private readonly TaskCompletionSource<bool> _completionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Action<long> _onCompleted;
    private volatile GameClient _client;
    private Exception _lastError;

    public event Action<WindBotSession> Started;
    public event Action<WindBotSession, Exception> Stopped;

    internal WindBotSession(
        WindBotInfo info,
        GameClient client,
        CancellationToken externalCancellationToken,
        Action<long> onCompleted)
    {
        Info = info ?? throw new ArgumentNullException(nameof(info));
        _client = client ?? throw new ArgumentNullException(nameof(client));
        InstanceId = client.InstanceId;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(externalCancellationToken);
        _onCompleted = onCompleted;
    }

    public long InstanceId { get; }

    public WindBotInfo Info { get; }

    public string Name => Info.Name;

    public string Deck => Info.Deck;

    public string ExecutorName => _client?.ExecutorName;
    public string CurrentStocMessage => _client?.CurrentSTOCMessage;
    public bool IsRunning => !Completion.IsCompleted;
    public bool IsConnected => _client?.IsConnected == true;

    public Exception LastError => _lastError;

    /// <summary>
    /// 会话结束时完成的任务（断线、取消或异常退出均会正常完成；异常信息记录于 <see cref="LastError"/>）。
    /// </summary>
    public Task Completion => _completionSource.Task;

    /// <summary>
    /// 等待会话结束；当 <paramref name="throwOnError"/> 为 <c>true</c> 且会话因异常退出时重新抛出 <see cref="LastError"/>。
    /// </summary>
    public async Task WaitForCompletionAsync(bool throwOnError = false)
    {
        await _completionSource.Task.ConfigureAwait(false);
        if (throwOnError && _lastError != null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(_lastError).Throw();
    }

    /// <summary>
    /// 以该 Bot 身份发送一条房间聊天消息。
    /// </summary>
    public void Chat(string message) => _client?.Chat(message);

    public void Surrender() => _client?.Surrender();

    /// <summary>
    /// 请求停止该 Bot 会话（异步生效，不阻塞当前线程）。
    /// </summary>
    public void Stop()
    {
        try
        {
            _cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>
    /// 停止该 Bot 会话并等待其彻底释放退出。
    /// </summary>
    public Task StopAsync()
    {
        Stop();
        // 同步 Started / Stopped 回调可能直接释放自己的句柄，不能等待当前回调返回。
        return _notificationThread == Environment.CurrentManagedThreadId ? Task.CompletedTask : Completion;
    }

    public void Dispose() => StopAsync().GetAwaiter().GetResult();

    public ValueTask DisposeAsync() => new(StopAsync());

    // 即便令牌已经取消，也要进入 finally 关闭宿主移交的通道。
    internal void Start(int tickDelay) => _ = Task.Run(() => RunAsync(tickDelay), CancellationToken.None);

    private async Task RunAsync(int tickDelay)
    {
        var client = _client;
        var token = _cts.Token;
        Exception error = null;
        client.Disconnected += Disconnected;
        try
        {
            token.ThrowIfCancellationRequested();
            client.Start();
            Logger.DebugWriteLine(client.Username + " started.");
            Notify(Started, handler => handler(this));

            while (client.CanTick && !token.IsCancellationRequested)
            {
                client.Tick();
                if (!client.CanTick)
                    break;
                if (tickDelay > 0)
                    await Task.Delay(tickDelay, token).ConfigureAwait(false);
                else
                    await Task.Yield();
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            error ??= ex;
            Logger.WriteErrorLine($"WindBot session failed [{client.GetLogContext()}]: {ex}");
        }
        finally
        {
            client.Disconnected -= Disconnected;
            Complete(client, error);
        }

        void Disconnected(Exception reason)
        {
            if (!token.IsCancellationRequested)
                error ??= reason;
        }
    }

    private void Complete(GameClient client, Exception error)
    {
        _client = null;

        try
        {
            client.Dispose();
        }
        catch (Exception ex)
        {
            error ??= ex;
            Logger.WriteErrorLine($"WindBot cleanup failed [{client.GetLogContext()}]: {ex}");
        }

        _lastError = error;
        try
        {
            _cts.Dispose();
            _onCompleted?.Invoke(InstanceId);
            Notify(Stopped, handler => handler(this, error));
        }
        finally
        {
            _completionSource.TrySetResult(true);
        }
    }

    private void Notify<T>(T handlers, Action<T> invoke) where T : Delegate
    {
        _notificationThread = Environment.CurrentManagedThreadId;
        try
        {
            foreach (var handler in Delegate.EnumerateInvocationList(handlers))
            {
                try
                {
                    invoke(handler);
                }
                catch (Exception ex)
                {
                    // 单个订阅者异常不应阻止其余通知或掩盖原始断线原因。
                    Logger.WriteErrorLine($"WindBot session callback failed [Instance={InstanceId}]: {ex}");
                }
            }
        }
        finally
        {
            _notificationThread = 0;
        }
    }
}
