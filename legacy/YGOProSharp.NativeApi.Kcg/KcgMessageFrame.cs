using System.Buffers.Binary;

namespace YGOProSharp.NativeApi.Kcg;

/// <summary>
/// 对应 KCG <c>OCG_DuelGetMessage</c> 中单条消息帧（[uint32 length][byte msgType][payload...]）。
/// </summary>
public readonly record struct KcgMessageFrame(KcgMessageType MessageType, byte[] RawPayload)
{
    /// <summary>
    /// 解析 KCG 长度前缀分帧缓冲区为消息列表。
    /// </summary>
    public static IReadOnlyList<KcgMessageFrame> ParseFrames(ReadOnlySpan<byte> buffer)
    {
        if (buffer.IsEmpty)
            return [];

        List<KcgMessageFrame> frames = new();
        int offset = 0;
        while (offset + 4 <= buffer.Length)
        {
            uint len = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(offset, 4));
            offset += 4;
            if (len == 0 || len > (uint)(buffer.Length - offset))
                break;

            ReadOnlySpan<byte> slice = buffer.Slice(offset, (int)len);
            frames.Add(new KcgMessageFrame((KcgMessageType)slice[0], slice.ToArray()));
            offset += (int)len;
        }

        return frames;
    }
}
