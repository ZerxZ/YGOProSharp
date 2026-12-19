using System.Buffers.Binary;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Protocol.FogOfWar;

/// <summary>
/// 玩家询问内部对手暗牌与效果描述脱敏器。
/// 即使某席位是当前合法应答者，询问列表中的对手里侧卡/牌堆卡也必须同步抹零 Code、Description（因其编码了 code&lt;&lt;4）以及牌堆物理下标；
/// 同时保留对手场上表侧公开共享效果（如 EFFECT_FLAG_BOTH_SIDE 场地/永续效果）的正常展示。
/// </summary>
public static class PromptPayloadSanitizer
{
    private const byte ModernClientModeHiddenSet = 2;

    public static byte[] SanitizeForRecipient(
        DuelMessageId id,
        ReadOnlySpan<byte> body,
        DuelWireFormat format,
        byte recipientSide,
        Func<byte, byte, int, byte>? resolveCardPosition = null)
    {
        bool modern = format == DuelWireFormat.ModernTlv;
        return id switch
        {
            DuelMessageId.SelectChain => SanitizeSelectChain(body, modern, recipientSide),
            DuelMessageId.SelectBattleCmd => SanitizeSelectBattleCmd(body, modern, recipientSide, resolveCardPosition),
            DuelMessageId.SelectIdleCmd => SanitizeSelectIdleCmd(body, modern, recipientSide, resolveCardPosition),
            DuelMessageId.SelectCard or DuelMessageId.SelectTribute =>
                SanitizeSelectCardLike(body, modern, recipientSide, isTribute: id == DuelMessageId.SelectTribute, resolveCardPosition),
            DuelMessageId.SelectUnselectCard => SanitizeSelectUnselect(body, modern, recipientSide),
            DuelMessageId.SelectSum => SanitizeSelectSum(body, modern, recipientSide, resolveCardPosition),
            _ => body.ToArray(),
        };
    }

    private static bool ShouldHideFromPromptRecipient(byte recipientSide, byte controller, byte location, int positionOrSubSeq)
    {
        if (controller == recipientSide)
        {
            return false;
        }

        if ((location & (SeatVisibilityContext.LocationOverlay | SeatVisibilityContext.LocationGrave)) != 0)
        {
            return false;
        }

        if ((location & SeatVisibilityContext.LocationDeck) != 0)
        {
            return true;
        }

        if ((location & SeatVisibilityContext.LocationHand) != 0)
        {
            return (positionOrSubSeq & SeatVisibilityContext.PositionFaceUpMask) == 0;
        }

        return (positionOrSubSeq & SeatVisibilityContext.PositionFaceDownMask) != 0;
    }

    private static byte ResolveActivatableEffectPosition(
        byte controller,
        byte location,
        int sequence,
        bool modern,
        byte modernClientMode,
        Func<byte, byte, int, byte>? resolveCardPosition)
    {
        if (resolveCardPosition is not null)
        {
            return resolveCardPosition(controller, location, sequence);
        }

        bool isOnField = (location & (SeatVisibilityContext.LocationMonsterZone | SeatVisibilityContext.LocationSpellZone)) != 0;
        if (isOnField)
        {
            return modern && modernClientMode == ModernClientModeHiddenSet
                ? SeatVisibilityContext.PositionFaceDownMask
                : SeatVisibilityContext.PositionFaceUpMask;
        }

        return SeatVisibilityContext.PositionFaceDownMask;
    }

    private static byte[] SanitizeSelectChain(ReadOnlySpan<byte> body, bool modern, byte recipientSide)
    {
        byte[] copy = body.ToArray();
        Span<byte> span = copy;

        int headerLen = modern ? 15 : 11;
        if (span.Length < headerLen)
        {
            throw new InvalidDataException("Truncated MSG_SELECT_CHAIN header.");
        }

        int count = modern ? BinaryPrimitives.ReadInt32LittleEndian(span.Slice(11, 4)) : span[1];
        int stride = modern ? 23 : 14;
        if (count < 0 || span.Length < headerLen + count * stride)
        {
            throw new InvalidDataException("Truncated MSG_SELECT_CHAIN entries.");
        }

        for (int i = 0; i < count; i++)
        {
            Span<byte> item = span.Slice(headerLen + i * stride, stride);
            int codeOff = modern ? 0 : 2;
            byte con = item[codeOff + 4];
            byte loc = item[codeOff + 5];
            int subSeq = modern ? BinaryPrimitives.ReadInt32LittleEndian(item.Slice(codeOff + 10, 4)) : item[codeOff + 7];

            if ((loc & SeatVisibilityContext.LocationDeck) != 0)
            {
                if (modern) BinaryPrimitives.WriteInt32LittleEndian(item.Slice(codeOff + 6, 4), 0);
                else item[codeOff + 6] = 0;
            }

            if (ShouldHideFromPromptRecipient(recipientSide, con, loc, subSeq))
            {
                BinaryPrimitives.WriteUInt32LittleEndian(item.Slice(codeOff, 4), 0u);
                if (modern) BinaryPrimitives.WriteUInt64LittleEndian(item.Slice(codeOff + 14, 8), 0UL);
                else BinaryPrimitives.WriteUInt32LittleEndian(item.Slice(codeOff + 8, 4), 0u);
            }
        }

        return copy;
    }

