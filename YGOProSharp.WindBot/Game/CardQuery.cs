using System.Numerics;
using System.Runtime.CompilerServices;

namespace WindBot.Game;

/// <summary>先在查询块边界内完整解码，成功后再写入卡片和双向关联。</summary>
internal struct CardQuery
{
    internal enum Block { End, Empty, Skip, Data }

    // 经典查询按标志位从低到高写入，每个字段占一个字，连接标记和变长列表另存。
    // 0x100000 是保留位，内核可能回传该位，但不写数据。
    private const Query Supported = Query.Code | Query.Position | Query.Alias | Query.Type | Query.Level
        | Query.Rank | Query.Attribute | Query.Race | Query.Attack | Query.Defence | Query.BaseAttack
        | Query.BaseDefence | Query.Reason | Query.ReasonCard | Query.EquipCard | Query.TargetCard
        | Query.OverlayCard | Query.Counters | Query.Owner | Query.Status | Query.LScale | Query.RScale | Query.Link;

    [InlineArray(24)] // 最后一位 Query.Link = 1 << 23
    private struct Words { private int _first; }

    private Words _words;
    private Query _flags;
    internal int LinkMarker { get; private set; }
    internal readonly int? EquipAddress => Has(Query.EquipCard) ? this[Query.EquipCard] : null;
    internal int[] Targets { get; private set; }
    internal int[] Overlays { get; private set; }

    internal readonly bool Has(Query field) => (_flags & field) != 0;
    internal readonly int this[Query field] => _words[BitOperations.TrailingZeroCount((uint)field)];

    internal static Block ReadBlock(BinaryReader packet, out CardQuery query)
    {
        query = default;
        var stream = packet.BaseStream;
        if (stream.Length - stream.Position < sizeof(int))
            return Block.End;
        int length = packet.ReadInt32();
        if (length < sizeof(int) || length - sizeof(int) > stream.Length - stream.Position)
            return Block.End;
        if (length == sizeof(int))
            return Block.Empty;

        long end = stream.Position + length - sizeof(int);
        bool valid = TryRead(packet, end, out query);
        // 已知外层长度时，坏块不影响下一格。空掩码只表示没有可见的更新。
        stream.Position = end;
        return valid && query._flags != 0 ? Block.Data : Block.Skip;
    }

    internal static bool TryRead(BinaryReader packet, long end, out CardQuery query)
    {
        query = default;
        var stream = packet.BaseStream;
        if (end - stream.Position < sizeof(int))
            return false;

        query._flags = (Query)packet.ReadInt32() & Supported;
        for (uint bits = (uint)query._flags; bits != 0; bits &= bits - 1)
        {
            if (end - stream.Position < sizeof(int))
                return false;
            int index = BitOperations.TrailingZeroCount(bits);
            int value = packet.ReadInt32();
            query._words[index] = value;
            var field = (Query)(1u << index);
            if (field == Query.Link)
            {
                if (end - stream.Position < sizeof(int))
                    return false;
                query.LinkMarker = packet.ReadInt32();
            }
            else if (field is Query.TargetCard or Query.OverlayCard or Query.Counters)
            {
                if (value < 0 || value > (end - stream.Position) / sizeof(int))
                    return false;
                if (field == Query.Counters)
                {
                    stream.Position += (long)value * sizeof(int);
                    continue;
                }

                int[] entries = value == 0 ? [] : new int[value];
                for (int i = 0; i < entries.Length; i++)
                    entries[i] = packet.ReadInt32();
                if (field == Query.TargetCard)
                    query.Targets = entries;
                else
                    query.Overlays = entries;
            }
        }
        return true;
    }
}
