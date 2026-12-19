using System.Buffers.Binary;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Engines.Managed.State;

namespace YGOProSharp.Engines.Managed.Rules;

/// <summary>
/// 纯托管核盘面查询序列化器（支持 Classic 位掩码记录与 Modern EDO/KCG TLV 分块记录）。
/// 严格遵循 Query.Code 输出原印刷卡密、Query.Alias 输出当前生效卡名的 OCG 规范。
/// </summary>
public static class ManagedQueryService
{
    public static byte[] QueryField(ManagedDuelState state, DuelWireFormat wireFormat)
    {
        using var ms = new MemoryStream(256);
        if (wireFormat == DuelWireFormat.ModernTlv)
        {
            WriteU32(ms, (uint)state.Options.DuelFlags);
            for (int p = 0; p < 2; p++)
            {
                ManagedPlayerState ps = state.Players[p];
                WriteU32(ms, (uint)Math.Max(0, ps.LifePoints));
                for (int m = 0; m < 7; m++)
                {
                    if (ps.MonsterZones[m] is ManagedCardInstance mc)
                    {
                        ms.WriteByte(1);
                        ms.WriteByte(mc.Position);
                        WriteU32(ms, (uint)mc.OverlayMaterials.Count);
                    }
                    else
                    {
                        ms.WriteByte(0);
                    }
                }

                for (int sz = 0; sz < 8; sz++)
                {
                    if (ps.SpellZones[sz] is ManagedCardInstance sc)
                    {
                        ms.WriteByte(1);
                        ms.WriteByte(sc.Position);
                        WriteU32(ms, (uint)sc.OverlayMaterials.Count);
                    }
                    else
                    {
                        ms.WriteByte(0);
                    }
                }

                WriteU32(ms, (uint)ps.Deck.Count);
                WriteU32(ms, (uint)ps.Hand.Count);
                WriteU32(ms, (uint)ps.Grave.Count);
                WriteU32(ms, (uint)ps.Removed.Count);
                WriteU32(ms, (uint)ps.Extra.Count);
                WriteU32(ms, 0u); // extra_p_count
            }

            WriteU32(ms, (uint)state.ChainStack.Count);
            foreach (ManagedChainLink link in state.ChainStack)
            {
                WriteU32(ms, link.Effect.HandlerCard.PrintedCode);
                WriteModernLocInfo(ms, link.Effect.HandlerCard.SnapshotLocation());
                ms.WriteByte(link.TriggeringLocation.Controller);
                ms.WriteByte(link.TriggeringLocation.Location);
                WriteU32(ms, (uint)link.TriggeringLocation.Sequence);
                WriteU64(ms, link.Effect.Description);
            }

            return ms.ToArray();
        }

        ms.WriteByte((byte)Math.Clamp(state.Options.MasterRule, 1, 5));
        for (int p = 0; p < 2; p++)
        {
            ManagedPlayerState ps = state.Players[p];
            WriteU32(ms, (uint)Math.Max(0, ps.LifePoints));
            for (int m = 0; m < 7; m++)
            {
                if (ps.MonsterZones[m] is ManagedCardInstance mc)
                {
                    ms.WriteByte(1);
                    ms.WriteByte(mc.Position);
                    ms.WriteByte((byte)Math.Min(255, mc.OverlayMaterials.Count));
                }
                else
                {
                    ms.WriteByte(0);
                }
            }

            for (int sz = 0; sz < 8; sz++)
            {
                if (ps.SpellZones[sz] is ManagedCardInstance sc)
                {
                    ms.WriteByte(1);
                    ms.WriteByte(sc.Position);
                }
                else
                {
                    ms.WriteByte(0);
                }
            }

            ms.WriteByte((byte)Math.Min(255, ps.Deck.Count));
            ms.WriteByte((byte)Math.Min(255, ps.Hand.Count));
            ms.WriteByte((byte)Math.Min(255, ps.Grave.Count));
            ms.WriteByte((byte)Math.Min(255, ps.Removed.Count));
            ms.WriteByte((byte)Math.Min(255, ps.Extra.Count));
            ms.WriteByte(0);
        }

        ms.WriteByte((byte)Math.Min(255, state.ChainStack.Count));
        foreach (ManagedChainLink link in state.ChainStack)
        {
            WriteU32(ms, link.Effect.HandlerCard.PrintedCode);
            ms.WriteByte(link.Effect.HandlerCard.Controller);
            ms.WriteByte(link.Effect.HandlerCard.Location);
            ms.WriteByte((byte)link.Effect.HandlerCard.Sequence);
            ms.WriteByte(link.Effect.HandlerCard.Position);
            ms.WriteByte(link.TriggeringLocation.Controller);
            ms.WriteByte(link.TriggeringLocation.Location);
            ms.WriteByte((byte)link.TriggeringLocation.Sequence);
            WriteU32(ms, (uint)link.Effect.Description);
        }

        return ms.ToArray();
    }

