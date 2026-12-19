using System.Buffers.Binary;
using YGOProSharp.Contracts.Engines;

namespace YGOProSharp.Protocol.FogOfWar;

/// <summary>
/// 场面、牌堆与连锁类公开/半公开事件的卡密与物理序号脱敏辅助器（供 SeatViewProjector 内部调用）。
/// </summary>
internal static class SeatViewBoardEventSanitizer
{
    private const uint ClassicPublicCardBit = 0x80000000u;

    public static byte[] MaskLeadingCardCode(ReadOnlySpan<byte> body, int minLength)
    {
        if (body.Length < minLength)
        {
            throw new InvalidDataException("Truncated card message payload.");
        }

        byte[] copy = body.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(0, 4), 0u);
        return copy;
    }

    public static byte[] MaskSpSummoning(ReadOnlySpan<byte> body, DuelWireFormat wireFormat, SeatVisibilityContext viewer)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int minLen = modern ? 14 : 8;
        if (body.Length < minLen)
        {
            throw new InvalidDataException("Truncated MSG_SPSUMMONING payload.");
        }

        byte controller = body[4];
        byte location = body[5];
        byte position = modern ? (byte)BinaryPrimitives.ReadInt32LittleEndian(body.Slice(10, 4)) : body[7];
        return viewer.CanSeeCardIdentity(controller, location, position)
            ? body.ToArray()
            : MaskLeadingCardCode(body, minLen);
    }

    public static byte[] MaskPosChange(ReadOnlySpan<byte> body, SeatVisibilityContext viewer)
    {
        if (body.Length < 9)
        {
            throw new InvalidDataException("Truncated MSG_POS_CHANGE payload.");
        }

        byte controller = body[4];
        byte location = body[5];
        byte prevPos = body[7];
        byte currPos = body[8];
        bool bothHidden = (prevPos & SeatVisibilityContext.PositionFaceUpMask) == 0
            && (currPos & SeatVisibilityContext.PositionFaceUpMask) == 0;

        if (bothHidden && !viewer.CanSeeCardIdentity(controller, location, currPos))
        {
            return MaskLeadingCardCode(body, 9);
        }

        return body.ToArray();
    }

    public static byte[] MaskSwap(ReadOnlySpan<byte> body, DuelWireFormat wireFormat, SeatVisibilityContext viewer)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int minLen = modern ? 28 : 16;
        if (body.Length < minLen)
        {
            throw new InvalidDataException("Truncated MSG_SWAP payload.");
        }

        byte[] copy = body.ToArray();
        int secondOffset = modern ? 14 : 8;
        int[] cardOffsets = [0, secondOffset];

        foreach (int off in cardOffsets)
        {
            byte con = copy[off + 4];
            byte loc = copy[off + 5];
            byte pos = modern ? (byte)BinaryPrimitives.ReadInt32LittleEndian(copy.AsSpan(off + 10, 4)) : copy[off + 7];
            if (!viewer.CanSeeCardIdentity(con, loc, pos))
            {
                BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(off, 4), 0u);
            }
        }

        return copy;
    }

    public static byte[] MaskDeckTop(ReadOnlySpan<byte> body, DuelWireFormat wireFormat)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int minLen = modern ? 13 : 6;
        if (body.Length < minLen)
        {
            throw new InvalidDataException("Truncated MSG_DECK_TOP payload.");
        }

        byte[] copy = body.ToArray();
        if (modern)
        {
            uint pos = BinaryPrimitives.ReadUInt32LittleEndian(copy.AsSpan(9, 4));
            if ((pos & SeatVisibilityContext.PositionFaceUpMask) == 0)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(5, 4), 0u);
            }
        }
        else
        {
            uint rawCode = BinaryPrimitives.ReadUInt32LittleEndian(copy.AsSpan(2, 4));
            if ((rawCode & ClassicPublicCardBit) == 0)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(2, 4), 0u);
            }
        }

        return copy;
    }

    public static byte[] SanitizeExcavatedTopCards(ReadOnlySpan<byte> body, DuelWireFormat wireFormat)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int headerLen = modern ? 5 : 2;
        int stride = modern ? 10 : 7;
        if (body.Length < headerLen)
        {
            throw new InvalidDataException("Truncated confirm-top payload.");
        }

        int count = modern ? BinaryPrimitives.ReadInt32LittleEndian(body.Slice(1, 4)) : body[1];
        if (count < 0 || body.Length < headerLen + count * stride)
        {
            throw new InvalidDataException("Truncated confirm-top entries.");
        }

        byte[] copy = body.ToArray();
        for (int i = 0; i < count; i++)
        {
            int itemOff = headerLen + i * stride;
            byte loc = copy[itemOff + 5];
            if ((loc & SeatVisibilityContext.LocationDeck) != 0)
            {
                if (modern) BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(itemOff + 6, 4), 0);
                else copy[itemOff + 6] = 0;
            }
        }

        return copy;
    }

    public static byte[] SanitizeChaining(ReadOnlySpan<byte> body, DuelWireFormat wireFormat)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int minLen = modern ? 30 : 16;
        if (body.Length < minLen)
        {
            throw new InvalidDataException("Truncated MSG_CHAINING payload.");
        }

        byte[] copy = body.ToArray();
        if ((copy[5] & SeatVisibilityContext.LocationDeck) != 0)
        {
            if (modern) BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(6, 4), 0);
            else copy[6] = 0;
        }

        int trigLocOff = modern ? 15 : 9;
        if ((copy[trigLocOff] & SeatVisibilityContext.LocationDeck) != 0)
        {
            if (modern) BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(16, 4), 0);
            else copy[10] = 0;
        }

        return copy;
    }

    public static byte[] SanitizeRandomSelected(ReadOnlySpan<byte> body, DuelWireFormat wireFormat, SeatVisibilityContext viewer)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int headerLen = modern ? 5 : 2;
        int stride = modern ? 10 : 4;
        if (body.Length < headerLen)
        {
            throw new InvalidDataException("Truncated MSG_RANDOM_SELECTED payload.");
        }

        int count = modern ? BinaryPrimitives.ReadInt32LittleEndian(body.Slice(1, 4)) : body[1];
        if (count < 0 || body.Length < headerLen + count * stride)
        {
            throw new InvalidDataException("Truncated MSG_RANDOM_SELECTED entries.");
        }

        byte[] copy = body.ToArray();
        for (int i = 0; i < count; i++)
        {
            int off = headerLen + i * stride;
            byte con = copy[off];
            byte loc = copy[off + 1];
            byte pos = modern ? (byte)BinaryPrimitives.ReadInt32LittleEndian(copy.AsSpan(off + 6, 4)) : copy[off + 3];
            bool scrubSeq = (loc & SeatVisibilityContext.LocationDeck) != 0
                || ((loc & SeatVisibilityContext.LocationHand) != 0 && !viewer.CanSeeCardIdentity(con, loc, pos));
            if (scrubSeq)
            {
                if (modern) BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(off + 2, 4), 0);
                else copy[off + 2] = 0;
            }
        }

        return copy;
    }

    public static byte[] SanitizeBecomeTarget(ReadOnlySpan<byte> body, DuelWireFormat wireFormat)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int headerLen = modern ? 4 : 1;
        int stride = modern ? 10 : 4;
        if (body.Length < headerLen)
        {
            throw new InvalidDataException("Truncated MSG_BECOME_TARGET payload.");
        }

        int count = modern ? BinaryPrimitives.ReadInt32LittleEndian(body[..4]) : body[0];
        if (count < 0 || body.Length < headerLen + count * stride)
        {
            throw new InvalidDataException("Truncated MSG_BECOME_TARGET entries.");
        }

        byte[] copy = body.ToArray();
        for (int i = 0; i < count; i++)
        {
            int off = headerLen + i * stride;
            if ((copy[off + 1] & SeatVisibilityContext.LocationDeck) != 0)
            {
                if (modern) BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(off + 2, 4), 0);
                else copy[off + 2] = 0;
            }
        }

        return copy;
    }

    public static byte[]? ProjectCardHint(ReadOnlySpan<byte> body, DuelWireFormat wireFormat, SeatVisibilityContext viewer)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int minLen = modern ? 19 : 9;
        if (body.Length < minLen)
        {
            throw new InvalidDataException("Truncated MSG_CARD_HINT payload.");
        }

        byte con = body[0];
        byte loc = body[1];
        byte pos = modern ? (byte)BinaryPrimitives.ReadInt32LittleEndian(body.Slice(6, 4)) : body[3];
        return viewer.CanSeeCardIdentity(con, loc, pos) ? body.ToArray() : null;
    }

    public static byte[] SanitizeReloadField(ReadOnlySpan<byte> body, DuelWireFormat wireFormat, SeatVisibilityContext viewer)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        byte[] copy = body.ToArray();
        Span<byte> span = copy;
        int pos = modern ? 4 : 1;
        if (span.Length < pos)
        {
            throw new InvalidDataException("Truncated MSG_RELOAD_FIELD header.");
        }

        for (int p = 0; p < 2; p++)
        {
            RequireMinLength(span, pos + 4);
            pos += 4; // lp
            for (int m = 0; m < 7; m++)
            {
                RequireMinLength(span, pos + 1);
                int occupiedBytes = modern ? 6 : 3;
                pos += span[pos] != 0 ? occupiedBytes : 1;
                RequireMinLength(span, pos);
            }

            for (int sz = 0; sz < 8; sz++)
            {
                RequireMinLength(span, pos + 1);
                int occupiedBytes = modern ? 6 : 2;
                pos += span[pos] != 0 ? occupiedBytes : 1;
                RequireMinLength(span, pos);
            }

            int pilesBytes = modern ? 24 : 6;
            RequireMinLength(span, pos + pilesBytes);
            pos += pilesBytes;
        }

        int countSize = modern ? 4 : 1;
        RequireMinLength(span, pos + countSize);
        int chainCount = modern ? BinaryPrimitives.ReadInt32LittleEndian(span.Slice(pos, 4)) : span[pos];
        pos += countSize;

        int chainStride = modern ? 28 : 15;
        if (chainCount < 0 || span.Length < pos + chainCount * chainStride)
        {
            throw new InvalidDataException("Truncated MSG_RELOAD_FIELD chain entries.");
        }

        for (int i = 0; i < chainCount; i++)
        {
            Span<byte> item = span.Slice(pos + i * chainStride, chainStride);
            byte con = item[4];
            byte loc = item[5];
            byte cardPos = modern ? (byte)BinaryPrimitives.ReadInt32LittleEndian(item.Slice(10, 4)) : item[7];

            if ((loc & SeatVisibilityContext.LocationDeck) != 0)
            {
                if (modern) BinaryPrimitives.WriteInt32LittleEndian(item.Slice(6, 4), 0);
                else item[6] = 0;
            }

            int trigLocOff = modern ? 15 : 9;
            if ((item[trigLocOff] & SeatVisibilityContext.LocationDeck) != 0)
            {
                if (modern) BinaryPrimitives.WriteInt32LittleEndian(item.Slice(16, 4), 0);
                else item[10] = 0;
            }

            if (!viewer.CanSeeCardIdentity(con, loc, cardPos))
            {
                BinaryPrimitives.WriteUInt32LittleEndian(item[..4], 0u);
                if (modern) BinaryPrimitives.WriteUInt64LittleEndian(item.Slice(20, 8), 0UL);
                else BinaryPrimitives.WriteUInt32LittleEndian(item.Slice(11, 4), 0u);
            }
        }

        return copy;
    }

    private static void RequireMinLength(ReadOnlySpan<byte> span, int required)
    {
        if (span.Length < required)
        {
            throw new InvalidDataException("Truncated MSG_RELOAD_FIELD payload.");
        }
    }
}
