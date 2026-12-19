using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using YGOProSharp.Abstractions.Ocg;

namespace YGOProSharp.NativeApi.Edo;

public sealed class EdoDuelCreationException : InvalidOperationException
{
    public EdoDuelCreationStatus Status { get; }

    public EdoDuelCreationException(EdoDuelCreationStatus status)
        : base($"Failed to create EDOPro OCGCore duel: {status} ({(int)status}).")
    {
        Status = status;
    }
}

/// <summary>
/// 单局 EDOPro OCGCore（edo9300/ygopro-core）托管会话。
/// 每局拥有独立回调上下文与 SafeHandle 生命周期，支持多线程并发创建多局且与原版 <c>ocgcore</c> 共存。
/// </summary>
public sealed unsafe class EdoDuelSession : IDisposable
{
    private readonly EdoDuelHandle _handle;
    private readonly bool _allowUnsafeLibraries;
    private GCHandle _callbackHandle;
    private bool _disposed;

    private EdoDuelSession(EdoDuelHandle handle, GCHandle callbackHandle, bool allowUnsafeLibraries)
    {
        _handle = handle;
        _callbackHandle = callbackHandle;
        _allowUnsafeLibraries = allowUnsafeLibraries;
    }

    /// <summary>
    /// 查询原生 <c>ocgcore_edo</c> 主/次版本号。
    /// </summary>
    public static (int Major, int Minor) GetVersion()
    {
        int major = 0;
        int minor = 0;
        EdoOcgImports.GetVersion(&major, &minor);
        return (major, minor);
    }

    /// <summary>
    /// 创建并初始化一个新的 EDOPro 对局实例。
    /// </summary>
    public static EdoDuelSession Create(EdoDuelOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.CardReader);
        ArgumentNullException.ThrowIfNull(options.ScriptReader);

        if (options.Seed is null || options.Seed.Length != 4)
            throw new ArgumentException("EDOPro Xoshiro256 seed must contain exactly 4 uint64 values.", nameof(options));

        if (options.Seed[0] == 0 && options.Seed[1] == 0 && options.Seed[2] == 0 && options.Seed[3] == 0)
            throw new ArgumentException("EDOPro Xoshiro256 seed cannot be all zeros.", nameof(options));

        CallbackContext context = new(options.CardReader, options.ScriptReader, options.LogHandler, options.EnableUnsafeLibraries);
        GCHandle gcHandle = GCHandle.Alloc(context);
        nint payload = GCHandle.ToIntPtr(gcHandle);

