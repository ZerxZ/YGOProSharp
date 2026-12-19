using System.Buffers.Binary;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Protocol.FogOfWar;
using YGOProSharp.Protocol.Framing;
using YGOProSharp.Protocol.Transports;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Bot.Client;

public sealed record VisibleFieldCard(byte TeamSide, byte Location, int Sequence, uint Code, byte Position);

public sealed record PendingClientPrompt(
    PromptTicket Ticket,
    DuelWireFormat WireFormat,
    DuelMessageId MessageId,
    ReadOnlyMemory<byte> SanitizedBody);

/// <summary>零特权客户端战争迷雾盘面镜像，仅反映本席位合法收到的公开或己方可见信息。</summary>
public sealed record SeatClientObservation(
    int TurnNumber,
    byte TurnTeamSide,
    ushort CurrentPhase,
    int Team0LifePoints,
    int Team1LifePoints,
    IReadOnlyList<uint> VisibleOwnHandCodes,
    IReadOnlyList<VisibleFieldCard> VisibleField,
    bool IsDuelEnded,
    byte? WinnerTeamSide,
    byte WinReason,
    string? LastRejectionCode);

/// <summary>
/// 全仓唯一实例级协议席位客户端（SeatProtocolClient）。
/// 零进程级静态单例与全局锁；单机手动玩家、内置声明式 AI Bot 与外部 MCP 席位桥共用此客户端，
/// 仅消费经 SeatViewProjector 脱敏后的协议帧，绝不直接触碰引擎内存。
/// </summary>
public sealed class SeatProtocolClient : IAsyncDisposable
{
    private readonly IDuelTransport _transport;
    private readonly List<byte> _rxBuffer = [];
    private readonly int[] _lp = [8000, 8000];
    private readonly List<uint> _visibleHandCodes = [];
    private readonly Dictionary<(byte Team, byte Loc, int Seq), VisibleFieldCard> _visibleField = [];
    private readonly List<SeatDuelEventPacket> _receivedEvents = [];

    private IAsyncEnumerator<ReadOnlyMemory<byte>>? _frameEnumerator;

    public SeatProtocolClient(
        Guid sessionId,
        string displayName,
        IDuelTransport transport,
        CardCatalogSnapshot catalog,
        bool isObserver = false,
        byte logicalTeamSide = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(catalog);

        SessionId = sessionId;
        DisplayName = displayName;
        _transport = transport;
        Catalog = catalog;
        IsObserver = isObserver;
        LogicalTeamSide = logicalTeamSide;
    }

    public Guid SessionId { get; }
    public string DisplayName { get; }
    public CardCatalogSnapshot Catalog { get; }
    public bool IsObserver { get; }
    public byte LogicalTeamSide { get; }
    public PromptTicket? ActivePrompt => ActivePromptDetail?.Ticket;
    public PendingClientPrompt? ActivePromptDetail { get; private set; }
    public long ReceivedFrameCount { get; private set; }
    public int TurnNumber { get; private set; }
    public byte TurnTeamSide { get; private set; }
    public ushort CurrentPhase { get; private set; }
    public bool IsDuelEnded { get; private set; }
    public byte? WinnerTeamSide { get; private set; }
    public byte WinReason { get; private set; }
    public string? LastRejectionCode { get; private set; }
    public IReadOnlyList<SeatDuelEventPacket> ReceivedEvents => _receivedEvents;

    public SeatClientObservation GetObservationSnapshot() => new(
        TurnNumber,
        TurnTeamSide,
        CurrentPhase,
        _lp[0],
        _lp[1],
        _visibleHandCodes.ToArray(),
        _visibleField.Values.ToArray(),
        IsDuelEnded,
        WinnerTeamSide,
        WinReason,
        LastRejectionCode);

