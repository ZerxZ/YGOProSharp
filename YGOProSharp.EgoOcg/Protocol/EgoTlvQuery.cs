using System.Buffers;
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
    /// <summary>执子玩家自己的视角。隐藏效果和主卡组顺序对本人同样保密。</summary>
    Owner = 1,
    /// <summary>对手与观战视角（含 2v2 非执子队友）：凡非表侧且非公开的暗牌，强制剥离所有私密卡片属性。</summary>
    OpponentOrSpectator = 2
}

public readonly record struct EgoTlvQueryEntry(EgoTlvQueryTag Tag, byte[] Payload);

/// <summary>
/// 自描述 TLV 卡片查询编解码与两级战争迷雾过滤器（参考 EDOPro <c>card::get_infos</c> 与 <c>CoreUtils::Query</c> clean-room 实现）：
/// - 每条字段采用 <c>[u16 entryLen][u32 tag][payload]</c>（<c>entryLen = 4 + payload.Length</c>），末尾以 <c>[u16 4][u32 QUERY_END]</c> 终结；
/// - 未知未来标签按 <c>entryLen</c> 安全跳过，天然前向兼容；
/// - 根据真实卡片状态与调用者指定的视角筛选可见字段。
/// </summary>
public static class EgoTlvQueryCodec
{
    /// <summary>暗牌只公开位置、归属和公开性标记，连带的素材卡密、指示物和关系同样需要过滤。</summary>
    public const EgoTlvQueryTag PrivateTags = EgoTlvQueryTag.All &
        ~(EgoTlvQueryTag.Position | EgoTlvQueryTag.Owner | EgoTlvQueryTag.IsPublic | EgoTlvQueryTag.IsHidden);

    /// <summary>保留 Ego 既有的 10 字节位置、4 字节归属和稀疏可选字段布局。</summary>
    public static byte[] WriteCardTlv(EgoCard card, EgoTlvQueryTag mask = EgoTlvQueryTag.All) =>
        WriteCardTlv(card, mask, EgoQueryViewer.OmniscientReplay);

