using System.Buffers.Binary;
using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.Core;

/// <summary>Classic 选和条目没有表示形式，末尾四字节是贡献值。</summary>
public readonly record struct ClassicSumCard(int Code, byte Controller, CardLocation Location, byte Sequence, uint Parameter)
{
    public SelectSumCandidate Values => SelectSumCandidate.FromPackedOpParam(Code, Parameter);

    internal static ClassicSumCard Decode(ReadOnlySpan<byte> entry) =>
        new(BinaryPrimitives.ReadInt32LittleEndian(entry), entry[4], (CardLocation)entry[5], entry[6],
            BinaryPrimitives.ReadUInt32LittleEndian(entry[7..]));

    public static ClassicSumCard Read(CoreMessageReader reader) => Decode(reader.ReadSpan(11));
}

/// <summary>精确模式的 Min 和 Max 只统计可选组，必选组另计。</summary>
public readonly record struct ClassicSumPrompt(bool Exact, byte Player, int Target, byte Min, byte Max,
    ImmutableArray<ClassicSumCard> Mandatory, ImmutableArray<ClassicSumCard> Cards)
{
    public static bool TryRead(BinaryReader packet, out ClassicSumPrompt prompt)
    {
        try
        {
            byte mode = packet.ReadByte();
            if (mode > 1)
            {
                prompt = default;
                return false;
            }
            prompt = new(mode == 0, packet.ReadByte(), packet.ReadInt32(), packet.ReadByte(), packet.ReadByte(),
                ReadGroup(packet), ReadGroup(packet));
            return true;
        }
        catch (EndOfStreamException)
        {
            prompt = default;
            return false;
        }
    }

    /// <summary>必选组的占位字节固定为零，可选组下标以本次询问为准。</summary>
    public byte[] EncodeResponse(ReadOnlySpan<int> indices)
    {
        int count = Mandatory.Length + indices.Length;
        if (count > 63)
            throw new ArgumentOutOfRangeException(nameof(indices));
        var response = new byte[count + 1];
        response[0] = (byte)count;
        for (int i = 0; i < indices.Length; i++)
        {
            if ((uint)indices[i] >= (uint)Cards.Length || indices[..i].Contains(indices[i]))
                throw new ArgumentException("选和候选下标重复或越界。", nameof(indices));
            response[1 + Mandatory.Length + i] = (byte)indices[i];
        }
        return response;
    }

    private static ImmutableArray<ClassicSumCard> ReadGroup(BinaryReader reader)
    {
        int count = reader.ReadByte();
        var cards = ImmutableArray.CreateBuilder<ClassicSumCard>(count);
        Span<byte> entry = stackalloc byte[11];
        for (int i = 0; i < count; i++)
        {
            reader.BaseStream.ReadExactly(entry);
            cards.Add(ClassicSumCard.Decode(entry));
        }
        return cards.MoveToImmutable();
    }
}
