using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.Core;

public enum ClassicIdleCommand
{
    Summon = 0,
    SpecialSummon = 1,
    Reposition = 2,
    SetMonster = 3,
    SetSpell = 4,
    Activate = 5,
    BattlePhase = 6,
    EndPhase = 7,
    ShuffleHand = 8
}

/// <summary>Index 是命令组内的原始索引。同卡、同描述的效果也各占一个位置。</summary>
public readonly record struct ClassicIdleCard(
    ClassicIdleCommand Command, int Index, int Code, byte Controller, CardLocation Location,
    byte Sequence, int Description, bool FieldOnly)
{
    public int Response => (Index << 16) | (int)Command;
}

public readonly record struct ClassicIdleOptions(
    byte Player, byte SummonCount, byte SpecialSummonCount, byte RepositionCount,
    byte SetMonsterCount, byte SetSpellCount, byte ActivateCount,
    bool CanBattle, bool CanEnd, bool CanShuffle)
{
    public bool Allows(int response)
    {
        int index = response >>> 16;
        return (ClassicIdleCommand)(response & 0xffff) switch
        {
            ClassicIdleCommand.Summon => index < SummonCount,
            ClassicIdleCommand.SpecialSummon => index < SpecialSummonCount,
            ClassicIdleCommand.Reposition => index < RepositionCount,
            ClassicIdleCommand.SetMonster => index < SetMonsterCount,
            ClassicIdleCommand.SetSpell => index < SetSpellCount,
            ClassicIdleCommand.Activate => index < ActivateCount,
            ClassicIdleCommand.BattlePhase => index == 0 && CanBattle,
            ClassicIdleCommand.EndPhase => index == 0 && CanEnd,
            ClassicIdleCommand.ShuffleHand => index == 0 && CanShuffle,
            _ => false
        };
    }
}

/// <summary>只读取 Classic MSG_SELECT_IDLECMD 的消息体。控制者编号保持决斗方视角。</summary>
public static class ClassicIdlePrompt
{
    /// <summary>客户端只接收完整且有可选命令的询问。失败时不返回部分候选。</summary>
    public static bool TryRead(BinaryReader packet, out ClassicIdleOptions options, out ImmutableArray<ClassicIdleCard> cards)
    {
        var builder = ImmutableArray.CreateBuilder<ClassicIdleCard>();
        try
        {
            options = ReadLayout(new CardReader(packet, builder));
        }
        catch (EndOfStreamException)
        {
            options = default;
            cards = [];
            return false;
        }
        cards = builder.DrainToImmutable();
        return cards.Length != 0 || options.CanBattle || options.CanEnd || options.CanShuffle;
    }

    /// <summary>服务端只推进消息游标并读取计数，不分配候选列表。</summary>
    public static ClassicIdleOptions ReadSummary(CoreMessageReader reader) => ReadLayout(new SummaryReader(reader));

    private static ClassicIdleOptions ReadLayout<T>(T reader) where T : struct, IReader => new(
        reader.ReadByte(),
        reader.ReadGroup(ClassicIdleCommand.Summon),
        reader.ReadGroup(ClassicIdleCommand.SpecialSummon),
        reader.ReadGroup(ClassicIdleCommand.Reposition),
        reader.ReadGroup(ClassicIdleCommand.SetMonster),
        reader.ReadGroup(ClassicIdleCommand.SetSpell),
        reader.ReadGroup(ClassicIdleCommand.Activate),
        reader.ReadByte() != 0, reader.ReadByte() != 0, reader.ReadByte() != 0);

    private interface IReader
    {
        byte ReadByte();
        byte ReadGroup(ClassicIdleCommand command);
    }

    private readonly struct SummaryReader(CoreMessageReader reader) : IReader
    {
        public byte ReadByte() => reader.ReadByte();

        public byte ReadGroup(ClassicIdleCommand command)
        {
            byte count = reader.ReadByte();
            reader.Skip(count * (command == ClassicIdleCommand.Activate ? 11 : 7));
            return count;
        }
    }

    private readonly struct CardReader(BinaryReader reader, ImmutableArray<ClassicIdleCard>.Builder cards) : IReader
    {
        public byte ReadByte() => reader.ReadByte();

        public byte ReadGroup(ClassicIdleCommand command)
        {
            byte count = reader.ReadByte();
            bool activate = command == ClassicIdleCommand.Activate;
            for (int i = 0; i < count; ++i)
            {
                int code = reader.ReadInt32();
                // 只有发动组会用卡号最高位标记 EFFECT_FLAG_FIELD_ONLY。
                cards.Add(new(command, i, activate ? code & int.MaxValue : code,
                    reader.ReadByte(), (CardLocation)reader.ReadByte(), reader.ReadByte(),
                    activate ? reader.ReadInt32() : 0, activate && code < 0));
            }
            return count;
        }
    }
}
