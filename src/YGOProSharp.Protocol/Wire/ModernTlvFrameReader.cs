using System.Buffers.Binary;

namespace YGOProSharp.Protocol.Wire;

public readonly record struct DecodedDuelMessage(DuelMessageId Id, ReadOnlyMemory<byte> Body);

/// <summary>
/// Modern（EDO / KCG）定长 TLV 核心消息流解析器（4 字节小端 payloadLength + 1 字节 msgId + body）。
/// </summary>
public static class ModernTlvFrameReader
{
    public static IReadOnlyList<DecodedDuelMessage> ParseAll(ReadOnlyMemory<byte> rawBuffer)
    {
        if (rawBuffer.IsEmpty)
        {
            return [];
        }

        var frames = new List<DecodedDuelMessage>();
        int offset = 0;
        ReadOnlySpan<byte> span = rawBuffer.Span;

        while (offset < span.Length)
        {
            if (span.Length - offset < 5)
            {
                throw new InvalidDataException($"Truncated Modern TLV header at byte offset {offset} (remaining: {span.Length - offset}).");
            }

            uint length = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(offset, 4));
            if (length == 0 || length > (uint)(span.Length - offset - 4))
            {
                throw new InvalidDataException($"Invalid Modern TLV payload length {length} at offset {offset}.");
            }

            var messageId = (DuelMessageId)span[offset + 4];
            int bodyLength = (int)length - 1;
            ReadOnlyMemory<byte> body = rawBuffer.Slice(offset + 5, bodyLength);
            frames.Add(new DecodedDuelMessage(messageId, body));
            offset += 4 + (int)length;
        }

        return frames;
    }
}
