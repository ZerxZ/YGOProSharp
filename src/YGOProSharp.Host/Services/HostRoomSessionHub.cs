using System.Collections.Concurrent;
using System.Globalization;
using System.Net.WebSockets;
using System.Text.Json;
using YGOProSharp.Contracts.Decks;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Scripts;
using YGOProSharp.RoomServer.Duel;
using YGOProSharp.RoomServer.Lobby;

namespace YGOProSharp.Host.Services;

/// <summary>
/// 轻量 WebSocket 实时房间与单局推流中枢（对齐 docs/specs/api-contract.md）。
/// 维护房间内所有已认证 WS 连接，每局创建独立 DuelInstance 与 PromptGate，局末立即销毁；
/// 所有下行 board / prompt / end / error 帧均在服务端序列化前完成战争迷雾脱敏。
/// </summary>
public sealed class HostRoomSessionHub(HostRoomDirectory directory, CardCatalogStore catalogStore)
{
    private readonly ConcurrentDictionary<string, RoomRuntimeState> _runtimes = new(StringComparer.Ordinal);

    public DeckList BuildStarterDeck(CardCatalogSnapshot catalog, string id, string name) =>
        HostRoomSessionHelpers.BuildStarterDeck(catalog, id, name);

    public Task BroadcastRoomStateAsync(string roomId, string summary, CancellationToken ct = default)
    {
        if (_runtimes.TryGetValue(roomId, out RoomRuntimeState? runtime))
        {
            return BroadcastRoomUpdateAsync(roomId, runtime, summary, ct);
        }

        return Task.CompletedTask;
    }

    public async Task HandleWebSocketAsync(HttpContext context, string roomId)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
        byte[] buffer = new byte[8192];
        WsRoomClient? client = null;
        RoomRuntimeState? runtime = null;

