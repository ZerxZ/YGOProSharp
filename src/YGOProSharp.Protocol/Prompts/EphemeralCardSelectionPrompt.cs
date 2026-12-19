using System.Buffers.Binary;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Protocol.FogOfWar;

namespace YGOProSharp.Protocol.Prompts;

public sealed record CardSelectionCandidate(
    int EphemeralOptionIndex,
    uint Code,
    byte Controller,
    byte Location,
    int MaskedSequence,
    int Position);

/// <summary>
/// 选卡询问脱敏与临时序号映射表。
/// 当候选卡位于 LocationDeck 时，强制抹除真实牌堆物理下标并按 (Controller, Code) 归一化重排，
/// 客户端仅可见 0..N-1 临时选项 ID，彻底杜绝通过检索弹窗逆推洗牌顺序。
/// </summary>
public sealed class EphemeralCardSelectionPrompt
{
    private readonly int[] _ephemeralToEngineIndex;

    private EphemeralCardSelectionPrompt(
        byte player,
        bool cancelable,
        int minCount,
        int maxCount,
        IReadOnlyList<CardSelectionCandidate> candidates,
        int[] ephemeralToEngineIndex)
    {
        Player = player;
        Cancelable = cancelable;
        MinCount = minCount;
        MaxCount = maxCount;
        Candidates = candidates;
        _ephemeralToEngineIndex = ephemeralToEngineIndex;
    }

    public byte Player { get; }
    public bool Cancelable { get; }
    public int MinCount { get; }
    public int MaxCount { get; }
    public IReadOnlyList<CardSelectionCandidate> Candidates { get; }

    public int ResolveEngineCandidateIndex(int ephemeralOptionIndex)
    {
        if ((uint)ephemeralOptionIndex >= (uint)_ephemeralToEngineIndex.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(ephemeralOptionIndex), "Unknown ephemeral selection option index.");
        }

