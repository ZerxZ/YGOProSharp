using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Protocol;

/// <summary>经典 ygopro-core 查询。长度包含自身，字段按标志位从低到高排列。</summary>
public static class EgoQuerySerializer
{
    public const int EmptyQueryLength = 4;
    private const Query CachedFields = Query.Alias | Query.Type | Query.Level | Query.Rank |
        Query.Attribute | Query.Race | Query.Attack | Query.Defence | Query.BaseAttack |
        Query.BaseDefence | Query.Reason | Query.Status | Query.LScale | Query.RScale | Query.Link;
    private const Query SupportedFields = CachedFields | Query.Code | Query.Position | Query.ReasonCard |
        Query.EquipCard | Query.TargetCard | Query.OverlayCard | Query.Counters | Query.Owner;

    // 以 QUERY_* 的位序保存标量。Link 和 LinkMarker 是一个不可拆分的 8 字节字段。
    [InlineArray(24)]
    internal struct FieldValues
    {
        private ulong _first;
    }

    internal sealed class CardCache
    {
        internal Query Known;
        internal FieldValues Values;
    }

    private static uint PublicLocation(EgoCard card) =>
        card.IsOnField && card.HasActiveEffect(EgoEffectCode.RevealOnfield)
            ? card.GetInfoLocation() | 0x80000000U // POS_REVEAL
            : card.GetInfoLocation();

    // 原生集合分别按实例 ID、指示物类型升序遍历。超量素材则必须保持实际叠放顺序。
    internal static IEnumerable<EgoCard> OrderedTargets(EgoCard card) => card.TargetCards.Count < 2
        ? card.TargetCards : card.TargetCards.OrderBy(static target => target.CardId);

    internal static IEnumerable<KeyValuePair<ushort, ushort>> OrderedCounters(EgoCard card) => card.Counters.Count < 2
        ? card.Counters : card.Counters.OrderBy(static counter => counter.Key);

    private static ulong ReadValue(EgoCard card, Query field) => field switch
    {
        Query.Code => card.Data.Code,
        Query.Position => PublicLocation(card),
        Query.Alias => card.GetCode(),
        Query.Type => card.GetTypeFlags(),
        Query.Level => card.GetLevel(),
        Query.Rank => card.GetRank(),
        Query.Attribute => card.GetAttribute(),
        Query.Race => unchecked((uint)card.GetRace()),
        Query.Attack => unchecked((uint)card.GetAttack()),
        Query.Defence => unchecked((uint)card.GetDefense()),
        Query.BaseAttack => unchecked((uint)card.BaseAttack),
        Query.BaseDefence => unchecked((uint)card.BaseDefense),
        Query.Reason => (uint)card.Reason,
        Query.ReasonCard => card.ReasonCard?.GetInfoLocation() ?? 0U,
        Query.EquipCard => card.EquipTarget!.GetInfoLocation(),
        Query.TargetCard => (uint)card.TargetCards.Count,
        Query.OverlayCard => (uint)card.XyzMaterials.Count,
        Query.Counters => (uint)card.Counters.Count,
        Query.Owner => (uint)card.Owner,
        Query.Status => (uint)(card.Status & (EgoCardStatus.Disabled | EgoCardStatus.Forbidden | EgoCardStatus.ProcComplete)),
        Query.LScale => card.GetLeftScale(),
        Query.RScale => card.GetRightScale(),
        Query.Link => card.GetLink() | ((ulong)card.GetLinkMarker() << 32),
        _ => throw new ArgumentOutOfRangeException(nameof(field))
    };

    // 只求值一次。整区先计算实际长度，缓冲区过小时不写半个查询，也不丢失下一次增量。
    private readonly struct SlotQuery
    {
        private readonly EgoCard? _card;
        private readonly CardCache? _cache;
        private readonly FieldValues _values;
        private readonly Query _flags;
        private readonly uint _reserved;
        private readonly Query _known;
        public readonly int Length;

        public SlotQuery(EgoCard? card, uint queryFlag, bool useCache)
        {
            _card = card;
            if (card is null)
            {
                Length = EmptyQueryLength;
                return;
            }

            _cache = card.Duel?.ClassicQueryCache.GetOrCreateValue(card);
            _values = _cache?.Values ?? default;
            _known = _cache?.Known ?? 0;
            // 经典内核在头部回传保留位（默认掩码含 0x100000），这些位本身不占数据字。
            _reserved = queryFlag & ~(uint)SupportedFields;
            Query requested = (Query)queryFlag & SupportedFields;
            if (card.EquipTarget is null)
                requested &= ~Query.EquipCard;

            Length = 8;
            for (uint bits = (uint)requested; bits != 0; bits &= bits - 1)
            {
                int index = BitOperations.TrailingZeroCount(bits);
                Query field = (Query)(1U << index);
                ulong value = ReadValue(card, field);
                bool same = (_known & field) != 0 && _values[index] == value;
                if (field == Query.Position && !same)
                    _known = 0;
                if (useCache && same && (field & CachedFields) != 0)
                    continue;

                _values[index] = value;
                _flags |= field;
                _known |= field;
                int extraWords = field switch
                {
                    Query.Link => 1,
                    Query.TargetCard or Query.OverlayCard or Query.Counters => (int)value,
                    _ => 0
                };
                Length = checked(Length + 4 + 4 * extraWords);
            }
        }

        public int Write(Span<byte> destination)
        {
            EnsureSize(destination, Length);
            BinaryPrimitives.WriteInt32LittleEndian(destination, Length);
            if (_card is null)
                return Length;
            BinaryPrimitives.WriteUInt32LittleEndian(destination[4..], (uint)_flags | _reserved);
            int offset = 8;
            for (uint bits = (uint)_flags; bits != 0; bits &= bits - 1)
            {
                int index = BitOperations.TrailingZeroCount(bits);
                Query field = (Query)(1U << index);
                if (field == Query.Link)
                {
                    BinaryPrimitives.WriteUInt64LittleEndian(destination[offset..], _values[index]);
                    offset += 8;
                    continue;
                }

                WriteWord(destination, ref offset, (uint)_values[index]);
                switch (field)
                {
                    case Query.TargetCard:
                        foreach (EgoCard target in OrderedTargets(_card))
                            WriteWord(destination, ref offset, target.GetInfoLocation());
                        break;
                    case Query.OverlayCard:
                        foreach (EgoCard material in _card.XyzMaterials)
                            WriteWord(destination, ref offset, material.Data.Code);
                        break;
                    case Query.Counters:
                        foreach ((ushort type, ushort count) in OrderedCounters(_card))
                            WriteWord(destination, ref offset, type | ((uint)count << 16));
                        break;
                }
            }

            if (_cache is not null)
            {
                _cache.Known = _known;
                _cache.Values = _values;
            }
            return Length;
        }
    }