    public static byte[] WriteCardTlv(EgoCard card, EgoTlvQueryTag mask, EgoQueryViewer viewer)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArrayBufferWriter<byte> buffer = new(256);
        EgoBinaryWriter writer = new(buffer);
        WriteCard(writer, card, mask, viewer);
        return buffer.WrittenSpan.ToArray();
    }

    private static bool IsPublicForQuery(EgoCard card)
    {
        if (card.IsFaceUp ||
            ((card.Location & (CardLocation.Hand | CardLocation.Onfield)) != 0 && card.HasActiveEffect(EgoEffectCode.Public)))
            return true;
        if (card.IsStatus(EgoCardStatus.Chaining) && card.Duel is { } duel)
        {
            foreach (EgoChainLink link in duel.CurrentChain)
                if (link.Handler == card && card.IsRelateToEffect(link.Effect))
                    return true;
        }
        return false;
    }

    private static bool CanSeePrivate(EgoQueryViewer viewer, EgoCard card, bool isPublic, bool isHidden) =>
        viewer switch
        {
            EgoQueryViewer.OmniscientReplay => true,
            EgoQueryViewer.Owner => !isHidden && card.Location != CardLocation.Deck,
            EgoQueryViewer.OpponentOrSpectator => !isHidden && card.Location != CardLocation.Deck &&
                (card.Location == CardLocation.Grave || isPublic),
            _ => throw new ArgumentOutOfRangeException(nameof(viewer))
        };

    private static void WriteHeader(EgoBinaryWriter writer, EgoTlvQueryTag tag, int payloadLength)
    {
        writer.WriteUInt16(checked((ushort)(4 + payloadLength)));
        writer.WriteUInt32((uint)tag);
    }

    private static void WriteUInt32(EgoBinaryWriter writer, EgoTlvQueryTag tag, uint value)
    {
        WriteHeader(writer, tag, 4);
        writer.WriteUInt32(value);
    }

    private static void WriteReference(EgoBinaryWriter writer, EgoCard? reference, EgoQueryViewer viewer)
    {
        if (viewer != EgoQueryViewer.OmniscientReplay && reference?.Location == CardLocation.Deck)
            reference = null;
        if (writer.IsModern)
        {
            writer.WriteLocation(reference);
            return;
        }

        // Ego 历史数据中直接保存卡片本身的序号和表示形式。
        writer.WriteByte((byte)(reference?.Controller ?? 0));
        writer.WriteByte((byte)(reference?.Location ?? 0));
        writer.WriteInt32(reference?.Sequence ?? 0);
        writer.WriteUInt32((uint)(reference?.Position ?? 0));
    }

    internal static void WriteCard(EgoBinaryWriter writer, EgoCard card, EgoTlvQueryTag mask, EgoQueryViewer viewer)
    {
        bool native = writer.IsModern;
        // 按真实状态判定权限，避免只查 CODE 时因掩码没有 IS_HIDDEN 而把暗牌写入结果。
        bool isPublic = native ? IsPublicForQuery(card) : card.IsPublic;
        bool isHidden = (viewer != EgoQueryViewer.OmniscientReplay || (mask & EgoTlvQueryTag.IsHidden) != 0) && card.IsHidden;
        if (!CanSeePrivate(viewer, card, isPublic, isHidden))
            mask &= ~PrivateTags;
        if (viewer != EgoQueryViewer.OmniscientReplay && card.Location == CardLocation.Deck)
        {
            // 对卡组只保留记录数，不用卡背、表示形式或持有者信息标记洗牌后的位置。
            mask = EgoTlvQueryTag.None;
            isPublic = false;
        }

        if ((mask & EgoTlvQueryTag.Code) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.Code, native ? card.Data.Code : card.GetCode());
        if ((mask & EgoTlvQueryTag.Position) != 0)
        {
            if (native)
                WriteUInt32(writer, EgoTlvQueryTag.Position, card.OverlayTarget is null ? (uint)card.Position : (uint)card.Sequence);
            else
            {
                WriteHeader(writer, EgoTlvQueryTag.Position, 10);
                WriteReference(writer, card, viewer);
            }
        }
        if ((mask & EgoTlvQueryTag.Alias) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.Alias, native ? card.GetCode() : card.Data.Alias);
        if ((mask & EgoTlvQueryTag.Type) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.Type, card.GetTypeFlags());
        if ((mask & EgoTlvQueryTag.Level) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.Level, card.GetLevel());
        if ((mask & EgoTlvQueryTag.Rank) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.Rank, card.GetRank());
        if ((mask & EgoTlvQueryTag.Attribute) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.Attribute, card.GetAttribute());
        if ((mask & EgoTlvQueryTag.Race) != 0)
        {
            WriteHeader(writer, EgoTlvQueryTag.Race, 8);
            writer.WriteUInt64(card.GetRace());
        }
        if ((mask & EgoTlvQueryTag.Attack) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.Attack, unchecked((uint)card.GetAttack()));
        if ((mask & EgoTlvQueryTag.Defense) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.Defense, unchecked((uint)card.GetDefense()));
        if ((mask & EgoTlvQueryTag.BaseAttack) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.BaseAttack, unchecked((uint)card.BaseAttack));
        if ((mask & EgoTlvQueryTag.BaseDefense) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.BaseDefense, unchecked((uint)card.BaseDefense));
        if ((mask & EgoTlvQueryTag.Reason) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.Reason, (uint)card.Reason);
        if (native && (mask & EgoTlvQueryTag.Cover) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.Cover, card.Cover);
        if ((mask & EgoTlvQueryTag.ReasonCard) != 0 && (native || card.ReasonCard is not null))
        {
            WriteHeader(writer, EgoTlvQueryTag.ReasonCard, 10);
            WriteReference(writer, card.ReasonCard, viewer);
        }
        if ((mask & EgoTlvQueryTag.EquipCard) != 0 && (native || card.EquipTarget is not null))
        {
            WriteHeader(writer, EgoTlvQueryTag.EquipCard, 10);
            WriteReference(writer, card.EquipTarget, viewer);
        }
        if ((mask & EgoTlvQueryTag.TargetCard) != 0 && (native || card.TargetCards.Count > 0))
        {
            WriteHeader(writer, EgoTlvQueryTag.TargetCard, checked(4 + card.TargetCards.Count * 10));
            writer.WriteUInt32((uint)card.TargetCards.Count);
            foreach (EgoCard target in native ? EgoQuerySerializer.OrderedTargets(card) : card.TargetCards)
                WriteReference(writer, target, viewer);
        }
        if ((mask & EgoTlvQueryTag.OverlayCard) != 0 && (native || card.XyzMaterials.Count > 0))
        {
            WriteHeader(writer, EgoTlvQueryTag.OverlayCard, checked(4 + card.XyzMaterials.Count * 4));
            writer.WriteUInt32((uint)card.XyzMaterials.Count);
            foreach (EgoCard material in card.XyzMaterials)
            {
                bool visible = viewer == EgoQueryViewer.OmniscientReplay ||
                    CanSeePrivate(viewer, material, IsPublicForQuery(material), material.IsHidden);
                writer.WriteUInt32(!visible ? 0U : native ? material.Data.Code : material.Code);
            }
        }
        if ((mask & EgoTlvQueryTag.Counters) != 0 && (native || card.Counters.Count > 0))
        {
            WriteHeader(writer, EgoTlvQueryTag.Counters, checked(4 + card.Counters.Count * 4));
            writer.WriteUInt32((uint)card.Counters.Count);
            foreach ((ushort type, ushort count) in native ? EgoQuerySerializer.OrderedCounters(card) : card.Counters)
                writer.WriteUInt32(type | ((uint)count << 16));
        }
        if ((mask & EgoTlvQueryTag.Owner) != 0)
        {
            if (native)
            {
                WriteHeader(writer, EgoTlvQueryTag.Owner, 1);
                writer.WriteByte((byte)card.Owner);
            }
            else
                WriteUInt32(writer, EgoTlvQueryTag.Owner, (uint)card.Owner);
        }
        if ((mask & EgoTlvQueryTag.Status) != 0)
        {
            const EgoCardStatus legacy = EgoCardStatus.Disabled | EgoCardStatus.Forbidden | EgoCardStatus.ProcComplete;
            WriteUInt32(writer, EgoTlvQueryTag.Status, (uint)(native ? card.Status : card.Status & legacy));
        }
        // EDO 和 KCG 均会无条件发送 QUERY_IS_PUBLIC。
        if (native || (mask & EgoTlvQueryTag.IsPublic) != 0)
        {
            WriteHeader(writer, EgoTlvQueryTag.IsPublic, 1);
            writer.WriteBool(isPublic);
        }
        if ((mask & EgoTlvQueryTag.LScale) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.LScale, card.GetLeftScale());
        if ((mask & EgoTlvQueryTag.RScale) != 0)
            WriteUInt32(writer, EgoTlvQueryTag.RScale, card.GetRightScale());
        if ((mask & EgoTlvQueryTag.Link) != 0 && (native || card.IsType(CardType.Link)))
        {
            WriteHeader(writer, EgoTlvQueryTag.Link, 8);
            writer.WriteUInt32(card.GetLink());
            writer.WriteUInt32(card.GetLinkMarker());
        }
        if ((mask & EgoTlvQueryTag.IsHidden) != 0)
        {
            WriteHeader(writer, EgoTlvQueryTag.IsHidden, 1);
            writer.WriteBool(isHidden);
        }
        if (!native && (mask & EgoTlvQueryTag.Cover) != 0 && card.Cover != 0)
            WriteUInt32(writer, EgoTlvQueryTag.Cover, card.Cover);

        WriteHeader(writer, EgoTlvQueryTag.End, 0);
    }

    public static IReadOnlyList<EgoTlvQueryEntry> ParseCardTlv(ReadOnlySpan<byte> tlvBytes)
    {
        if (tlvBytes.IsEmpty)
            return [];
        IReadOnlyList<EgoTlvQueryEntry>? entries = ReadCard(ref tlvBytes);
        if (!tlvBytes.IsEmpty)
            throw new FormatException("单卡 TLV 终结符后有多余数据。");
        return entries ?? [];
    }

    /// <summary>解码 EDO/KCG 整区结果，保留 null 空槽，使列表下标与场上槽位一致。</summary>
    public static IReadOnlyList<IReadOnlyList<EgoTlvQueryEntry>?> ParseLocationTlv(ReadOnlySpan<byte> data)
    {
        if (data.Length < 4 || BinaryPrimitives.ReadUInt32LittleEndian(data) != data.Length - 4)
            throw new FormatException("区域 TLV 的长度前缀与实际字节数不符。");
        data = data[4..];
        List<IReadOnlyList<EgoTlvQueryEntry>?> cards = [];
        while (!data.IsEmpty)
            cards.Add(ReadCard(ref data));
        return cards;
    }

    private static IReadOnlyList<EgoTlvQueryEntry>? ReadCard(ref ReadOnlySpan<byte> data)
    {
        List<EgoTlvQueryEntry>? entries = null;
        while (data.Length >= 2)
        {
            ushort length = BinaryPrimitives.ReadUInt16LittleEndian(data);
            data = data[2..];
            if (length == 0 && entries is null)
                return null;
            if (length < 4 || length > data.Length)
                throw new FormatException($"卡片 TLV 字段长度 {length} 无效。");

            EgoTlvQueryTag tag = (EgoTlvQueryTag)BinaryPrimitives.ReadUInt32LittleEndian(data);
            ReadOnlySpan<byte> payload = data[4..length];
            data = data[length..];
            if (tag == EgoTlvQueryTag.End)
            {
                if (!payload.IsEmpty)
                    throw new FormatException("QUERY_END 不应携带数据。");
                return entries ?? [];
            }
            (entries ??= []).Add(new EgoTlvQueryEntry(tag, payload.ToArray()));
        }
        throw new FormatException("卡片 TLV 缺少终结符。");
    }

    /// <summary>
    /// 过滤已保存的 Ego TLV。缺失位置或隐藏标记时无法确认可见性，按暗牌处理。
    /// 能直接访问卡片时请用带 viewer 的 WriteCardTlv，以保留已授权的素材信息和精简掩码。
    /// </summary>
    public static byte[] SanitizeCardTlv(ReadOnlySpan<byte> rawTlv, EgoQueryViewer viewer)
    {
        if (viewer == EgoQueryViewer.OmniscientReplay)
            return rawTlv.ToArray();
        if (viewer is not (EgoQueryViewer.Owner or EgoQueryViewer.OpponentOrSpectator))
            throw new ArgumentOutOfRangeException(nameof(viewer));

        IReadOnlyList<EgoTlvQueryEntry> entries = ParseCardTlv(rawTlv);
        bool isHidden = true;
        bool isPublic = false;
        bool isFaceUp = false;
        CardLocation location = 0;
        foreach (EgoTlvQueryEntry e in entries)
        {
            if (e.Tag == EgoTlvQueryTag.IsHidden && e.Payload.Length == 1)
                isHidden = e.Payload[0] != 0;
            else if (e.Tag == EgoTlvQueryTag.IsPublic && e.Payload.Length == 1)
                isPublic = e.Payload[0] != 0;
            else if (e.Tag == EgoTlvQueryTag.Position && e.Payload.Length == 10)
            {
                location = (CardLocation)e.Payload[1];
                CardPosition pos = (CardPosition)BinaryPrimitives.ReadUInt32LittleEndian(e.Payload.AsSpan(6, 4));
                isFaceUp = (pos & CardPosition.FaceUp) != 0;
            }
        }

        bool visible = !isHidden && location != 0 &&
            (viewer == EgoQueryViewer.Owner || isPublic || location == CardLocation.Grave || isFaceUp);
        ArrayBufferWriter<byte> buffer = new(Math.Max(6, rawTlv.Length));
        EgoBinaryWriter writer = new(buffer);
        foreach (EgoTlvQueryEntry e in entries)
        {
            // 旧查询中的素材仅有卡密，没有逐张隐藏标志。未知字段也无法证明可见。
            if (location == CardLocation.Deck || (e.Tag & ~EgoTlvQueryTag.All) != 0 ||
                e.Tag == EgoTlvQueryTag.OverlayCard || (!visible && (e.Tag & PrivateTags) != 0))
                continue;
            WriteHeader(writer, e.Tag, e.Payload.Length);
            writer.WriteBytes(e.Payload);
        }
        WriteHeader(writer, EgoTlvQueryTag.End, 0);
        return buffer.WrittenSpan.ToArray();
    }
}
