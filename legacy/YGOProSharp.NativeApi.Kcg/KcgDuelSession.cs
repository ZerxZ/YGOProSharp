using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using YGOProSharp.Abstractions.Ocg;

namespace YGOProSharp.NativeApi.Kcg;

public sealed class KcgDuelCreationException : InvalidOperationException
{
    public KcgDuelCreationStatus Status { get; }

    public KcgDuelCreationException(KcgDuelCreationStatus status)
        : base($"Failed to create KCG OCGCore duel: {status} ({(int)status}).")
    {
        Status = status;
    }
}

/// <summary>
/// 单局 KCG OCGCore（knight00/ocgcore-KCG）托管会话。
/// 每局拥有独立回调上下文、原生 <c>cards_data</c>（<c>payload5</c>）与 SafeHandle 生命周期，
/// 支持多线程并发创建多局且与 <c>ocgcore</c> / <c>ocgcore_edo</c> 同进程共存。
/// </summary>
public sealed unsafe class KcgDuelSession : IDisposable
{
    private readonly KcgDuelHandle _handle;
    private readonly bool _allowUnsafeLibraries;
    private GCHandle _callbackHandle;
    private bool _disposed;

    private KcgDuelSession(KcgDuelHandle handle, GCHandle callbackHandle, bool allowUnsafeLibraries)
    {
        _handle = handle;
        _callbackHandle = callbackHandle;
        _allowUnsafeLibraries = allowUnsafeLibraries;
    }

    /// <summary>
    /// 查询原生 <c>ocgcore_kcg</c> 主/次版本号。
    /// </summary>
    public static (int Major, int Minor) GetVersion()
    {
        int major = 0;
        int minor = 0;
        KcgOcgImports.GetVersion(&major, &minor);
        return (major, minor);
    }

    /// <summary>
    /// 创建并初始化一个新的 KCG 对局实例。
    /// </summary>
    public static KcgDuelSession Create(KcgDuelOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.CardReader);
        ArgumentNullException.ThrowIfNull(options.ScriptReader);

        if (options.Seed is null || options.Seed.Length != 4)
            throw new ArgumentException("KCG Xoshiro256 seed must contain exactly 4 uint64 values.", nameof(options));

        if (options.Seed[0] == 0 && options.Seed[1] == 0 && options.Seed[2] == 0 && options.Seed[3] == 0)
            throw new ArgumentException("KCG Xoshiro256 seed cannot be all zeros.", nameof(options));

        CallbackContext context = new(options.CardReader, options.ScriptReader, options.LogHandler, options.EnableUnsafeLibraries);
        GCHandle gcHandle = GCHandle.Alloc(context);
        nint payload = GCHandle.ToIntPtr(gcHandle);
        nint cardsDataPtr = 0;

        try
        {
            cardsDataPtr = KcgOcgImports.KcgCreateCardsData();
            if (cardsDataPtr == 0)
                throw new KcgDuelCreationException(KcgDuelCreationStatus.NotCreated);

            if (options.RandomCardPool is { Count: > 0 } pool)
            {
                foreach (KcgCardData? card in pool)
                {
                    if (card is null)
                        continue;

                    ushort[] setCodes = card.SetCodes ?? [];
                    if (setCodes.Length == 0)
                    {
                        KcgOcgImports.KcgCardsDataAddCard(
                            cardsDataPtr,
                            card.Code,
                            (uint)card.Type,
                            (uint)card.Attribute,
                            card.Ot,
                            null,
                            0,
                            (ulong)card.Race);
                    }
                    else
                    {
                        fixed (ushort* scPtr = setCodes)
                        {
                            KcgOcgImports.KcgCardsDataAddCard(
                                cardsDataPtr,
                                card.Code,
                                (uint)card.Type,
                                (uint)card.Attribute,
                                card.Ot,
                                scPtr,
                                (uint)setCodes.Length,
                                (ulong)card.Race);
                        }
                    }
                }
            }

            KcgDuelOptionsNative nativeOptions = new()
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
                Payload5 = cardsDataPtr,
                EnableUnsafeLibraries = options.EnableUnsafeLibraries ? (byte)1 : (byte)0
            };

            for (int i = 0; i < 4; i++)
                nativeOptions.Seed[i] = options.Seed[i];

            nint rawDuel = 0;
            KcgDuelCreationStatus status = (KcgDuelCreationStatus)KcgOcgImports.CreateDuel(&rawDuel, &nativeOptions);
            if (status != KcgDuelCreationStatus.Success || rawDuel == 0)
            {
                KcgOcgImports.KcgDestroyCardsData(cardsDataPtr);
                cardsDataPtr = 0;
                gcHandle.Free();
                throw new KcgDuelCreationException(status);
            }

            KcgDuelHandle safeHandle = new(rawDuel, cardsDataPtr);
            cardsDataPtr = 0; // 所有权已移交 SafeHandle

            if (options.EnableLuaHardening && !options.EnableUnsafeLibraries)
            {
                _ = LoadScriptCore(
                    rawDuel,
                    OcgScriptSecurity.InternalEdoHardeningScriptName,
                    OcgScriptSecurity.EdoHardeningBootstrapLuaUtf8.Span,
                    allowUnsafe: false,
                    skipNameCheck: true);
            }