    private static void WriteWord(Span<byte> destination, ref int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(destination[offset..], value);
        offset += 4;
    }

    private static void EnsureSize(Span<byte> destination, int length)
    {
        if (destination.Length < length)
            throw new ArgumentException($"查询缓冲区至少需要 {length} 字节。", nameof(destination));
    }

    public static int WriteSlotQuery(EgoCard? card, Span<byte> destination, uint queryFlag) =>
        WriteSlotQuery(card, destination, queryFlag, false);

    public static int WriteSlotQuery(EgoCard? card, Span<byte> destination, uint queryFlag, bool useCache) =>
        new SlotQuery(card, queryFlag, useCache).Write(destination);

    public static int WriteQueryInfos(this EgoCard card, Span<byte> destination, uint queryFlag) =>
        WriteCardQueryInfos(card, destination, queryFlag);

    public static int WriteCardQueryInfos(EgoCard card, Span<byte> destination, uint queryFlag)
    {
        ArgumentNullException.ThrowIfNull(card);
        return WriteSlotQuery(card, destination, queryFlag);
    }

    internal static IReadOnlyList<EgoCard?>? GetSlots(EgoPlayerField field, CardLocation location) => location switch
    {
        CardLocation.MonsterZone => field.MonsterZones,
        CardLocation.SpellZone => field.SpellZones,
        _ => field.GetCardList(location)
    };

    public static int QueryFieldCard(EgoDuel duel, int player, CardLocation location, Span<byte> destination, uint queryFlag) =>
        QueryFieldCard(duel, player, location, destination, queryFlag, false);

    public static int QueryFieldCard(EgoDuel duel, int player, CardLocation location, Span<byte> destination, uint queryFlag, bool useCache)
    {
        if ((uint)player > 1 || GetSlots(duel.Players[player], location) is not { Count: > 0 } cards)
            return 0;

        int count = cards.Count;
        SlotQuery[] queries = ArrayPool<SlotQuery>.Shared.Rent(count);
        try
        {
            int length = 0;
            for (int i = 0; i < count; i++)
            {
                queries[i] = new SlotQuery(cards[i], queryFlag, useCache);
                length = checked(length + queries[i].Length);
            }

            EnsureSize(destination, length);
            int offset = 0;
            for (int i = 0; i < count; i++)
                offset += queries[i].Write(destination[offset..]);
            return offset;
        }
        finally
        {
            ArrayPool<SlotQuery>.Shared.Return(queries, clearArray: true);
        }
    }

    internal static int CountFaceUpPendulums(EgoPlayerField field) =>
        field.Extra.Count(static card => card.IsFaceUp && (card.Data.Type & (uint)CardType.Pendulum) != 0);

    public static int QueryFieldInfo(EgoDuel duel, Span<byte> destination)
    {
        IReadOnlyList<EgoChainLink> chain = duel.CurrentChain;
        // 每方 LP、槽位存在标记、6 项区域计数。每条连锁另占 15 字节。
        int length = checked(3 + 15 * chain.Count);
        foreach (EgoPlayerField field in duel.Players)
        {
            length += 4 + field.MonsterZones.Length + field.SpellZones.Length + 6;
            length += 2 * field.GetMainMonsterCount() + field.GetSpellZoneCount();
        }
        EnsureSize(destination, length);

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

            destination[offset++] = (byte)Math.Min(255, field.MainDeck.Count);
            destination[offset++] = (byte)Math.Min(255, field.Hand.Count);
            destination[offset++] = (byte)Math.Min(255, field.Grave.Count);
            destination[offset++] = (byte)Math.Min(255, field.Removed.Count);
            destination[offset++] = (byte)Math.Min(255, field.Extra.Count);
            destination[offset++] = (byte)Math.Min(255, CountFaceUpPendulums(field));
        }

        destination[offset++] = (byte)chain.Count;
        for (int i = 0; i < chain.Count; i++)
        {
            EgoChainLink link = chain[i];
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(offset, 4), link.Handler.Data.Code);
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
