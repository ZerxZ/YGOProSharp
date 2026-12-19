using System.Globalization;
using YGOProSharp.Contracts.Decks;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Protocol.FogOfWar;
using YGOProSharp.Protocol.Framing;
using YGOProSharp.Protocol.Transports;
using YGOProSharp.Protocol.Wire;
using YGOProSharp.RoomServer.Topology;

namespace YGOProSharp.RoomServer.Duel;

public sealed record DuelAdvanceBatch(
    bool IsCompleted,
    bool IsFaulted,
    byte? WinnerTeamSide,
    byte WinReason,
    string? FaultDiagnostic,
    ActivePromptProjection? ActivePrompt);

public sealed record DuelAnswerOutcome(
    bool Accepted,
    string? ErrorCode,
    DuelAdvanceBatch? Batch);

/// <summary>
/// 单小局隔离决斗编排器（DuelInstance）。
/// 严格与 RoomLobby 物理隔离：拥有独立 SessionId/DuelId、IDuelEngine、唯一 PromptTicketGate、回放录制器与视角脱敏广播器；
/// 仅依赖 Contracts + Protocol + Data，不直接耦合任何具体引擎实现，每小局结束即完整销毁。
/// </summary>
public sealed class DuelInstance : IDisposable
{
    private const byte LocationDeck = SeatVisibilityContext.LocationDeck;
    private const byte LocationExtra = SeatVisibilityContext.LocationExtra;
    private const byte PositionFaceDownDefense = 0x08;

    private readonly IDuelEngine _engine;
    private readonly CardCatalogSnapshot _catalog;
    private readonly SeatTopology _topology;
    private readonly DuelBoardProjection _board;
    private readonly TimeSpan _promptTimeout;
    private readonly Lock _gate = new();
    private readonly Dictionary<int, IDuelTransport> _seatTransports = [];
    private readonly List<IDuelTransport> _spectatorTransports = [];

    private ActivePromptProjection? _activePrompt;
    private byte? _lastPromptTeamSide;
    private DuelMessageId _lastPromptId;
    private byte[]? _lastPromptSanitizedBody;
    private bool _started;
    private bool _disposed;

    public DuelInstance(
        string duelId,
        IDuelEngineFactory engineFactory,
        DuelEngineOptions options,
        CardCatalogSnapshot catalog,
        IDuelScriptProvider scriptProvider,
        SeatTopology topology,
        IReadOnlyList<DeckList> seatDecks,
        TimeSpan? promptTimeout = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(duelId);
        ArgumentNullException.ThrowIfNull(engineFactory);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(scriptProvider);
        ArgumentNullException.ThrowIfNull(topology);
        ArgumentNullException.ThrowIfNull(seatDecks);

        if (seatDecks.Count != topology.SeatCount)
        {
            throw new ArgumentException($"Expected {topology.SeatCount} seat decks for topology mode '{topology.Mode}'.", nameof(seatDecks));
        }

        DuelId = duelId;
        SessionId = Guid.NewGuid();
        _catalog = catalog;
        _topology = topology;
        _promptTimeout = promptTimeout ?? PromptTicketGate.DefaultPromptTimeout;
        PromptGate = new PromptTicketGate(SessionId);
        _board = new DuelBoardProjection(options.StartLpTeamA, options.StartLpTeamB);
        Replay = new DuelReplayRecord(duelId, options, seatDecks, DateTimeOffset.UtcNow);

        _engine = engineFactory.Create(options, catalog, scriptProvider);
        LoadDecksIntoEngine(seatDecks);
    }

    public string DuelId { get; }
    public Guid SessionId { get; }
    public DuelCoreKind CoreKind => _engine.CoreKind;
    public DuelWireFormat WireFormat => _engine.WireFormat;
    public PromptTicketGate PromptGate { get; }
    public DuelReplayRecord Replay { get; }
    public bool IsCompleted { get; private set; }
    public bool IsFaulted { get; private set; }
    public byte? WinnerTeamSide { get; private set; }
    public byte WinReason { get; private set; }
    public string? FaultDiagnostic { get; private set; }
    public ActivePromptProjection? ActivePrompt => _activePrompt;

    public void AttachSeatTransport(int seatIndex, IDuelTransport transport)
    {
        ArgumentNullException.ThrowIfNull(transport);
        if ((uint)seatIndex >= (uint)_topology.SeatCount)
        {
            throw new ArgumentOutOfRangeException(nameof(seatIndex));
        }

        lock (_gate)
        {
            _seatTransports[seatIndex] = transport;
        }
    }

