using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

public enum EgoChainContinuation
{
    IdleMainPhase,
    BattlePhase,
    AttackDeclaration,
    DamagePreCalculate,
    DamageStepEnd,
    MainEnd,
    AfterDraw,
    BeforeDamageStep,
    DamageStepStart,
    BattleConfirm,
    AfterDamageCalculation,
    NormalSummoning,
    AfterSummon,
    BattleStepEnd,
    AfterChain,
    PhaseEvent
}

public readonly record struct EgoAttackCandidate(EgoCard Card, bool CanDirectAttack);

/// <summary>
/// 强类型判别联合待决策提示：涵盖常规阶段提示与脚本协程挂起产生的交互请求。
/// </summary>
public abstract record EgoPendingPrompt(int Player);

public sealed record EgoAnnounceCardPrompt(int Player, IReadOnlyList<ulong> Opcodes) : EgoPendingPrompt(Player);

public sealed record EgoSortCardPrompt(int Player, int TargetPlayer, bool Bottom,
    IReadOnlyList<EgoCard> Candidates) : EgoPendingPrompt(Player);

public sealed record EgoIdlePrompt(
    int Player,
    IReadOnlyList<EgoCard> Summonable,
    IReadOnlyList<EgoCard> SpSummonable,
    IReadOnlyList<EgoCard> Reposable,
    IReadOnlyList<EgoCard> MonsterSetable,
    IReadOnlyList<EgoCard> SpellTrapSetable,
    IReadOnlyList<EgoEffect> Activatable,
    bool CanEnterBattle,
    bool CanEnterEnd,
    IReadOnlyList<EgoSkillInstance>? ActivatableSkills = null,
    bool CanShuffle = false) : EgoPendingPrompt(Player);

public sealed record EgoBattlePrompt(
    int Player,
    IReadOnlyList<EgoEffect> Activatable,
    IReadOnlyList<EgoAttackCandidate> Attackable,
    bool CanEnterMain2,
    bool CanEnterEnd) : EgoPendingPrompt(Player);

public readonly record struct EgoTriggerEventContext(
    EgoGroup? EventGroup,
    int EventPlayer,
    int EventValue,
    EgoEffect? ReasonEffect,
    EgoReason Reason,
    int ReasonPlayer);

public sealed record EgoChainPrompt(
    int Player,
    IReadOnlyList<EgoEffect> Candidates,
    EgoChainContinuation Continuation,
    IReadOnlyList<EgoTriggerEventContext>? TriggerContexts = null,
    bool IsSegocPrompt = false,
    bool IsForcedSegoc = false,
    uint HintTimingSelf = 0,
    uint HintTimingOpponent = 0,
    byte? SpecialCount = null) : EgoPendingPrompt(Player);

public sealed record EgoTributePrompt(
    int Player,
    EgoCard TargetCard,
    bool IsSet,
    int RequiredCount,
    IReadOnlyList<EgoCard> Candidates) : EgoPendingPrompt(Player)
{
    public bool Cancelable { get; init; } = true;
    public int MaximumCount { get; init; } = RequiredCount;
    internal int Destination { get; init; } = Player;
    internal uint Zone { get; init; } = 0x1F;
}

public sealed record EgoAttackTargetPrompt(
    int Player,
    EgoCard Attacker,
    IReadOnlyList<EgoCard> Candidates) : EgoPendingPrompt(Player);

public sealed record EgoCardSelectPrompt(
    int Player,
    IReadOnlyList<EgoCard> Candidates,
    int MinCount,
    int MaxCount,
    bool Cancelable,
    string? Message = null,
    IReadOnlyList<EgoCard>? UnselectCandidates = null,
    bool Finishable = false,
    int DisplayMin = 0,
    int DisplayMax = 0) : EgoPendingPrompt(Player)
{
    internal Func<IReadOnlyList<EgoCard>, bool>? ValidateSelection { get; init; }
}

public sealed record EgoYesNoPrompt(
    int Player,
    string Message,
    ulong Description = 0,
    EgoCard? EffectCard = null) : EgoPendingPrompt(Player);

public sealed record EgoOptionPrompt(
    int Player,
    IReadOnlyList<string> Options,
    string? Message = null) : EgoPendingPrompt(Player);

