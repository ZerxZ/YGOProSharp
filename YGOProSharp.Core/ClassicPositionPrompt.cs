using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.Core;

/// <summary>Classic 表示形式询问。回包必须是允许的单一表示形式，不能发送组合掩码。</summary>
public readonly record struct ClassicPositionPrompt(byte Player, int Code, CardPosition Positions)
{
    private const int BodySize = 6;
    public static ClassicPositionPrompt Read(CoreMessageReader reader) => Decode(reader.ReadSpan(BodySize));

    public static bool TryRead(BinaryReader reader, out ClassicPositionPrompt prompt)
    {
        Span<byte> body = stackalloc byte[BodySize];
        if (reader.BaseStream.ReadAtLeast(body, BodySize, throwOnEndOfStream: false) == BodySize)
        {
            var parsed = Decode(body);
            if (parsed.Player <= 1 && parsed.Positions != 0)
            {
                prompt = parsed;
                return true;
            }
        }
        prompt = default;
        return false;
    }

    private static ClassicPositionPrompt Decode(ReadOnlySpan<byte> body) =>
        new(body[0], BinaryPrimitives.ReadInt32LittleEndian(body[1..]), (CardPosition)(body[5] & 0x0f));

    public bool Allows(CardPosition position) =>
        (position is CardPosition.FaceUpAttack or CardPosition.FaceDownAttack or
            CardPosition.FaceUpDefence or CardPosition.FaceDownDefence) && (Positions & position) != 0;

    public List<CardPosition> Choices()
    {
        var result = new List<CardPosition>(4);
        for (int bit = 1; bit <= 8; bit <<= 1)
            if (Allows((CardPosition)bit))
                result.Add((CardPosition)bit);
        return result;
    }
}
