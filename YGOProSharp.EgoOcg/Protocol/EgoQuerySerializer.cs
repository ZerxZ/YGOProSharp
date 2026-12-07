using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Protocol;

/// <summary>
/// 传统 ygopro-core 二进制卡片/场地查询序列化器（隔离二进制协议编码，保持 <see cref="EgoCard"/> 与 <see cref="EgoZoneManager"/> 纯领域职责）。
/// </summary>
public static class EgoQuerySerializer
{
    public const int EmptyQueryLength = 4;

    public static int WriteSlotQuery(EgoCard? card, Span<byte> destination, uint queryFlag)
    {
        if (card is null)
        {
            BinaryPrimitives.WriteInt32LittleEndian(destination, EmptyQueryLength);
            return EmptyQueryLength;
        }
        return WriteCardQueryInfos(card, destination, queryFlag);
    }

    public static int WriteQueryInfos(this EgoCard card, Span<byte> destination, uint queryFlag) =>
        WriteCardQueryInfos(card, destination, queryFlag);

    public static int WriteCardQueryInfos(EgoCard card, Span<byte> destination, uint queryFlag)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (destination.Length < 8)
            throw new ArgumentException("Destination buffer too small for query header.", nameof(destination));

        int offset = 8;
        uint actualFlag = queryFlag;

