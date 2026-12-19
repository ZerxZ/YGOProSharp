using System.Runtime.InteropServices;
using System.Text;
using YGOProSharp.Abstractions.Ocg;

namespace YGOProSharp.NativeApi;

/// <summary>
/// ocgcore 的托管 runtime 边界（managed runtime boundary），负责 native callback、共享 script buffer 生命周期和活动 duel session。
/// 由于 ocgcore C++ 内部持有进程全局静态回调指针（sreader/creader/mhandler）与无锁全局 duel_set，
/// 此处通过进程级可重入锁 <see cref="NativeCallGate"/> 与永不回收的静态委托统一串行化底层调用并按会话分发。
/// </summary>
public sealed unsafe class NativeOcgRuntime : IOcgRuntime
{
    private const nuint ScriptBufferSize = 0x100000;

    internal static readonly object NativeCallGate = new();
    private static readonly Dictionary<IntPtr, WeakReference<NativeDuelSession>> s_globalDuels = new();
    private static readonly OcgCoreImports.CardReader s_cardReaderDelegate = DispatchCardReader;
    private static readonly OcgCoreImports.ScriptReader s_scriptReaderDelegate = DispatchScriptReader;
    private static readonly OcgCoreImports.MessageHandler s_messageHandlerDelegate = DispatchMessageHandler;

    private static bool s_callbacksBound;
    private static NativeOcgRuntime? s_scopedRuntime;
    private static Queue<string>? s_creationDiagnostics;
    private static NativeOcgRuntime? s_lastInitializedRuntime;

    private readonly Dictionary<IntPtr, WeakReference<NativeDuelSession>> _duels = new();
    private readonly NativeDuelFactory _duelFactory;

    private OcgRuntimeOptions? _options;
    private IntPtr _scriptBuffer;
    private bool _loadingInternalHardening;

    public NativeOcgRuntime()
    {
        _duelFactory = new NativeDuelFactory(this);
    }

    public IDuelFactory DuelFactory => _duelFactory;

    internal bool IsInitialized => _options is not null;

    internal bool EnableLuaHardening => _options?.EnableLuaHardening ?? true;

    /// <summary>
    /// 向 ocgcore 注册托管 provider，并为后续 duel session 准备 callback 状态。
    /// </summary>
    public void Initialize(OcgRuntimeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        lock (NativeCallGate)
        {
            DisposeCore();

            _options = options;
            _scriptBuffer = (IntPtr)NativeMemory.Alloc(ScriptBufferSize);

            try
            {
                if (!s_callbacksBound)
                {
                    OcgCoreImports.SetCardReader(s_cardReaderDelegate);
                    OcgCoreImports.SetScriptReader(s_scriptReaderDelegate);
                    OcgCoreImports.SetMessageHandler(s_messageHandlerDelegate);
                    s_callbacksBound = true;
                }

                s_lastInitializedRuntime = this;
            }
            catch (Exception exception) when (NativeOcgErrors.IsNativeRuntimeFailure(exception))
            {
                DisposeCore();
                throw NativeOcgErrors.CreateRuntimeFailure(exception);
            }
        }
    }

    public void Dispose()
    {
        lock (NativeCallGate)
            DisposeCore();
    }

    internal CallScope EnterCallScope(Queue<string>? creationDiagnostics = null)
    {
        CallScope scope = new(s_scopedRuntime, s_creationDiagnostics);
        s_scopedRuntime = this;
        s_creationDiagnostics = creationDiagnostics;
        return scope;
    }

    internal readonly struct CallScope : IDisposable
    {
        private readonly NativeOcgRuntime? _previous;
        private readonly Queue<string>? _previousDiagnostics;

        public CallScope(NativeOcgRuntime? previous, Queue<string>? previousDiagnostics)
        {
            _previous = previous;
            _previousDiagnostics = previousDiagnostics;
        }

        public void Dispose()
        {
            s_scopedRuntime = _previous;
            s_creationDiagnostics = _previousDiagnostics;
        }
    }

    internal void Register(NativeDuelSession session)
    {
        lock (NativeCallGate)
        {
            WeakReference<NativeDuelSession> weak = new(session);
            _duels[session.NativeHandle] = weak;
            s_globalDuels[session.NativeHandle] = weak;
        }
    }

    internal void Unregister(IntPtr nativeHandle)
    {
        lock (NativeCallGate)
        {
            _duels.Remove(nativeHandle);
            s_globalDuels.Remove(nativeHandle);
        }
    }

    internal void EnsureInitialized()
    {
        if (!IsInitialized)
            throw new InvalidOperationException("Native OCG runtime has not been initialized. Reference YGOProSharp.Native and call Initialize before creating duels.");
    }

