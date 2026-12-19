using System.Buffers.Binary;

namespace YGOProSharp.NativeApi;

// 仅在旧 EDO / KCG 内核未返回素材时使用。宿主的 QUERY_OVERLAY_CARD 只含原始卡密，
// 不足以重建当前等级、效果、状态等动态字段，不能用静态卡库冒充原生查询结果。
internal static class OverlayQuery
{
    internal static byte[] FromHost(ReadOnlySpan<byte> host, uint index, uint flags)
    {
        const uint code = 1, position = 2, overlay = 0x10000, end = 0x80000000;
        if (host.IsEmpty)
            return [];
        if (host.Length < 16 || BinaryPrimitives.ReadUInt32LittleEndian(host[2..]) != overlay)
            throw new InvalidDataException("原生内核返回了无效的素材列表。");
        uint count = BinaryPrimitives.ReadUInt32LittleEndian(host[6..]);
        if (count > (host.Length - 16) / 4 || BinaryPrimitives.ReadUInt16LittleEndian(host) != 8 + count * 4)
            throw new InvalidDataException("原生内核返回的素材数量与数据长度不符。");
        if (index >= count)
            return [];
        if ((flags & ~(code | position | end)) != 0)
            throw new NotSupportedException("当前原生库只能通过宿主查询素材卡密和叠放序号。查询其他字段需要重建或升级原生库。");

        // 与现代线协议一致，补上默认公开标志。旧库无法确认动态可见性时按非公开处理。
        byte[] result = new byte[13 + ((flags & code) != 0 ? 10 : 0) + ((flags & position) != 0 ? 10 : 0)];
        int offset = 0;
        if ((flags & code) != 0)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(result, 8);
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(2), code);
            host.Slice(10 + (int)index * 4, 4).CopyTo(result.AsSpan(6));
            offset += 10;
        }
        if ((flags & position) != 0)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(offset), 8);
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset + 2), position);
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset + 6), index);
            offset += 10;
        }
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(offset), 5);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset + 2), 0x100000);
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(^6), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(^4), end);
        return result;
    }
}
