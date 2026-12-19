using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Logging;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Contracts.Logging;
using YGOProSharp.Engines.Native.Interop;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Engines.Native.Modern;

public sealed class EdoNativeDuelEngineFactory : IDuelEngineFactory
{
    public DuelCoreKind CoreKind => DuelCoreKind.Edo;
    public bool IsAvailable => NativeDuelEngineCatalog.TryResolveLibraryPath(DuelCoreKind.Edo) is not null;

    public IDuelEngine Create(DuelEngineOptions options, IDuelCardProvider cards, IDuelScriptProvider scripts) =>
        EdoNativeDuelEngine.Create(options, cards, scripts);
}

/// <summary>
/// EDOPro（ocgcore_edo）原生内核会话。每局拥有独立回调载荷与 SafeHandle 生命周期，支持无全局锁多线程并发。
/// </summary>
public sealed unsafe class EdoNativeDuelEngine : IDuelEngine
{
    internal const ulong MasterRule5ModernFlags = 0x2E800UL; // PZone | EmZone | FsxMmZone | TrapMonstersNotUseZone | TriggerOnlyInLocation
    internal const ulong ModernRelayTagFlag = 0x80UL;        // DUEL_RELAY / Tag rotation

    internal static ulong ResolveModernDuelFlags(DuelEngineOptions options)
    {
        ulong flags = options.DuelFlags != 0
            ? options.DuelFlags
            : (options.MasterRule >= 5 ? MasterRule5ModernFlags : 0UL);
        return flags;
    }
    private const int StatusEnd = 0;
    private const int StatusAwaiting = 1;

    private static readonly ILogger Logger = AppLog.CreateLogger<EdoNativeDuelEngine>();

    private readonly EdoDuelHandle _handle;
    private readonly DuelEngineOptions _options;
    private GCHandle _callbackHandle;
    private bool _disposed;

    private EdoNativeDuelEngine(EdoDuelHandle handle, GCHandle callbackHandle, DuelEngineOptions options)
    {
        _handle = handle;
        _callbackHandle = callbackHandle;
        _options = options;
    }

    public DuelCoreKind CoreKind => DuelCoreKind.Edo;
    public DuelWireFormat WireFormat => DuelWireFormat.ModernTlv;

    public static (int Major, int Minor) GetNativeVersion()
    {
        int major = 0;
        int minor = 0;
        EdoOcgImports.GetVersion(&major, &minor);
        return (major, minor);
    }

    public static EdoNativeDuelEngine Create(
        DuelEngineOptions options,
        IDuelCardProvider cards,
        IDuelScriptProvider scripts)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(cards);
        ArgumentNullException.ThrowIfNull(scripts);

        Xoshiro256Seed seed = NormalizeNonZeroSeed(options.Seed);
        var ctx = new CallbackContext(cards, scripts);
        GCHandle gcHandle = GCHandle.Alloc(ctx);
        nint payload = GCHandle.ToIntPtr(gcHandle);