            return new KcgDuelSession(safeHandle, gcHandle, options.EnableUnsafeLibraries);
        }
        catch
        {
            if (cardsDataPtr != 0)
                KcgOcgImports.KcgDestroyCardsData(cardsDataPtr);
            if (gcHandle.IsAllocated)
                gcHandle.Free();
            throw;
        }
    }

    public void AddCard(in KcgNewCardInfo info)
    {
        ThrowIfDisposed();
        KcgNewCardInfo copy = info;
        KcgOcgImports.DuelNewCard(_handle, &copy);
    }

    public void AddCard(
        uint code,
        byte team,
        byte controller,
        KcgLocation location,
        uint sequence = 0,
        KcgPosition position = KcgPosition.FacedownDefense,
        byte duelist = 0)
    {
        KcgNewCardInfo info = new()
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
        KcgOcgImports.StartDuel(_handle);
    }

    public KcgDuelStatus Process()
    {
        ThrowIfDisposed();
        return (KcgDuelStatus)KcgOcgImports.DuelProcess(_handle);
    }

    public byte[] GetMessageBytes()
    {
        ThrowIfDisposed();
        uint length = 0;
        byte* ptr = KcgOcgImports.DuelGetMessage(_handle, &length);
        return CopyNativeBuffer(ptr, length);
    }

    public IReadOnlyList<KcgMessageFrame> GetMessageFrames()
    {
        byte[] bytes = GetMessageBytes();
        return KcgMessageFrame.ParseFrames(bytes);
    }

    public void SetResponse(ReadOnlySpan<byte> response)
    {
        ThrowIfDisposed();
        if (response.IsEmpty)
        {
            KcgOcgImports.DuelSetResponse(_handle, null, 0);
            return;
        }

        fixed (byte* ptr = response)
            KcgOcgImports.DuelSetResponse(_handle, ptr, (uint)response.Length);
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

    public uint QueryCount(byte team, KcgLocation location)
    {
        ThrowIfDisposed();
        return KcgOcgImports.DuelQueryCount(_handle, team, (uint)location);
    }

    public byte[] QueryCard(in KcgQueryInfo info)
    {
        ThrowIfDisposed();
        KcgQueryInfo copy = info;
        uint length = 0;
        byte* ptr = KcgOcgImports.DuelQuery(_handle, &length, &copy);
        if (length != 0 || info.Location != (KcgLocation.MZone | KcgLocation.Overlay)
            && info.Location != (KcgLocation.SZone | KcgLocation.Overlay))
            return CopyNativeBuffer(ptr, length);

        // 兼容旧版素材查询。新库支持时始终优先使用原生结果。
        copy.Location &= ~KcgLocation.Overlay;
        copy.Flags = KcgQueryFlags.OverlayCard;
        copy.OverlaySequence = 0;
        return OverlayQuery.FromHost(QueryCard(copy), info.OverlaySequence, (uint)info.Flags);
    }

    public byte[] QueryLocation(in KcgQueryInfo info)
    {
        ThrowIfDisposed();
        KcgQueryInfo copy = info;
        uint length = 0;
        byte* ptr = KcgOcgImports.DuelQueryLocation(_handle, &length, &copy);
        return CopyNativeBuffer(ptr, length);
    }

    public byte[] QueryField()
    {
        ThrowIfDisposed();
        uint length = 0;
        byte* ptr = KcgOcgImports.DuelQueryField(_handle, &length);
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

        // 强制在托管层拦截 Lua 二进制字节码（0x1B）与内嵌 NUL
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
                return KcgOcgImports.LoadScript(rawDuel, bufPtr, (uint)scriptBytes.Length, namePtr) != 0;
            }
        }

        byte[] nameBytes = new byte[nameByteCount + 1];
        Encoding.UTF8.GetBytes(scriptName, nameBytes);

        fixed (byte* namePtr = nameBytes)
        fixed (byte* bufPtr = scriptBytes)
        {
            return KcgOcgImports.LoadScript(rawDuel, bufPtr, (uint)scriptBytes.Length, namePtr) != 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnCardReader(nint payload, uint code, KcgCardDataNative* data)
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

            KcgCardData? card = ctx.CardReader(code);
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
            data->Ot = card.Ot;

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
    private static void OnCardReaderDone(nint payload, KcgCardDataNative* data)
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
            ctx.LogHandler(message, (KcgLogType)logType);
        }
        catch
        {
            // 严禁让托管异常跨越 unmanaged C ABI 边界
        }
    }

    private sealed class CallbackContext(
        Func<uint, KcgCardData?> cardReader,
        Func<string, byte[]?> scriptReader,
        Action<string, KcgLogType>? logHandler,
        bool allowUnsafeLibraries)
    {
        public Func<uint, KcgCardData?> CardReader { get; } = cardReader;
        public Func<string, byte[]?> ScriptReader { get; } = scriptReader;
        public Action<string, KcgLogType>? LogHandler { get; } = logHandler;
        public bool AllowUnsafeLibraries { get; } = allowUnsafeLibraries;
    }
}
