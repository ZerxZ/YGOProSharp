using System.Buffers.Binary;
using YGOProSharp.Contracts.Engines;

namespace YGOProSharp.Protocol.FogOfWar;

/// <summary>
/// MSG_UPDATE_DATA / MSG_UPDATE_CARD 查询载荷脱敏器（同时支持 Classic 定长位掩码记录与 Modern EDO/KCG TLV 分块记录）。
/// 精确解析 QUERY_POSITION、QUERY_IS_PUBLIC 与 QUERY_IS_HIDDEN 的实际载荷值；
/// 对无权查看的暗牌彻底剥离卡密、Alias、种族属性、攻守、刻度、连接箭头、关联目标及计数器等私有信息。
/// </summary>
public static class QueryPayloadSanitizer
{
    private const uint QueryCode = 0x01u;
    private const uint QueryPosition = 0x02u;
    private const uint QueryReasonCard = 0x2000u;
    private const uint QueryEquipCard = 0x4000u;
    private const uint QueryTargetCard = 0x8000u;
    private const uint QueryOverlayCard = 0x10000u;
    private const uint QueryCounters = 0x20000u;
    private const uint QueryOwner = 0x40000u;
    private const uint QueryStatus = 0x80000u;
    private const uint QueryIsPublic = 0x100000u;
    private const uint QueryLScale = 0x200000u;
    private const uint QueryRScale = 0x400000u;
    private const uint QueryLink = 0x800000u;
    private const uint QueryIsHidden = 0x1000000u;
    private const uint QueryCover = 0x2000000u;
    private const uint QueryEnd = 0x80000000u;

    // 暗牌在 Modern TLV 下仅允许保留公开元信息分块（对齐 CoreUtils::Query::IsPublicQuery 并额外收紧目标与装备泄漏）
    private const uint ModernAllowedHiddenChunksMask =
        QueryPosition | QueryOwner | QueryIsPublic | QueryIsHidden | QueryCover | QueryEnd;

    public static byte[] SanitizeUpdateData(ReadOnlySpan<byte> body, DuelWireFormat wireFormat, SeatVisibilityContext viewer)
    {
        if (body.Length < 2)
        {
            throw new InvalidDataException("Truncated MSG_UPDATE_DATA header.");
        }

        byte controller = body[0];
        byte location = body[1];
        ReadOnlySpan<byte> records = body[2..];

        using var ms = new MemoryStream(body.Length);
        ms.WriteByte(controller);
        ms.WriteByte(location);
        if (wireFormat == DuelWireFormat.ModernTlv)
        {
            WriteSanitizedModernQueryStream(ms, records, controller, location, viewer);
        }
        else
        {
            WriteSanitizedClassicRecords(ms, records, controller, location, viewer);
        }

        return ms.ToArray();
    }

    public static byte[]? SanitizeUpdateCard(ReadOnlySpan<byte> body, DuelWireFormat wireFormat, SeatVisibilityContext viewer)
    {
        // Classic 与 Modern (EDO/KCG) 的 MSG_UPDATE_CARD 头部均为 3 字节：controller(1) + location(1) + sequence(1)
        const int headerLen = 3;
        if (body.Length < headerLen + 2)
        {
            throw new InvalidDataException("Truncated MSG_UPDATE_CARD header.");
        }

        byte controller = body[0];
        byte location = body[1];
        ReadOnlySpan<byte> record = body[headerLen..];

        if (wireFormat == DuelWireFormat.ModernTlv)
        {
            if (BinaryPrimitives.ReadUInt16LittleEndian(record[..2]) == 0)
            {
                return null;
            }

            using var modernOut = new MemoryStream(body.Length);
            modernOut.Write(body[..headerLen]);
            int consumed = WriteSanitizedModernSingleCard(modernOut, record, controller, location, viewer);
            if (consumed != record.Length)
            {
                throw new InvalidDataException("Trailing bytes after Modern MSG_UPDATE_CARD TLV record.");
            }

            return modernOut.ToArray();
        }

        if (record.Length < 4)
        {
            throw new InvalidDataException("Truncated Classic MSG_UPDATE_CARD record length.");
        }

        int declaredLen = BinaryPrimitives.ReadInt32LittleEndian(record[..4]);
        if (declaredLen <= 4)
        {
            return null;
        }

        using var classicOut = new MemoryStream(body.Length);
        classicOut.Write(body[..headerLen]);
        WriteSanitizedClassicRecords(classicOut, record, controller, location, viewer);
        return classicOut.ToArray();
    }

    public static byte[] SanitizeRawQueryStream(
        ReadOnlySpan<byte> rawRecords,
        byte controller,
        byte location,
        DuelWireFormat wireFormat,
        SeatVisibilityContext viewer)
    {
        using var ms = new MemoryStream(rawRecords.Length);
        if (wireFormat == DuelWireFormat.ModernTlv)
        {
            WriteSanitizedModernQueryStream(ms, rawRecords, controller, location, viewer);
        }
        else
        {
            WriteSanitizedClassicRecords(ms, rawRecords, controller, location, viewer);
        }

        return ms.ToArray();
    }