    public static byte[] QueryCard(
        ManagedDuelState state,
        byte player,
        byte location,
        byte sequence,
        uint queryFlags,
        DuelWireFormat wireFormat)
    {
        if (player > 1)
        {
            return [];
        }

        ManagedCardInstance? card = FindCardAt(state.Players[player], location, sequence);
        if (card is null)
        {
            return [];
        }

        using var ms = new MemoryStream(128);
        if (wireFormat == DuelWireFormat.ModernTlv)
        {
            WriteModernCardChunks(ms, card, queryFlags);
        }
        else
        {
            WriteClassicCardRecord(ms, card, queryFlags);
        }

        return ms.ToArray();
    }

    public static byte[] QueryLocation(
        ManagedDuelState state,
        byte player,
        byte location,
        uint queryFlags,
        DuelWireFormat wireFormat)
    {
        if (player > 1)
        {
            return [];
        }

        ManagedPlayerState ps = state.Players[player];
        IReadOnlyList<ManagedCardInstance?> slots = GetLocationSlots(ps, location);

        if (wireFormat == DuelWireFormat.ModernTlv)
        {
            using var inner = new MemoryStream(256);
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] is ManagedCardInstance card)
                {
                    WriteModernCardChunks(inner, card, queryFlags);
                }
                else
                {
                    inner.Write([0, 0]); // int16(0) empty slot
                }
            }

            byte[] innerBytes = inner.ToArray();
            byte[] framed = new byte[4 + innerBytes.Length];
            BinaryPrimitives.WriteUInt32LittleEndian(framed.AsSpan(0, 4), (uint)innerBytes.Length);
            innerBytes.CopyTo(framed.AsSpan(4));
            return framed;
        }

        using var classic = new MemoryStream(256);
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] is ManagedCardInstance card)
            {
                WriteClassicCardRecord(classic, card, queryFlags);
            }
            else
            {
                WriteU32(classic, 4u);
            }
        }

        return classic.ToArray();
    }

    private static void WriteModernCardChunks(MemoryStream ms, ManagedCardInstance card, uint flags)
    {
        if ((flags & OcgConstants.QueryCode) != 0) WriteTlvU32(ms, OcgConstants.QueryCode, card.PrintedCode);
        if ((flags & OcgConstants.QueryPosition) != 0) WriteTlvU32(ms, OcgConstants.QueryPosition, card.Position);
        if ((flags & OcgConstants.QueryAlias) != 0) WriteTlvU32(ms, OcgConstants.QueryAlias, card.EffectiveCode);
        if ((flags & OcgConstants.QueryType) != 0) WriteTlvU32(ms, OcgConstants.QueryType, card.Data.Type);
        if ((flags & OcgConstants.QueryLevel) != 0) WriteTlvU32(ms, OcgConstants.QueryLevel, unchecked((uint)card.Data.Level));
        if ((flags & OcgConstants.QueryRank) != 0) WriteTlvU32(ms, OcgConstants.QueryRank, (card.Data.Type & OcgConstants.TypeXyz) != 0 ? (uint)Math.Max(0, card.Data.Level) : 0u);
        if ((flags & OcgConstants.QueryAttribute) != 0) WriteTlvU32(ms, OcgConstants.QueryAttribute, card.Data.Attribute);
        if ((flags & OcgConstants.QueryRace) != 0) WriteTlvU64(ms, OcgConstants.QueryRace, card.Data.Race);
        if ((flags & OcgConstants.QueryAttack) != 0) WriteTlvU32(ms, OcgConstants.QueryAttack, unchecked((uint)card.CurrentAttack));
        if ((flags & OcgConstants.QueryDefense) != 0) WriteTlvU32(ms, OcgConstants.QueryDefense, unchecked((uint)card.CurrentDefense));
        if ((flags & OcgConstants.QueryBaseAttack) != 0) WriteTlvU32(ms, OcgConstants.QueryBaseAttack, unchecked((uint)card.Data.Attack));
        if ((flags & OcgConstants.QueryBaseDefense) != 0) WriteTlvU32(ms, OcgConstants.QueryBaseDefense, unchecked((uint)card.Data.Defense));
        if ((flags & OcgConstants.QueryReason) != 0) WriteTlvU32(ms, OcgConstants.QueryReason, card.CurrentReason);
        if ((flags & OcgConstants.QueryOwner) != 0) WriteTlvU8(ms, OcgConstants.QueryOwner, card.Owner);
        if ((flags & OcgConstants.QueryStatus) != 0) WriteTlvU32(ms, OcgConstants.QueryStatus, card.StatusFlags);

        // 与 ocgcore-KCG card.cpp:226 对齐，始终附带 QUERY_IS_PUBLIC 真实可见状态
        byte isPub = (card.IsFaceUp || card.IsPubliclyRevealed) ? (byte)1 : (byte)0;
        WriteTlvU8(ms, OcgConstants.QueryIsPublic, isPub);

        if ((flags & OcgConstants.QueryLScale) != 0) WriteTlvU32(ms, OcgConstants.QueryLScale, card.Data.LeftScale);
        if ((flags & OcgConstants.QueryRScale) != 0) WriteTlvU32(ms, OcgConstants.QueryRScale, card.Data.RightScale);
        if ((flags & OcgConstants.QueryLink) != 0)
        {
            Span<byte> buf = stackalloc byte[14];
            BinaryPrimitives.WriteUInt16LittleEndian(buf[..2], 12);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.Slice(2, 4), OcgConstants.QueryLink);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.Slice(6, 4), (card.Data.Type & OcgConstants.TypeLink) != 0 ? (uint)Math.Max(0, card.Data.Level) : 0u);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.Slice(10, 4), card.Data.LinkMarker);
            ms.Write(buf);
        }

        if ((flags & OcgConstants.QueryIsHidden) != 0)
        {
            WriteTlvU8(ms, OcgConstants.QueryIsHidden, 0);
        }
        Span<byte> endChunk = stackalloc byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(endChunk[..2], 4);
        BinaryPrimitives.WriteUInt32LittleEndian(endChunk.Slice(2, 4), OcgConstants.QueryEnd);
        ms.Write(endChunk);
    }

    private static void WriteClassicCardRecord(MemoryStream dest, ManagedCardInstance card, uint flags)
    {
        uint supportedMask = OcgConstants.QueryCode | OcgConstants.QueryPosition | OcgConstants.QueryAlias |
                             OcgConstants.QueryType | OcgConstants.QueryLevel | OcgConstants.QueryRank |
                             OcgConstants.QueryAttribute | OcgConstants.QueryRace | OcgConstants.QueryAttack |
                             OcgConstants.QueryDefense | OcgConstants.QueryBaseAttack | OcgConstants.QueryBaseDefense |
                             OcgConstants.QueryReason | OcgConstants.QueryOwner | OcgConstants.QueryStatus |
                             OcgConstants.QueryLScale | OcgConstants.QueryRScale | OcgConstants.QueryLink;
        uint effectiveFlags = flags & supportedMask;

        using var body = new MemoryStream(96);
        WriteU32(body, effectiveFlags);
        if ((effectiveFlags & OcgConstants.QueryCode) != 0) WriteU32(body, card.PrintedCode);
        if ((effectiveFlags & OcgConstants.QueryPosition) != 0)
        {
            uint packed = (uint)card.Controller | ((uint)card.Location << 8) | ((uint)(card.Sequence & 0xFF) << 16) | ((uint)card.Position << 24);
            WriteU32(body, packed);
        }

        if ((effectiveFlags & OcgConstants.QueryAlias) != 0) WriteU32(body, card.EffectiveCode);
        if ((effectiveFlags & OcgConstants.QueryType) != 0) WriteU32(body, card.Data.Type);
        if ((effectiveFlags & OcgConstants.QueryLevel) != 0) WriteU32(body, unchecked((uint)card.Data.Level));
        if ((effectiveFlags & OcgConstants.QueryRank) != 0) WriteU32(body, (card.Data.Type & OcgConstants.TypeXyz) != 0 ? (uint)Math.Max(0, card.Data.Level) : 0u);
        if ((effectiveFlags & OcgConstants.QueryAttribute) != 0) WriteU32(body, card.Data.Attribute);
        if ((effectiveFlags & OcgConstants.QueryRace) != 0) WriteU32(body, unchecked((uint)card.Data.Race));
        if ((effectiveFlags & OcgConstants.QueryAttack) != 0) WriteU32(body, unchecked((uint)card.CurrentAttack));
        if ((effectiveFlags & OcgConstants.QueryDefense) != 0) WriteU32(body, unchecked((uint)card.CurrentDefense));
        if ((effectiveFlags & OcgConstants.QueryBaseAttack) != 0) WriteU32(body, unchecked((uint)card.Data.Attack));
        if ((effectiveFlags & OcgConstants.QueryBaseDefense) != 0) WriteU32(body, unchecked((uint)card.Data.Defense));
        if ((effectiveFlags & OcgConstants.QueryReason) != 0) WriteU32(body, card.CurrentReason);
        if ((effectiveFlags & OcgConstants.QueryOwner) != 0) WriteU32(body, card.Owner);
        if ((effectiveFlags & OcgConstants.QueryStatus) != 0) WriteU32(body, card.StatusFlags);
        if ((effectiveFlags & OcgConstants.QueryLScale) != 0) WriteU32(body, card.Data.LeftScale);
        if ((effectiveFlags & OcgConstants.QueryRScale) != 0) WriteU32(body, card.Data.RightScale);
        if ((effectiveFlags & OcgConstants.QueryLink) != 0)
        {
            WriteU32(body, (card.Data.Type & OcgConstants.TypeLink) != 0 ? (uint)Math.Max(0, card.Data.Level) : 0u);
            WriteU32(body, card.Data.LinkMarker);
        }

        byte[] payload = body.ToArray();
        WriteU32(dest, (uint)(4 + payload.Length));
        dest.Write(payload);
    }

    private static ManagedCardInstance? FindCardAt(ManagedPlayerState ps, byte location, int sequence) => location switch
    {
        OcgConstants.LocationMonsterZone => (uint)sequence < (uint)ps.MonsterZones.Length ? ps.MonsterZones[sequence] : null,
        OcgConstants.LocationSpellZone => (uint)sequence < (uint)ps.SpellZones.Length ? ps.SpellZones[sequence] : null,
        OcgConstants.LocationDeck => (uint)sequence < (uint)ps.Deck.Count ? ps.Deck[sequence] : null,
        OcgConstants.LocationHand => (uint)sequence < (uint)ps.Hand.Count ? ps.Hand[sequence] : null,
        OcgConstants.LocationGrave => (uint)sequence < (uint)ps.Grave.Count ? ps.Grave[sequence] : null,
        OcgConstants.LocationRemoved => (uint)sequence < (uint)ps.Removed.Count ? ps.Removed[sequence] : null,
        OcgConstants.LocationExtra => (uint)sequence < (uint)ps.Extra.Count ? ps.Extra[sequence] : null,
        _ => null,
    };

    private static IReadOnlyList<ManagedCardInstance?> GetLocationSlots(ManagedPlayerState ps, byte location) => location switch
    {
        OcgConstants.LocationMonsterZone => ps.MonsterZones,
        OcgConstants.LocationSpellZone => ps.SpellZones,
        OcgConstants.LocationDeck => ps.Deck,
        OcgConstants.LocationHand => ps.Hand,
        OcgConstants.LocationGrave => ps.Grave,
        OcgConstants.LocationRemoved => ps.Removed,
        OcgConstants.LocationExtra => ps.Extra,
        _ => [],
    };

    private static void WriteModernLocInfo(MemoryStream ms, ManagedCardLocation loc)
    {
        ms.WriteByte(loc.Controller);
        ms.WriteByte(loc.Location);
        WriteU32(ms, (uint)loc.Sequence);
        WriteU32(ms, loc.Position);
    }

    private static void WriteTlvU32(MemoryStream ms, uint flag, uint value)
    {
        Span<byte> buf = stackalloc byte[10];
        BinaryPrimitives.WriteUInt16LittleEndian(buf[..2], 8);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.Slice(2, 4), flag);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.Slice(6, 4), value);
        ms.Write(buf);
    }

    private static void WriteTlvU64(MemoryStream ms, uint flag, ulong value)
    {
        Span<byte> buf = stackalloc byte[14];
        BinaryPrimitives.WriteUInt16LittleEndian(buf[..2], 12);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.Slice(2, 4), flag);
        BinaryPrimitives.WriteUInt64LittleEndian(buf.Slice(6, 8), value);
        ms.Write(buf);
    }

    private static void WriteTlvU8(MemoryStream ms, uint flag, byte value)
    {
        Span<byte> buf = stackalloc byte[7];
        BinaryPrimitives.WriteUInt16LittleEndian(buf[..2], 5);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.Slice(2, 4), flag);
        buf[6] = value;
        ms.Write(buf);
    }

    private static void WriteU32(MemoryStream ms, uint value)
    {
        Span<byte> buf = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(buf, value);
        ms.Write(buf);
    }

    private static void WriteU64(MemoryStream ms, ulong value)
    {
        Span<byte> buf = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(buf, value);
        ms.Write(buf);
    }
}
