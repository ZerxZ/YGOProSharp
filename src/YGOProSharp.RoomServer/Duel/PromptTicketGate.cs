using System.Globalization;
using YGOProSharp.Contracts.Engines;

namespace YGOProSharp.RoomServer.Duel;

public sealed record IssuedPromptTicket(
    PromptTicket Ticket,
    string TicketId,
    DateTimeOffset ExpiresAtUtc);

/// <summary>
/// 单局单调递增询问票据门禁（PromptTicketGate）。
/// 每次向特定执子席位下发询问时签发唯一递增票据与 UTC 截止时间；
/// 任何过期、重复、越席、跨局或类型不匹配的应答一律在进入引擎前拒绝（stale_prompt）。
/// </summary>
public sealed class PromptTicketGate(Guid sessionId)
{
    public static readonly TimeSpan DefaultPromptTimeout = TimeSpan.FromSeconds(120);

    private ulong _nextSequence;
    private IssuedPromptTicket? _outstanding;

    public Guid SessionId { get; } = sessionId;
    public PromptTicket? Outstanding => _outstanding?.Ticket;
    public IssuedPromptTicket? ActiveIssued => _outstanding;

    public PromptTicket Issue(int seatIndex, byte promptType) =>
        IssueWithMetadata(seatIndex, promptType, DefaultPromptTimeout, DateTimeOffset.UtcNow).Ticket;

    public IssuedPromptTicket IssueWithMetadata(
        int seatIndex,
        byte promptType,
        TimeSpan timeout,
        DateTimeOffset? nowUtc = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seatIndex);
        DateTimeOffset now = nowUtc ?? DateTimeOffset.UtcNow;
        ulong seq = ++_nextSequence;
        var ticket = new PromptTicket(SessionId, seatIndex, seq, promptType);
        var issued = new IssuedPromptTicket(
            ticket,
            string.Create(CultureInfo.InvariantCulture, $"p{seq}"),
            now + (timeout > TimeSpan.Zero ? timeout : DefaultPromptTimeout));
        _outstanding = issued;
        return issued;
    }

    public bool TryConsume(PromptTicket presentedTicket) =>
        TryConsume(presentedTicket, DateTimeOffset.UtcNow);

    public bool TryConsume(PromptTicket presentedTicket, DateTimeOffset nowUtc)
    {
        if (_outstanding is not IssuedPromptTicket active || active.Ticket != presentedTicket)
        {
            return false;
        }

        if (nowUtc > active.ExpiresAtUtc)
        {
            _outstanding = null;
            return false;
        }

        _outstanding = null;
        return true;
    }

    public bool TryConsumeById(string? ticketId, int seatIndex, DateTimeOffset nowUtc, out PromptTicket consumedTicket)
    {
        consumedTicket = default;
        if (string.IsNullOrWhiteSpace(ticketId) ||
            _outstanding is not IssuedPromptTicket active ||
            !string.Equals(active.TicketId, ticketId, StringComparison.Ordinal) ||
            active.Ticket.SeatIndex != seatIndex)
        {
            return false;
        }

        if (nowUtc > active.ExpiresAtUtc)
        {
            _outstanding = null;
            return false;
        }

        consumedTicket = active.Ticket;
        _outstanding = null;
        return true;
    }

    public void InvalidateAll() => _outstanding = null;
}
