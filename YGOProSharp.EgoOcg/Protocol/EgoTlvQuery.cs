using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Protocol;

/// <summary>
/// 自描述 TLV 卡片查询标签（对齐 EDOPro <c>QUERY_*</c> 规范，支持 64 位种族、<c>QUERY_IS_PUBLIC</c>、<c>QUERY_IS_HIDDEN</c>、<c>QUERY_COVER</c> 与 <c>QUERY_END</c>）。
/// </summary>
[Flags]
public enum EgoTlvQueryTag : uint
{
    None = 0,
    Code = 0x1U,
    Position = 0x2U,
    Alias = 0x4U,
    Type = 0x8U,
    Level = 0x10U,
    Rank = 0x20U,
    Attribute = 0x40U,
    Race = 0x80U,
    Attack = 0x100U,
    Defense = 0x200U,
    BaseAttack = 0x400U,
    BaseDefense = 0x800U,
    Reason = 0x1000U,
    ReasonCard = 0x2000U,
    EquipCard = 0x4000U,
    TargetCard = 0x8000U,
    OverlayCard = 0x10000U,
    Counters = 0x20000U,
    Owner = 0x40000U,
    Status = 0x80000U,
    IsPublic = 0x100000U,
    LScale = 0x200000U,
    RScale = 0x400000U,
    Link = 0x800000U,
    IsHidden = 0x1000000U,
    Cover = 0x2000000U,
    End = 0x80000000U,

    All = Code | Position | Alias | Type | Level | Rank | Attribute | Race |
          Attack | Defense | BaseAttack | BaseDefense | Reason | ReasonCard |
          EquipCard | TargetCard | OverlayCard | Counters | Owner | Status |
          IsPublic | LScale | RScale | Link | IsHidden | Cover
}

/// <summary>
/// 查询视图权限等级（实现 EDOPro 两级战争迷雾过滤：全知回放 / 持有者视图 / 对手与观战视图）。
/// </summary>
public enum EgoQueryViewer
{
    /// <summary>全知视角（仅限回放落盘与内部测试，绝不发给在线对战者或观战者）。</summary>
    OmniscientReplay = 0,
    /// <summary>卡片持有者/控制者视角：仅对 <c>QUERY_IS_HIDDEN</c>（例如里侧除外/暗黑隐藏）脱敏。</summary>
    Owner = 1,
    /// <summary>对手与观战视角（含 2v2 非执子队友）：凡非表侧且非公开的暗牌，强制剥离所有私密卡片属性。</summary>
    OpponentOrSpectator = 2
}

public readonly record struct EgoTlvQueryEntry(EgoTlvQueryTag Tag, byte[] Payload);

/// <summary>
/// 自描述 TLV 卡片查询编解码与两级战争迷雾过滤器（参考 EDOPro <c>card::get_infos</c> 与 <c>CoreUtils::Query</c> clean-room 实现）：
/// - 每条字段采用 <c>[u16 entryLen][u32 tag][payload]</c>（<c>entryLen = 4 + payload.Length</c>），末尾以 <c>[u16 4][u32 QUERY_END]</c> 终结；
/// - 未知未来标签按 <c>entryLen</c> 安全跳过，天然前向兼容；
/// - 统一一份全知 TLV 可零解析重写地投影出持有者视图与对手/观战视图。
/// </summary>
public static class EgoTlvQueryCodec
{
    /// <summary>在暗牌状态下必须向非授权视角剥离的私密标签集合。</summary>
    public const EgoTlvQueryTag PrivateTags =
        EgoTlvQueryTag.Code | EgoTlvQueryTag.Alias | EgoTlvQueryTag.Type |
        EgoTlvQueryTag.Level | EgoTlvQueryTag.Rank | EgoTlvQueryTag.Attribute |
        EgoTlvQueryTag.Race | EgoTlvQueryTag.Attack | EgoTlvQueryTag.Defense |
        EgoTlvQueryTag.BaseAttack | EgoTlvQueryTag.BaseDefense |
        EgoTlvQueryTag.Status | EgoTlvQueryTag.LScale | EgoTlvQueryTag.RScale |
        EgoTlvQueryTag.Link;