        static void WriteUInt32(Span<byte> dst, ref int pos, uint value)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(pos, 4), value);
            pos += 4;
        }

        static void WriteInt32(Span<byte> dst, ref int pos, int value)
        {
            BinaryPrimitives.WriteInt32LittleEndian(dst.Slice(pos, 4), value);
            pos += 4;
        }

        if ((actualFlag & (uint)Query.Code) != 0)
            WriteUInt32(destination, ref offset, card.Data.Code != 0 ? card.Data.Code : card.OriginalCode);
        if ((actualFlag & (uint)Query.Position) != 0)
            WriteUInt32(destination, ref offset, card.GetInfoLocation());
        if ((actualFlag & (uint)Query.Alias) != 0)
            WriteUInt32(destination, ref offset, card.GetCode());
        if ((actualFlag & (uint)Query.Type) != 0)
            WriteUInt32(destination, ref offset, card.GetTypeFlags());
        if ((actualFlag & (uint)Query.Level) != 0)
            WriteUInt32(destination, ref offset, card.GetLevel());
        if ((actualFlag & (uint)Query.Rank) != 0)
            WriteUInt32(destination, ref offset, card.GetRank());
        if ((actualFlag & (uint)Query.Attribute) != 0)
            WriteUInt32(destination, ref offset, card.GetAttribute());
        if ((actualFlag & (uint)Query.Race) != 0)
            WriteUInt32(destination, ref offset, (uint)(card.GetRace() & 0xFFFFFFFFUL));
        if ((actualFlag & (uint)Query.Attack) != 0)
            WriteInt32(destination, ref offset, card.GetAttack());
        if ((actualFlag & (uint)Query.Defence) != 0)
            WriteInt32(destination, ref offset, card.GetDefense());
        if ((actualFlag & (uint)Query.BaseAttack) != 0)
            WriteInt32(destination, ref offset, card.BaseAttack);
        if ((actualFlag & (uint)Query.BaseDefence) != 0)
            WriteInt32(destination, ref offset, card.BaseDefense);
        if ((actualFlag & (uint)Query.Reason) != 0)
            WriteUInt32(destination, ref offset, (uint)card.Reason);
        if ((actualFlag & (uint)Query.ReasonCard) != 0)
            WriteUInt32(destination, ref offset, card.ReasonCard?.GetInfoLocation() ?? 0U);
        if ((actualFlag & (uint)Query.EquipCard) != 0)
        {
            if (card.EquipTarget is not null)
                WriteUInt32(destination, ref offset, card.EquipTarget.GetInfoLocation());
            else
                actualFlag &= ~(uint)Query.EquipCard;
        }
        if ((actualFlag & (uint)Query.TargetCard) != 0)
        {
            WriteInt32(destination, ref offset, card.TargetCards.Count);
            for (int i = 0; i < card.TargetCards.Count; i++)
                WriteUInt32(destination, ref offset, card.TargetCards[i].GetInfoLocation());
        }
        if ((actualFlag & (uint)Query.OverlayCard) != 0)
        {
            WriteInt32(destination, ref offset, card.XyzMaterials.Count);
            for (int i = 0; i < card.XyzMaterials.Count; i++)
            {
                EgoCard xm = card.XyzMaterials[i];
                WriteUInt32(destination, ref offset, xm.Data.Code != 0 ? xm.Data.Code : xm.OriginalCode);
            }
        }
        if ((actualFlag & (uint)Query.Counters) != 0)
        {
            WriteInt32(destination, ref offset, card.Counters.Count);
            foreach (KeyValuePair<ushort, ushort> kv in card.Counters)
                WriteUInt32(destination, ref offset, kv.Key | ((uint)kv.Value << 16));
        }
        if ((actualFlag & (uint)Query.Owner) != 0)
            WriteInt32(destination, ref offset, card.Owner);
        if ((actualFlag & (uint)Query.Status) != 0)
            WriteUInt32(destination, ref offset, (uint)(card.Status & (EgoCardStatus.Disabled | EgoCardStatus.Forbidden | EgoCardStatus.ProcComplete)));
        if ((actualFlag & (uint)Query.LScale) != 0)
            WriteUInt32(destination, ref offset, card.GetLeftScale());
        if ((actualFlag & (uint)Query.RScale) != 0)
            WriteUInt32(destination, ref offset, card.GetRightScale());
        if ((actualFlag & (uint)Query.Link) != 0)
        {
            WriteUInt32(destination, ref offset, card.GetLink());
            WriteUInt32(destination, ref offset, card.GetLinkMarker());
        }

        BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(0, 4), offset);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(4, 4), actualFlag);
        return offset;
    }

    public static int QueryFieldCard(EgoDuel duel, int player, CardLocation location, Span<byte> destination, uint queryFlag)
    {
        if ((uint)player > 1U)
            return 0;

        EgoPlayerField field = duel.Players[player];
        int offset = 0;

        if (location == CardLocation.MonsterZone)
        {
            for (int i = 0; i < field.MonsterZones.Length; i++)
                offset += WriteSlotQuery(field.MonsterZones[i], destination[offset..], queryFlag);
            return offset;
        }

        if (location == CardLocation.SpellZone)
        {
            for (int i = 0; i < field.SpellZones.Length; i++)
                offset += WriteSlotQuery(field.SpellZones[i], destination[offset..], queryFlag);
            return offset;
        }

        List<EgoCard>? list = field.GetCardList(location);
        if (list is null)
            return 0;

        for (int i = 0; i < list.Count; i++)
            offset += WriteCardQueryInfos(list[i], destination[offset..], queryFlag);
        return offset;
    }

    public static int QueryFieldInfo(EgoDuel duel, Span<byte> destination)
    {
        int offset = 0;
        destination[offset++] = (byte)GameMessage.ReloadField;
        destination[offset++] = (byte)duel.MasterRule;

        for (int p = 0; p < 2; p++)
        {
            EgoPlayerField field = duel.Players[p];
            BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(offset, 4), field.LifePoints);
            offset += 4;

            for (int m = 0; m < EgoPlayerField.MonsterZoneCount; m++)
            {
                if (field.MonsterZones[m] is { } mc)
                {
                    destination[offset++] = 1;
                    destination[offset++] = (byte)mc.Position;
                    destination[offset++] = (byte)mc.XyzMaterials.Count;
                }
                else
                {
                    destination[offset++] = 0;
                }
            }

            for (int s = 0; s < EgoPlayerField.SpellZoneCount; s++)
            {
                if (field.SpellZones[s] is { } sc)
                {
                    destination[offset++] = 1;
                    destination[offset++] = (byte)sc.Position;
                }
                else
                {
                    destination[offset++] = 0;
                }
            }

            int extraPendulumCount = 0;
            for (int i = 0; i < field.Extra.Count; i++)
            {
                if (field.Extra[i].IsFaceUp)
                    extraPendulumCount++;
            }

            destination[offset++] = (byte)Math.Min(255, field.MainDeck.Count);
            destination[offset++] = (byte)Math.Min(255, field.Hand.Count);
            destination[offset++] = (byte)Math.Min(255, field.Grave.Count);
            destination[offset++] = (byte)Math.Min(255, field.Removed.Count);
            destination[offset++] = (byte)Math.Min(255, field.Extra.Count);
            destination[offset++] = (byte)Math.Min(255, extraPendulumCount);
        }

        IReadOnlyList<EgoChainLink> chain = duel.CurrentChain;
        destination[offset++] = (byte)chain.Count;
        for (int i = 0; i < chain.Count; i++)
        {
            EgoChainLink link = chain[i];
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(offset, 4), link.TriggerCode != 0 ? link.TriggerCode : link.Handler.Code);
            offset += 4;
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(offset, 4), link.Handler.GetInfoLocation());
            offset += 4;
            destination[offset++] = (byte)link.TriggerController;
            destination[offset++] = (byte)link.TriggerLocation;
            destination[offset++] = (byte)link.TriggerSequence;
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(offset, 4), link.Effect.Description);
            offset += 4;
        }

        return offset;
    }
}
