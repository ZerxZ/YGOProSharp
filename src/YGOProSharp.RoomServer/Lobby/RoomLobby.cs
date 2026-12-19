using YGOProSharp.Contracts.Decks;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.RoomServer.Topology;

namespace YGOProSharp.RoomServer.Lobby;

public enum RoomLifecyclePhase
{
    WaitingForPlayers = 0,
    SideDecking = 1,
    InDuel = 2,
    Completed = 3,
}

public sealed record RoomSeatSlot(int SeatIndex, string PlayerName, bool IsReady, DeckList? SubmittedDeck, bool IsBot = false);

/// <summary>
/// 独立于单局引擎的房间大厅状态机（RoomLobby）。
/// 仅管控席位拓扑（1v1 Single / Bo3 Match / 2v2 Tag）、准备、换边与比分；
/// 每局开始时固定捕获不可变 CardCatalogSnapshot 并创建全新 DuelInstance，局末即销毁，彻底根除跨局脏状态残留。
/// </summary>
public sealed class RoomLobby(string roomId, RoomMatchMode matchMode, DuelCoreKind coreKind)
{
    private readonly RoomSeatSlot?[] _seats = new RoomSeatSlot?[matchMode == RoomMatchMode.Tag2v2 ? 4 : 2];

    public string RoomId { get; } = string.IsNullOrWhiteSpace(roomId)
        ? throw new ArgumentException("Room ID cannot be empty.", nameof(roomId))
        : roomId;

    public SeatTopology Topology { get; } = new(matchMode);
    public DuelCoreKind CoreKind { get; } = coreKind;
    public RoomLifecyclePhase Phase { get; private set; } = RoomLifecyclePhase.WaitingForPlayers;
    public CardCatalogSnapshot PinnedCatalog { get; private set; } = CardCatalogSnapshot.Empty;
    public IReadOnlyList<RoomSeatSlot?> Seats => _seats;
    public int Team0Score { get; private set; }
    public int Team1Score { get; private set; }
    public int CompletedGames { get; private set; }

    public int[] ScoreSnapshot => [Team0Score, Team1Score];

    public bool TryOccupySeat(int seatIndex, string playerName, bool isBot = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(playerName);
        if (Phase != RoomLifecyclePhase.WaitingForPlayers || (uint)seatIndex >= (uint)_seats.Length || _seats[seatIndex] is not null)
        {
            return false;
        }

        _seats[seatIndex] = new RoomSeatSlot(seatIndex, playerName.Trim(), IsReady: false, SubmittedDeck: null, IsBot: isBot);
        return true;
    }

    public bool TryLeaveSeat(int seatIndex)
    {
        if (Phase != RoomLifecyclePhase.WaitingForPlayers || (uint)seatIndex >= (uint)_seats.Length || _seats[seatIndex] is null)
        {
            return false;
        }

        _seats[seatIndex] = null;
        return true;
    }

    public bool TrySetReady(int seatIndex, DeckList deck, bool ready)
    {
        ArgumentNullException.ThrowIfNull(deck);
        if (Phase is not (RoomLifecyclePhase.WaitingForPlayers or RoomLifecyclePhase.SideDecking) ||
            (uint)seatIndex >= (uint)_seats.Length)
        {
            return false;
        }

        if (_seats[seatIndex] is not RoomSeatSlot current)
        {
            return false;
        }

        if (Phase == RoomLifecyclePhase.SideDecking && current.SubmittedDeck is not null &&
            !PreservesSideDeckCardPool(current.SubmittedDeck, deck))
        {
            return false;
        }

        _seats[seatIndex] = current with { SubmittedDeck = deck, IsReady = ready };
        return true;
    }

    public bool AllSeatsReady()
    {
        for (int i = 0; i < _seats.Length; i++)
        {
            if (_seats[i] is not { IsReady: true, SubmittedDeck: not null })
            {
                return false;
            }
        }

        return true;
    }

    public DeckList[] CollectSeatDecks()
    {
        if (!AllSeatsReady())
        {
            throw new InvalidOperationException("Not all seats have submitted valid ready decks.");
        }

        var decks = new DeckList[_seats.Length];
        for (int i = 0; i < _seats.Length; i++)
        {
            decks[i] = _seats[i]!.SubmittedDeck!;
        }

        return decks;
    }

    public void BeginDuel(CardCatalogSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (Phase is not (RoomLifecyclePhase.WaitingForPlayers or RoomLifecyclePhase.SideDecking))
        {
            throw new InvalidOperationException($"Cannot start a duel while room phase is '{Phase}'.");
        }

        if (!AllSeatsReady())
        {
            throw new InvalidOperationException("Cannot start duel before all seats are ready with valid decks.");
        }

        Topology.ResetActiveHolders();
        PinnedCatalog = snapshot;
        Phase = RoomLifecyclePhase.InDuel;
    }

    /// <summary>
    /// 记录单小局胜负并驱动 Match 换边或完赛转换；小局对应的 DuelInstance 须在调用方同步销毁。
    /// </summary>
    public RoomLifecyclePhase RecordGameResult(byte? winnerTeamSide)
    {
        if (Phase != RoomLifecyclePhase.InDuel)
        {
            throw new InvalidOperationException($"Cannot record duel result while room phase is '{Phase}'.");
        }

        CompletedGames++;
        if (winnerTeamSide == 0) Team0Score++;
        else if (winnerTeamSide == 1) Team1Score++;

        if (Topology.Mode != RoomMatchMode.Match1v1)
        {
            Phase = RoomLifecyclePhase.Completed;
            return Phase;
        }

        if (Team0Score >= 2 || Team1Score >= 2 || CompletedGames >= 5)
        {
            Phase = RoomLifecyclePhase.Completed;
            return Phase;
        }

        for (int i = 0; i < _seats.Length; i++)
        {
            if (_seats[i] is RoomSeatSlot slot)
            {
                _seats[i] = slot with { IsReady = slot.IsBot };
            }
        }

        Phase = RoomLifecyclePhase.SideDecking;
        return Phase;
    }

    public void CompleteRoom()
    {
        Phase = RoomLifecyclePhase.Completed;
    }

    private static bool PreservesSideDeckCardPool(DeckList original, DeckList sided)
    {
        var counts = new Dictionary<uint, int>();
        AddAll(counts, original.Main, 1);
        AddAll(counts, original.Extra, 1);
        AddAll(counts, original.Side, 1);

        AddAll(counts, sided.Main, -1);
        AddAll(counts, sided.Extra, -1);
        AddAll(counts, sided.Side, -1);

        foreach (int remaining in counts.Values)
        {
            if (remaining != 0) return false;
        }

        return true;
    }

    private static void AddAll(Dictionary<uint, int> counts, IReadOnlyList<uint> cards, int delta)
    {
        for (int i = 0; i < cards.Count; i++)
        {
            uint code = cards[i];
            counts[code] = counts.GetValueOrDefault(code) + delta;
        }
    }
}