    public static byte[] WriteCardTlv(EgoCard card, EgoTlvQueryTag mask = EgoTlvQueryTag.All)
    {
        ArgumentNullException.ThrowIfNull(card);
        using MemoryStream ms = new(192);
        Span<byte> tmp = stackalloc byte[16];

        void WriteTag(EgoTlvQueryTag tag, ReadOnlySpan<byte> payload)
        {
            ushort entryLen = checked((ushort)(4 + payload.Length));
            Span<byte> hdr = stackalloc byte[6];
            BinaryPrimitives.WriteUInt16LittleEndian(hdr[..2], entryLen);
            BinaryPrimitives.WriteUInt32LittleEndian(hdr[2..6], (uint)tag);
            ms.Write(hdr);
            if (!payload.IsEmpty)
                ms.Write(payload);
        }

        void WriteUInt32Tag(EgoTlvQueryTag tag, uint value)
        {
            Span<byte> buf = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(buf, value);
            WriteTag(tag, buf);
        }

        void WriteInt32Tag(EgoTlvQueryTag tag, int value)
        {
            Span<byte> buf = stackalloc byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(buf, value);
            WriteTag(tag, buf);
        }

        if ((mask & EgoTlvQueryTag.Code) != 0)
            WriteUInt32Tag(EgoTlvQueryTag.Code, card.GetCode());

        if ((mask & EgoTlvQueryTag.Position) != 0)
        {
            // EDOPro 10 字节宽位置头：[u8 con][u8 loc][u32 seq][u32 pos]
            tmp[0] = (byte)card.Controller;
            tmp[1] = (byte)card.Location;
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.Slice(2, 4), (uint)card.Sequence);
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.Slice(6, 4), (uint)card.Position);
            WriteTag(EgoTlvQueryTag.Position, tmp[..10]);
        }

        if ((mask & EgoTlvQueryTag.Alias) != 0)
            WriteUInt32Tag(EgoTlvQueryTag.Alias, card.Data.Alias);
        if ((mask & EgoTlvQueryTag.Type) != 0)
            WriteUInt32Tag(EgoTlvQueryTag.Type, card.GetTypeFlags());
        if ((mask & EgoTlvQueryTag.Level) != 0)
            WriteUInt32Tag(EgoTlvQueryTag.Level, card.GetLevel());
        if ((mask & EgoTlvQueryTag.Rank) != 0)
            WriteUInt32Tag(EgoTlvQueryTag.Rank, card.GetRank());
        if ((mask & EgoTlvQueryTag.Attribute) != 0)
            WriteUInt32Tag(EgoTlvQueryTag.Attribute, card.GetAttribute());

        if ((mask & EgoTlvQueryTag.Race) != 0)
        {
            // 64 位扩展种族（原生承载 Rush Duel 64-bit RACE_*）
            BinaryPrimitives.WriteUInt64LittleEndian(tmp[..8], card.GetRace());
            WriteTag(EgoTlvQueryTag.Race, tmp[..8]);
        }

        if ((mask & EgoTlvQueryTag.Attack) != 0)
            WriteInt32Tag(EgoTlvQueryTag.Attack, card.GetAttack());
        if ((mask & EgoTlvQueryTag.Defense) != 0)
            WriteInt32Tag(EgoTlvQueryTag.Defense, card.GetDefense());
        if ((mask & EgoTlvQueryTag.BaseAttack) != 0)
            WriteInt32Tag(EgoTlvQueryTag.BaseAttack, card.BaseAttack);
        if ((mask & EgoTlvQueryTag.BaseDefense) != 0)
            WriteInt32Tag(EgoTlvQueryTag.BaseDefense, card.BaseDefense);
        if ((mask & EgoTlvQueryTag.Reason) != 0)
            WriteUInt32Tag(EgoTlvQueryTag.Reason, (uint)card.Reason);

        if ((mask & EgoTlvQueryTag.ReasonCard) != 0 && card.ReasonCard is { } rc)
        {
            tmp[0] = (byte)rc.Controller;
            tmp[1] = (byte)rc.Location;
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.Slice(2, 4), (uint)rc.Sequence);
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.Slice(6, 4), (uint)rc.Position);
            WriteTag(EgoTlvQueryTag.ReasonCard, tmp[..10]);
        }

        if ((mask & EgoTlvQueryTag.EquipCard) != 0 && card.EquipTarget is { } eq)
        {
            tmp[0] = (byte)eq.Controller;
            tmp[1] = (byte)eq.Location;
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.Slice(2, 4), (uint)eq.Sequence);
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.Slice(6, 4), (uint)eq.Position);
            WriteTag(EgoTlvQueryTag.EquipCard, tmp[..10]);
        }

        if ((mask & EgoTlvQueryTag.TargetCard) != 0 && card.TargetCards.Count > 0)
        {
            byte[] payload = new byte[4 + card.TargetCards.Count * 10];
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(0, 4), (uint)card.TargetCards.Count);
            int p = 4;
            for (int i = 0; i < card.TargetCards.Count; i++)
            {
                EgoCard t = card.TargetCards[i];
                payload[p++] = (byte)t.Controller;
                payload[p++] = (byte)t.Location;
                BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(p, 4), (uint)t.Sequence);
                p += 4;
                BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(p, 4), (uint)t.Position);
                p += 4;
            }
            WriteTag(EgoTlvQueryTag.TargetCard, payload);
        }

        if ((mask & EgoTlvQueryTag.OverlayCard) != 0 && card.XyzMaterials.Count > 0)
        {
            byte[] payload = new byte[4 + card.XyzMaterials.Count * 4];
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(0, 4), (uint)card.XyzMaterials.Count);
            for (int i = 0; i < card.XyzMaterials.Count; i++)
                BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(4 + i * 4, 4), card.XyzMaterials[i].Code);
            WriteTag(EgoTlvQueryTag.OverlayCard, payload);
        }

        if ((mask & EgoTlvQueryTag.Counters) != 0 && card.Counters.Count > 0)
        {
            byte[] payload = new byte[4 + card.Counters.Count * 4];
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(0, 4), (uint)card.Counters.Count);
            int p = 4;
            foreach (KeyValuePair<ushort, ushort> kv in card.Counters)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(p, 4), kv.Key | ((uint)kv.Value << 16));
                p += 4;
            }
            WriteTag(EgoTlvQueryTag.Counters, payload);
        }

        if ((mask & EgoTlvQueryTag.Owner) != 0)
            WriteInt32Tag(EgoTlvQueryTag.Owner, card.Owner);
        if ((mask & EgoTlvQueryTag.Status) != 0)
            WriteUInt32Tag(EgoTlvQueryTag.Status, (uint)(card.Status & (EgoCardStatus.Disabled | EgoCardStatus.Forbidden | EgoCardStatus.ProcComplete)));
        if ((mask & EgoTlvQueryTag.IsPublic) != 0)
        {
            tmp[0] = card.IsPublic ? (byte)1 : (byte)0;
            WriteTag(EgoTlvQueryTag.IsPublic, tmp[..1]);
        }
        if ((mask & EgoTlvQueryTag.LScale) != 0)
            WriteUInt32Tag(EgoTlvQueryTag.LScale, card.GetLeftScale());
        if ((mask & EgoTlvQueryTag.RScale) != 0)
            WriteUInt32Tag(EgoTlvQueryTag.RScale, card.GetRightScale());
        if ((mask & EgoTlvQueryTag.Link) != 0 && card.IsType(CardType.Link))
        {
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.Slice(0, 4), card.GetLink());
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.Slice(4, 4), card.GetLinkMarker());
            WriteTag(EgoTlvQueryTag.Link, tmp[..8]);
        }
        if ((mask & EgoTlvQueryTag.IsHidden) != 0)
        {
            tmp[0] = card.IsHidden ? (byte)1 : (byte)0;
            WriteTag(EgoTlvQueryTag.IsHidden, tmp[..1]);
        }
        if ((mask & EgoTlvQueryTag.Cover) != 0 && card.Cover != 0)
            WriteUInt32Tag(EgoTlvQueryTag.Cover, card.Cover);

        // 终结符：[u16 4][u32 QUERY_END]
        WriteTag(EgoTlvQueryTag.End, []);
        return ms.ToArray();
    }

    public static IReadOnlyList<EgoTlvQueryEntry> ParseCardTlv(ReadOnlySpan<byte> tlvBytes)
    {
        List<EgoTlvQueryEntry> entries = [];
        int offset = 0;
        while (offset + 2 <= tlvBytes.Length)
        {
            ushort entryLen = BinaryPrimitives.ReadUInt16LittleEndian(tlvBytes.Slice(offset, 2));
            offset += 2;
            if (entryLen == 0)
                break;
            if (entryLen < 4 || offset + entryLen > tlvBytes.Length)
                throw new FormatException($"Malformed TLV entry length {entryLen} at offset {offset - 2}.");

            EgoTlvQueryTag tag = (EgoTlvQueryTag)BinaryPrimitives.ReadUInt32LittleEndian(tlvBytes.Slice(offset, 4));
            ReadOnlySpan<byte> payload = tlvBytes.Slice(offset + 4, entryLen - 4);
            offset += entryLen;

            if (tag == EgoTlvQueryTag.End)
                break;

            entries.Add(new EgoTlvQueryEntry(tag, payload.ToArray()));
        }
        return entries;
    }

    /// <summary>
    /// 按视角级别执行两级战争迷雾过滤（不修改源缓冲）：
    /// - <see cref="EgoQueryViewer.OmniscientReplay"/>：完整保留；
    /// - <see cref="EgoQueryViewer.Owner"/>：若卡存在 <c>QUERY_IS_HIDDEN = 1</c>（如里侧除外/暗黑隐藏），对持有者同样剥离全部私密字段；
    /// - <see cref="EgoQueryViewer.OpponentOrSpectator"/>：若卡处于隐藏状态，或非表侧且非公开状态，强制剥离所有 <see cref="PrivateTags"/> 字段。
    /// </summary>
    public static byte[] SanitizeCardTlv(ReadOnlySpan<byte> rawTlv, EgoQueryViewer viewer)
    {
        if (viewer == EgoQueryViewer.OmniscientReplay)
            return rawTlv.ToArray();

        IReadOnlyList<EgoTlvQueryEntry> entries = ParseCardTlv(rawTlv);
        bool isHidden = false;
        bool isPublic = false;
        bool isFaceUp = false;
        CardLocation loc = 0;

        for (int i = 0; i < entries.Count; i++)
        {
            EgoTlvQueryEntry e = entries[i];
            if (e.Tag == EgoTlvQueryTag.IsHidden && e.Payload.Length >= 1)
                isHidden = e.Payload[0] != 0;
            else if (e.Tag == EgoTlvQueryTag.IsPublic && e.Payload.Length >= 1)
                isPublic = e.Payload[0] != 0;
            else if (e.Tag == EgoTlvQueryTag.Position && e.Payload.Length >= 10)
            {
                loc = (CardLocation)e.Payload[1];
                CardPosition pos = (CardPosition)BinaryPrimitives.ReadUInt32LittleEndian(e.Payload.AsSpan(6, 4));
                isFaceUp = (pos & CardPosition.FaceUp) != 0;
            }
        }

        // 墓地永远公开；里侧除外/手牌/卡组/里侧场卡对对手和观战者不可见，除非 QUERY_IS_PUBLIC = 1
        bool cardVisiblyPublic = !isHidden && (isPublic || loc == CardLocation.Grave ||
                                               ((loc is CardLocation.MonsterZone or CardLocation.SpellZone or CardLocation.Removed or CardLocation.Extra) && isFaceUp));

        bool redactPrivate = viewer switch
        {
            EgoQueryViewer.Owner => isHidden,
            EgoQueryViewer.OpponentOrSpectator => !cardVisiblyPublic,
            _ => false
        };

        using MemoryStream ms = new(rawTlv.Length);
        Span<byte> hdr = stackalloc byte[6];
        for (int i = 0; i < entries.Count; i++)
        {
            EgoTlvQueryEntry e = entries[i];
            if (redactPrivate && (e.Tag & PrivateTags) != 0)
                continue;

            ushort entryLen = checked((ushort)(4 + e.Payload.Length));
            BinaryPrimitives.WriteUInt16LittleEndian(hdr[..2], entryLen);
            BinaryPrimitives.WriteUInt32LittleEndian(hdr[2..6], (uint)e.Tag);
            ms.Write(hdr);
            if (e.Payload.Length > 0)
                ms.Write(e.Payload);
        }

        BinaryPrimitives.WriteUInt16LittleEndian(hdr[..2], 4);
        BinaryPrimitives.WriteUInt32LittleEndian(hdr[2..6], (uint)EgoTlvQueryTag.End);
        ms.Write(hdr);
        return ms.ToArray();
    }
}