    private static byte[] SanitizeSelectBattleCmd(
        ReadOnlySpan<byte> body,
        bool modern,
        byte recipientSide,
        Func<byte, byte, int, byte>? resolveCardPosition)
    {
        byte[] copy = body.ToArray();
        Span<byte> span = copy;
        int pos = 1;
        SanitizeActivatableCommandList(span, ref pos, modern, recipientSide, resolveCardPosition);
        return copy;
    }

    private static byte[] SanitizeSelectIdleCmd(
        ReadOnlySpan<byte> body,
        bool modern,
        byte recipientSide,
        Func<byte, byte, int, byte>? resolveCardPosition)
    {
        byte[] copy = body.ToArray();
        Span<byte> span = copy;
        int pos = 1;
        int countSize = modern ? 4 : 1;
        int[] actionStrides = modern ? [10, 10, 7, 10, 10] : [7, 7, 7, 7, 7];

        foreach (int stride in actionStrides)
        {
            if (span.Length < pos + countSize)
            {
                throw new InvalidDataException("Truncated MSG_SELECT_IDLECMD header.");
            }

            int cnt = modern ? BinaryPrimitives.ReadInt32LittleEndian(span.Slice(pos, 4)) : span[pos];
            pos += countSize + checked(cnt * stride);
            if (cnt < 0 || span.Length < pos)
            {
                throw new InvalidDataException("Truncated MSG_SELECT_IDLECMD action list.");
            }
        }

        SanitizeActivatableCommandList(span, ref pos, modern, recipientSide, resolveCardPosition);
        return copy;
    }

    private static void SanitizeActivatableCommandList(
        Span<byte> span,
        ref int pos,
        bool modern,
        byte recipientSide,
        Func<byte, byte, int, byte>? resolveCardPosition)
    {
        int countSize = modern ? 4 : 1;
        if (span.Length < pos + countSize)
        {
            throw new InvalidDataException("Truncated activatable command count.");
        }

        int actCount = modern ? BinaryPrimitives.ReadInt32LittleEndian(span.Slice(pos, 4)) : span[pos];
        pos += countSize;
        int actStride = modern ? 19 : 11;
        if (actCount < 0 || span.Length < pos + actCount * actStride)
        {
            throw new InvalidDataException("Truncated activatable command entries.");
        }

        for (int i = 0; i < actCount; i++)
        {
            Span<byte> item = span.Slice(pos + i * actStride, actStride);
            byte con = item[4];
            byte loc = item[5];
            int seq = modern ? BinaryPrimitives.ReadInt32LittleEndian(item.Slice(6, 4)) : item[6];
            if ((loc & SeatVisibilityContext.LocationDeck) != 0)
            {
                if (modern) BinaryPrimitives.WriteInt32LittleEndian(item.Slice(6, 4), 0);
                else item[6] = 0;
            }

            byte clientMode = modern ? item[18] : (byte)0;
            byte effectivePos = ResolveActivatableEffectPosition(con, loc, seq, modern, clientMode, resolveCardPosition);
            if (ShouldHideFromPromptRecipient(recipientSide, con, loc, effectivePos))
            {
                BinaryPrimitives.WriteUInt32LittleEndian(item[..4], 0u);
                if (modern) BinaryPrimitives.WriteUInt64LittleEndian(item.Slice(10, 8), 0UL);
                else BinaryPrimitives.WriteUInt32LittleEndian(item.Slice(7, 4), 0u);
            }
        }

        pos += actCount * actStride;
    }

