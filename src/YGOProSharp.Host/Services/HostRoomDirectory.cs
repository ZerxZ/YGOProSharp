using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.RoomServer.Lobby;
using YGOProSharp.RoomServer.Topology;

namespace YGOProSharp.Host.Services;

public sealed record RoomDto(
    string Id,
    string Name,
    string Mode,
    string Engine,
    bool AllowSpectators,
    int Players,
    int Capacity,
    string State);

public sealed record CreateRoomRequestDto(string? Name, string? Mode, string? Engine, bool AllowSpectators = true);

public sealed record JoinRoomRequestDto(string? Role);

public sealed record RoomSeatDto(int SeatIndex, string PlayerName, bool IsReady, bool IsBot);

public sealed record AddBotRequestDto(string? Name = null);

public sealed record AdmissionDto(RoomDto Room, string Role, string StreamToken);

public sealed record StreamTokenBinding(string RoomId, string Role, int? SeatIndex, DateTimeOffset ExpiresAtUtc);

/// <summary>
/// 轻量内存房间目录与单次有效 WebSocket 绑定令牌签发器（对齐 docs/specs/api-contract.md）。
/// </summary>
public sealed class HostRoomDirectory
{
    private readonly Lock _gate = new();
    private readonly List<ManagedRoomEntry> _rooms = [];
    private readonly ConcurrentDictionary<string, StreamTokenBinding> _pendingTokens = new(StringComparer.Ordinal);
    private int _nextRoomNumber = 1000;

    public IReadOnlyList<RoomDto> ListRooms()
    {
        lock (_gate)
        {
            var result = new List<RoomDto>(_rooms.Count);
            for (int i = _rooms.Count - 1; i >= 0; i--)
            {
                if (_rooms[i].Lobby.Phase != RoomLifecyclePhase.Completed)
                {
                    result.Add(ToDto(_rooms[i]));
                }
            }

            return result;
        }
    }

    public bool TryCompleteRoom(string roomId)
    {
        lock (_gate)
        {
            ManagedRoomEntry? entry = _rooms.Find(r => string.Equals(r.Lobby.RoomId, roomId, StringComparison.Ordinal));
            if (entry is null || entry.Lobby.Phase == RoomLifecyclePhase.Completed)
            {
                return false;
            }

            entry.Lobby.CompleteRoom();
            return true;
        }
    }

    public (AdmissionDto? Admission, int HttpStatus, string? ErrorCode, string? ErrorMessage, string? Field) TryCreateRoom(
        CreateRoomRequestDto request,
        Func<DuelCoreKind, bool> isEngineAvailable)
    {
        string trimmedName = request.Name?.Trim() ?? string.Empty;
        if (trimmedName.Length is < 1 or > 32)
        {
            return (null, StatusCodes.Status400BadRequest, "invalid_room_name", "房间名称长度需为 1–32 个字符。", "name");
        }

        if (!TryParseMode(request.Mode, out RoomMatchMode matchMode, out string normalizedMode))
        {
            return (null, StatusCodes.Status400BadRequest, "invalid_mode", "不支持的赛制模式。", "mode");
        }

        if (!TryParseEngine(request.Engine, out DuelCoreKind coreKind, out string normalizedEngine))
        {
            return (null, StatusCodes.Status400BadRequest, "invalid_engine", "不支持的决斗内核标识。", "engine");
        }

        if (!isEngineAvailable(coreKind))
        {
            return (null, StatusCodes.Status503ServiceUnavailable, "engine_unavailable", "所选决斗内核当前未就绪。", "engine");
        }

        lock (_gate)
        {
            string roomId = (++_nextRoomNumber).ToString(CultureInfo.InvariantCulture);
            var lobby = new RoomLobby(roomId, matchMode, coreKind);
            _ = lobby.TryOccupySeat(0, "Seat-1");

            var entry = new ManagedRoomEntry(lobby, trimmedName, normalizedMode, normalizedEngine, request.AllowSpectators);
            _rooms.Add(entry);

            string token = IssueStreamToken(roomId, "player", seatIndex: 0);
            return (new AdmissionDto(ToDto(entry), "player", token), StatusCodes.Status201Created, null, null, null);
        }
    }

