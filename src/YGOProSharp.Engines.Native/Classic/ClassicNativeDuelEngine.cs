using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Logging;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Contracts.Logging;
using YGOProSharp.Engines.Native.Interop;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Engines.Native.Classic;

public sealed class ClassicNativeDuelEngineFactory : IDuelEngineFactory
{
    public DuelCoreKind CoreKind => DuelCoreKind.YgoClassic;
    public bool IsAvailable => NativeDuelEngineCatalog.TryResolveLibraryPath(DuelCoreKind.YgoClassic) is not null;

    public IDuelEngine Create(DuelEngineOptions options, IDuelCardProvider cards, IDuelScriptProvider scripts) =>
        ClassicNativeDuelEngine.Create(options, cards, scripts);
}

/// <summary>
/// 传统 ocgcore 原生内核统一门面。由于上游 C++ 内部持有全局静态回调与无锁 duel_set，
/// 通过进程级可重入锁与激活上下文作用域安全复用同一进程内的多局并发实例。
/// </summary>
public sealed unsafe class ClassicNativeDuelEngine : IDuelEngine
{
    private const uint ProcessorLenMask = 0xFFFFu;
    private const uint ProcessorEndFlag = 0x10000u;
    private const int MaxResponseBytes = 64;

    private static readonly ILogger Logger = AppLog.CreateLogger<ClassicNativeDuelEngine>();
    private static readonly Lock GlobalGate = new();
    private static readonly ClassicOcgImports.CardReader PinnedCardReader = DispatchCardReader;
    private static readonly ClassicOcgImports.ScriptReader PinnedScriptReader = DispatchScriptReader;
    private static readonly ClassicOcgImports.MessageHandler PinnedMessageHandler = DispatchMessageHandler;

    private static readonly byte[] SharedPinnedScriptBuffer = GC.AllocateArray<byte>(LuaBytecodeGuard.MaxScriptBytes, pinned: true);
    private static bool s_callbacksRegistered;
    private static ClassicNativeDuelEngine? s_activeEngine;

    private readonly ClassicDuelHandle _handle;
    private readonly DuelEngineOptions _options;
    private readonly IDuelCardProvider _cards;
    private readonly IDuelScriptProvider _scripts;
    private readonly byte[] _messageScratch = new byte[0x10000];
    private readonly byte[] _queryScratch = new byte[0x10000];
    private readonly byte[] _responseScratch = new byte[MaxResponseBytes];
    private bool _loadingHardening;
    private bool _disposed;

    private ClassicNativeDuelEngine(
        ClassicDuelHandle handle,
        DuelEngineOptions options,
        IDuelCardProvider cards,
        IDuelScriptProvider scripts)
    {
        _handle = handle;
        _options = options;
        _cards = cards;
        _scripts = scripts;
    }

    public DuelCoreKind CoreKind => DuelCoreKind.YgoClassic;
    public DuelWireFormat WireFormat => DuelWireFormat.Classic;

    public static ClassicNativeDuelEngine Create(
        DuelEngineOptions options,
        IDuelCardProvider cards,
        IDuelScriptProvider scripts)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(cards);
        ArgumentNullException.ThrowIfNull(scripts);