        try
        {
            EdoDuelOptionsNative nativeOptions = new()
            {
                Flags = (ulong)options.Flags,
                Team1 = options.Team1,
                Team2 = options.Team2,
                CardReader = &OnCardReader,
                Payload1 = payload,
                ScriptReader = &OnScriptReader,
                Payload2 = payload,
                LogHandler = &OnLogHandler,
                Payload3 = payload,
                CardReaderDone = &OnCardReaderDone,
                Payload4 = payload,
                EnableUnsafeLibraries = options.EnableUnsafeLibraries ? (byte)1 : (byte)0
            };

            for (int i = 0; i < 4; i++)
                nativeOptions.Seed[i] = options.Seed[i];

            nint rawDuel = 0;
            EdoDuelCreationStatus status = (EdoDuelCreationStatus)EdoOcgImports.CreateDuel(&rawDuel, &nativeOptions);
            if (status != EdoDuelCreationStatus.Success || rawDuel == 0)
            {
                gcHandle.Free();
                throw new EdoDuelCreationException(status);
            }

            if (options.EnableLuaHardening && !options.EnableUnsafeLibraries)
            {
                _ = LoadScriptCore(
                    rawDuel,
                    OcgScriptSecurity.InternalEdoHardeningScriptName,
                    OcgScriptSecurity.EdoHardeningBootstrapLuaUtf8.Span,
                    allowUnsafe: false,
                    skipNameCheck: true);
            }

            return new EdoDuelSession(new EdoDuelHandle(rawDuel), gcHandle, options.EnableUnsafeLibraries);
        }
        catch
        {
            if (gcHandle.IsAllocated)
                gcHandle.Free();
            throw;
        }
    }

    public void AddCard(in EdoNewCardInfo info)
    {
        ThrowIfDisposed();
        EdoNewCardInfo copy = info;
        EdoOcgImports.DuelNewCard(_handle, &copy);
    }

    public void AddCard(
        uint code,
        byte team,
        byte controller,
        EdoLocation location,
        uint sequence = 0,
        EdoPosition position = EdoPosition.FacedownDefense,
        byte duelist = 0)
    {
        EdoNewCardInfo info = new()
        {
            Team = team,
            Duelist = duelist,
            Code = code,
            Controller = controller,
            Location = location,
            Sequence = sequence,
            Position = position
        };
        AddCard(in info);
    }

    public void Start()
    {
        ThrowIfDisposed();
        EdoOcgImports.StartDuel(_handle);
    }

    public EdoDuelStatus Process()
    {
        ThrowIfDisposed();
        return (EdoDuelStatus)EdoOcgImports.DuelProcess(_handle);
    }

    public byte[] GetMessageBytes()
    {
        ThrowIfDisposed();
        uint length = 0;
        byte* ptr = EdoOcgImports.DuelGetMessage(_handle, &length);
        return CopyNativeBuffer(ptr, length);
    }

    public IReadOnlyList<EdoMessageFrame> GetMessageFrames()
    {
        byte[] bytes = GetMessageBytes();
        return EdoMessageFrame.ParseFrames(bytes);
    }

    public void SetResponse(ReadOnlySpan<byte> response)
    {
        ThrowIfDisposed();
        if (response.IsEmpty)
        {
            EdoOcgImports.DuelSetResponse(_handle, null, 0);
            return;
        }

        fixed (byte* ptr = response)
            EdoOcgImports.DuelSetResponse(_handle, ptr, (uint)response.Length);
    }

    public void SetResponseInt32(int value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
        SetResponse(buffer);
    }

    public bool LoadScript(string scriptName, ReadOnlySpan<byte> scriptBytes)
    {
        ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(scriptName);
        if (scriptBytes.IsEmpty)
            return false;

        bool addedRef = false;
        try
        {
            _handle.DangerousAddRef(ref addedRef);
            return LoadScriptCore(_handle.DangerousGetHandle(), scriptName, scriptBytes, allowUnsafe: _allowUnsafeLibraries, skipNameCheck: false);
        }
        finally
        {
            if (addedRef)
                _handle.DangerousRelease();
        }
    }

    public bool LoadScript(string scriptName, string luaSource)
    {
        ArgumentNullException.ThrowIfNull(luaSource);
        return LoadScript(scriptName, Encoding.UTF8.GetBytes(luaSource));
    }

    public uint QueryCount(byte team, EdoLocation location)
    {
        ThrowIfDisposed();
        return EdoOcgImports.DuelQueryCount(_handle, team, (uint)location);
    }

    public byte[] QueryCard(in EdoQueryInfo info)
    {
        ThrowIfDisposed();
        EdoQueryInfo copy = info;
        uint length = 0;
        byte* ptr = EdoOcgImports.DuelQuery(_handle, &length, &copy);
        if (length != 0 || info.Location != (EdoLocation.MZone | EdoLocation.Overlay)
            && info.Location != (EdoLocation.SZone | EdoLocation.Overlay))
            return CopyNativeBuffer(ptr, length);

        // 兼容旧版素材查询。新库支持时始终优先使用原生结果。
        copy.Location &= ~EdoLocation.Overlay;
        copy.Flags = EdoQueryFlags.OverlayCard;
        copy.OverlaySequence = 0;
        return OverlayQuery.FromHost(QueryCard(copy), info.OverlaySequence, (uint)info.Flags);
    }

    public byte[] QueryLocation(in EdoQueryInfo info)
    {
        ThrowIfDisposed();
        EdoQueryInfo copy = info;
        uint length = 0;
        byte* ptr = EdoOcgImports.DuelQueryLocation(_handle, &length, &copy);
        return CopyNativeBuffer(ptr, length);
    }

    public byte[] QueryField()
    {
        ThrowIfDisposed();
        uint length = 0;
        byte* ptr = EdoOcgImports.DuelQueryField(_handle, &length);
        return CopyNativeBuffer(ptr, length);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        // 必须先销毁 native duel，再释放 GCHandle，防止析构期间回调访问已释放上下文
        _handle.Dispose();
        if (_callbackHandle.IsAllocated)
            _callbackHandle.Free();
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private static byte[] CopyNativeBuffer(byte* ptr, uint length)
    {
        if (ptr == null || length == 0)
            return [];

        byte[] result = new byte[length];
        new ReadOnlySpan<byte>(ptr, (int)length).CopyTo(result);
        return result;
    }

    private static bool LoadScriptCore(
        nint rawDuel,
        string scriptName,
        ReadOnlySpan<byte> scriptBytes,
        bool allowUnsafe = false,
        bool skipNameCheck = false)
    {
        if (scriptBytes.IsEmpty)
            return false;

        if (!skipNameCheck && !OcgScriptSecurity.IsSafeLuaScriptName(scriptName, requireLuaExtension: false))
            return false;

        // 强制在托管层拦截 Lua 二进制字节码（0x1B）与内嵌 NUL，补齐 EDOPro 原生 luaL_loadbuffer 默认 mode="bt" 的缺口
        if (!allowUnsafe && !OcgScriptSecurity.IsSafeLuaScriptPayload(scriptBytes, out _))
            return false;

        int nameByteCount = Encoding.UTF8.GetByteCount(scriptName);
        if (nameByteCount < 256)
        {
            Span<byte> stackName = stackalloc byte[nameByteCount + 1];
            Encoding.UTF8.GetBytes(scriptName, stackName);
            stackName[nameByteCount] = 0;

            fixed (byte* namePtr = stackName)
            fixed (byte* bufPtr = scriptBytes)
            {
                return EdoOcgImports.LoadScript(rawDuel, bufPtr, (uint)scriptBytes.Length, namePtr) != 0;
            }
        }

        byte[] nameBytes = new byte[nameByteCount + 1];
        Encoding.UTF8.GetBytes(scriptName, nameBytes);

        fixed (byte* namePtr = nameBytes)
        fixed (byte* bufPtr = scriptBytes)
        {
            return EdoOcgImports.LoadScript(rawDuel, bufPtr, (uint)scriptBytes.Length, namePtr) != 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnCardReader(nint payload, uint code, EdoCardDataNative* data)
    {
        if (data == null)
            return;

        *data = default;
        if (payload == 0)
            return;

        try
        {
            if (GCHandle.FromIntPtr(payload).Target is not CallbackContext ctx)
                return;

            EdoCardData? card = ctx.CardReader(code);
            if (card is null)
                return;

            data->Code = card.Code;
            data->Alias = card.Alias;
            data->Type = (uint)card.Type;
            data->Level = card.Level;
            data->Attribute = (uint)card.Attribute;
            data->Race = (ulong)card.Race;
            data->Attack = card.Attack;
            data->Defense = card.Defense;
            data->LScale = card.LScale;
            data->RScale = card.RScale;
            data->LinkMarker = card.LinkMarker;

            if (card.SetCodes is { Length: > 0 } setCodes)
            {
                int count = 0;
                for (int i = 0; i < setCodes.Length; i++)
                {
                    if (setCodes[i] != 0)
                        count++;
                }

                if (count > 0)
                {
                    ushort* nativeSetCodes = (ushort*)NativeMemory.Alloc((nuint)(count + 1), sizeof(ushort));
                    int idx = 0;
                    for (int i = 0; i < setCodes.Length; i++)
                    {
                        if (setCodes[i] != 0)
                            nativeSetCodes[idx++] = setCodes[i];
                    }
                    nativeSetCodes[idx] = 0;
                    data->SetCodes = nativeSetCodes;
                }
            }
        }
        catch
        {
            if (data->SetCodes != null)
            {
                NativeMemory.Free(data->SetCodes);
                data->SetCodes = null;
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnCardReaderDone(nint payload, EdoCardDataNative* data)
    {
        if (data == null || data->SetCodes == null)
            return;

        NativeMemory.Free(data->SetCodes);
        data->SetCodes = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnScriptReader(nint payload, nint rawDuel, byte* namePtr)
    {
        if (payload == 0 || rawDuel == 0 || namePtr == null)
            return 0;

        try
        {
            if (GCHandle.FromIntPtr(payload).Target is not CallbackContext ctx)
                return 0;

            string? scriptName = Marshal.PtrToStringUTF8((nint)namePtr);
            if (!OcgScriptSecurity.IsSafeLuaScriptName(scriptName, requireLuaExtension: true))
                return 0;

            byte[]? bytes = ctx.ScriptReader(scriptName!);
            if (bytes is null || bytes.Length == 0)
                return 0;

            return LoadScriptCore(rawDuel, scriptName!, bytes, allowUnsafe: ctx.AllowUnsafeLibraries, skipNameCheck: true) ? 1 : 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnLogHandler(nint payload, byte* strPtr, int logType)
    {
        if (payload == 0)
            return;

        try
        {
            if (GCHandle.FromIntPtr(payload).Target is not CallbackContext ctx || ctx.LogHandler is null)
                return;

            string message = strPtr != null ? Marshal.PtrToStringUTF8((nint)strPtr) ?? string.Empty : string.Empty;
            ctx.LogHandler(message, (EdoLogType)logType);
        }
        catch
        {
            // 严禁让托管异常跨越 unmanaged C ABI 边界
        }
    }

    private sealed class CallbackContext(
        Func<uint, EdoCardData?> cardReader,
        Func<string, byte[]?> scriptReader,
        Action<string, EdoLogType>? logHandler,
        bool allowUnsafeLibraries)
    {
        public Func<uint, EdoCardData?> CardReader { get; } = cardReader;
        public Func<string, byte[]?> ScriptReader { get; } = scriptReader;
        public Action<string, EdoLogType>? LogHandler { get; } = logHandler;
        public bool AllowUnsafeLibraries { get; } = allowUnsafeLibraries;
    }
}
