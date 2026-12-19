using YGOProSharp.Contracts.Decks;
using YGOProSharp.Contracts.Engines;

namespace YGOProSharp.RoomServer.Duel;

public sealed record ReplayResponseEntry(
    ulong TicketSequence,
    int SeatIndex,
    byte PromptType,
    byte[] ResponseBytes);

/// <summary>
/// 单局确定性回放录制器（随 DuelInstance 生命周期创建与封存）。
/// 仅记录开局种子、卡组清单与已通过 PromptTicketGate 核验的合法应答序列，
/// 公开摘要绝不携带任何进行中暗牌状态或种子私钥。
/// </summary>
public sealed class DuelReplayRecord
{
    private readonly List<ReplayResponseEntry> _responses = [];

    public DuelReplayRecord(
        string duelId,
        DuelEngineOptions options,
        IReadOnlyList<DeckList> seatDecks,
        DateTimeOffset startedAtUtc)
    {
        DuelId = duelId;
        Options = options;
        SeatDecks = seatDecks.ToArray();
        StartedAtUtc = startedAtUtc;
    }

    public string DuelId { get; }
    public DuelEngineOptions Options { get; }
    public IReadOnlyList<DeckList> SeatDecks { get; }
    public DateTimeOffset StartedAtUtc { get; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public byte? WinnerTeamSide { get; private set; }
    public byte WinReason { get; private set; }
    public IReadOnlyList<ReplayResponseEntry> Responses => _responses;

    internal void RecordAcceptedResponse(ulong sequence, int seatIndex, byte promptType, ReadOnlySpan<byte> responseBytes)
    {
        _responses.Add(new ReplayResponseEntry(sequence, seatIndex, promptType, responseBytes.ToArray()));
    }

    internal void MarkCompleted(byte? winnerTeamSide, byte winReason, DateTimeOffset completedAtUtc)
    {
        WinnerTeamSide = winnerTeamSide;
        WinReason = winReason;
        CompletedAtUtc = completedAtUtc;
    }
}