    public (AdmissionDto? Admission, int HttpStatus, string? ErrorCode, string? ErrorMessage) TryJoinRoom(
        string roomId,
        string? rawRole)
    {
        string role = rawRole?.Trim() ?? string.Empty;
        if (role is not ("player" or "spectator"))
        {
            return (null, StatusCodes.Status400BadRequest, "invalid_role", "入场身份仅支持 player 或 spectator。");
        }

        lock (_gate)
        {
            ManagedRoomEntry? entry = _rooms.Find(r => string.Equals(r.Lobby.RoomId, roomId, StringComparison.Ordinal));
            if (entry is null || entry.Lobby.Phase == RoomLifecyclePhase.Completed)
            {
                return (null, StatusCodes.Status404NotFound, "room_not_found", "目标房间不存在或已关闭。");
            }

            if (role == "spectator")
            {
                if (!entry.AllowSpectators)
                {
                    return (null, StatusCodes.Status403Forbidden, "spectators_disabled", "该房间未开放观战。");
                }

                string specToken = IssueStreamToken(entry.Lobby.RoomId, "spectator", seatIndex: null);
                return (new AdmissionDto(ToDto(entry), "spectator", specToken), StatusCodes.Status200OK, null, null);
            }

            if (entry.Lobby.Phase != RoomLifecyclePhase.WaitingForPlayers)
            {
                return (null, StatusCodes.Status409Conflict, "room_already_started", "对局已开始，无法新占玩家席位。");
            }

            int? seat = null;
            for (int i = 0; i < entry.Lobby.Topology.SeatCount; i++)
            {
                if (entry.Lobby.TryOccupySeat(i, $"Seat-{i + 1}"))
                {
                    seat = i;
                    break;
                }
            }

            if (seat is null)
            {
                return (null, StatusCodes.Status409Conflict, "room_full", "房间玩家席位已满。");
            }

            string playerToken = IssueStreamToken(entry.Lobby.RoomId, "player", seat);
            return (new AdmissionDto(ToDto(entry), "player", playerToken), StatusCodes.Status200OK, null, null);
        }
    }

    public (RoomDto? Room, int HttpStatus, string? ErrorCode, string? ErrorMessage) TryAddBot(
        string roomId,
        string? botName,
        Contracts.Decks.DeckList botDeck)
    {
        lock (_gate)
        {
            ManagedRoomEntry? entry = _rooms.Find(r => string.Equals(r.Lobby.RoomId, roomId, StringComparison.Ordinal));
            if (entry is null || entry.Lobby.Phase == RoomLifecyclePhase.Completed)
            {
                return (null, StatusCodes.Status404NotFound, "room_not_found", "目标房间不存在或已关闭。");
            }

            if (entry.Lobby.Phase != RoomLifecyclePhase.WaitingForPlayers)
            {
                return (null, StatusCodes.Status409Conflict, "room_already_started", "对局已开始，无法添加机器人。");
            }

            for (int i = 0; i < entry.Lobby.Topology.SeatCount; i++)
            {
                string label = string.IsNullOrWhiteSpace(botName) ? $"EgoBot-{i + 1}" : botName.Trim();
                if (entry.Lobby.TryOccupySeat(i, label, isBot: true))
                {
                    _ = entry.Lobby.TrySetReady(i, botDeck, ready: true);
                    return (ToDto(entry), StatusCodes.Status200OK, null, null);
                }
            }

            return (null, StatusCodes.Status409Conflict, "room_full", "房间玩家席位已满。");
        }
    }

    internal bool TryGetActiveLobby(
        string roomId,
        out RoomLobby? lobby,
        out RoomDto? roomDto,
        out IReadOnlyList<RoomSeatDto>? seats)
    {
        lock (_gate)
        {
            ManagedRoomEntry? entry = _rooms.Find(r => string.Equals(r.Lobby.RoomId, roomId, StringComparison.Ordinal));
            if (entry is null || entry.Lobby.Phase == RoomLifecyclePhase.Completed)
            {
                lobby = null;
                roomDto = null;
                seats = null;
                return false;
            }

            lobby = entry.Lobby;
            roomDto = ToDto(entry);
            seats = BuildSeatDtos(entry.Lobby);
            return true;
        }
    }

