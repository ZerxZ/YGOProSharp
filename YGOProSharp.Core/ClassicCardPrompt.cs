using System.Buffers.Binary;
using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.Core;

/// <summary>末字节可能是表示形式、超量素材序号或解放权重，保留原始值。</summary>
public readonly record struct ClassicCardCandidate(int Code, byte Controller, CardLocation Location,
    byte Sequence, byte Parameter)
{
    internal const int Size = 8;

    public static ClassicCardCandidate Read(CoreMessageReader reader) => Decode(reader.ReadSpan(Size));

    internal static ClassicCardCandidate Decode(ReadOnlySpan<byte> entry) =>
        new(BinaryPrimitives.ReadInt32LittleEndian(entry), entry[4], (CardLocation)entry[5], entry[6], entry[7]);
}

/// <summary>Classic 普通选卡和解放共用一种格式。逐步选卡另有完成标记与可撤回组。</summary>
public readonly record struct ClassicCardPrompt(byte Player, bool Finishable, bool Cancelable, byte Min, byte Max,
    ImmutableArray<ClassicCardCandidate> Cards, ImmutableArray<ClassicCardCandidate> Selected)
{
    public static bool TryRead(BinaryReader packet, bool stepwise, out ClassicCardPrompt prompt)
    {
        try
        {
            byte player = packet.ReadByte();
            bool finishable = stepwise && packet.ReadByte() != 0;
            bool cancelable = packet.ReadByte() != 0;
            byte min = packet.ReadByte();
            byte max = packet.ReadByte();
            var cards = ReadGroup(packet);
            prompt = new(player, finishable, cancelable, min, max, cards, stepwise ? ReadGroup(packet) : []);
            return true;
        }
        catch (EndOfStreamException)
        {
            prompt = default;
            return false;
        }
    }

    private static ImmutableArray<ClassicCardCandidate> ReadGroup(BinaryReader packet)
    {
        int count = packet.ReadByte();
        var cards = ImmutableArray.CreateBuilder<ClassicCardCandidate>(count);
        Span<byte> entry = stackalloc byte[ClassicCardCandidate.Size];
        for (int i = 0; i < count; ++i)
        {
            packet.BaseStream.ReadExactly(entry);
            cards.Add(ClassicCardCandidate.Decode(entry));
        }
        return cards.MoveToImmutable();
    }
}