public sealed record EgoPositionPrompt(
    int Player,
    EgoCard Card,
    CardPosition AllowedPositions) : EgoPendingPrompt(Player);

public readonly record struct EgoSelectedZone(int Player, CardLocation Location, int Sequence);

/// <summary>
/// 区域格位选择提示（对应 <c>MSG_SELECT_PLACE</c> / <c>MSG_SELECT_DISFIELD</c>）：
/// <paramref name="Count"/> 为 0 表示可选取消的 1 格选择；<paramref name="DisabledZoneMask"/> 中位为 0 表示可选、1 表示不可选。
/// </summary>
public sealed record EgoPlacePrompt(
    int Player,
    byte Count,
    uint DisabledZoneMask,
    bool IsDisableField = false) : EgoPendingPrompt(Player)
{
    public EgoSelectedZone[] PickDefaultZones() => [.. EgoInteractionGate.BuildImmediatePlaceFallback(this).Zones];
}

/// <summary>
/// EDOPro <c>ProgressiveBuffer</c> 自适应选卡响应编码模式。
/// </summary>
public enum EgoCardSelectionEncoding : uint
{
    UInt32Array = 0,
    UInt16Array = 1,
    ByteArray = 2,
    Bitset = 3
}

/// <summary>
/// 玩家响应编解码辅助：兼容经典 YGOPro 选卡帧、单选整数以及 EDOPro 4 种 <c>ProgressiveBuffer</c> 自适应选卡格式（含 >255 候选与任意长位图）。
/// </summary>
public static class EgoResponseDecoder
{
    public static (ushort Action, int Index) DecodeActionResponse(int rawResponse) =>
        ((ushort)(rawResponse & 0xFFFF), (rawResponse >> 16) & 0xFFFF);

    public static int EncodeIdleCommand(EgoIdleCommand command, int index = 0) =>
        (int)command | (index << 16);

    public static int EncodeBattleCommand(EgoBattleCommand command, int index = 0) =>
        (int)command | (index << 16);

    public static byte[] EncodeCardSelection(params byte[] candidateIndices)
    {
        byte[] payload = new byte[1 + candidateIndices.Length];
        payload[0] = (byte)candidateIndices.Length;
        candidateIndices.CopyTo(payload, 1);
        return payload;
    }

    public static byte[] EncodePlaceSelection(params EgoSelectedZone[] zones)
    {
        ArgumentNullException.ThrowIfNull(zones);
        if (zones.Length == 0)
            return [0, 0, 0xFF];

        byte[] payload = new byte[zones.Length * 3];
        for (int i = 0; i < zones.Length; i++)
        {
            payload[i * 3] = (byte)zones[i].Player;
            payload[i * 3 + 1] = (byte)zones[i].Location;
            payload[i * 3 + 2] = (byte)zones[i].Sequence;
        }
        return payload;
    }