    private void DisposeCore()
    {
        foreach (WeakReference<NativeDuelSession> weak in _duels.Values.ToArray())
        {
            if (weak.TryGetTarget(out NativeDuelSession? duel))
                duel.Dispose();
        }

        foreach (IntPtr handle in _duels.Keys)
            s_globalDuels.Remove(handle);
        _duels.Clear();

        if (_scriptBuffer != IntPtr.Zero)
        {
            NativeMemory.Free((void*)_scriptBuffer);
            _scriptBuffer = IntPtr.Zero;
        }

        _options = null;
        if (ReferenceEquals(s_lastInitializedRuntime, this))
            s_lastInitializedRuntime = null;
        if (ReferenceEquals(s_scopedRuntime, this))
            s_scopedRuntime = null;
    }

    private static uint DispatchCardReader(uint code, OcgCardData* data)
    {
        NativeOcgRuntime? active = s_scopedRuntime ?? s_lastInitializedRuntime;
        return active is not null ? active.OnCardReader(code, data) : code;
    }

    private static IntPtr DispatchScriptReader(string scriptName, int* length)
    {
        NativeOcgRuntime? active = s_scopedRuntime ?? s_lastInitializedRuntime;
        return active is not null ? active.OnScriptReader(scriptName, length) : IntPtr.Zero;
    }

    private static uint DispatchMessageHandler(IntPtr duelPtr, uint messageType)
    {
        lock (NativeCallGate)
        {
            if (s_globalDuels.TryGetValue(duelPtr, out WeakReference<NativeDuelSession>? weak)
                && weak.TryGetTarget(out NativeDuelSession? duel))
            {
                duel.OnMessage(ReadLogMessage(duelPtr));
            }
            else if (s_creationDiagnostics is not null)
            {
                // create_duel / create_duel_v2 在返回句柄前同步加载三份基础脚本。
                // 每次建局单独暂存，嵌套调用离开后由 CallScope 恢复外层队列。
                NativeDuelSession.BufferDiagnostic(s_creationDiagnostics, ReadLogMessage(duelPtr));
            }
        }
        return 0;
    }

    private static string ReadLogMessage(IntPtr duelPtr)
    {
        // 当前内核 strbuffer 为 256 字节，沿用兼容旧运行库的接收容量，在下次写入前复制文本。
        Span<byte> bytes = stackalloc byte[OcgCoreConstants.FieldInfoLength];
        bytes.Clear();
        fixed (byte* buffer = bytes)
            OcgCoreImports.GetLogMessage(duelPtr, buffer);
        int end = bytes.IndexOf((byte)0);
        return Encoding.UTF8.GetString(end < 0 ? bytes : bytes[..end]);
    }

    private uint OnCardReader(uint code, OcgCardData* data)
    {
        // native core 按 code 请求 card_data；存储策略仍留在已配置的 provider 中。
        if (_options?.CardDataProvider.TryGetCardData(code, out OcgCardData cardData) == true)
            *data = cardData;

        return code;
    }

    internal void ApplyDuelHardening(DuelHandle handle)
    {
        if (!EnableLuaHardening || _scriptBuffer == IntPtr.Zero)
            return;

        _loadingInternalHardening = true;
        try
        {
            _ = OcgCoreImports.PreloadScript(handle, OcgScriptSecurity.InternalYgoHardeningScriptName);
        }
        finally
        {
            _loadingInternalHardening = false;
        }
    }

    private IntPtr OnScriptReader(string scriptName, int* length)
    {
        if (_scriptBuffer == IntPtr.Zero || _options is null)
            return IntPtr.Zero;

        // 仅在宿主内部建局硬化阶段放行内置静态硬化引导脚本，外部脚本请求一律拒绝该保留名
        if (string.Equals(scriptName, OcgScriptSecurity.InternalYgoHardeningScriptName, StringComparison.OrdinalIgnoreCase))
        {
            if (!_loadingInternalHardening)
                return IntPtr.Zero;

            ReadOnlySpan<byte> bootstrap = OcgScriptSecurity.YgoHardeningBootstrapLuaUtf8.Span;
            if ((nuint)bootstrap.Length > ScriptBufferSize)
                return IntPtr.Zero;

            bootstrap.CopyTo(new Span<byte>((void*)_scriptBuffer, bootstrap.Length));
            *length = bootstrap.Length;
            return _scriptBuffer;
        }

        if (!OcgScriptSecurity.IsSafeLuaScriptName(scriptName, requireLuaExtension: false))
            return IntPtr.Zero;

        if (!_options.ScriptProvider.TryGetScript(scriptName, out byte[] script))
            return IntPtr.Zero;

        // O(1)/SIMD 载荷预检：在进入 native Lua 加载器前拦截二进制字节码（0x1B）、内嵌 NUL 与超限载荷
        if (!OcgScriptSecurity.IsSafeLuaScriptPayload(script, out _))
            return IntPtr.Zero;

        if ((nuint)script.Length > ScriptBufferSize)
            return IntPtr.Zero;

        script.AsSpan().CopyTo(new Span<byte>((void*)_scriptBuffer, script.Length));
        *length = script.Length;
        return _scriptBuffer;
    }
}