    private static void WriteSanitizedModernQueryStream(
        MemoryStream dest,
        ReadOnlySpan<byte> streamPayload,
        byte controller,
        byte location,
        SeatVisibilityContext viewer)
    {
        if (streamPayload.Length < 4)
        {
            throw new InvalidDataException("Truncated Modern QueryStream size prefix.");
        }

        uint innerSize = BinaryPrimitives.ReadUInt32LittleEndian(streamPayload[..4]);
        if (innerSize > (uint)(streamPayload.Length - 4))
        {
            throw new InvalidDataException($"Modern QueryStream size {innerSize} exceeds buffer length {streamPayload.Length - 4}.");
        }

        ReadOnlySpan<byte> slots = streamPayload.Slice(4, (int)innerSize);
        using var sanitizedInner = new MemoryStream(slots.Length);
        int offset = 0;
        while (offset < slots.Length)
        {
            offset += WriteSanitizedModernSingleCard(sanitizedInner, slots[offset..], controller, location, viewer);
        }

        Span<byte> lenPrefix = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(lenPrefix, checked((uint)sanitizedInner.Length));
        dest.Write(lenPrefix);
        sanitizedInner.Position = 0;
        sanitizedInner.CopyTo(dest);
    }

    private static int WriteSanitizedModernSingleCard(
        MemoryStream dest,
        ReadOnlySpan<byte> slice,
        byte controller,
        byte location,
        SeatVisibilityContext viewer)
    {
        if (slice.Length < 2)
        {
            throw new InvalidDataException("Truncated Modern TLV query chunk size.");
        }

        ushort firstChunkSize = BinaryPrimitives.ReadUInt16LittleEndian(slice[..2]);
        if (firstChunkSize == 0)
        {
            dest.Write(slice[..2]);
            return 2;
        }

        byte position = SeatVisibilityContext.PositionFaceDownMask;
        bool isExplicitPublic = false;
        bool isDarknessHidden = false;
        int scan = 0;

        while (scan < slice.Length)
        {
            if (slice.Length - scan < 6)
            {
                throw new InvalidDataException("Truncated Modern TLV query chunk header.");
            }

            ushort chunkSize = BinaryPrimitives.ReadUInt16LittleEndian(slice.Slice(scan, 2));
            if (chunkSize < 4 || scan + 2 + chunkSize > slice.Length)
            {
                throw new InvalidDataException($"Invalid Modern TLV query chunk size {chunkSize}.");
            }

            uint flag = BinaryPrimitives.ReadUInt32LittleEndian(slice.Slice(scan + 2, 4));
            ReadOnlySpan<byte> valueSpan = slice.Slice(scan + 6, chunkSize - 4);
            scan += 2 + chunkSize;

            if (flag == QueryPosition && valueSpan.Length >= 4)
            {
                position = (byte)(BinaryPrimitives.ReadUInt32LittleEndian(valueSpan[..4]) & 0xFFu);
            }
            else if (flag == QueryIsPublic && !valueSpan.IsEmpty)
            {
                isExplicitPublic = valueSpan[0] != 0;
            }
            else if (flag == QueryIsHidden && !valueSpan.IsEmpty)
            {
                isDarknessHidden = valueSpan[0] != 0;
            }
            else if (flag == QueryEnd)
            {
                break;
            }
        }

        ReadOnlySpan<byte> cardSpan = slice[..scan];
        bool canSee = CanViewerSeeQueriedCard(viewer, controller, location, position, isExplicitPublic, isDarknessHidden);
        if (canSee)
        {
            dest.Write(cardSpan);
            return scan;
        }

        bool wroteEnd = false;
        int emitOffset = 0;
        while (emitOffset < cardSpan.Length)
        {
            ushort chunkSize = BinaryPrimitives.ReadUInt16LittleEndian(cardSpan.Slice(emitOffset, 2));
            uint flag = BinaryPrimitives.ReadUInt32LittleEndian(cardSpan.Slice(emitOffset + 2, 4));
            int totalBytes = 2 + chunkSize;
            if ((flag & ModernAllowedHiddenChunksMask) != 0)
            {
                dest.Write(cardSpan.Slice(emitOffset, totalBytes));
                if (flag == QueryEnd)
                {
                    wroteEnd = true;
                }
            }

            emitOffset += totalBytes;
        }

        if (!wroteEnd)
        {
            Span<byte> endChunk = stackalloc byte[6];
            BinaryPrimitives.WriteUInt16LittleEndian(endChunk[..2], 4);
            BinaryPrimitives.WriteUInt32LittleEndian(endChunk.Slice(2, 4), QueryEnd);
            dest.Write(endChunk);
        }

        return scan;
    }