    private static byte[] SanitizeSelectCardLike(
        ReadOnlySpan<byte> body,
        bool modern,
        byte recipientSide,
        bool isTribute,
        Func<byte, byte, int, byte>? resolveCardPosition)
    {
        byte[] copy = body.ToArray();
        Span<byte> span = copy;
        int countPos = modern ? 10 : 4;
        int offset = modern ? 14 : 5;
        int count = modern ? BinaryPrimitives.ReadInt32LittleEndian(span.Slice(countPos, 4)) : span[countPos];
        SanitizeCardCandidateSlice(span, ref offset, count, modern, recipientSide, isTribute, resolveCardPosition);
        return copy;
    }

    private static byte[] SanitizeSelectUnselect(ReadOnlySpan<byte> body, bool modern, byte recipientSide)
    {
        byte[] copy = body.ToArray();
        Span<byte> span = copy;
        int offset = modern ? 11 : 5;
        int c1 = modern ? BinaryPrimitives.ReadInt32LittleEndian(span.Slice(offset, 4)) : span[offset];
        offset += modern ? 4 : 1;
        SanitizeCardCandidateSlice(span, ref offset, c1, modern, recipientSide, isTribute: false, resolveCardPosition: null);

        int c2 = modern ? BinaryPrimitives.ReadInt32LittleEndian(span.Slice(offset, 4)) : span[offset];
        offset += modern ? 4 : 1;
        SanitizeCardCandidateSlice(span, ref offset, c2, modern, recipientSide, isTribute: false, resolveCardPosition: null);
        return copy;
    }

    private static byte[] SanitizeSelectSum(
        ReadOnlySpan<byte> body,
        bool modern,
        byte recipientSide,
        Func<byte, byte, int, byte>? resolveCardPosition)
    {
        byte[] copy = body.ToArray();
        Span<byte> span = copy;
        int offset = modern ? 14 : 8;
        int stride = modern ? 14 : 11;

        for (int g = 0; g < 2; g++)
        {
            int count = modern ? BinaryPrimitives.ReadInt32LittleEndian(span.Slice(offset, 4)) : span[offset];
            offset += modern ? 4 : 1;
            for (int i = 0; i < count; i++)
            {
                Span<byte> item = span.Slice(offset + i * stride, stride);
                byte con = item[4];
                byte loc = item[5];
                int seq = modern ? BinaryPrimitives.ReadInt32LittleEndian(item.Slice(6, 4)) : item[6];
                if ((loc & SeatVisibilityContext.LocationDeck) != 0)
                {
                    if (modern) BinaryPrimitives.WriteInt32LittleEndian(item.Slice(6, 4), 0);
                    else item[6] = 0;
                }

                byte effectivePos = resolveCardPosition?.Invoke(con, loc, seq) ?? SeatVisibilityContext.PositionFaceDownMask;
                if (ShouldHideFromPromptRecipient(recipientSide, con, loc, effectivePos))
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(item[..4], 0u);
                }
            }

            offset += count * stride;
        }

        return copy;
    }

    private static void SanitizeCardCandidateSlice(
        Span<byte> span,
        ref int offset,
        int count,
        bool modern,
        byte recipientSide,
        bool isTribute,
        Func<byte, byte, int, byte>? resolveCardPosition)
    {
        int stride = modern ? (isTribute ? 11 : 14) : 8;
        for (int i = 0; i < count; i++)
        {
            Span<byte> item = span.Slice(offset + i * stride, stride);
            byte con = item[4];
            byte loc = item[5];
            int seq = modern ? BinaryPrimitives.ReadInt32LittleEndian(item.Slice(6, 4)) : item[6];
            int posField = isTribute
                ? (resolveCardPosition?.Invoke(con, loc, seq) ?? SeatVisibilityContext.PositionFaceDownMask)
                : (modern ? BinaryPrimitives.ReadInt32LittleEndian(item.Slice(10, 4)) : item[7]);

            if ((loc & SeatVisibilityContext.LocationDeck) != 0)
            {
                if (modern) BinaryPrimitives.WriteInt32LittleEndian(item.Slice(6, 4), 0);
                else item[6] = 0;
            }

            if (ShouldHideFromPromptRecipient(recipientSide, con, loc, posField))
            {
                BinaryPrimitives.WriteUInt32LittleEndian(item[..4], 0u);
            }
        }

        offset += count * stride;
    }
}