        return _ephemeralToEngineIndex[ephemeralOptionIndex];
    }

    public byte[] BuildResponse(DuelWireFormat wireFormat, ReadOnlySpan<int> chosenEphemeralIndices) =>
        wireFormat == DuelWireFormat.ModernTlv
            ? BuildModernResponse(chosenEphemeralIndices)
            : BuildClassicResponse(chosenEphemeralIndices);

    public byte[] BuildCancelResponse()
    {
        if (!Cancelable)
        {
            throw new InvalidOperationException("Current card selection prompt is not cancelable.");
        }

        return [0xFF, 0xFF, 0xFF, 0xFF];
    }

    public byte[] BuildClassicResponse(ReadOnlySpan<int> chosenEphemeralIndices)
    {
        ValidateSelectionCount(chosenEphemeralIndices.Length);

        var seen = new HashSet<int>();
        byte[] response = new byte[1 + chosenEphemeralIndices.Length];
        response[0] = checked((byte)chosenEphemeralIndices.Length);
        for (int i = 0; i < chosenEphemeralIndices.Length; i++)
        {
            int opt = chosenEphemeralIndices[i];
            if (!seen.Add(opt))
            {
                throw new InvalidOperationException("Duplicate candidate option selected.");
            }

            response[1 + i] = checked((byte)ResolveEngineCandidateIndex(opt));
        }

        return response;
    }

    /// <summary>
    /// 构建 Modern (EDO / KCG) 选卡回包：[int32 type = 0][uint32 count][int32 engineIndex...]。
    /// </summary>
    public byte[] BuildModernResponse(ReadOnlySpan<int> chosenEphemeralIndices)
    {
        ValidateSelectionCount(chosenEphemeralIndices.Length);

        var seen = new HashSet<int>();
        byte[] response = new byte[8 + chosenEphemeralIndices.Length * 4];
        BinaryPrimitives.WriteInt32LittleEndian(response.AsSpan(0, 4), 0);
        BinaryPrimitives.WriteUInt32LittleEndian(response.AsSpan(4, 4), checked((uint)chosenEphemeralIndices.Length));

        for (int i = 0; i < chosenEphemeralIndices.Length; i++)
        {
            int opt = chosenEphemeralIndices[i];
            if (!seen.Add(opt))
            {
                throw new InvalidOperationException("Duplicate candidate option selected.");
            }

            int engineIdx = ResolveEngineCandidateIndex(opt);
            BinaryPrimitives.WriteInt32LittleEndian(response.AsSpan(8 + i * 4, 4), engineIdx);
        }

        return response;
    }

    public static EphemeralCardSelectionPrompt DecodeSelectCard(ReadOnlySpan<byte> body, DuelWireFormat wireFormat)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int minHeader = modern ? 14 : 5;
        if (body.Length < minHeader)
        {
            throw new InvalidDataException("Truncated MSG_SELECT_CARD payload.");
        }

        byte player = body[0];
        bool cancelable = body[1] != 0;
        int minCount;
        int maxCount;
        int count;
        int offset;

        if (modern)
        {
            minCount = (int)BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(2, 4));
            maxCount = (int)BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(6, 4));
            count = (int)BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(10, 4));
            offset = 14;
        }
        else
        {
            minCount = body[2];
            maxCount = body[3];
            count = body[4];
            offset = 5;
        }

        int entrySize = modern ? 14 : 8;
        if (count < 0 || body.Length < offset + count * entrySize)
        {
            throw new InvalidDataException("Truncated MSG_SELECT_CARD candidate entries.");
        }

        var rawEntries = new (int OriginalIndex, uint Code, byte Controller, byte Location, int Sequence, int Position)[count];
        for (int i = 0; i < count; i++)
        {
            ReadOnlySpan<byte> item = body.Slice(offset + i * entrySize, entrySize);
            uint code = BinaryPrimitives.ReadUInt32LittleEndian(item[..4]);
            byte controller = item[4];
            byte location = item[5];
            int seq = modern ? BinaryPrimitives.ReadInt32LittleEndian(item.Slice(6, 4)) : item[6];
            int pos = modern ? BinaryPrimitives.ReadInt32LittleEndian(item.Slice(10, 4)) : item[7];
            rawEntries[i] = (i, code, controller, location, seq, pos);
        }

        // 位于主卡组的候选按 (Controller, Code) 归一化排序并隐藏物理下标；公开区域保留原相对顺序与槽位
        var ordered = rawEntries
            .OrderBy(e => (e.Location & SeatVisibilityContext.LocationDeck) != 0 ? 0 : 1)
            .ThenBy(e => (e.Location & SeatVisibilityContext.LocationDeck) != 0 ? e.Controller : (byte)0)
            .ThenBy(e => (e.Location & SeatVisibilityContext.LocationDeck) != 0 ? e.Code : 0u)
            .ThenBy(e => e.OriginalIndex)
            .ToArray();

        var candidates = new CardSelectionCandidate[count];
        var map = new int[count];
        for (int i = 0; i < count; i++)
        {
            var e = ordered[i];
            bool inDeck = (e.Location & SeatVisibilityContext.LocationDeck) != 0;
            candidates[i] = new CardSelectionCandidate(
                EphemeralOptionIndex: i,
                Code: e.Code,
                Controller: e.Controller,
                Location: e.Location,
                MaskedSequence: inDeck ? 0 : e.Sequence,
                Position: inDeck ? 0 : e.Position);
            map[i] = e.OriginalIndex;
        }

        return new EphemeralCardSelectionPrompt(player, cancelable, minCount, maxCount, candidates, map);
    }

    private void ValidateSelectionCount(int selectedCount)
    {
        if (selectedCount < MinCount || selectedCount > MaxCount)
        {
            throw new InvalidOperationException($"Selected count {selectedCount} is outside [{MinCount}, {MaxCount}].");
        }
    }
}