        try
        {
            var nativeOpts = new EdoDuelOptionsNative
            {
                Flags = ResolveModernDuelFlags(options),
                Team1 = new ModernPlayerOptions
                {
                    StartingLp = (uint)Math.Max(0, options.StartLpTeamA),
                    StartingDrawCount = (uint)Math.Max(0, options.StartHand),
                    DrawCountPerTurn = (uint)Math.Max(0, options.DrawCount),
                },
                Team2 = new ModernPlayerOptions
                {
                    StartingLp = (uint)Math.Max(0, options.StartLpTeamB),
                    StartingDrawCount = (uint)Math.Max(0, options.StartHand),
                    DrawCountPerTurn = (uint)Math.Max(0, options.DrawCount),
                },
                CardReader = &OnCardReader,
                Payload1 = payload,
                ScriptReader = &OnScriptReader,
                Payload2 = payload,
                LogHandler = &OnLogHandler,
                Payload3 = payload,
                CardReaderDone = &OnCardReaderDone,
                Payload4 = payload,
                EnableUnsafeLibraries = 0,
            };

            nativeOpts.Seed[0] = seed.S0;
            nativeOpts.Seed[1] = seed.S1;
            nativeOpts.Seed[2] = seed.S2;
            nativeOpts.Seed[3] = seed.S3;

            nint rawDuel = 0;
            int status = EdoOcgImports.CreateDuel(&rawDuel, &nativeOpts);
            if (status != 0 || rawDuel == 0)
            {
                gcHandle.Free();
                throw new InvalidOperationException($"Failed to create EDO native duel (status={status}).");
            }

            PreloadCoreScripts(rawDuel, scripts, LoadVerifiedScript);
            _ = LoadVerifiedScript(
                rawDuel,
                LuaBytecodeGuard.InternalHardeningScriptName,
                LuaBytecodeGuard.ModernHardeningBootstrapUtf8.Span,
                skipNameValidation: true);

            return new EdoNativeDuelEngine(new EdoDuelHandle(rawDuel), gcHandle, options);
        }
        catch
        {
            if (gcHandle.IsAllocated)
            {
                gcHandle.Free();
            }

            throw;
        }
    }

    public void AddCard(uint code, byte owner, byte player, byte location, byte sequence, byte position)
    {
        ThrowIfDisposed();
        int maxSeats = _options.IsTagDuel ? 4 : 2;
        if (owner >= maxSeats)
        {
            throw new ArgumentOutOfRangeException(nameof(owner), $"Seat owner {owner} exceeds mode limit ({maxSeats}).");
        }

        if (!_options.IsTagDuel && player >= 2)
        {
            throw new ArgumentOutOfRangeException(nameof(player), $"Controller side {player} must be 0 or 1.");
        }

        byte team = _options.IsTagDuel ? (byte)(owner < 2 ? 0 : 1) : owner;
        byte duelist = _options.IsTagDuel ? (byte)(owner is 1 or 2 ? 1 : 0) : (byte)0;
        byte controller = _options.IsTagDuel ? (player < 2 ? player : team) : player;
        var info = new ModernNewCardInfo
        {
            Team = team,
            Duelist = duelist,
            Code = code,
            Controller = controller,
            Location = location,
            Sequence = sequence,
            Position = position,
        };
        EdoOcgImports.DuelNewCard(_handle, &info);
    }

    public void StartDuel()
    {
        ThrowIfDisposed();
        EdoOcgImports.StartDuel(_handle);
    }

    public DuelStepResult Process()
    {
        ThrowIfDisposed();
        int status = EdoOcgImports.DuelProcess(_handle);
        uint length = 0;
        byte* ptr = EdoOcgImports.DuelGetMessage(_handle, &length);
        byte[] raw = ptr != null && length > 0 ? new ReadOnlySpan<byte>(ptr, (int)length).ToArray() : [];

        if (status == StatusEnd)
        {
            return new DuelStepResult(DuelStepStatus.Completed, raw);
        }

        if (status == StatusAwaiting)
        {
            IReadOnlyList<DecodedDuelMessage> frames = ModernTlvFrameReader.ParseAll(raw);
            for (int i = frames.Count - 1; i >= 0; i--)
            {
                if (DuelMessageClassifier.IsPlayerPrompt(frames[i].Id))
                {
                    ReadOnlySpan<byte> body = frames[i].Body.Span;
                    int? waiting = body.IsEmpty ? null : body[0];
                    return new DuelStepResult(DuelStepStatus.AwaitingPrompt, raw, waiting, (byte)frames[i].Id);
                }
            }

            return new DuelStepResult(DuelStepStatus.AwaitingPrompt, raw);
        }

        return new DuelStepResult(DuelStepStatus.Continuing, raw);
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
        {
            EdoOcgImports.DuelSetResponse(_handle, ptr, (uint)response.Length);
        }
    }

    public ReadOnlyMemory<byte> QueryField()
    {
        ThrowIfDisposed();
        uint len = 0;
        byte* ptr = EdoOcgImports.DuelQueryField(_handle, &len);
        return ptr != null && len > 0 ? new ReadOnlySpan<byte>(ptr, (int)len).ToArray() : ReadOnlyMemory<byte>.Empty;
    }

    public ReadOnlyMemory<byte> QueryCard(byte player, byte location, byte sequence, uint queryFlags)
    {
        ThrowIfDisposed();
        var info = new ModernQueryInfo { Flags = queryFlags, Controller = player, Location = location, Sequence = sequence };
        uint len = 0;
        byte* ptr = EdoOcgImports.DuelQuery(_handle, &len, &info);
        return ptr != null && len > 0 ? new ReadOnlySpan<byte>(ptr, (int)len).ToArray() : ReadOnlyMemory<byte>.Empty;
    }

    public ReadOnlyMemory<byte> QueryFieldLocation(byte player, byte location, uint queryFlags)
    {
        ThrowIfDisposed();
        var info = new ModernQueryInfo { Flags = queryFlags, Controller = player, Location = location };
        uint len = 0;
        byte* ptr = EdoOcgImports.DuelQueryLocation(_handle, &len, &info);
        return ptr != null && len > 0 ? new ReadOnlySpan<byte>(ptr, (int)len).ToArray() : ReadOnlyMemory<byte>.Empty;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _handle.Dispose();
        if (_callbackHandle.IsAllocated)
        {
            _callbackHandle.Free();
        }
    }

    internal delegate bool ScriptLoaderFunc(nint rawDuel, string scriptName, ReadOnlySpan<byte> scriptBytes, bool skipNameValidation);

    internal static void PreloadCoreScripts(nint rawDuel, IDuelScriptProvider scripts, ScriptLoaderFunc loader)
    {
        foreach (string coreFile in new[] { "constant.lua", "utility.lua", "procedure.lua" })
        {
            ReadOnlyMemory<byte>? bytes = scripts.TryGetScript(coreFile);
            if (bytes is { IsEmpty: false } mem)
            {
                _ = loader(rawDuel, coreFile, mem.Span, skipNameValidation: false);
            }
        }
    }

    internal static Xoshiro256Seed NormalizeNonZeroSeed(Xoshiro256Seed seed) =>
        seed.S0 == 0 && seed.S1 == 0 && seed.S2 == 0 && seed.S3 == 0
            ? Xoshiro256Seed.FromSingleSeed(1UL)
            : seed;

    private static bool LoadVerifiedScript(nint rawDuel, string scriptName, ReadOnlySpan<byte> scriptBytes, bool skipNameValidation)
    {
        if (!skipNameValidation && !LuaBytecodeGuard.IsSafeScriptName(scriptName))
        {
            return false;
        }

        if (!LuaBytecodeGuard.IsSafeScriptPayload(scriptBytes))
        {
            return false;
        }

        int utf8Len = Encoding.UTF8.GetByteCount(scriptName);
        byte[] nameBytes = new byte[utf8Len + 1];
        Encoding.UTF8.GetBytes(scriptName, nameBytes);

        fixed (byte* namePtr = nameBytes)
        fixed (byte* scriptPtr = scriptBytes)
        {
            return EdoOcgImports.LoadScript(rawDuel, scriptPtr, (uint)scriptBytes.Length, namePtr) != 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnCardReader(nint payload, uint code, EdoCardDataNative* data)
    {
        if (data == null)
        {
            return;
        }

        *data = default;
        if (payload == 0 || GCHandle.FromIntPtr(payload).Target is not CallbackContext ctx)
        {
            return;
        }

        CardDefinition? card = ctx.Cards.TryGetCard(code);
        if (card is null)
        {
            return;
        }

        data->Code = card.Code;
        data->Alias = card.Alias;
        data->Type = card.Type;
        data->Level = card.Level > 0 ? (uint)card.Level : 0u;
        data->Attribute = card.Attribute;
        data->Race = card.Race;
        data->Attack = card.Attack;
        data->Defense = card.Defense;
        data->LScale = card.LeftScale;
        data->RScale = card.RightScale;
        data->LinkMarker = card.LinkMarker;
        data->SetCodes = AllocateNullTerminatedSetCodes(card.SetCodes);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnCardReaderDone(nint payload, EdoCardDataNative* data)
    {
        if (data != null && data->SetCodes != null)
        {
            NativeMemory.Free(data->SetCodes);
            data->SetCodes = null;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnScriptReader(nint payload, nint rawDuel, byte* namePtr)
    {
        if (payload == 0 || rawDuel == 0 || namePtr == null)
        {
            return 0;
        }

        try
        {
            if (GCHandle.FromIntPtr(payload).Target is not CallbackContext ctx)
            {
                return 0;
            }

            string? name = Marshal.PtrToStringUTF8((nint)namePtr);
            if (!LuaBytecodeGuard.IsSafeScriptName(name, requireLuaExtension: true))
            {
                return 0;
            }

            ReadOnlyMemory<byte>? script = ctx.Scripts.TryGetScript(name!);
            return script is { IsEmpty: false } mem && LoadVerifiedScript(rawDuel, name!, mem.Span, skipNameValidation: true) ? 1 : 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnLogHandler(nint payload, byte* strPtr, int logType)
    {
        try
        {
            string msg = strPtr != null ? Marshal.PtrToStringUTF8((nint)strPtr) ?? string.Empty : string.Empty;
            Logger.LogWarning("EDO ocgcore diagnostic ({LogType}): {Message}", logType, msg);
        }
        catch
        {
        }
    }

    internal static ushort* AllocateNullTerminatedSetCodes(IReadOnlyList<ushort> setCodes)
    {
        int count = 0;
        for (int i = 0; i < setCodes.Count; i++)
        {
            if (setCodes[i] != 0)
            {
                count++;
            }
        }

        if (count == 0)
        {
            return null;
        }

        ushort* ptr = (ushort*)NativeMemory.Alloc((nuint)(count + 1), sizeof(ushort));
        int idx = 0;
        for (int i = 0; i < setCodes.Count; i++)
        {
            if (setCodes[i] != 0)
            {
                ptr[idx++] = setCodes[i];
            }
        }

        ptr[idx] = 0;
        return ptr;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private sealed record CallbackContext(IDuelCardProvider Cards, IDuelScriptProvider Scripts);
}
