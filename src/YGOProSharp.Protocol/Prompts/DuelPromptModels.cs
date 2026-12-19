namespace YGOProSharp.Protocol.Prompts;

/// <summary>强类型决斗询问基类。单机玩家、声明式 Bot 与 MCP 席位统一消费此模型，杜绝重复手写二进制解析。</summary>
public abstract record DuelPrompt(byte WaitingTeamSide);

public sealed record IdleActionEntry(int ActionIndex, uint Code, byte Controller, byte Location, int Sequence, ulong Description = 0);

public sealed record IdleCmdPrompt(
    byte WaitingTeamSide,
    IReadOnlyList<IdleActionEntry> Summonable,
    IReadOnlyList<IdleActionEntry> SpecialSummonable,
    IReadOnlyList<IdleActionEntry> Repositionable,
    IReadOnlyList<IdleActionEntry> MonsterSettable,
    IReadOnlyList<IdleActionEntry> SpellSettable,
    IReadOnlyList<IdleActionEntry> Activatable,
    bool CanEnterBattlePhase,
    bool CanEndTurn,
    bool CanShuffleHand) : DuelPrompt(WaitingTeamSide)
{
    /// <summary>编码标准 32 位命令响应：(index &lt;&lt; 16) | actionType（0..5 为卡操作，6=进战阶，7=结束回合，8=切手牌）。</summary>
    public static byte[] BuildResponse(int actionType, int index = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(actionType);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(actionType, 8);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        int value = (index << 16) | (actionType & 0xFFFF);
        return BitConverter.GetBytes(value);
    }
}

public sealed record BattleActionEntry(
    int ActionIndex,
    uint Code,
    byte Controller,
    byte Location,
    int Sequence,
    ulong Description,
    bool CanDirectAttack);

public sealed record BattleCmdPrompt(
    byte WaitingTeamSide,
    IReadOnlyList<BattleActionEntry> Activatable,
    IReadOnlyList<BattleActionEntry> Attackable,
    bool CanEnterMainPhase2,
    bool CanEndTurn) : DuelPrompt(WaitingTeamSide)
{
    /// <summary>actionType: 0=发动效果, 1=攻击宣言, 2=进主要阶段2, 3=结束回合。</summary>
    public static byte[] BuildResponse(int actionType, int index = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(actionType);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(actionType, 3);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return BitConverter.GetBytes((index << 16) | (actionType & 0xFFFF));
    }
}

public sealed record ChainOptionEntry(
    int ChainOptionIndex,
    byte EffectFlag,
    bool IsForced,
    uint Code,
    byte Controller,
    byte Location,
    int Sequence,
    int SubSequence,
    ulong Description);

public sealed record ChainPrompt(
    byte WaitingTeamSide,
    byte SpecialCount,
    bool HasForced,
    uint HintTiming0,
    uint HintTiming1,
    IReadOnlyList<ChainOptionEntry> Options) : DuelPrompt(WaitingTeamSide)
{
    public static byte[] BuildCancelResponse() => BitConverter.GetBytes(-1);
    public static byte[] BuildSelectResponse(int optionIndex) => BitConverter.GetBytes(optionIndex);
}

public sealed record YesNoPrompt(byte WaitingTeamSide, ulong Description) : DuelPrompt(WaitingTeamSide)
{
    public static byte[] BuildResponse(bool accept) => BitConverter.GetBytes(accept ? 1 : 0);
}

public sealed record EffectYesNoPrompt(
    byte WaitingTeamSide,
    uint Code,
    byte Controller,
    byte Location,
    int Sequence,
    int Position,
    ulong Description) : DuelPrompt(WaitingTeamSide)
{
    public static byte[] BuildResponse(bool accept) => BitConverter.GetBytes(accept ? 1 : 0);
}

public sealed record OptionPrompt(byte WaitingTeamSide, IReadOnlyList<ulong> Options) : DuelPrompt(WaitingTeamSide)
{
    public static byte[] BuildResponse(int selectedIndex) => BitConverter.GetBytes(selectedIndex);
}

public sealed record PlacePrompt(byte WaitingTeamSide, byte MinCount, uint SelectableFieldMask) : DuelPrompt(WaitingTeamSide)
{
    public static byte[] BuildSinglePlaceResponse(byte player, byte location, byte sequence) =>
        [player, location, sequence];
}

public sealed record PositionPrompt(byte WaitingTeamSide, uint Code, byte AllowedPositionsMask) : DuelPrompt(WaitingTeamSide)
{
    public static byte[] BuildResponse(byte chosenPosition) => BitConverter.GetBytes((int)chosenPosition);
}

public sealed record SumCandidateEntry(
    int Index,
    uint Code,
    byte Controller,
    byte Location,
    int Sequence,
    uint SumParameter);

public sealed record SumSelectionPrompt(
    byte WaitingTeamSide,
    byte SelectMode,
    uint TargetSum,
    int MinCount,
    int MaxCount,
    IReadOnlyList<SumCandidateEntry> MustSelect,
    IReadOnlyList<SumCandidateEntry> Selectable) : DuelPrompt(WaitingTeamSide);

public sealed record UnselectCardPrompt(
    byte WaitingTeamSide,
    bool CanFinish,
    bool CanCancel,
    int MinCount,
    int MaxCount,
    IReadOnlyList<CardSelectionCandidate> Selectable,
    IReadOnlyList<CardSelectionCandidate> Selected) : DuelPrompt(WaitingTeamSide);

public sealed record CounterCandidateEntry(int Index, uint Code, byte Controller, byte Location, byte Sequence, ushort CounterAmount);

public sealed record CounterPrompt(
    byte WaitingTeamSide,
    ushort CounterType,
    ushort RequiredQuantity,
    IReadOnlyList<CounterCandidateEntry> Candidates) : DuelPrompt(WaitingTeamSide);

public sealed record SortCandidateEntry(int Index, uint Code, byte Controller, byte Location, int Sequence);

public sealed record SortPrompt(byte WaitingTeamSide, bool IsChainSort, IReadOnlyList<SortCandidateEntry> Candidates)
    : DuelPrompt(WaitingTeamSide);

public sealed record AnnounceMaskPrompt(byte WaitingTeamSide, byte Count, ulong AvailableMask, bool IsRace)
    : DuelPrompt(WaitingTeamSide);

public sealed record AnnounceNumberPrompt(byte WaitingTeamSide, IReadOnlyList<ulong> SelectableNumbers)
    : DuelPrompt(WaitingTeamSide);

public sealed record AnnounceCardPrompt(byte WaitingTeamSide, IReadOnlyList<ulong> OpcodeProgram)
    : DuelPrompt(WaitingTeamSide);

public sealed record RockPaperScissorsPrompt(byte WaitingTeamSide) : DuelPrompt(WaitingTeamSide)
{
    /// <summary>1=剪刀, 2=石头, 3=布。</summary>
    public static byte[] BuildResponse(int handChoice)
    {
        if (handChoice is < 1 or > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(handChoice), "RPS choice must be 1, 2, or 3.");
        }

        return BitConverter.GetBytes(handChoice);
    }
}
