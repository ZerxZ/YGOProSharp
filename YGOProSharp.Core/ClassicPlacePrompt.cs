using System.Buffers.Binary;
using System.Numerics;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.Core;

/// <summary>Classic 选格和禁用区域。位号相对询问者，响应中的玩家号则是决斗方的绝对编号。</summary>
public readonly record struct ClassicPlacePrompt(byte Player, int Count, uint Available)
{
    private const int BodySize = 6;
    private const int MaxZones = 64 / 3; // 每格三个字节，响应上限为 64 字节。
    private const uint ZoneMask = 0xff7fff7f; // 双方怪兽区都没有序号 7。
    private const uint LeftExtra = (1u << 5) | (1u << 22);
    private const uint RightExtra = (1u << 6) | (1u << 21);

    public bool Cancelable => Count == 0;
    public int Required => Cancelable ? 1 : Count;

    public static ClassicPlacePrompt Read(CoreMessageReader reader) => Decode(reader.ReadSpan(BodySize));

    public static bool TryRead(BinaryReader reader, out ClassicPlacePrompt prompt)
    {
        Span<byte> body = stackalloc byte[BodySize];
        if (reader.BaseStream.ReadAtLeast(body, BodySize, throwOnEndOfStream: false) == BodySize)
        {
            var parsed = Decode(body);
            if (parsed.Player <= 1 && (parsed.Cancelable || parsed.Pick() != 0))
            {
                prompt = parsed;
                return true;
            }
        }
        prompt = default;
        return false;
    }

    private static ClassicPlacePrompt Decode(ReadOnlySpan<byte> body) =>
        new(body[0], body[1], ~BinaryPrimitives.ReadUInt32LittleEndian(body[2..]) & ZoneMask);

    public bool Allows(uint selected) => Player <= 1 && (selected == 0 ? Cancelable :
        Required is > 0 and <= MaxZones && BitOperations.PopCount(selected) == Required
        && (selected & ~(Available & ZoneMask)) == 0
        && (selected & LeftExtra) != LeftExtra && (selected & RightExtra) != RightExtra);

    /// <summary>优先使用指定的位号，再按协议顺序补齐。无法凑齐时返回 0，绝不发送部分答案。</summary>
    public uint Pick(ReadOnlySpan<int> priority = default)
    {
        if (Required is < 1 or > MaxZones || Player > 1)
            return 0;
        uint remaining = Available & ZoneMask;
        uint result = 0;
        int needed = Required;
        foreach (int index in priority)
        {
            if ((uint)index < 32 && Take(1u << index))
                return result;
        }
        while (remaining != 0)
            if (Take(1u << BitOperations.TrailingZeroCount(remaining)))
                return result;
        return 0;

        bool Take(uint bit)
        {
            if ((remaining & bit) == 0)
                return false;
            result |= bit;
            remaining &= ~bit;
            if ((bit & LeftExtra) != 0)
                remaining &= ~LeftExtra;
            if ((bit & RightExtra) != 0)
                remaining &= ~RightExtra;
            return --needed == 0;
        }
    }

    public byte[] EncodeResponse(uint selected)
    {
        if (!Allows(selected))
            throw new ArgumentException("选格数量、可用位置或额外怪兽区冲突。", nameof(selected));
        if (selected == 0)
            return [Player, 0, 0xff];

        byte[] response = new byte[Required * 3];
        int offset = 0;
        while (selected != 0)
        {
            int index = BitOperations.TrailingZeroCount(selected);
            WriteZone(response.AsSpan(offset), index);
            offset += 3;
            selected &= selected - 1;
        }
        return response;
    }

    /// <summary>保留手动选择的先后顺序。下标是协议位号，不是菜单序号。</summary>
    public bool TryEncodeOrdered(ReadOnlySpan<int> indices, out byte[] response)
    {
        response = [];
        if (indices.Length != Required)
            return false;
        uint selected = 0;
        foreach (int index in indices)
        {
            if ((uint)index >= 32)
                return false;
            selected |= 1u << index;
        }
        if (!Allows(selected))
            return false;
        response = new byte[indices.Length * 3];
        for (int i = 0; i < indices.Length; i++)
            WriteZone(response.AsSpan(i * 3), indices[i]);
        return true;
    }

    public (byte Controller, CardLocation Location, byte Sequence) GetZone(int index)
    {
        if ((uint)index >= 32 || (Available & ZoneMask & (1u << index)) == 0)
            throw new ArgumentOutOfRangeException(nameof(index));
        return ((byte)(Player ^ (index >> 4)), (index & 8) == 0 ? CardLocation.MonsterZone : CardLocation.SpellZone,
            (byte)(index & 7));
    }

    private void WriteZone(Span<byte> target, int index)
    {
        var zone = GetZone(index);
        target[0] = zone.Controller;
        target[1] = (byte)zone.Location;
        target[2] = zone.Sequence;
    }
}
