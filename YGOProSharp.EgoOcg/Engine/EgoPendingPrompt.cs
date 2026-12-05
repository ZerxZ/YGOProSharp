using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

public enum EgoChainContinuation
{
    IdleMainPhase,
    BattlePhase,
    AttackDeclaration
}

public readonly record struct EgoAttackCandidate(EgoCard Card, bool CanDirectAttack);

/// <summary>
/// 强类型判别联合待决策提示：涵盖常规阶段提示与脚本协程挂起产生的交互请求。
/// </summary>
public abstract record EgoPendingPrompt(int Player);

public sealed record EgoIdlePrompt(
    int Player,
    IReadOnlyList<EgoCard> Summonable,
    IReadOnlyList<EgoCard> SpSummonable,
    IReadOnlyList<EgoCard> Reposable,
    IReadOnlyList<EgoCard> MonsterSetable,
    IReadOnlyList<EgoCard> SpellTrapSetable,
    IReadOnlyList<EgoEffect> Activatable,
    bool CanEnterBattle,
    bool CanEnterEnd) : EgoPendingPrompt(Player);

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
    IReadOnlyList<EgoTriggerEventContext>? TriggerContexts = null) : EgoPendingPrompt(Player);

public sealed record EgoTributePrompt(
    int Player,
    EgoCard TargetCard,
    bool IsSet,
    int RequiredCount,
    IReadOnlyList<EgoCard> Candidates) : EgoPendingPrompt(Player);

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
    string? Message = null) : EgoPendingPrompt(Player);

public sealed record EgoYesNoPrompt(
    int Player,
    string Message,
    uint Description = 0) : EgoPendingPrompt(Player);

public sealed record EgoOptionPrompt(
    int Player,
    IReadOnlyList<string> Options,
    string? Message = null) : EgoPendingPrompt(Player);

public sealed record EgoPositionPrompt(
    int Player,
    EgoCard Card,
    CardPosition AllowedPositions) : EgoPendingPrompt(Player);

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

    public static bool TrySelectCards(
        ReadOnlySpan<byte> responseBytes,
        int responseInt,
        IReadOnlyList<EgoCard> candidates,
        int min,
        int max,
        out List<EgoCard> selected)
    {
        selected = [];

        // 1. 优先识别经典 YGOPro 紧凑格式：[u8 count][u8 idx0...]（恰好满足长度匹配时）
        if (responseBytes.Length >= 2 &&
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

        // 3. 兼容经典带尾部填充字节的 [u8 count][u8 idx...] 缓冲
        if (responseBytes.Length >= 2 &&
            responseBytes[0] >= min &&
            responseBytes[0] <= max &&
            responseBytes.Length >= 1 + responseBytes[0])
        {
            if (TryReadClassicBytes(responseBytes, candidates, selected))
                return true;
            selected.Clear();
        }

        // 4. 单选整数回退
        if (min <= 1 && max >= 1 && (uint)responseInt < (uint)candidates.Count)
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
                if (count < (uint)min || count > (uint)max || responseBytes.Length < 8 + (int)count)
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
