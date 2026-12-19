using YGOProSharp.Contracts.Engines;
using YGOProSharp.Engines.Managed.Rules;
using YGOProSharp.Engines.Managed.Scripting;
using YGOProSharp.Engines.Managed.State;
using YGOProSharp.Engines.Managed.Wire;

namespace YGOProSharp.Engines.Managed;

/// <summary>纯托管微内核（ego）工厂实现，与 Engines.Native 共享同一 IDuelEngineFactory 契约。</summary>
public sealed class ManagedDuelEngineFactory(DuelWireFormat wireFormat = DuelWireFormat.ModernTlv) : IDuelEngineFactory
{
    public DuelCoreKind CoreKind => DuelCoreKind.EgoManaged;
    public bool IsAvailable => true;

    public IDuelEngine Create(DuelEngineOptions options, IDuelCardProvider cards, IDuelScriptProvider scripts) =>
        new ManagedDuelEngine(options, cards, scripts, wireFormat);
}

/// <summary>
/// 纯 C# 托管决斗微内核门面（组合 State / Rules / NLua Scripting / Wire 四层正交模块）。
/// </summary>
public sealed class ManagedDuelEngine : IDuelEngine
{
    private readonly ManagedDuelRulesEngine _rules;
    private readonly ManagedLuaScriptRuntime _scriptRuntime;
    private bool _disposed;

    public ManagedDuelEngine(
        DuelEngineOptions options,
        IDuelCardProvider cards,
        IDuelScriptProvider scripts,
        DuelWireFormat wireFormat = DuelWireFormat.ModernTlv,
        int scriptTimeoutMilliseconds = ManagedLuaSandboxPolicy.DefaultTimeoutMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(cards);
        ArgumentNullException.ThrowIfNull(scripts);

        WireFormat = wireFormat;
        State = new ManagedDuelState(options);
        _rules = new ManagedDuelRulesEngine(State, cards);
        _scriptRuntime = new ManagedLuaScriptRuntime(_rules, scripts, scriptTimeoutMilliseconds);
        _rules.AttachScriptRuntime(_scriptRuntime);
    }

    public DuelCoreKind CoreKind => DuelCoreKind.EgoManaged;
    public DuelWireFormat WireFormat { get; }
    public ManagedDuelState State { get; }

    public void AddCard(uint code, byte owner, byte player, byte location, byte sequence, byte position)
    {
        ThrowIfDisposed();
        _rules.AddCard(code, owner, player, location, sequence, position);
    }

    public void StartDuel()
    {
        ThrowIfDisposed();
        _rules.StartDuel();
    }

    public DuelStepResult Process()
    {
        ThrowIfDisposed();
        DuelStepStatus status = _rules.Step();
        IReadOnlyList<ManagedDuelDomainEvent> events = _rules.DrainEvents();
        byte[] raw = DuelEventWireProjector.ProjectBatch(events, WireFormat);

        if (status == DuelStepStatus.Faulted)
        {
            return new DuelStepResult(DuelStepStatus.Faulted, raw, FaultDiagnostic: _rules.FaultDiagnostic);
        }

        if (status == DuelStepStatus.AwaitingPrompt && _rules.PendingPrompt is ManagedPendingPrompt prompt)
        {
            return new DuelStepResult(
                DuelStepStatus.AwaitingPrompt,
                raw,
                WaitingPlayer: prompt.WaitingPlayer,
                PendingPromptType: (byte)prompt.PromptMessageId);
        }

        return new DuelStepResult(status, raw);
    }

    public void SetResponse(ReadOnlySpan<byte> response)
    {
        ThrowIfDisposed();
        _rules.ApplyResponse(response, WireFormat);
    }

    public ReadOnlyMemory<byte> QueryField()
    {
        ThrowIfDisposed();
        return ManagedQueryService.QueryField(State, WireFormat);
    }

    public ReadOnlyMemory<byte> QueryCard(byte player, byte location, byte sequence, uint queryFlags)
    {
        ThrowIfDisposed();
        return ManagedQueryService.QueryCard(State, player, location, sequence, queryFlags, WireFormat);
    }

    public ReadOnlyMemory<byte> QueryFieldLocation(byte player, byte location, uint queryFlags)
    {
        ThrowIfDisposed();
        return ManagedQueryService.QueryLocation(State, player, location, queryFlags, WireFormat);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _scriptRuntime.Dispose();
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
