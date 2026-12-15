using System.Buffers.Binary;
using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.Core;

/// <summary>Classic 战斗菜单中发动和攻击各有独立的候选下标。</summary>
public readonly record struct ClassicBattleCard(int Code, byte Controller, CardLocation Location, byte Sequence,
    int Description, bool FieldOnly, bool CanDirectAttack)
{
    internal static int EntrySize(bool activation) => activation ? 11 : 8;

    public static ClassicBattleCard Read(CoreMessageReader reader, bool activation) =>
        Decode(reader.ReadSpan(EntrySize(activation)), activation);

    internal static ClassicBattleCard Decode(ReadOnlySpan<byte> entry, bool activation)
    {
        int raw = BinaryPrimitives.ReadInt32LittleEndian(entry);
        return new(activation ? raw & int.MaxValue : raw, entry[4], (CardLocation)entry[5], entry[6],
            activation ? BinaryPrimitives.ReadInt32LittleEndian(entry[7..]) : 0,
            activation && raw < 0, !activation && entry[7] != 0);
    }
}

public readonly record struct ClassicBattlePrompt(byte Player, ImmutableArray<ClassicBattleCard> Effects,
    ImmutableArray<ClassicBattleCard> Attackers, bool CanMainPhaseTwo, bool CanEnd)
{
    public bool Allows(int response) => (response & 0xffff) switch
    {
        0 => (response >>> 16) < Effects.Length,
        1 => (response >>> 16) < Attackers.Length,
        2 => response == 2 && CanMainPhaseTwo,
        3 => response == 3 && CanEnd,
        _ => false
    };

    public static bool TryRead(BinaryReader packet, out ClassicBattlePrompt prompt)
    {
        try
        {
            prompt = new(packet.ReadByte(), Group(packet, true), Group(packet, false),
                packet.ReadByte() != 0, packet.ReadByte() != 0);
            return !prompt.Effects.IsEmpty || !prompt.Attackers.IsEmpty || prompt.CanMainPhaseTwo || prompt.CanEnd;
        }
        catch (EndOfStreamException)
        {
            prompt = default;
            return false;
        }
    }

    private static ImmutableArray<ClassicBattleCard> Group(BinaryReader reader, bool activation)
    {
        int count = reader.ReadByte();
        var cards = ImmutableArray.CreateBuilder<ClassicBattleCard>(count);
        Span<byte> entry = stackalloc byte[ClassicBattleCard.EntrySize(activation)];
        for (int i = 0; i < count; i++)
        {
            reader.BaseStream.ReadExactly(entry);
            cards.Add(ClassicBattleCard.Decode(entry, activation));
        }
        return cards.MoveToImmutable();
    }
}