    public void AttachSpectatorTransport(IDuelTransport transport)
    {
        ArgumentNullException.ThrowIfNull(transport);
        lock (_gate)
        {
            _spectatorTransports.Add(transport);
        }
    }

    public ProjectedBoardDto ProjectBoardForSeat(int seatIndex)
    {
        lock (_gate)
        {
            return _board.ProjectFor(_topology.CreateVisibilityForSeat(seatIndex), _topology);
        }
    }

    public ProjectedBoardDto ProjectBoardForSpectator()
    {
        lock (_gate)
        {
            return _board.ProjectFor(_topology.CreateSpectatorVisibility(), _topology);
        }
    }

    public ProjectedPromptDto? GetPromptForSeat(int seatIndex)
    {
        lock (_gate)
        {
            if (_activePrompt is null || _activePrompt.Issued.Ticket.SeatIndex != seatIndex)
            {
                return null;
            }

            return _activePrompt.Dto;
        }
    }

    /// <summary>
    /// 按指定席位或观战者视角查询经 QueryPayloadSanitizer 战争迷雾脱敏的区域数据（供 MDPro3 等经典 TCP 客户端同步手牌与盘面）。
    /// </summary>
    public byte[] QuerySanitizedLocation(int? viewerSeatIndex, byte targetTeam, byte location, uint queryFlags)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ReadOnlyMemory<byte> raw = _engine.QueryFieldLocation(targetTeam, location, queryFlags);
            if (raw.IsEmpty) return [];
            SeatVisibilityContext vis = viewerSeatIndex is int seat
                ? _topology.CreateVisibilityForSeat(seat)
                : _topology.CreateSpectatorVisibility();
            return QueryPayloadSanitizer.SanitizeRawQueryStream(raw.Span, targetTeam, location, _engine.WireFormat, vis);
        }
    }

    public DuelAdvanceBatch Start()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_started)
            {
                throw new InvalidOperationException("DuelInstance has already started.");
            }

            _started = true;
            _engine.StartDuel();
            return AdvanceLocked(DateTimeOffset.UtcNow);
        }
    }

    public DuelAnswerOutcome TrySubmitRawAnswer(
        PromptTicket presentedTicket,
        ReadOnlySpan<byte> rawEngineResponse,
        DateTimeOffset? nowUtc = null,
        int? verifiedSenderSeatIndex = null)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (IsCompleted || IsFaulted)
            {
                return new DuelAnswerOutcome(false, "duel_ended", null);
            }

            DateTimeOffset now = nowUtc ?? DateTimeOffset.UtcNow;
            if (!PromptGate.TryConsume(presentedTicket, now))
            {
                // 仅向已核验发送者席位回发拒绝帧，严禁信任客户端自报的 presentedTicket.SeatIndex
                if (verifiedSenderSeatIndex is int senderSeat)
                {
                    DispatchToSeat(senderSeat, SeatWirePacketCodec.EncodePromptRejected(presentedTicket.Sequence, "stale_prompt"));
                }

                return new DuelAnswerOutcome(false, "stale_prompt", null);
            }

            _activePrompt = null;
            Replay.RecordAcceptedResponse(presentedTicket.Sequence, presentedTicket.SeatIndex, presentedTicket.PromptType, rawEngineResponse);
            _engine.SetResponse(rawEngineResponse);
            return new DuelAnswerOutcome(true, null, AdvanceLocked(now));
        }
    }

    public DuelAnswerOutcome TrySubmitOptionAnswer(
        string duelId,
        int seatIndex,
        string? ticketId,
        IReadOnlyList<string>? optionIds,
        DateTimeOffset? nowUtc = null)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!string.Equals(duelId, DuelId, StringComparison.Ordinal))
            {
                return new DuelAnswerOutcome(false, "stale_prompt", null);
            }

            if (IsCompleted || IsFaulted || _activePrompt is null)
            {
                return new DuelAnswerOutcome(false, "stale_prompt", null);
            }

            DateTimeOffset now = nowUtc ?? DateTimeOffset.UtcNow;
            ActivePromptProjection current = _activePrompt;
            if (current.Issued.Ticket.SeatIndex != seatIndex ||
                !string.Equals(current.Issued.TicketId, ticketId, StringComparison.Ordinal) ||
                now > current.Issued.ExpiresAtUtc)
            {
                return new DuelAnswerOutcome(false, "stale_prompt", null);
            }

            if (!current.TryEncodeAnswer(optionIds, out byte[] rawResponse, out string? optionErr))
            {
                return new DuelAnswerOutcome(false, optionErr ?? "invalid_answer", null);
            }

            if (!PromptGate.TryConsumeById(ticketId, seatIndex, now, out PromptTicket consumed))
            {
                return new DuelAnswerOutcome(false, "stale_prompt", null);
            }

            _activePrompt = null;
            Replay.RecordAcceptedResponse(consumed.Sequence, consumed.SeatIndex, consumed.PromptType, rawResponse);
            _engine.SetResponse(rawResponse);
            return new DuelAnswerOutcome(true, null, AdvanceLocked(now));
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _activePrompt = null;
            PromptGate.InvalidateAll();
            _engine.Dispose();
        }
    }

    private DuelAdvanceBatch AdvanceLocked(DateTimeOffset nowUtc)
    {
        for (int guard = 0; guard < 128; guard++)
        {
            DuelStepResult step = _engine.Process();
            ProcessMessageBatchLocked(step.RawMessages, nowUtc);

            if (step.Status == DuelStepStatus.Faulted)
            {
                IsFaulted = true;
                IsCompleted = true;
                _activePrompt = null;
                PromptGate.InvalidateAll();
                FaultDiagnostic = step.FaultDiagnostic ?? "Duel engine faulted.";
                Replay.MarkCompleted(null, 0xFF, nowUtc);
                BroadcastDuelEnded(null, 0xFF);
                return BuildBatchLocked();
            }

            if (step.Status == DuelStepStatus.Completed || IsCompleted)
            {
                IsCompleted = true;
                _activePrompt = null;
                PromptGate.InvalidateAll();
                Replay.MarkCompleted(WinnerTeamSide, WinReason, nowUtc);
                BroadcastDuelEnded(WinnerTeamSide, WinReason);
                return BuildBatchLocked();
            }

            if (step.Status == DuelStepStatus.AwaitingPrompt)
            {
                return BuildBatchLocked();
            }
        }

        IsFaulted = true;
        IsCompleted = true;
        FaultDiagnostic = "DuelInstance exceeded 128 engine steps without yielding a prompt or ending.";
        PromptGate.InvalidateAll();
        return BuildBatchLocked();
    }

    private void ProcessMessageBatchLocked(ReadOnlyMemory<byte> rawMessages, DateTimeOffset nowUtc)
    {
        if (rawMessages.IsEmpty) return;

        IReadOnlyList<DecodedDuelMessage> frames = _engine.WireFormat == DuelWireFormat.Classic
            ? ClassicMessageReader.ParseAll(rawMessages)
            : ModernTlvFrameReader.ParseAll(rawMessages);

        foreach (DecodedDuelMessage frame in frames)
        {
            ReadOnlySpan<byte> body = frame.Body.Span;

            if (frame.Id == DuelMessageId.TagSwap && body.Length >= 1)
            {
                _topology.RotateTeamHolder((byte)(body[0] & 1));
            }

            if (frame.Id == DuelMessageId.Win && body.Length >= 2)
            {
                WinnerTeamSide = body[0] <= 1 ? body[0] : null;
                WinReason = body[1];
                IsCompleted = true;
            }

            _board.ApplyEngineMessage(frame.Id, body, _engine.WireFormat);

            if (DuelMessageClassifier.IsPlayerPrompt(frame.Id))
            {
                HandlePromptFrameLocked(frame.Id, body, nowUtc);
                continue;
            }

            BroadcastSanitizedEventLocked(frame.Id, body);
        }
    }

    private void HandlePromptFrameLocked(DuelMessageId promptId, ReadOnlySpan<byte> rawBody, DateTimeOffset nowUtc)
    {
        byte promptTeam = ResolvePromptTeamSide(promptId, rawBody);
        if (promptTeam > 1) return;

        _lastPromptTeamSide = promptTeam;
        int activeSeat = _topology.GetActiveSeatForTeam(promptTeam);
        SeatVisibilityContext activeVis = _topology.CreateVisibilityForSeat(activeSeat);

        byte[]? sanitized = SeatViewProjector.ProjectMessageBody(
            promptId,
            rawBody,
            _engine.WireFormat,
            activeVis,
            retryTargetTeamSide: _lastPromptTeamSide);

        if (sanitized is null) return;

        if (promptId == DuelMessageId.Retry)
        {
            DispatchToSeat(activeSeat, SeatWirePacketCodec.EncodePromptRejected(PromptGate.ActiveIssued?.Ticket.Sequence ?? 0, "engine_retry"));
            if (_lastPromptSanitizedBody is not null && _lastPromptId != default)
            {
                IssuedPromptTicket retried = PromptGate.IssueWithMetadata(activeSeat, (byte)_lastPromptId, _promptTimeout, nowUtc);
                _activePrompt = ActivePromptProjection.Project(retried, _lastPromptId, _lastPromptSanitizedBody, _engine.WireFormat, _catalog);
                DispatchToSeat(activeSeat, SeatWirePacketCodec.EncodePromptIssued(retried.Ticket, _engine.WireFormat, _lastPromptSanitizedBody));
            }

            return;
        }

        _lastPromptId = promptId;
        _lastPromptSanitizedBody = sanitized;

        IssuedPromptTicket issued = PromptGate.IssueWithMetadata(activeSeat, (byte)promptId, _promptTimeout, nowUtc);
        _activePrompt = ActivePromptProjection.Project(issued, promptId, sanitized, _engine.WireFormat, _catalog);
        DispatchToSeat(activeSeat, SeatWirePacketCodec.EncodePromptIssued(issued.Ticket, _engine.WireFormat, sanitized));
    }

    private void BroadcastSanitizedEventLocked(DuelMessageId id, ReadOnlySpan<byte> rawBody)
    {
        foreach (var (seatIndex, transport) in _seatTransports)
        {
            SeatVisibilityContext vis = _topology.CreateVisibilityForSeat(seatIndex);
            byte[]? sanitized = SeatViewProjector.ProjectMessageBody(id, rawBody, _engine.WireFormat, vis, _lastPromptTeamSide);
            if (sanitized is not null)
            {
                TrySend(transport, SeatWirePacketCodec.EncodeDuelEvent(_engine.WireFormat, id, sanitized));
            }
        }

        if (_spectatorTransports.Count > 0)
        {
            SeatVisibilityContext specVis = _topology.CreateSpectatorVisibility();
            byte[]? specSanitized = SeatViewProjector.ProjectMessageBody(id, rawBody, _engine.WireFormat, specVis, _lastPromptTeamSide);
            if (specSanitized is not null)
            {
                byte[] wire = SeatWirePacketCodec.EncodeDuelEvent(_engine.WireFormat, id, specSanitized);
                for (int i = 0; i < _spectatorTransports.Count; i++)
                {
                    TrySend(_spectatorTransports[i], wire);
                }
            }
        }
    }

    private void BroadcastDuelEnded(byte? winnerTeamSide, byte winReason)
    {
        byte[] wire = SeatWirePacketCodec.EncodeDuelEnded(winnerTeamSide, winReason);
        foreach (IDuelTransport transport in _seatTransports.Values)
        {
            TrySend(transport, wire);
        }

        for (int i = 0; i < _spectatorTransports.Count; i++)
        {
            TrySend(_spectatorTransports[i], wire);
        }
    }

    private void DispatchToSeat(int seatIndex, byte[] frame)
    {
        if (_seatTransports.TryGetValue(seatIndex, out IDuelTransport? transport))
        {
            TrySend(transport, frame);
        }
    }

    private static void TrySend(IDuelTransport transport, byte[] frame)
    {
        try
        {
            ValueTask task = transport.SendFrameAsync(frame);
            if (!task.IsCompletedSuccessfully)
            {
                _ = task.AsTask().ContinueWith(
                    static t => _ = t.Exception,
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }
        catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException)
        {
        }
    }

    private byte ResolvePromptTeamSide(DuelMessageId promptId, ReadOnlySpan<byte> body) => promptId switch
    {
        DuelMessageId.Retry => _lastPromptTeamSide ?? 0xFF,
        DuelMessageId.SelectSum when _engine.WireFormat == DuelWireFormat.Classic => body.Length > 1 ? body[1] : (byte)0xFF,
        _ => body.IsEmpty ? (byte)0xFF : body[0],
    };

    private void LoadDecksIntoEngine(IReadOnlyList<DeckList> seatDecks)
    {
        for (byte seat = 0; seat < seatDecks.Count; seat++)
        {
            DeckList deck = seatDecks[seat];
            byte team = _topology.GetTeamSideForSeat(seat);
            _board.RegisterInitialDeckCounts(team, deck.Main.Count, deck.Extra.Count);

            for (int i = 0; i < deck.Main.Count; i++)
            {
                _engine.AddCard(deck.Main[i], seat, seat, LocationDeck, (byte)Math.Min(255, i), PositionFaceDownDefense);
            }

            for (int i = 0; i < deck.Extra.Count; i++)
            {
                _engine.AddCard(deck.Extra[i], seat, seat, LocationExtra, (byte)Math.Min(255, i), PositionFaceDownDefense);
            }
        }
    }

    private DuelAdvanceBatch BuildBatchLocked() =>
        new(IsCompleted, IsFaulted, WinnerTeamSide, WinReason, FaultDiagnostic, _activePrompt);
}