        try
        {
            WebSocketReceiveResult first = await socket.ReceiveAsync(buffer, context.RequestAborted);
            if (first.MessageType != WebSocketMessageType.Text || !first.EndOfMessage)
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation, "Expected single-frame bind", context.RequestAborted);
                return;
            }

            string? streamToken = HostRoomSessionHelpers.TryExtractBindToken(buffer.AsMemory(0, first.Count));
            if (!directory.TryConsumeStreamToken(roomId, streamToken, out StreamTokenBinding? binding, out RoomDto? room))
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation, "Invalid or expired streamToken", context.RequestAborted);
                return;
            }

            runtime = _runtimes.GetOrAdd(roomId, _ => new RoomRuntimeState());
            client = new WsRoomClient(socket, binding!.Role, binding.SeatIndex);
            runtime.AddClient(client);

            await SendInitialSnapshotAsync(roomId, runtime, client, room!, context.RequestAborted);

            while (socket.State == WebSocketState.Open && !context.RequestAborted.IsCancellationRequested)
            {
                WebSocketReceiveResult next = await socket.ReceiveAsync(buffer, context.RequestAborted);
                if (next.MessageType == WebSocketMessageType.Close)
                {
                    if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                    {
                        await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Closed", context.RequestAborted);
                    }

                    break;
                }

                await HandleClientMessageAsync(roomId, runtime, client, next, buffer, context.RequestAborted);
            }
        }
        catch (Exception ex) when (ex is WebSocketException or IOException or OperationCanceledException)
        {
        }
        finally
        {
            if (runtime is not null && client is not null)
            {
                runtime.RemoveClient(client);
                if (client.SeatIndex is int seat && !runtime.HasActiveClientForSeat(seat))
                {
                    _ = directory.TryReleaseWaitingSeat(roomId, seat);
                }
            }
        }
    }

    private async Task SendInitialSnapshotAsync(
        string roomId,
        RoomRuntimeState runtime,
        WsRoomClient client,
        RoomDto fallbackRoom,
        CancellationToken ct)
    {
        var (roomDto, seats, score) = directory.SnapshotLobbyState(roomId);
        RoomDto effectiveRoom = roomDto ?? fallbackRoom;
        string summary = client.Role == "spectator"
            ? $"已以公开观战视角接入房间 #{effectiveRoom.Id}"
            : $"已入座房间 #{effectiveRoom.Id}（席位 {(client.SeatIndex ?? 0) + 1}/{effectiveRoom.Capacity}），等待全员准备。";

        await client.SendJsonAsync(new
        {
            type = "room",
            seq = client.NextSeq(),
            data = new { summary, room = effectiveRoom, seats, score },
        }, ct);

        DuelInstance? activeDuel = runtime.ActiveDuel;
        if (activeDuel is not null && !activeDuel.IsCompleted)
        {
            ProjectedBoardDto board = client.SeatIndex is int seat
                ? activeDuel.ProjectBoardForSeat(seat)
                : activeDuel.ProjectBoardForSpectator();
            await client.SendJsonAsync(new { type = "board", seq = client.NextSeq(), duelId = activeDuel.DuelId, data = board }, ct);

            if (client.SeatIndex is int playerSeat && activeDuel.GetPromptForSeat(playerSeat) is ProjectedPromptDto prompt)
            {
                await client.SendJsonAsync(new { type = "prompt", seq = client.NextSeq(), duelId = activeDuel.DuelId, data = prompt }, ct);
            }
        }
    }

    private async Task HandleClientMessageAsync(
        string roomId,
        RoomRuntimeState runtime,
        WsRoomClient client,
        WebSocketReceiveResult frame,
        byte[] buffer,
        CancellationToken ct)
    {
        if (frame.MessageType != WebSocketMessageType.Text || !frame.EndOfMessage)
        {
            await SendErrorAsync(client, "invalid_frame", "仅支持单帧完整 UTF-8 JSON 文本协议消息。", ct);
            return;
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(buffer.AsMemory(0, frame.Count));
        }
        catch (JsonException)
        {
            await SendErrorAsync(client, "invalid_json", "无法解析客户端上行 JSON 协议帧。", ct);
            return;
        }

        using (doc)
        {
            string? msgType = doc.RootElement.TryGetProperty("type", out JsonElement t) ? t.GetString() : null;
            switch (msgType)
            {
                case "bind":
                    await SendErrorAsync(client, "already_bound", "当前连接已完成席位绑定，请勿重复发送 bind 帧。", ct);
                    return;

                case "ready":
                    await HandleReadyAsync(roomId, runtime, client, doc.RootElement, ct);
                    return;

                case "answer":
                    await HandleAnswerAsync(roomId, runtime, client, doc.RootElement, ct);
                    return;

                default:
                    await SendErrorAsync(client, "unsupported_message_type", "不支持的客户端上行消息类型。", ct);
                    return;
            }
        }
    }

    private async Task HandleReadyAsync(
        string roomId,
        RoomRuntimeState runtime,
        WsRoomClient client,
        JsonElement root,
        CancellationToken ct)
    {
        if (client.SeatIndex is not int seatIndex)
        {
            await SendErrorAsync(client, "forbidden_spectator_action", "观战者无权准备或提交卡组。", ct);
            return;
        }

        if (!directory.TryGetActiveLobby(roomId, out RoomLobby? lobby, out _, out _) || lobby is null)
        {
            await SendErrorAsync(client, "room_not_found", "目标房间不存在或已关闭。", ct);
            return;
        }

        CardCatalogSnapshot catalog = catalogStore.Current;
        DeckList deck = HostRoomSessionHelpers.ParseSubmittedDeckOrStarter(root, catalog, seatIndex);
        bool readyFlag = !root.TryGetProperty("ready", out JsonElement r) || r.ValueKind != JsonValueKind.False;

        DuelAdvanceBatch? startedBatch = null;
        string? startError = null;
        lock (runtime.SyncRoot)
        {
            if (!lobby.TrySetReady(seatIndex, deck, readyFlag))
            {
                startError = "当前阶段或卡池不允许修改准备状态。";
            }
            else if (lobby.AllSeatsReady() && runtime.ActiveDuel is null)
            {
                startedBatch = StartNextDuelLocked(lobby, runtime, catalog);
            }
        }

        if (startError is not null)
        {
            await SendErrorAsync(client, "ready_rejected", startError, ct);
            return;
        }

        await BroadcastRoomUpdateAsync(roomId, runtime, $"席位 {seatIndex + 1} 已更新准备状态。", ct);
        if (startedBatch is not null)
        {
            await DriveBotsAndBroadcastAsync(roomId, lobby, runtime, startedBatch, ct);
        }
    }

    private async Task HandleAnswerAsync(
        string roomId,
        RoomRuntimeState runtime,
        WsRoomClient client,
        JsonElement root,
        CancellationToken ct)
    {
        if (client.SeatIndex is not int seatIndex)
        {
            await SendErrorAsync(client, "forbidden_spectator_answer", "观战者禁止代答对局询问。", ct);
            return;
        }

        string duelId = root.TryGetProperty("duelId", out JsonElement d) ? d.GetString() ?? string.Empty : string.Empty;
        string? ticket = root.TryGetProperty("ticket", out JsonElement tk) ? tk.GetString() : null;
        string[]? optionIds = null;
        if (root.TryGetProperty("optionIds", out JsonElement opts) && opts.ValueKind == JsonValueKind.Array)
        {
            optionIds = opts.EnumerateArray().Select(e => e.GetString() ?? string.Empty).ToArray();
        }

        DuelAnswerOutcome outcome;
        RoomLobby? lobby;
        lock (runtime.SyncRoot)
        {
            if (runtime.ActiveDuel is null || !directory.TryGetActiveLobby(roomId, out lobby, out _, out _) || lobby is null)
            {
                outcome = new DuelAnswerOutcome(false, "no_active_prompt", null);
                lobby = null;
            }
            else
            {
                outcome = runtime.ActiveDuel.TrySubmitOptionAnswer(duelId, seatIndex, ticket, optionIds);
            }
        }

        if (!outcome.Accepted)
        {
            string code = outcome.ErrorCode ?? "stale_prompt";
            string msg = code switch
            {
                "no_active_prompt" => "当前房间尚未进入对局或询问票据无效。",
                "invalid_option_id" or "invalid_option_count" => "所选行动选项不在当前合法候选中。",
                _ => "询问票据已过期、重复或不属于当前执子席位。",
            };
            await SendErrorAsync(client, code, msg, ct);
            return;
        }

        if (lobby is not null && outcome.Batch is not null)
        {
            await DriveBotsAndBroadcastAsync(roomId, lobby, runtime, outcome.Batch, ct);
        }
    }

    private static DuelAdvanceBatch StartNextDuelLocked(RoomLobby lobby, RoomRuntimeState runtime, CardCatalogSnapshot catalog)
    {
        lobby.BeginDuel(catalog);
        int gameNo = ++runtime.GameSequence;
        string duelId = string.Create(CultureInfo.InvariantCulture, $"d{gameNo}");
        IDuelEngineFactory factory = HostRoomSessionHelpers.ResolveEngineFactory(lobby.CoreKind);
        var options = new DuelEngineOptions
        {
            CoreKind = lobby.CoreKind,
            IsTagDuel = lobby.Topology.IsTag,
            Seed = Xoshiro256Seed.FromSingleSeed((ulong)Random.Shared.NextInt64(1, long.MaxValue)),
            StartLpTeamA = lobby.Topology.IsTag ? 16000 : 8000,
            StartLpTeamB = lobby.Topology.IsTag ? 16000 : 8000,
            StartHand = 5,
            DrawCount = 1,
        };

        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = string.Empty,
            ["utility.lua"] = string.Empty,
            ["procedure.lua"] = string.Empty,
        });

        var duel = new DuelInstance(duelId, factory, options, catalog, scripts, lobby.Topology, lobby.CollectSeatDecks());
        runtime.ActiveDuel = duel;
        return duel.Start();
    }

    private async Task DriveBotsAndBroadcastAsync(
        string roomId,
        RoomLobby lobby,
        RoomRuntimeState runtime,
        DuelAdvanceBatch batch,
        CancellationToken ct)
    {
        DuelAdvanceBatch current = batch;

        for (int botSteps = 0; botSteps < 128 && !current.IsCompleted && !current.IsFaulted && current.ActivePrompt is not null; botSteps++)
        {
            int waitingSeat = current.ActivePrompt.Issued.Ticket.SeatIndex;
            RoomSeatSlot? slot = waitingSeat >= 0 && waitingSeat < lobby.Seats.Count ? lobby.Seats[waitingSeat] : null;
            if (slot is not { IsBot: true }) break;

            lock (runtime.SyncRoot)
            {
                DuelInstance? duel = runtime.ActiveDuel;
                if (duel is null || duel.ActivePrompt is null) break;

                ProjectedBoardDto board = duel.ProjectBoardForSeat(waitingSeat);
                byte team = lobby.Topology.GetTeamSideForSeat(waitingSeat);
                string chosenId = HostRoomSessionHelpers.ChooseBotOptionId(duel.ActivePrompt.Dto, board, team, isPartnerProtected: lobby.Topology.IsTag);
                DuelAnswerOutcome botOutcome = duel.TrySubmitOptionAnswer(duel.DuelId, waitingSeat, duel.ActivePrompt.Dto.Ticket, [chosenId]);
                if (!botOutcome.Accepted || botOutcome.Batch is null) break;
                current = botOutcome.Batch;
            }
        }

        DuelInstance? activeDuel;
        lock (runtime.SyncRoot)
        {
            activeDuel = runtime.ActiveDuel;
        }

        if (activeDuel is null) return;

        string duelId = activeDuel.DuelId;
        foreach (WsRoomClient c in runtime.SnapshotClients())
        {
            ProjectedBoardDto view = c.SeatIndex is int seat
                ? activeDuel.ProjectBoardForSeat(seat)
                : activeDuel.ProjectBoardForSpectator();
            await c.SendJsonAsync(new { type = "board", seq = c.NextSeq(), duelId, data = view }, ct);
        }

        if (current.IsCompleted || current.IsFaulted)
        {
            int[] score;
            lock (runtime.SyncRoot)
            {
                _ = lobby.RecordGameResult(current.WinnerTeamSide);
                score = lobby.ScoreSnapshot;
                runtime.ActiveDuel?.Dispose();
                runtime.ActiveDuel = null;
            }

            string endSummary = current.IsFaulted
                ? $"本局因脚本熔断终止：{current.FaultDiagnostic}"
                : current.WinnerTeamSide is byte w ? $"本局结束：阵营 {w + 1} 获胜" : "本局结束：平局";

            foreach (WsRoomClient c in runtime.SnapshotClients())
            {
                await c.SendJsonAsync(new
                {
                    type = "end",
                    seq = c.NextSeq(),
                    duelId,
                    data = new { summary = endSummary, winnerSide = current.WinnerTeamSide, reason = current.WinReason, score },
                }, ct);
            }

            await BroadcastRoomUpdateAsync(roomId, runtime, endSummary, ct);
            return;
        }

        if (current.ActivePrompt is ActivePromptProjection prompt)
        {
            int targetSeat = prompt.Issued.Ticket.SeatIndex;
            foreach (WsRoomClient c in runtime.SnapshotClients())
            {
                if (c.SeatIndex == targetSeat)
                {
                    await c.SendJsonAsync(new { type = "prompt", seq = c.NextSeq(), duelId, data = prompt.Dto }, ct);
                }
            }
        }
    }

    private async Task BroadcastRoomUpdateAsync(string roomId, RoomRuntimeState runtime, string summary, CancellationToken ct)
    {
        var (roomDto, seats, score) = directory.SnapshotLobbyState(roomId);
        foreach (WsRoomClient c in runtime.SnapshotClients())
        {
            await c.SendJsonAsync(new
            {
                type = "room",
                seq = c.NextSeq(),
                data = new { summary, room = roomDto, seats, score },
            }, ct);
        }
    }

    private static Task SendErrorAsync(WsRoomClient client, string code, string summary, CancellationToken ct) =>
        client.SendJsonAsync(new { type = "error", seq = client.NextSeq(), data = new { code, summary } }, ct);
}
