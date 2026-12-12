using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Protocol;

/// <summary>
/// EDO/KCG OCG_QueryInfo。单查素材时 Location 为宿主区域与 Overlay 的组合，
/// Sequence 为宿主槽位，OverlaySequence 为素材序号。整区查询忽略两个序号。
/// </summary>
public readonly record struct EgoQueryInfo(
    EgoTlvQueryTag Flags,
    byte Controller,
    CardLocation Location,
    uint Sequence = 0,
    uint OverlaySequence = 0);

/// <summary>EDOPro 与 KCG 的 OCG_DuelQuery 族使用同一查询布局。</summary>
internal static class EgoModernQuerySerializer
{
    private static bool IsValid(in EgoQueryInfo info) =>
        info.Controller <= 1 && BitOperations.IsPow2((uint)(info.Location & ~CardLocation.Overlay));

    private static EgoCard? ResolveCard(EgoDuel duel, in EgoQueryInfo info)
    {
        if (!IsValid(info) || info.Sequence > int.MaxValue)
            return null;

        CardLocation location = info.Location & ~CardLocation.Overlay;
        int sequence = (int)info.Sequence;
        EgoPlayerField field = duel.Players[info.Controller];
        EgoCard? card = location switch
        {
            (CardLocation)EgoSymbolicLocation.MMZone => sequence < duel.Ruleset.MainMonsterSlots.Length
                ? field.MonsterZones[duel.Ruleset.MainMonsterSlots[sequence]] : null,
            (CardLocation)EgoSymbolicLocation.STZone => sequence < duel.Ruleset.MainSpellSlots.Length
                ? field.SpellZones[duel.Ruleset.MainSpellSlots[sequence]] : null,
            (CardLocation)EgoSymbolicLocation.EMZone => sequence < 2
                ? field.MonsterZones[EgoPlayerField.MainMonsterZoneCount + sequence] : null,
            CardLocation.FieldZone when sequence != 0 => null,
            CardLocation.PendulumZone when sequence > 1 => null,
            _ => duel.GetFieldCard(info.Controller, location, sequence)
        };
        if (card is null || (info.Location & CardLocation.Overlay) == 0)
            return card;
        return info.OverlaySequence < card.XyzMaterials.Count
            ? card.XyzMaterials[(int)info.OverlaySequence] : null;
    }

    private static EgoBinaryWriter CreateWriter(ArrayBufferWriter<byte> buffer, EgoDuel duel) =>
        new(buffer, duel.Options.Profile == EgoApiProfile.Kcg ? EgoApiProfile.Kcg : EgoApiProfile.Edo);

    internal static byte[] QueryCard(EgoDuel duel, in EgoQueryInfo info, EgoQueryViewer viewer)
    {
        if (ResolveCard(duel, info) is not { } card)
            return [];

        ArrayBufferWriter<byte> buffer = new(256);
        EgoBinaryWriter writer = CreateWriter(buffer, duel);
        EgoTlvQueryCodec.WriteCard(writer, card, info.Flags, viewer);
        return buffer.WrittenSpan.ToArray();
    }

    internal static byte[] QueryLocation(EgoDuel duel, in EgoQueryInfo info, EgoQueryViewer viewer)
    {
        if (!IsValid(info))
            return [];

        ArrayBufferWriter<byte> buffer = new();
        EgoBinaryWriter writer = CreateWriter(buffer, duel);
        writer.WriteUInt32(0U);
        if ((info.Location & CardLocation.Overlay) != 0)
        {
            // 原生整区接口的叠放查询只返回一个空槽。素材明细由单卡查询提供。
            writer.WriteUInt16(0);
        }
        else if (EgoQuerySerializer.GetSlots(duel.Players[info.Controller], info.Location) is { } cards)
        {
            foreach (EgoCard? card in cards)
            {
                if (card is null)
                    writer.WriteUInt16(0);
                else
                    EgoTlvQueryCodec.WriteCard(writer, card, info.Flags, viewer);
            }
        }
        byte[] result = buffer.WrittenSpan.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(result, (uint)result.Length - 4);
        return result;
    }

    private static void WriteSlots(EgoBinaryWriter writer, EgoCard?[] cards)
    {
        foreach (EgoCard? card in cards)
        {
            writer.WriteByte((byte)(card is null ? 0 : 1));
            if (card is null)
                continue;
            writer.WriteByte((byte)card.Position);
            writer.WriteUInt32((uint)card.XyzMaterials.Count);
        }
    }

    internal static byte[] QueryField(EgoDuel duel)
    {
        ArrayBufferWriter<byte> buffer = new(192);
        EgoBinaryWriter writer = CreateWriter(buffer, duel);
        writer.WriteUInt32(unchecked((uint)duel.Flags));
        foreach (EgoPlayerField field in duel.Players)
        {
            writer.WriteInt32(field.LifePoints);
            WriteSlots(writer, field.MonsterZones);
            WriteSlots(writer, field.SpellZones);
            writer.WriteUInt32((uint)field.MainDeck.Count);
            writer.WriteUInt32((uint)field.Hand.Count);
            writer.WriteUInt32((uint)field.Grave.Count);
            writer.WriteUInt32((uint)field.Removed.Count);
            writer.WriteUInt32((uint)field.Extra.Count);
            writer.WriteUInt32((uint)EgoQuerySerializer.CountFaceUpPendulums(field));
        }
        writer.WriteUInt32((uint)duel.CurrentChain.Count);
        foreach (EgoChainLink link in duel.CurrentChain)
        {
            writer.WriteUInt32(link.Handler.Data.Code);
            writer.WriteLocation(link.Handler);
            writer.WriteByte((byte)link.TriggerController);
            writer.WriteByte((byte)link.TriggerLocation);
            writer.WriteUInt32((uint)link.TriggerSequence);
            writer.WriteUInt64(link.Effect.ExtendedDescription != 0 ? link.Effect.ExtendedDescription : link.Effect.Description);
        }
        return buffer.WrittenSpan.ToArray();
    }
}