    /// <summary>
    /// 按 <c>playerop.cpp:453-475</c> 解码并严格校验 <c>MSG_SELECT_PLACE</c> / <c>MSG_SELECT_DISFIELD</c> 的 3 字节元组响应。
    /// </summary>
    public static bool TryDecodePlaceSelection(
        ReadOnlySpan<byte> responseBytes,
        int responseInt,
        int promptPlayer,
        byte count,
        uint disabledZoneMask,
        out List<EgoSelectedZone> selectedZones,
        out uint selectedMask,
        out bool canceled)
    {
        selectedZones = [];
        selectedMask = 0U;
        canceled = false;

        bool cancelable = count == 0;
        int required = Math.Max(1, (int)count);

        if (cancelable && responseBytes.IsEmpty && responseInt == -1)
        {
            canceled = true;
            return true;
        }

        if (responseBytes.Length >= required * 3)
        {
            uint usedWithEmzMirrors = 0U;
            for (int i = 0; i < required; i++)
            {
                byte p = responseBytes[i * 3];
                byte l = responseBytes[i * 3 + 1];
                byte s = responseBytes[i * 3 + 2];

                if (cancelable && i == 0 && l == 0)
                {
                    canceled = true;
                    return true;
                }

                if ((p != 0 && p != 1) ||
                    (l != (byte)CardLocation.MonsterZone && l != (byte)CardLocation.SpellZone) ||
                    s > 7 ||
                    (l == (byte)CardLocation.MonsterZone && s == 7))
                {
                    selectedZones.Clear();
                    selectedMask = 0U;
                    return false;
                }

                int bitIndex = s + (p == promptPlayer ? 0 : 16) + (l == (byte)CardLocation.MonsterZone ? 0 : 8);
                uint bit = 1U << bitIndex;
                if ((bit & disabledZoneMask) != 0U || (bit & usedWithEmzMirrors) != 0U)
                {
                    selectedZones.Clear();
                    selectedMask = 0U;
                    return false;
                }

                uint mirrorMark = bit;
                if ((bit & (1U << 5)) != 0U) mirrorMark |= 1U << (16 + 6);
                if ((bit & (1U << 6)) != 0U) mirrorMark |= 1U << (16 + 5);
                if ((bit & (1U << (16 + 5))) != 0U) mirrorMark |= 1U << 6;
                if ((bit & (1U << (16 + 6))) != 0U) mirrorMark |= 1U << 5;

                usedWithEmzMirrors |= mirrorMark;
                selectedMask |= bit;
                selectedZones.Add(new EgoSelectedZone(p, (CardLocation)l, s));
            }
            return true;
        }

        // 单元测试便捷单格位序号回退（0..31 位索引）
        if (required == 1 && responseBytes.IsEmpty && (uint)responseInt < 32U)
        {
            int seq = responseInt & 0xF;
            if (seq == 7)
                return false;
            uint bit = 1U << responseInt;
            if ((bit & disabledZoneMask) != 0U)
                return false;

            int side = (responseInt >> 4) == 0 ? promptPlayer : (1 - promptPlayer);
            CardLocation loc = seq < 7 ? CardLocation.MonsterZone : CardLocation.SpellZone;
            int realSeq = seq < 7 ? seq : (seq - 8);
            selectedZones.Add(new EgoSelectedZone(side, loc, realSeq));
            selectedMask = bit;
            return true;
        }

        return false;
    }

    /// <summary>
    /// 自动选取字节数最小的 EDOPro 选卡响应格式（Bitset / u8[] / u16[] / u32[]），支持超过 255 张候选卡。
    /// </summary>
    public static byte[] EncodeAdaptiveCardSelection(IReadOnlyList<int> candidateIndices, int poolSize)
    {
        ArgumentNullException.ThrowIfNull(candidateIndices);
        int maxIndex = 0;
        for (int i = 0; i < candidateIndices.Count; i++)
        {
            if (candidateIndices[i] > maxIndex)
                maxIndex = candidateIndices[i];
        }

        int bitsetBytes = 4 + ((Math.Max(poolSize, maxIndex + 1) + 7) / 8);
        int u8Bytes = maxIndex <= byte.MaxValue ? 8 + candidateIndices.Count : int.MaxValue;
        int u16Bytes = maxIndex <= ushort.MaxValue ? 8 + candidateIndices.Count * 2 : int.MaxValue;
        int u32Bytes = 8 + candidateIndices.Count * 4;

        int minBytes = Math.Min(Math.Min(bitsetBytes, u8Bytes), Math.Min(u16Bytes, u32Bytes));
        EgoCardSelectionEncoding bestMode = minBytes == bitsetBytes
            ? EgoCardSelectionEncoding.Bitset
            : minBytes == u8Bytes
                ? EgoCardSelectionEncoding.ByteArray
                : minBytes == u16Bytes
                    ? EgoCardSelectionEncoding.UInt16Array
                    : EgoCardSelectionEncoding.UInt32Array;

        return EncodeTypedCardSelection(bestMode, candidateIndices, poolSize);
    }

