using System.Buffers.Binary;
using System.Text;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Protocol.Framing;

/// <summary>
/// 席位传输层二进制信封类型。
/// RoomServer 与 SeatProtocolClient（单机玩家 / 声明式 Bot / MCP 席位桥）统一经由此编解码器通过 IDuelTransport 交换帧。
/// </summary>
public enum SeatPacketKind : byte
{
    DuelEvent = 0x01,
    PromptIssued = 0x02,
    PromptResponse = 0x03,
    DuelEnded = 0x04,
    PromptRejected = 0x05,
}

public readonly record struct SeatDuelEventPacket(
    DuelWireFormat WireFormat,
    DuelMessageId MessageId,
    ReadOnlyMemory<byte> SanitizedBody);

public readonly record struct SeatPromptIssuedPacket(
    PromptTicket Ticket,
    DuelWireFormat WireFormat,
    ReadOnlyMemory<byte> SanitizedBody);

public readonly record struct SeatPromptResponsePacket(
    PromptTicket Ticket,
    ReadOnlyMemory<byte> EngineResponse);

public readonly record struct SeatDuelEndedPacket(
    byte? WinnerTeamSide,
    byte WinReason);

public readonly record struct SeatPromptRejectedPacket(
    ulong Sequence,
    string ErrorCode);

/// <summary>
/// 席位协议帧编解码器，复用 PacketFramer 长度前缀，实现零全局单例的全双工帧通信。
/// </summary>
public static class SeatWirePacketCodec
{
    private const int TicketHeaderLength = 16 + 4 + 8 + 1;

    public static byte[] EncodeDuelEvent(DuelWireFormat wireFormat, DuelMessageId messageId, ReadOnlySpan<byte> sanitizedBody)
    {
        byte[] payload = new byte[2 + sanitizedBody.Length];
        payload[0] = (byte)wireFormat;
        payload[1] = (byte)messageId;
        sanitizedBody.CopyTo(payload.AsSpan(2));
        return PacketFramer.Encode((byte)SeatPacketKind.DuelEvent, payload);
    }

    public static bool TryDecodeDuelEvent(ReadOnlySpan<byte> body, out SeatDuelEventPacket packet)
    {
        packet = default;
        if (body.Length < 2) return false;
        packet = new SeatDuelEventPacket((DuelWireFormat)body[0], (DuelMessageId)body[1], body[2..].ToArray());
        return true;
    }

    public static byte[] EncodePromptIssued(PromptTicket ticket, DuelWireFormat wireFormat, ReadOnlySpan<byte> sanitizedPromptBody)
    {
        byte[] payload = new byte[TicketHeaderLength + 1 + sanitizedPromptBody.Length];
        WriteTicket(payload.AsSpan(0, TicketHeaderLength), ticket);
        payload[TicketHeaderLength] = (byte)wireFormat;
        sanitizedPromptBody.CopyTo(payload.AsSpan(TicketHeaderLength + 1));
        return PacketFramer.Encode((byte)SeatPacketKind.PromptIssued, payload);
    }

    public static bool TryDecodePromptIssued(ReadOnlySpan<byte> body, out SeatPromptIssuedPacket packet)
    {
        packet = default;
        if (body.Length < TicketHeaderLength + 1) return false;
        PromptTicket ticket = ReadTicket(body[..TicketHeaderLength]);
        var wireFormat = (DuelWireFormat)body[TicketHeaderLength];
        packet = new SeatPromptIssuedPacket(ticket, wireFormat, body[(TicketHeaderLength + 1)..].ToArray());
        return true;
    }

    public static byte[] EncodePromptResponse(PromptTicket ticket, ReadOnlySpan<byte> engineResponse)
    {
        byte[] payload = new byte[TicketHeaderLength + engineResponse.Length];
        WriteTicket(payload.AsSpan(0, TicketHeaderLength), ticket);
        engineResponse.CopyTo(payload.AsSpan(TicketHeaderLength));
        return PacketFramer.Encode((byte)SeatPacketKind.PromptResponse, payload);
    }

    public static bool TryDecodePromptResponse(ReadOnlySpan<byte> body, out SeatPromptResponsePacket packet)
    {
        packet = default;
        if (body.Length < TicketHeaderLength) return false;
        PromptTicket ticket = ReadTicket(body[..TicketHeaderLength]);
        packet = new SeatPromptResponsePacket(ticket, body[TicketHeaderLength..].ToArray());
        return true;
    }

    public static byte[] EncodeDuelEnded(byte? winnerTeamSide, byte winReason)
    {
        Span<byte> payload = [winnerTeamSide ?? (byte)0xFF, winReason];
        return PacketFramer.Encode((byte)SeatPacketKind.DuelEnded, payload);
    }

    public static bool TryDecodeDuelEnded(ReadOnlySpan<byte> body, out SeatDuelEndedPacket packet)
    {
        packet = default;
        if (body.Length < 2) return false;
        byte? winner = body[0] <= 1 ? body[0] : null;
        packet = new SeatDuelEndedPacket(winner, body[1]);
        return true;
    }

    public static byte[] EncodePromptRejected(ulong sequence, string errorCode)
    {
        byte[] codeBytes = Encoding.UTF8.GetBytes(errorCode);
        byte[] payload = new byte[8 + codeBytes.Length];
        BinaryPrimitives.WriteUInt64LittleEndian(payload.AsSpan(0, 8), sequence);
        codeBytes.CopyTo(payload.AsSpan(8));
        return PacketFramer.Encode((byte)SeatPacketKind.PromptRejected, payload);
    }

    public static bool TryDecodePromptRejected(ReadOnlySpan<byte> body, out SeatPromptRejectedPacket packet)
    {
        packet = default;
        if (body.Length < 8) return false;
        ulong seq = BinaryPrimitives.ReadUInt64LittleEndian(body[..8]);
        string code = Encoding.UTF8.GetString(body[8..]);
        packet = new SeatPromptRejectedPacket(seq, code);
        return true;
    }

    private static void WriteTicket(Span<byte> dest, PromptTicket ticket)
    {
        ticket.SessionId.TryWriteBytes(dest[..16]);
        BinaryPrimitives.WriteInt32LittleEndian(dest.Slice(16, 4), ticket.SeatIndex);
        BinaryPrimitives.WriteUInt64LittleEndian(dest.Slice(20, 8), ticket.Sequence);
        dest[28] = ticket.PromptType;
    }

    private static PromptTicket ReadTicket(ReadOnlySpan<byte> src)
    {
        var sessionId = new Guid(src[..16]);
        int seatIndex = BinaryPrimitives.ReadInt32LittleEndian(src.Slice(16, 4));
        ulong sequence = BinaryPrimitives.ReadUInt64LittleEndian(src.Slice(20, 8));
        byte promptType = src[28];
        return new PromptTicket(sessionId, seatIndex, sequence, promptType);
    }
}