        lock (GlobalGate)
        {
            EnsureGlobalRuntimeInitialized();
            var placeholder = new ClassicNativeDuelEngine(new ClassicDuelHandle(), options, cards, scripts);
            using (placeholder.ActivateScope())
            {
                Span<uint> seedWords =
                [
                    (uint)options.Seed.S0, (uint)(options.Seed.S0 >> 32),
                    (uint)options.Seed.S1, (uint)(options.Seed.S1 >> 32),
                    (uint)options.Seed.S2, (uint)(options.Seed.S2 >> 32),
                    (uint)options.Seed.S3, (uint)(options.Seed.S3 >> 32),
                ];

                nint rawDuel;
                fixed (uint* seedPtr = seedWords)
                {
                    rawDuel = ClassicOcgImports.CreateDuelV2(seedPtr);
                }

                if (rawDuel == 0)
                {
                    throw new InvalidOperationException("Failed to create Classic ocgcore duel instance.");
                }

                var handle = new ClassicDuelHandle(rawDuel);
                var engine = new ClassicNativeDuelEngine(handle, options, cards, scripts);
                using (engine.ActivateScope())
                {
                    engine._loadingHardening = true;
                    try
                    {
                        _ = ClassicOcgImports.PreloadScript(handle, LuaBytecodeGuard.InternalHardeningScriptName);
                    }
                    finally
                    {
                        engine._loadingHardening = false;
                    }

                    ClassicOcgImports.SetPlayerInfo(handle, 0, options.StartLpTeamA, options.StartHand, options.DrawCount);
                    ClassicOcgImports.SetPlayerInfo(handle, 1, options.StartLpTeamB, options.StartHand, options.DrawCount);
                }

                return engine;
            }
        }
    }

    public void AddCard(uint code, byte owner, byte player, byte location, byte sequence, byte position)
    {
        int maxSeats = _options.IsTagDuel ? 4 : 2;
        if (owner >= maxSeats)
        {
            throw new ArgumentOutOfRangeException(nameof(owner), $"Seat owner {owner} exceeds mode limit ({maxSeats}).");
        }

        if (!_options.IsTagDuel && player >= 2)
        {
            throw new ArgumentOutOfRangeException(nameof(player), $"Controller side {player} must be 0 or 1.");
        }

        lock (GlobalGate)
        {
            ThrowIfDisposed();
            using (ActivateScope())
            {
                if (_options.IsTagDuel)
                {
                    // 对齐 ocgcore tag_duel.cpp：C++ player[] 长度固定为 2（0=A队, 1=B队）。
                    // 席位 0 (A1) 与席位 3 (B2) 为 Turn 1 场上初始持牌池；席位 1 (A2) 与席位 2 (B1) 装入 tag_player[] 备用池。
                    byte team = (byte)(owner < 2 ? 0 : 1);
                    bool useTagPool = owner is 1 or 2;
                    if (useTagPool)
                    {
                        ClassicOcgImports.NewTagCard(_handle, code, team, location);
                    }
                    else
                    {
                        byte controller = player < 2 ? player : team;
                        ClassicOcgImports.NewCard(_handle, code, team, controller, location, sequence, position);
                    }
                }
                else
                {
                    ClassicOcgImports.NewCard(_handle, code, owner, player, location, sequence, position);
                }
            }
        }
    }

    public void StartDuel()
    {
        lock (GlobalGate)
        {
            ThrowIfDisposed();
            using (ActivateScope())
            {
                uint classicFlags = _options.DuelFlags != 0
                    ? (uint)_options.DuelFlags
                    : ((uint)Math.Clamp(_options.MasterRule, 1, 5) << 16);
                if (_options.IsTagDuel)
                {
                    classicFlags |= 0x20u; // DUEL_TAG_MODE
                }

                ClassicOcgImports.StartDuel(_handle, classicFlags);
            }
        }
    }

    public DuelStepResult Process()
    {
        lock (GlobalGate)
        {
            ThrowIfDisposed();
            using (ActivateScope())
            {
                for (int emptyTick = 0; emptyTick < 256; emptyTick++)
                {
                    uint result = ClassicOcgImports.Process(_handle);
                    int len = (int)(result & ProcessorLenMask);
                    bool isEnd = (result & ProcessorEndFlag) != 0;

                    if (len > 0)
                    {
                        fixed (byte* buf = _messageScratch)
                        {
                            ClassicOcgImports.GetMessage(_handle, buf);
                        }

                        byte[] raw = _messageScratch.AsSpan(0, len).ToArray();
                        if (isEnd)
                        {
                            return new DuelStepResult(DuelStepStatus.Completed, raw);
                        }

                        IReadOnlyList<DecodedDuelMessage> decoded = ClassicMessageReader.ParseAll(raw);
                        if (decoded.Count > 0 && DuelMessageClassifier.IsPlayerPrompt(decoded[^1].Id))
                        {
                            DecodedDuelMessage last = decoded[^1];
                            int? waiting = ExtractPromptPlayer(last);
                            return new DuelStepResult(DuelStepStatus.AwaitingPrompt, raw, waiting, (byte)last.Id);
                        }

                        return new DuelStepResult(DuelStepStatus.Continuing, raw);
                    }

                    if (isEnd)
                    {
                        return new DuelStepResult(DuelStepStatus.Completed, ReadOnlyMemory<byte>.Empty);
                    }
                }

                return new DuelStepResult(DuelStepStatus.Faulted, ReadOnlyMemory<byte>.Empty, FaultDiagnostic: "Classic ocgcore exceeded 256 empty processor ticks.");
            }
        }
    }

    public void SetResponse(ReadOnlySpan<byte> response)
    {
        if (response.Length > MaxResponseBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(response), $"Classic ocgcore response cannot exceed {MaxResponseBytes} bytes.");
        }

        lock (GlobalGate)
        {
            ThrowIfDisposed();
            Array.Clear(_responseScratch);
            response.CopyTo(_responseScratch);
            using (ActivateScope())
            fixed (byte* ptr = _responseScratch)
            {
                ClassicOcgImports.SetResponseBytes(_handle, ptr);
            }
        }
    }

    public ReadOnlyMemory<byte> QueryField()
    {
        lock (GlobalGate)
        {
            ThrowIfDisposed();
            using (ActivateScope())
            fixed (byte* buf = _queryScratch)
            {
                int len = ClassicOcgImports.QueryFieldInfo(_handle, buf);
                return len > 0 ? _queryScratch.AsSpan(0, len).ToArray() : ReadOnlyMemory<byte>.Empty;
            }
        }
    }

    public ReadOnlyMemory<byte> QueryCard(byte player, byte location, byte sequence, uint queryFlags)
    {
        lock (GlobalGate)
        {
            ThrowIfDisposed();
            using (ActivateScope())
            fixed (byte* buf = _queryScratch)
            {
                int len = ClassicOcgImports.QueryCard(_handle, player, location, sequence, queryFlags, buf, useCache: 0);
                return len > 0 ? _queryScratch.AsSpan(0, len).ToArray() : ReadOnlyMemory<byte>.Empty;
            }
        }
    }

    public ReadOnlyMemory<byte> QueryFieldLocation(byte player, byte location, uint queryFlags)
    {
        lock (GlobalGate)
        {
            ThrowIfDisposed();
            using (ActivateScope())
            fixed (byte* buf = _queryScratch)
            {
                int len = ClassicOcgImports.QueryFieldCard(_handle, player, location, queryFlags, buf, useCache: 0);
                return len > 0 ? _queryScratch.AsSpan(0, len).ToArray() : ReadOnlyMemory<byte>.Empty;
            }
        }
    }

    public void Dispose()
    {
        lock (GlobalGate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _handle.Dispose();
        }
    }

    private static int? ExtractPromptPlayer(DecodedDuelMessage msg)
    {
        ReadOnlySpan<byte> body = msg.Body.Span;
        if (msg.Id == DuelMessageId.SelectSum)
        {
            return body.Length > 1 ? body[1] : null;
        }

        return body.IsEmpty ? null : body[0];
    }

    private static void EnsureGlobalRuntimeInitialized()
    {
        if (!s_callbacksRegistered)
        {
            ClassicOcgImports.SetCardReader(PinnedCardReader);
            ClassicOcgImports.SetScriptReader(PinnedScriptReader);
            ClassicOcgImports.SetMessageHandler(PinnedMessageHandler);
            s_callbacksRegistered = true;
        }
    }

    private static uint DispatchCardReader(uint code, ClassicCardDataNative* data)
    {
        if (data == null)
        {
            return code;
        }

        *data = default;
        CardDefinition? card = s_activeEngine?._cards.TryGetCard(code);
        if (card is null)
        {
            return code;
        }

        data->Code = card.Code;
        data->Alias = card.Alias;
        data->Type = card.Type;
        data->Level = card.Level > 0 ? (uint)card.Level : 0u;
        data->Attribute = card.Attribute;
        data->Race = (uint)card.Race;
        data->Attack = card.Attack;
        data->Defense = card.Defense;
        data->LScale = card.LeftScale;
        data->RScale = card.RightScale;
        data->LinkMarker = card.LinkMarker;

        int maxSetCodes = Math.Min(16, card.SetCodes.Count);
        for (int i = 0; i < maxSetCodes; i++)
        {
            data->SetCode[i] = card.SetCodes[i];
        }

        return code;
    }

    private static nint DispatchScriptReader(string scriptName, int* length)
    {
        ClassicNativeDuelEngine? engine = s_activeEngine;
        if (engine is null || length == null)
        {
            return 0;
        }

        nint bufferAddress = Marshal.UnsafeAddrOfPinnedArrayElement(SharedPinnedScriptBuffer, 0);

        if (string.Equals(scriptName, LuaBytecodeGuard.InternalHardeningScriptName, StringComparison.OrdinalIgnoreCase))
        {
            if (!engine._loadingHardening)
            {
                return 0;
            }

            ReadOnlySpan<byte> bootstrap = LuaBytecodeGuard.ClassicHardeningBootstrapUtf8.Span;
            bootstrap.CopyTo(SharedPinnedScriptBuffer);
            *length = bootstrap.Length;
            return bufferAddress;
        }

        if (!LuaBytecodeGuard.IsSafeScriptName(scriptName))
        {
            return 0;
        }

        ReadOnlyMemory<byte>? payload = engine._scripts.TryGetScript(scriptName);
        if (payload is not { IsEmpty: false } mem || !LuaBytecodeGuard.IsSafeScriptPayload(mem.Span))
        {
            return 0;
        }

        mem.Span.CopyTo(SharedPinnedScriptBuffer);
        *length = mem.Length;
        return bufferAddress;
    }

    private static uint DispatchMessageHandler(nint duel, uint messageType)
    {
        Span<byte> buf = stackalloc byte[256];
        buf.Clear();
        fixed (byte* ptr = buf)
        {
            ClassicOcgImports.GetLogMessage(duel, ptr);
        }

        int nul = buf.IndexOf((byte)0);
        string text = Encoding.UTF8.GetString(nul >= 0 ? buf[..nul] : buf);
        Logger.LogWarning("Classic ocgcore diagnostic ({MessageType}): {Message}", messageType, text);
        return 0;
    }

    private ActiveScope ActivateScope() => new(this);

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private readonly struct ActiveScope : IDisposable
    {
        private readonly ClassicNativeDuelEngine? _previous;

        public ActiveScope(ClassicNativeDuelEngine next)
        {
            _previous = s_activeEngine;
            s_activeEngine = next;
        }

        public void Dispose() => s_activeEngine = _previous;
    }
}
