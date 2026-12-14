using System.Buffers.Binary;
using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.Core;

/// <summary>数组下标就是连锁响应值。同卡的不同效果不能合并。</summary>
public readonly record struct ClassicChainEffect(byte Flag, bool Forced, int Code, byte Controller,
    CardLocation Location, byte Sequence, byte SubSequence, int Description)
{
    internal const int Size = 14;

    public static ClassicChainEffect Read(CoreMessageReader reader) => Decode(reader.ReadSpan(Size));

    internal static ClassicChainEffect Decode(ReadOnlySpan<byte> entry) =>
        new(entry[0], entry[1] != 0, BinaryPrimitives.ReadInt32LittleEndian(entry[2..]),
            entry[6], (CardLocation)entry[7], entry[8], entry[9], BinaryPrimitives.ReadInt32LittleEndian(entry[10..]));
}

/// <summary>只解码 Classic MSG_SELECT_CHAIN。空窗口合法，此时应答 -1。</summary>
public readonly record struct ClassicChainPrompt(byte Player, byte SpecialCount, int Hint1, int Hint2,
    ImmutableArray<ClassicChainEffect> Effects)
{
    public const int HeaderSize = 11;

    public static bool TryRead(BinaryReader packet, out ClassicChainPrompt prompt)
    {
        try
        {
            Span<byte> header = stackalloc byte[HeaderSize];
            packet.BaseStream.ReadExactly(header);
            int count = header[1];
            var effects = ImmutableArray.CreateBuilder<ClassicChainEffect>(count);
            Span<byte> entry = stackalloc byte[ClassicChainEffect.Size];
            for (int i = 0; i < count; ++i)
            {
                packet.BaseStream.ReadExactly(entry);
                effects.Add(ClassicChainEffect.Decode(entry));
            }
            prompt = new(header[0], header[2], BinaryPrimitives.ReadInt32LittleEndian(header[3..]),
                BinaryPrimitives.ReadInt32LittleEndian(header[7..]), effects.MoveToImmutable());
            return true;
        }
        catch (EndOfStreamException)
        {
            prompt = default;
            return false;
        }
    }
}
