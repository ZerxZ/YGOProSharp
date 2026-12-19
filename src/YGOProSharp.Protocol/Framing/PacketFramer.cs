using System.Buffers.Binary;

namespace YGOProSharp.Protocol.Framing;

/// <summary>
/// 零堆分配 YGO 长度前缀协议帧编解码器（2 字节小端 payload 长度 + 1 字节 packetId + body）。
/// 统一处理截断包与粘包，禁止在业务侧散落重复手写解包器。
/// </summary>
public static class PacketFramer
{
    public const int MaxPacketBodyLength = 65534;

    public static byte[] Encode(byte packetId, ReadOnlySpan<byte> body)
    {
        if (body.Length > MaxPacketBodyLength)
        {
            throw new ArgumentOutOfRangeException(nameof(body), $"Packet body exceeds {MaxPacketBodyLength} bytes.");
        }

        ushort totalPayloadLength = (ushort)(1 + body.Length);
        byte[] frame = new byte[2 + totalPayloadLength];
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(0, 2), totalPayloadLength);
        frame[2] = packetId;
        body.CopyTo(frame.AsSpan(3));
        return frame;
    }

    /// <summary>
    /// 尝试从流式字节缓冲读取一帧完整数据包；半包时返回 false 且 consumedBytes 为 0。
    /// </summary>
    public static bool TryReadFrame(
        ReadOnlySpan<byte> buffer,
        out byte packetId,
        out ReadOnlySpan<byte> body,
        out int consumedBytes)
    {
        packetId = 0;
        body = default;
        consumedBytes = 0;

        if (buffer.Length < 2)
        {
            return false;
        }

        ushort payloadLength = BinaryPrimitives.ReadUInt16LittleEndian(buffer[..2]);
        if (payloadLength == 0)
        {
            throw new InvalidDataException("Invalid zero-length YGO protocol packet.");
        }

        int frameLength = 2 + payloadLength;
        if (buffer.Length < frameLength)
        {
            return false;
        }

        packetId = buffer[2];
        body = buffer.Slice(3, payloadLength - 1);
        consumedBytes = frameLength;
        return true;
    }
}