    public static byte[] EncodeTypedCardSelection(EgoCardSelectionEncoding mode, IReadOnlyList<int> candidateIndices, int poolSize = 0)
    {
        ArgumentNullException.ThrowIfNull(candidateIndices);
        switch (mode)
        {
            case EgoCardSelectionEncoding.Bitset:
            {
                int maxBit = Math.Max(poolSize, candidateIndices.Count > 0 ? candidateIndices.Max() + 1 : 0);
                int byteLen = (maxBit + 7) / 8;
                byte[] buf = new byte[4 + byteLen];
                BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(0, 4), (uint)EgoCardSelectionEncoding.Bitset);
                for (int i = 0; i < candidateIndices.Count; i++)
                {
                    int idx = candidateIndices[i];
                    if (idx < 0)
                        throw new ArgumentOutOfRangeException(nameof(candidateIndices));
                    buf[4 + (idx >> 3)] |= (byte)(1 << (idx & 7));
                }
                return buf;
            }
            case EgoCardSelectionEncoding.ByteArray:
            {
                byte[] buf = new byte[8 + candidateIndices.Count];
                BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(0, 4), (uint)EgoCardSelectionEncoding.ByteArray);
                BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(4, 4), (uint)candidateIndices.Count);
                for (int i = 0; i < candidateIndices.Count; i++)
                    buf[8 + i] = checked((byte)candidateIndices[i]);
                return buf;
            }
            case EgoCardSelectionEncoding.UInt16Array:
            {
                byte[] buf = new byte[8 + candidateIndices.Count * 2];
                BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(0, 4), (uint)EgoCardSelectionEncoding.UInt16Array);
                BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(4, 4), (uint)candidateIndices.Count);
                for (int i = 0; i < candidateIndices.Count; i++)
                    BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(8 + i * 2, 2), checked((ushort)candidateIndices[i]));
                return buf;
            }
            default:
            {
                byte[] buf = new byte[8 + candidateIndices.Count * 4];
                BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(0, 4), (uint)EgoCardSelectionEncoding.UInt32Array);
                BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(4, 4), (uint)candidateIndices.Count);
                for (int i = 0; i < candidateIndices.Count; i++)
                    BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(8 + i * 4, 4), checked((uint)candidateIndices[i]));
                return buf;
            }
        }
    }

    /// <summary>SELECT_UNSELECT_CARD 使用两个 32 位整数，不使用普通多选的自适应数组。</summary>
    public static byte[] EncodeUnselect(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        byte[] response = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(response, 1);
        BinaryPrimitives.WriteInt32LittleEndian(response.AsSpan(4), index);
        return response;
    }

    public static bool TrySelectCards(
        ReadOnlySpan<byte> responseBytes,
        int responseInt,
        IReadOnlyList<EgoCard> candidates,
        int min,
        int max,
        out List<EgoCard> selected,
        bool modern = false,
        bool unselect = false)
    {
        selected = [];
        if (modern && !responseBytes.IsEmpty)
        {
            if (unselect)
            {
                if (responseBytes.Length != 8 || BinaryPrimitives.ReadInt32LittleEndian(responseBytes) != 1)
                    return false;
                int index = BinaryPrimitives.ReadInt32LittleEndian(responseBytes[4..]);
                if ((uint)index >= (uint)candidates.Count)
                    return false;
                selected.Add(candidates[index]);
                return true;
            }
            if (responseBytes.Length >= 4 && TryReadTypedSelection(responseBytes, candidates, min, max, selected))
                return true;
            selected.Clear();
            return false;
        }

        // 1. 优先识别经典 YGOPro 紧凑格式：[u8 count][u8 idx0...]（恰好满足长度匹配时）
        if (!responseBytes.IsEmpty &&
            responseBytes.Length == 1 + responseBytes[0] &&
            responseBytes[0] >= min &&
            responseBytes[0] <= max)
        {
            if (TryReadClassicBytes(responseBytes, candidates, selected))
                return true;
            selected.Clear();
        }

        // 2. 识别 EDOPro ProgressiveBuffer 4 种扩展选卡格式（type 0..3）
        if (responseBytes.Length >= 4 && TryReadTypedSelection(responseBytes, candidates, min, max, selected))
            return true;
        selected.Clear();

        // 3. 仅允许零填充，避免把无效扩展帧的类型字节误读为经典格式的选卡数量。
        if (responseBytes.Length >= 2 &&
            responseBytes[0] >= min &&
            responseBytes[0] <= max &&
            responseBytes.Length > 1 + responseBytes[0] &&
            responseBytes[(1 + responseBytes[0])..].IndexOfAnyExcept((byte)0) < 0)
        {
            if (TryReadClassicBytes(responseBytes, candidates, selected))
                return true;
            selected.Clear();
        }

        // 4. 只有整数重载才使用单选索引。非空字节帧解析失败应重试。
        if (responseBytes.IsEmpty && min <= 1 && max >= 1 && (uint)responseInt < (uint)candidates.Count)
        {
            selected.Add(candidates[responseInt]);
            return true;
        }

        return false;
    }

    private static bool TryReadClassicBytes(ReadOnlySpan<byte> responseBytes, IReadOnlyList<EgoCard> candidates, List<EgoCard> selected)
    {
        HashSet<int> used = [];
        int count = responseBytes[0];
        for (int i = 0; i < count; i++)
        {
            int idx = responseBytes[1 + i];
            if ((uint)idx >= (uint)candidates.Count || !used.Add(idx))
                return false;
            selected.Add(candidates[idx]);
        }
        return true;
    }

    private static bool TryReadTypedSelection(
        ReadOnlySpan<byte> responseBytes,
        IReadOnlyList<EgoCard> candidates,
        int min,
        int max,
        List<EgoCard> selected)
    {
        uint rawType = BinaryPrimitives.ReadUInt32LittleEndian(responseBytes.Slice(0, 4));
        if (rawType > 3U)
            return false;

        HashSet<int> used = [];
        switch ((EgoCardSelectionEncoding)rawType)
        {
            case EgoCardSelectionEncoding.Bitset:
            {
                ReadOnlySpan<byte> bits = responseBytes[4..];
                for (int byteIdx = 0; byteIdx < bits.Length; byteIdx++)
                {
                    byte b = bits[byteIdx];
                    if (b == 0)
                        continue;
                    for (int bit = 0; bit < 8; bit++)
                    {
                        if ((b & (1 << bit)) == 0)
                            continue;
                        int idx = (byteIdx << 3) + bit;
                        if ((uint)idx >= (uint)candidates.Count)
                            return false;
                        selected.Add(candidates[idx]);
                    }
                }
                return selected.Count >= min && selected.Count <= max;
            }
            case EgoCardSelectionEncoding.ByteArray:
            {
                if (responseBytes.Length < 8)
                    return false;
                uint count = BinaryPrimitives.ReadUInt32LittleEndian(responseBytes.Slice(4, 4));
                if (count < (uint)min || count > (uint)max || responseBytes.Length < 8L + count)
                    return false;
                for (int i = 0; i < (int)count; i++)
                {
                    int idx = responseBytes[8 + i];
                    if ((uint)idx >= (uint)candidates.Count || !used.Add(idx))
                        return false;
                    selected.Add(candidates[idx]);
                }
                return true;
            }
            case EgoCardSelectionEncoding.UInt16Array:
            {
                if (responseBytes.Length < 8)
                    return false;
                uint count = BinaryPrimitives.ReadUInt32LittleEndian(responseBytes.Slice(4, 4));
                if (count < (uint)min || count > (uint)max || (long)responseBytes.Length < 8L + count * 2L)
                    return false;
                for (int i = 0; i < (int)count; i++)
                {
                    int idx = BinaryPrimitives.ReadUInt16LittleEndian(responseBytes.Slice(8 + i * 2, 2));
                    if ((uint)idx >= (uint)candidates.Count || !used.Add(idx))
                        return false;
                    selected.Add(candidates[idx]);
                }
                return true;
            }
            case EgoCardSelectionEncoding.UInt32Array:
            {
                if (responseBytes.Length < 8)
                    return false;
                uint count = BinaryPrimitives.ReadUInt32LittleEndian(responseBytes.Slice(4, 4));
                if (count < (uint)min || count > (uint)max || (long)responseBytes.Length < 8L + count * 4L)
                    return false;
                for (int i = 0; i < (int)count; i++)
                {
                    uint idx = BinaryPrimitives.ReadUInt32LittleEndian(responseBytes.Slice(8 + i * 4, 4));
                    if (idx >= (uint)candidates.Count || !used.Add((int)idx))
                        return false;
                    selected.Add(candidates[(int)idx]);
                }
                return true;
            }
            default:
                return false;
        }
    }
}
