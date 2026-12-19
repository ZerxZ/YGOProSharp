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

public sealed class KcgNativeDuelEngineFactory : IDuelEngineFactory
{
    public DuelCoreKind CoreKind => DuelCoreKind.Kcg;
    public bool IsAvailable => NativeDuelEngineCatalog.TryResolveLibraryPath(DuelCoreKind.Kcg) is not null;

    public IDuelEngine Create(DuelEngineOptions options, IDuelCardProvider cards, IDuelScriptProvider scripts) =>
        KcgNativeDuelEngine.Create(options, cards, scripts);
}

/// <summary>
/// KCG（knight00/ocgcore-KCG）原生内核会话。
/// 完整支持有符号负数 Level、uint32 Ot 以及同 CRT C++ payload5 (cards_data) 零泄漏生命周期桥接。
/// </summary>
public sealed unsafe class KcgNativeDuelEngine : IDuelEngine
{
    private const int StatusEnd = 0;
    private const int StatusAwaiting = 1;

    private static readonly ILogger Logger = AppLog.CreateLogger<KcgNativeDuelEngine>();

    private readonly KcgDuelHandle _handle;
    private readonly DuelEngineOptions _options;
    private GCHandle _callbackHandle;
    private bool _disposed;

    private KcgNativeDuelEngine(KcgDuelHandle handle, GCHandle callbackHandle, DuelEngineOptions options)
    {
        _handle = handle;
        _callbackHandle = callbackHandle;
        _options = options;
    }

    public DuelCoreKind CoreKind => DuelCoreKind.Kcg;
    public DuelWireFormat WireFormat => DuelWireFormat.ModernTlv;

    public static (int Major, int Minor) GetNativeVersion()
    {
        int major = 0;
        int minor = 0;
        KcgOcgImports.GetVersion(&major, &minor);
        return (major, minor);
    }

    public static KcgNativeDuelEngine Create(
        DuelEngineOptions options,
        IDuelCardProvider cards,
        IDuelScriptProvider scripts)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(cards);
        ArgumentNullException.ThrowIfNull(scripts);

        Xoshiro256Seed seed = EdoNativeDuelEngine.NormalizeNonZeroSeed(options.Seed);
        var ctx = new CallbackContext(cards, scripts);
        GCHandle gcHandle = GCHandle.Alloc(ctx);
        nint payload = GCHandle.ToIntPtr(gcHandle);
        nint cardsDataPtr = 0;

        try
        {
            cardsDataPtr = KcgOcgImports.KcgCreateCardsData();
            if (cardsDataPtr == 0)
            {
                throw new InvalidOperationException("Failed to allocate KCG native cards_data (payload5) map.");
            }

            PopulateKcgCardsPool(cardsDataPtr, cards);

            var nativeOpts = new KcgDuelOptionsNative
            {
                Flags = EdoNativeDuelEngine.ResolveModernDuelFlags(options),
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
                Payload5 = cardsDataPtr,
                EnableUnsafeLibraries = 0,
            };

            nativeOpts.Seed[0] = seed.S0;
            nativeOpts.Seed[1] = seed.S1;
            nativeOpts.Seed[2] = seed.S2;
            nativeOpts.Seed[3] = seed.S3;

            nint rawDuel = 0;
            int status = KcgOcgImports.CreateDuel(&rawDuel, &nativeOpts);
            if (status != 0 || rawDuel == 0)
            {
                KcgOcgImports.KcgDestroyCardsData(cardsDataPtr);
                cardsDataPtr = 0;
                gcHandle.Free();
                throw new InvalidOperationException($"Failed to create KCG native duel (status={status}).");
            }

            var safeHandle = new KcgDuelHandle(rawDuel, cardsDataPtr);
            cardsDataPtr = 0;

            EdoNativeDuelEngine.PreloadCoreScripts(rawDuel, scripts, LoadVerifiedScript);
            _ = LoadVerifiedScript(
                rawDuel,
                LuaBytecodeGuard.InternalHardeningScriptName,
                LuaBytecodeGuard.ModernHardeningBootstrapUtf8.Span,
                skipNameValidation: true);

            return new KcgNativeDuelEngine(safeHandle, gcHandle, options);
        }
        catch
        {
            if (cardsDataPtr != 0)
            {
                KcgOcgImports.KcgDestroyCardsData(cardsDataPtr);
            }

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
        KcgOcgImports.DuelNewCard(_handle, &info);
    }