    private static void WriteSanitizedClassicRecords(
        MemoryStream dest,
        ReadOnlySpan<byte> records,
        byte controller,
        byte location,
        SeatVisibilityContext viewer)
    {
        Span<byte> scratch8 = stackalloc byte[8];
        int offset = 0;

        while (offset < records.Length)
        {
            if (records.Length - offset < 4)
            {
                throw new InvalidDataException($"Truncated query record length header at offset {offset}.");
            }

            int recordLen = BinaryPrimitives.ReadInt32LittleEndian(records.Slice(offset, 4));
            if (recordLen < 4 || recordLen > records.Length - offset)
            {
                throw new InvalidDataException($"Invalid query record length {recordLen} at offset {offset}.");
            }

            if (recordLen == 4)
            {
                BinaryPrimitives.WriteInt32LittleEndian(scratch8[..4], 4);
                dest.Write(scratch8[..4]);
                offset += 4;
                continue;
            }

            if (recordLen < 8)
            {
                throw new InvalidDataException($"Malformed non-empty query record length {recordLen} (< 8).");
            }

            ReadOnlySpan<byte> fullRecord = records.Slice(offset, recordLen);
            offset += recordLen;

            ExtractClassicCardVisibility(fullRecord[4..], out byte pos, out bool isPublic, out bool isHidden);
            if (CanViewerSeeQueriedCard(viewer, controller, location, pos, isPublic, isHidden))
            {
                dest.Write(fullRecord);
            }
            else
            {
                BinaryPrimitives.WriteInt32LittleEndian(scratch8[..4], 8);
                BinaryPrimitives.WriteUInt32LittleEndian(scratch8.Slice(4, 4), 0u);
                dest.Write(scratch8);
            }
        }
    }

    private static bool CanViewerSeeQueriedCard(
        SeatVisibilityContext viewer,
        byte controller,
        byte location,
        byte position,
        bool isExplicitPublic,
        bool isDarknessHidden)
    {
        if (isDarknessHidden)
        {
            return viewer.Role == ViewerRole.Duelist
                && viewer.LogicalTeamSide == controller
                && (!viewer.IsTagDuel || viewer.IsActiveTeamHolder);
        }

        byte effectivePos = isExplicitPublic ? SeatVisibilityContext.PositionFaceUpMask : position;
        return viewer.CanSeeCardIdentity(controller, location, effectivePos);
    }

    private static void ExtractClassicCardVisibility(
        ReadOnlySpan<byte> flagAndFields,
        out byte pos,
        out bool isExplicitPublic,
        out bool isDarknessHidden)
    {
        pos = SeatVisibilityContext.PositionFaceDownMask;
        isExplicitPublic = false;
        isDarknessHidden = false;

        uint flags = BinaryPrimitives.ReadUInt32LittleEndian(flagAndFields[..4]);
        int off = 4;

        if ((flags & QueryCode) != 0) off += 4;
        if ((flags & QueryPosition) != 0 && flagAndFields.Length >= off + 4)
        {
            uint rawPosWord = BinaryPrimitives.ReadUInt32LittleEndian(flagAndFields.Slice(off, 4));
            pos = (byte)((rawPosWord >> 24) & 0xFFu);
            off += 4;
        }

        if ((flags & (QueryIsPublic | QueryIsHidden)) == 0)
        {
            return;
        }

        // 按 Classic ParseCompat 字段顺序精确步进以读取 QUERY_IS_PUBLIC / QUERY_IS_HIDDEN 真实值
        for (uint bit = 0x04u; bit <= 0x1000u; bit <<= 1)
        {
            if ((flags & bit) != 0) off += 4;
        }

        if ((flags & QueryReasonCard) != 0) off += 4;
        if ((flags & QueryEquipCard) != 0) off += 4;

        uint[] countedFlags = [QueryTargetCard, QueryOverlayCard, QueryCounters];
        foreach (uint cf in countedFlags)
        {
            if ((flags & cf) != 0)
            {
                if (flagAndFields.Length < off + 4) return;
                uint cnt = BinaryPrimitives.ReadUInt32LittleEndian(flagAndFields.Slice(off, 4));
                off += 4 + checked((int)cnt * 4);
            }
        }

        if ((flags & QueryOwner) != 0) off += 4;
        if ((flags & QueryStatus) != 0) off += 4;
        if ((flags & QueryIsPublic) != 0 && flagAndFields.Length >= off + 4)
        {
            isExplicitPublic = BinaryPrimitives.ReadUInt32LittleEndian(flagAndFields.Slice(off, 4)) != 0;
            off += 4;
        }

        if ((flags & QueryLScale) != 0) off += 4;
        if ((flags & QueryRScale) != 0) off += 4;
        if ((flags & QueryLink) != 0) off += 8;
        if ((flags & QueryIsHidden) != 0 && flagAndFields.Length >= off + 4)
        {
            isDarknessHidden = BinaryPrimitives.ReadUInt32LittleEndian(flagAndFields.Slice(off, 4)) != 0;
        }
    }
}
