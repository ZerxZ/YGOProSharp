using YGOProSharp.Protocol.Framing;
using YGOProSharp.Protocol.Transports;

namespace YGOProSharp.RoomServer.Duel;

/// <summary>
/// 席位传输通道泵（DuelTransportBridge）。
/// 监听每个已绑定席位的 IDuelTransport 上行帧，强制核验传输身份与票据席位一致（严防伪造席位代答），
/// 并将合法应答转交 DuelInstance.TrySubmitRawAnswer 推进对局。
/// </summary>
public sealed class DuelTransportBridge(DuelInstance duel)
{
    private readonly DuelInstance _duel = duel ?? throw new ArgumentNullException(nameof(duel));
    private readonly List<(int SeatIndex, IDuelTransport ServerEnd)> _seatEnds = [];

    public void BindSeat(int seatIndex, IDuelTransport serverEnd)
    {
        ArgumentNullException.ThrowIfNull(serverEnd);
        _duel.AttachSeatTransport(seatIndex, serverEnd);
        _seatEnds.Add((seatIndex, serverEnd));
    }

    public void BindSpectator(IDuelTransport serverEnd)
    {
        ArgumentNullException.ThrowIfNull(serverEnd);
        _duel.AttachSpectatorTransport(serverEnd);
    }

    /// <summary>
    /// 启动对局并并发泵送全部绑定席位的上行应答，直至对局结束、熔断或取消。
    /// </summary>
    public async Task<DuelAdvanceBatch> RunUntilCompletedAsync(CancellationToken cancellationToken = default)
    {
        DuelAdvanceBatch initial = _duel.Start();
        if (initial.IsCompleted || initial.IsFaulted)
        {
            return initial;
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task[] pumps = _seatEnds
            .Select(entry => PumpSeatInboundAsync(entry.SeatIndex, entry.ServerEnd, linkedCts))
            .ToArray();

        await Task.WhenAll(pumps).ConfigureAwait(false);
        return new DuelAdvanceBatch(
            _duel.IsCompleted,
            _duel.IsFaulted,
            _duel.WinnerTeamSide,
            _duel.WinReason,
            _duel.FaultDiagnostic,
            _duel.ActivePrompt);
    }

    private async Task PumpSeatInboundAsync(int boundSeatIndex, IDuelTransport serverEnd, CancellationTokenSource stopCts)
    {
        var rxBuffer = new List<byte>();
        try
        {
            await foreach (ReadOnlyMemory<byte> chunk in serverEnd.ReadFramesAsync(stopCts.Token).ConfigureAwait(false))
            {
                foreach (byte b in chunk.Span) rxBuffer.Add(b);
                while (rxBuffer.Count >= 2)
                {
                    byte[] snap = rxBuffer.ToArray();
                    if (!PacketFramer.TryReadFrame(snap, out byte packetId, out ReadOnlySpan<byte> body, out int consumed))
                    {
                        break;
                    }

                    rxBuffer.RemoveRange(0, consumed);
                    if ((SeatPacketKind)packetId != SeatPacketKind.PromptResponse ||
                        !SeatWirePacketCodec.TryDecodePromptResponse(body, out SeatPromptResponsePacket pkt))
                    {
                        continue;
                    }

                    // 强制绑定身份：绝不信任客户端在票据中自报的席位号
                    if (pkt.Ticket.SeatIndex != boundSeatIndex)
                    {
                        await TrySendRejectionAsync(serverEnd, pkt.Ticket.Sequence, "seat_mismatch").ConfigureAwait(false);
                        continue;
                    }

                    DuelAnswerOutcome outcome = _duel.TrySubmitRawAnswer(
                        pkt.Ticket,
                        pkt.EngineResponse.Span,
                        verifiedSenderSeatIndex: boundSeatIndex);
                    if (outcome.Batch is { IsCompleted: true } or { IsFaulted: true })
                    {
                        await stopCts.CancelAsync().ConfigureAwait(false);
                        return;
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static async ValueTask TrySendRejectionAsync(IDuelTransport serverEnd, ulong seq, string code)
    {
        try
        {
            await serverEnd.SendFrameAsync(SeatWirePacketCodec.EncodePromptRejected(seq, code)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException)
        {
        }
    }
}