    public void StartDuel()
    {
        ThrowIfDisposed();
        KcgOcgImports.StartDuel(_handle);
    }

    public DuelStepResult Process()
    {
        ThrowIfDisposed();
        int status = KcgOcgImports.DuelProcess(_handle);
        uint length = 0;
        byte* ptr = KcgOcgImports.DuelGetMessage(_handle, &length);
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
            KcgOcgImports.DuelSetResponse(_handle, null, 0);
            return;
        }

        fixed (byte* ptr = response)
        {
            KcgOcgImports.DuelSetResponse(_handle, ptr, (uint)response.Length);
        }
    }

    public ReadOnlyMemory<byte> QueryField()
    {
        ThrowIfDisposed();
        uint len = 0;
        byte* ptr = KcgOcgImports.DuelQueryField(_handle, &len);
        return ptr != null && len > 0 ? new ReadOnlySpan<byte>(ptr, (int)len).ToArray() : ReadOnlyMemory<byte>.Empty;
    }

    public ReadOnlyMemory<byte> QueryCard(byte player, byte location, byte sequence, uint queryFlags)
    {
        ThrowIfDisposed();
        var info = new ModernQueryInfo { Flags = queryFlags, Controller = player, Location = location, Sequence = sequence };
        uint len = 0;
        byte* ptr = KcgOcgImports.DuelQuery(_handle, &len, &info);
        return ptr != null && len > 0 ? new ReadOnlySpan<byte>(ptr, (int)len).ToArray() : ReadOnlyMemory<byte>.Empty;
    }

    public ReadOnlyMemory<byte> QueryFieldLocation(byte player, byte location, uint queryFlags)
    {
        ThrowIfDisposed();
        var info = new ModernQueryInfo { Flags = queryFlags, Controller = player, Location = location };
        uint len = 0;
        byte* ptr = KcgOcgImports.DuelQueryLocation(_handle, &len, &info);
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

    private static void PopulateKcgCardsPool(nint cardsDataPtr, IDuelCardProvider cards)
    {
        foreach (CardDefinition card in cards.EnumerateKnownCards())
        {
            int count = card.SetCodes.Count;
            if (count == 0)
            {
                KcgOcgImports.KcgCardsDataAddCard(cardsDataPtr, card.Code, card.Type, card.Attribute, card.Ot, null, 0u, card.Race);
                continue;
            }

            ushort[] copy = card.SetCodes as ushort[] ?? card.SetCodes.ToArray();
            fixed (ushort* scPtr = copy)
            {
                KcgOcgImports.KcgCardsDataAddCard(cardsDataPtr, card.Code, card.Type, card.Attribute, card.Ot, scPtr, (uint)copy.Length, card.Race);
            }
        }
    }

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
            return KcgOcgImports.LoadScript(rawDuel, scriptPtr, (uint)scriptBytes.Length, namePtr) != 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnCardReader(nint payload, uint code, KcgCardDataNative* data)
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
        data->Level = card.Level; // KCG 原生支持有符号 int32_t 负数等级
        data->Attribute = card.Attribute;
        data->Race = card.Race;
        data->Attack = card.Attack;
        data->Defense = card.Defense;
        data->LScale = card.LeftScale;
        data->RScale = card.RightScale;
        data->LinkMarker = card.LinkMarker;
        data->Ot = card.Ot;
        data->SetCodes = EdoNativeDuelEngine.AllocateNullTerminatedSetCodes(card.SetCodes);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnCardReaderDone(nint payload, KcgCardDataNative* data)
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
            Logger.LogWarning("KCG ocgcore diagnostic ({LogType}): {Message}", logType, msg);
        }
        catch
        {
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private sealed record CallbackContext(IDuelCardProvider Cards, IDuelScriptProvider Scripts);
}