    internal (RoomDto? Room, IReadOnlyList<RoomSeatDto> Seats, int[] Score) SnapshotLobbyState(string roomId)
    {
        lock (_gate)
        {
            ManagedRoomEntry? entry = _rooms.Find(r => string.Equals(r.Lobby.RoomId, roomId, StringComparison.Ordinal));
            if (entry is null)
            {
                return (null, [], [0, 0]);
            }

            RoomDto? dto = entry.Lobby.Phase == RoomLifecyclePhase.Completed ? null : ToDto(entry);
            return (dto, BuildSeatDtos(entry.Lobby), entry.Lobby.ScoreSnapshot);
        }
    }

    internal bool TryReleaseWaitingSeat(string roomId, int seatIndex)
    {
        lock (_gate)
        {
            ManagedRoomEntry? entry = _rooms.Find(r => string.Equals(r.Lobby.RoomId, roomId, StringComparison.Ordinal));
            return entry is not null && entry.Lobby.TryLeaveSeat(seatIndex);
        }
    }

    /// <summary>
    /// 供经典 YGOPro / MDPro3 TCP 服务端按房号或房间密码查找现有房间，或在不存在时自动创建并加入席位。
    /// 支持 Web 大厅已建房间（如 "1001"）无缝接入，以及 AI#/M#/T# 快捷密码建房。
    /// </summary>
    internal (RoomLobby Lobby, int? AssignedSeatIndex, bool IsNewRoom, bool WantsBot) ResolveOrCreateTcpRoom(
        string? rawPassword,
        string playerName,
        Func<int, bool> isSeatAlreadyClaimedByTcp,
        Contracts.Decks.DeckList defaultBotDeck)
    {
        string pass = rawPassword?.Trim() ?? string.Empty;
        lock (_gate)
        {
            ManagedRoomEntry? existing = null;
            if (!string.IsNullOrEmpty(pass))
            {
                existing = _rooms.Find(r =>
                    r.Lobby.Phase != RoomLifecyclePhase.Completed &&
                    (string.Equals(r.Lobby.RoomId, pass, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(r.Name, pass, StringComparison.OrdinalIgnoreCase)));
            }

            if (existing is not null)
            {
                if (existing.Lobby.Phase != RoomLifecyclePhase.WaitingForPlayers)
                {
                    return (existing.Lobby, null, false, false);
                }

                // 优先占用空闲席位；若 Web 建房预占了人类席位且尚无 TCP 绑定，则允许 MDPro3 无缝认领该人类席位
                for (int i = 0; i < existing.Lobby.Topology.SeatCount; i++)
                {
                    if (existing.Lobby.TryOccupySeat(i, playerName))
                    {
                        return (existing.Lobby, i, false, false);
                    }
                }

                for (int i = 0; i < existing.Lobby.Topology.SeatCount; i++)
                {
                    RoomSeatSlot? slot = existing.Lobby.Seats[i];
                    if (slot is { IsBot: false } && !isSeatAlreadyClaimedByTcp(i))
                    {
                        _ = existing.Lobby.TryLeaveSeat(i);
                        _ = existing.Lobby.TryOccupySeat(i, playerName);
                        return (existing.Lobby, i, false, false);
                    }
                }

                return (existing.Lobby, null, false, false);
            }

            bool wantsBot = pass.StartsWith("AI#", StringComparison.OrdinalIgnoreCase) ||
                            pass.StartsWith("BOT#", StringComparison.OrdinalIgnoreCase);
            RoomMatchMode mode = pass.StartsWith("M#", StringComparison.OrdinalIgnoreCase)
                ? RoomMatchMode.Match1v1
                : pass.StartsWith("T#", StringComparison.OrdinalIgnoreCase)
                    ? RoomMatchMode.Tag2v2
                    : RoomMatchMode.Single1v1;
            string modeId = mode switch { RoomMatchMode.Match1v1 => "match", RoomMatchMode.Tag2v2 => "tag", _ => "single" };
            string roomId = (++_nextRoomNumber).ToString(CultureInfo.InvariantCulture);
            string displayName = string.IsNullOrWhiteSpace(pass) ? $"MDPro3 #{roomId}" : (pass.Length > 32 ? pass[..32] : pass);

            var lobby = new RoomLobby(roomId, mode, DuelCoreKind.YgoClassic);
            _ = lobby.TryOccupySeat(0, playerName);
            if (wantsBot && lobby.TryOccupySeat(1, "EgoBot-Alpha", isBot: true))
            {
                _ = lobby.TrySetReady(1, defaultBotDeck, ready: true);
            }

            var created = new ManagedRoomEntry(lobby, displayName, modeId, "ygo", AllowSpectators: true);
            _rooms.Add(created);
            return (lobby, 0, true, wantsBot);
        }
    }

    private static IReadOnlyList<RoomSeatDto> BuildSeatDtos(RoomLobby lobby)
    {
        var list = new List<RoomSeatDto>(lobby.Seats.Count);
        for (int i = 0; i < lobby.Seats.Count; i++)
        {
            if (lobby.Seats[i] is RoomSeatSlot slot)
            {
                list.Add(new RoomSeatDto(slot.SeatIndex, slot.PlayerName, slot.IsReady, slot.IsBot));
            }
        }

        return list;
    }

    public bool TryConsumeStreamToken(string roomId, string? token, out StreamTokenBinding? binding, out RoomDto? room)
    {
        binding = null;
        room = null;
        if (string.IsNullOrWhiteSpace(token) || !_pendingTokens.TryRemove(token, out StreamTokenBinding? stored))
        {
            return false;
        }

        if (!string.Equals(stored.RoomId, roomId, StringComparison.Ordinal) || stored.ExpiresAtUtc < DateTimeOffset.UtcNow)
        {
            return false;
        }

        lock (_gate)
        {
            ManagedRoomEntry? entry = _rooms.Find(r => string.Equals(r.Lobby.RoomId, roomId, StringComparison.Ordinal));
            if (entry is null || entry.Lobby.Phase == RoomLifecyclePhase.Completed)
            {
                return false;
            }

            binding = stored;
            room = ToDto(entry);
            return true;
        }
    }

    private string IssueStreamToken(string roomId, string role, int? seatIndex)
    {
        string token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        _pendingTokens[token] = new StreamTokenBinding(roomId, role, seatIndex, DateTimeOffset.UtcNow.AddMinutes(2));
        return token;
    }

    private static RoomDto ToDto(ManagedRoomEntry entry)
    {
        int occupied = 0;
        for (int i = 0; i < entry.Lobby.Seats.Count; i++)
        {
            if (entry.Lobby.Seats[i] is not null)
            {
                occupied++;
            }
        }

        string state = entry.Lobby.Phase switch
        {
            RoomLifecyclePhase.WaitingForPlayers => "waiting",
            RoomLifecyclePhase.InDuel => "playing",
            RoomLifecyclePhase.SideDecking => "siding",
            _ => throw new InvalidOperationException($"Completed room '{entry.Lobby.RoomId}' cannot be projected as an active lobby room."),
        };

        return new RoomDto(
            Id: entry.Lobby.RoomId,
            Name: entry.Name,
            Mode: entry.ModeId,
            Engine: entry.EngineId,
            AllowSpectators: entry.AllowSpectators,
            Players: occupied,
            Capacity: entry.Lobby.Topology.SeatCount,
            State: state);
    }

    private static bool TryParseMode(string? raw, out RoomMatchMode mode, out string normalized)
    {
        switch (raw?.Trim())
        {
            case "single":
                mode = RoomMatchMode.Single1v1;
                normalized = "single";
                return true;
            case "match":
                mode = RoomMatchMode.Match1v1;
                normalized = "match";
                return true;
            case "tag":
                mode = RoomMatchMode.Tag2v2;
                normalized = "tag";
                return true;
            default:
                mode = default;
                normalized = string.Empty;
                return false;
        }
    }

    private static bool TryParseEngine(string? raw, out DuelCoreKind kind, out string normalized)
    {
        switch (raw?.Trim())
        {
            case "ygo":
                kind = DuelCoreKind.YgoClassic;
                normalized = "ygo";
                return true;
            case "edo":
                kind = DuelCoreKind.Edo;
                normalized = "edo";
                return true;
            case "kcg":
                kind = DuelCoreKind.Kcg;
                normalized = "kcg";
                return true;
            case "ego":
                kind = DuelCoreKind.EgoManaged;
                normalized = "ego";
                return true;
            default:
                kind = default;
                normalized = string.Empty;
                return false;
        }
    }

    private sealed record ManagedRoomEntry(
        RoomLobby Lobby,
        string Name,
        string ModeId,
        string EngineId,
        bool AllowSpectators);
}