    public ValueTask SendRawFrameAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default) =>
        _transport.SendFrameAsync(frame, cancellationToken);

    public async ValueTask SubmitResponseAsync(PromptTicket ticket, ReadOnlyMemory<byte> engineResponse, CancellationToken cancellationToken = default)
    {
        if (IsObserver)
        {
            throw new InvalidOperationException("Observer seats cannot submit duel prompt responses.");
        }

        if (ActivePromptDetail is null || ActivePromptDetail.Ticket != ticket)
        {
            throw new InvalidOperationException("Presented PromptTicket does not match the client's active prompt.");
        }

        ActivePromptDetail = null;
        byte[] encoded = SeatWirePacketCodec.EncodePromptResponse(ticket, engineResponse.Span);
        await _transport.SendFrameAsync(encoded, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>持续读取并解析帧直到收到下一条待应答询问、对局结束或传输关闭。</summary>
    public async Task<PendingClientPrompt?> ReceiveNextPromptAsync(CancellationToken cancellationToken = default)
    {
        if (ActivePromptDetail is not null) return ActivePromptDetail;
        if (IsDuelEnded) return null;

        _frameEnumerator ??= _transport.ReadFramesAsync(cancellationToken).GetAsyncEnumerator(cancellationToken);
        while (await _frameEnumerator.MoveNextAsync().ConfigureAwait(false))
        {
            IngestBytes(_frameEnumerator.Current.Span);
            if (ActivePromptDetail is not null || IsDuelEnded)
            {
                return ActivePromptDetail;
            }
        }

        return null;
    }

    public async Task PumpFramesAsync(Func<ReadOnlyMemory<byte>, ValueTask>? onFrame, CancellationToken cancellationToken = default)
    {
        await foreach (ReadOnlyMemory<byte> frame in _transport.ReadFramesAsync(cancellationToken).ConfigureAwait(false))
        {
            IngestBytes(frame.Span);
            if (onFrame is not null)
            {
                await onFrame(frame).ConfigureAwait(false);
            }
        }
    }

    public void IngestBytes(ReadOnlySpan<byte> chunk)
    {
        if (chunk.IsEmpty) return;
        foreach (byte b in chunk) _rxBuffer.Add(b);

        while (_rxBuffer.Count >= 2)
        {
            byte[] snap = _rxBuffer.ToArray();
            if (!PacketFramer.TryReadFrame(snap, out byte packetId, out ReadOnlySpan<byte> body, out int consumed))
            {
                break;
            }

            _rxBuffer.RemoveRange(0, consumed);
            ReceivedFrameCount++;
            HandleFramedPacket((SeatPacketKind)packetId, body);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_frameEnumerator is not null)
        {
            await _frameEnumerator.DisposeAsync().ConfigureAwait(false);
            _frameEnumerator = null;
        }

        await _transport.DisposeAsync().ConfigureAwait(false);
    }

    private void HandleFramedPacket(SeatPacketKind kind, ReadOnlySpan<byte> body)
    {
        switch (kind)
        {
            case SeatPacketKind.DuelEvent when SeatWirePacketCodec.TryDecodeDuelEvent(body, out SeatDuelEventPacket ev):
                _receivedEvents.Add(ev);
                ApplySanitizedDuelEvent(ev);
                break;

            case SeatPacketKind.PromptIssued when SeatWirePacketCodec.TryDecodePromptIssued(body, out SeatPromptIssuedPacket prompt):
                ActivePromptDetail = new PendingClientPrompt(prompt.Ticket, prompt.WireFormat, (DuelMessageId)prompt.Ticket.PromptType, prompt.SanitizedBody);
                break;

            case SeatPacketKind.DuelEnded when SeatWirePacketCodec.TryDecodeDuelEnded(body, out SeatDuelEndedPacket ended):
                IsDuelEnded = true;
                WinnerTeamSide = ended.WinnerTeamSide;
                WinReason = ended.WinReason;
                ActivePromptDetail = null;
                break;

            case SeatPacketKind.PromptRejected when SeatWirePacketCodec.TryDecodePromptRejected(body, out SeatPromptRejectedPacket rejected):
                LastRejectionCode = rejected.ErrorCode;
                break;
        }
    }

    private void ApplySanitizedDuelEvent(SeatDuelEventPacket ev)
    {
        ReadOnlySpan<byte> body = ev.SanitizedBody.Span;
        bool modern = ev.WireFormat == DuelWireFormat.ModernTlv;

        switch (ev.MessageId)
        {
            case DuelMessageId.Start when body.Length >= 10:
                _lp[0] = BinaryPrimitives.ReadInt32LittleEndian(body.Slice(2, 4));
                _lp[1] = BinaryPrimitives.ReadInt32LittleEndian(body.Slice(6, 4));
                break;

            case DuelMessageId.NewTurn when body.Length >= 1:
                TurnNumber++;
                TurnTeamSide = (byte)(body[0] & 1);
                break;

            case DuelMessageId.NewPhase when body.Length >= 2:
                CurrentPhase = BinaryPrimitives.ReadUInt16LittleEndian(body[..2]);
                break;

            case DuelMessageId.Draw when body.Length >= (modern ? 5 : 2):
            {
                byte team = (byte)(body[0] & 1);
                if (!IsObserver && team == LogicalTeamSide)
                {
                    int header = modern ? 5 : 2;
                    int count = modern ? BinaryPrimitives.ReadInt32LittleEndian(body.Slice(1, 4)) : body[1];
                    int stride = modern ? 8 : 4;
                    for (int i = 0; i < count && header + i * stride + 4 <= body.Length; i++)
                    {
                        uint code = BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(header + i * stride, 4)) & 0x7FFFFFFFu;
                        if (code != 0) _visibleHandCodes.Add(code);
                    }
                }

                break;
            }

            case DuelMessageId.Damage or DuelMessageId.PayLpCost when body.Length >= 5:
            {
                byte team = (byte)(body[0] & 1);
                int amount = BinaryPrimitives.ReadInt32LittleEndian(body.Slice(1, 4));
                _lp[team] = Math.Max(0, _lp[team] - amount);
                break;
            }

            case DuelMessageId.Recover when body.Length >= 5:
            {
                byte team = (byte)(body[0] & 1);
                _lp[team] += BinaryPrimitives.ReadInt32LittleEndian(body.Slice(1, 4));
                break;
            }

            case DuelMessageId.LpUpdate when body.Length >= 5:
                _lp[body[0] & 1] = Math.Max(0, BinaryPrimitives.ReadInt32LittleEndian(body.Slice(1, 4)));
                break;

            case DuelMessageId.Move when body.Length >= (modern ? 28 : 16):
            {
                uint code = BinaryPrimitives.ReadUInt32LittleEndian(body[..4]);
                byte prevCon = (byte)(body[4] & 1);
                byte prevLoc = body[5];
                int prevSeq = modern ? BinaryPrimitives.ReadInt32LittleEndian(body.Slice(6, 4)) : body[6];
                byte currCon = (byte)((modern ? body[14] : body[8]) & 1);
                byte currLoc = modern ? body[15] : body[9];
                int currSeq = modern ? BinaryPrimitives.ReadInt32LittleEndian(body.Slice(16, 4)) : body[10];
                byte currPos = modern ? (byte)BinaryPrimitives.ReadInt32LittleEndian(body.Slice(20, 4)) : body[11];

                _visibleField.Remove((prevCon, prevLoc, prevSeq));
                if (prevLoc == SeatVisibilityContext.LocationHand && prevCon == LogicalTeamSide && code != 0)
                {
                    _visibleHandCodes.Remove(code);
                }

                if (currLoc is SeatVisibilityContext.LocationMonsterZone or SeatVisibilityContext.LocationSpellZone)
                {
                    _visibleField[(currCon, currLoc, currSeq)] = new VisibleFieldCard(currCon, currLoc, currSeq, code, currPos);
                }
                else if (currLoc == SeatVisibilityContext.LocationHand && !IsObserver && currCon == LogicalTeamSide && code != 0)
                {
                    _visibleHandCodes.Add(code);
                }

                break;
            }

            case DuelMessageId.Win when body.Length >= 2:
                IsDuelEnded = true;
                WinnerTeamSide = body[0] <= 1 ? body[0] : null;
                WinReason = body[1];
                break;
        }
    }
}
