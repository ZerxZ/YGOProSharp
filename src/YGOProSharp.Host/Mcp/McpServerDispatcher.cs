using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using YGOProSharp.Contracts.Decks;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Scripts;
using YGOProSharp.Engines.Native;
using YGOProSharp.Host.Services;
using YGOProSharp.RoomServer.Duel;
using YGOProSharp.RoomServer.Topology;

namespace YGOProSharp.Host.Mcp;

/// <summary>
/// 零特权标准 MCP（Model Context Protocol, JSON-RPC 2.0）工具分发器。
/// 同时支撑 Streamable HTTP（POST /mcp）与 CLI stdio（--mcp-stdio），
/// 全程零内置大模型 SDK、零出站模型调用，所有对局观测均经 SeatViewProjector 战争迷雾脱敏。
/// </summary>
public sealed class McpServerDispatcher(
    CardCatalogStore catalogStore,
    HostRoomDirectory roomDirectory,
    HostRoomSessionHub sessionHub) : IDisposable
{
    private const string ProtocolVersion = "2025-03-26";
    private static readonly JsonSerializerOptions CamelJson = new(JsonSerializerDefaults.Web);

    private readonly ConcurrentDictionary<string, McpDuelSeatSession> _sessions = new(StringComparer.Ordinal);

    public string HandleJsonRpcLine(string requestJson)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(requestJson);
        }
        catch (JsonException)
        {
            return SerializeError(id: null, -32700, "Parse error: invalid JSON.");
        }

        using (doc)
        {
            JsonElement root = doc.RootElement;
            object? id = ExtractId(root);
            string? method = root.TryGetProperty("method", out JsonElement m) ? m.GetString() : null;
            JsonElement paramsEl = root.TryGetProperty("params", out JsonElement p) ? p : default;

            return method switch
            {
                "initialize" => SerializeResult(id, new
                {
                    protocolVersion = ProtocolVersion,
                    capabilities = new { tools = new { listChanged = false } },
                    serverInfo = new { name = "YGOProSharp.Host.Mcp", version = "2.0.0-m6" },
                }),
                "notifications/initialized" => string.Empty,
                "ping" => SerializeResult(id, new { }),
                "tools/list" => SerializeResult(id, new { tools = BuildToolSchemas() }),
                "tools/call" => HandleToolCall(id, paramsEl),
                _ => SerializeError(id, -32601, $"Method not found: '{method}'."),
            };
        }
    }

    public void Dispose()
    {
        foreach (string key in _sessions.Keys.ToArray())
        {
            if (_sessions.TryRemove(key, out McpDuelSeatSession? session))
            {
                session.Duel.Dispose();
            }
        }
    }

    private string HandleToolCall(object? id, JsonElement paramsEl)
    {
        if (paramsEl.ValueKind != JsonValueKind.Object ||
            !paramsEl.TryGetProperty("name", out JsonElement nameEl) ||
            nameEl.GetString() is not string toolName)
        {
            return SerializeError(id, -32602, "Invalid params: 'name' is required.");
        }

        JsonElement args = paramsEl.TryGetProperty("arguments", out JsonElement a) && a.ValueKind == JsonValueKind.Object
            ? a
            : default;

        try
        {
            object toolPayload = toolName switch
            {
                "system_status" => ExecuteSystemStatus(),
                "search_cards" => ExecuteSearchCards(args),
                "list_rooms" => new { items = roomDirectory.ListRooms() },
                "open_practice_seat" => ExecuteOpenPracticeSeat(args),
                "get_seat_view" => ExecuteGetSeatView(args),
                "submit_seat_answer" => ExecuteSubmitSeatAnswer(args),
                _ => throw new KeyNotFoundException($"Unknown MCP tool '{toolName}'."),
            };

            string textJson = JsonSerializer.Serialize(toolPayload, CamelJson);
            return SerializeResult(id, new
            {
                content = new[] { new { type = "text", text = textJson } },
                structuredContent = toolPayload,
                isError = false,
            });
        }
        catch (KeyNotFoundException ex)
        {
            return SerializeError(id, -32602, ex.Message);
        }
        catch (ArgumentException ex)
        {
            return SerializeResult(id, new
            {
                content = new[] { new { type = "text", text = ex.Message } },
                isError = true,
            });
        }
    }

    private object ExecuteSystemStatus()
    {
        var engines = NativeDuelEngineCatalog.Descriptors
            .Select(d => new { id = d.ApiEngineId, available = NativeDuelEngineCatalog.TryResolveLibraryPath(d.CoreKind) is not null })
            .Append(new { id = "ego", available = true })
            .ToArray();
        return new { version = "2.0.0-m6", snapshotId = catalogStore.Current.SnapshotId, engines };
    }

    private object ExecuteSearchCards(JsonElement args)
    {
        string? q = TryGetString(args, "q");
        int limit = args.ValueKind == JsonValueKind.Object && args.TryGetProperty("limit", out JsonElement lim) && lim.TryGetInt32(out int v)
            ? v
            : CardCatalogSearch.DefaultLimit;
        string? cursor = TryGetString(args, "cursor");
        CardSearchResult res = CardCatalogSearch.Execute(catalogStore.Current, q, limit, cursor);
        return new { status = res.Status.ToString(), snapshotId = res.SnapshotId, items = res.Items, nextCursor = res.NextCursor };
    }

    private object ExecuteOpenPracticeSeat(JsonElement args)
    {
        string engineId = TryGetString(args, "engine") ?? "ego";
        DuelCoreKind coreKind = engineId switch
        {
            "ygo" => DuelCoreKind.YgoClassic,
            "edo" => DuelCoreKind.Edo,
            "kcg" => DuelCoreKind.Kcg,
            "ego" => DuelCoreKind.EgoManaged,
            _ => throw new ArgumentException($"Unsupported engine '{engineId}'."),
        };

        CardCatalogSnapshot catalog = catalogStore.Current;
        DeckList agentDeck = sessionHub.BuildStarterDeck(catalog, "mcp-agent", "MCP Agent Deck");
        DeckList botDeck = sessionHub.BuildStarterDeck(catalog, "mcp-bot", "Practice Bot Deck");

        var topology = new SeatTopology(RoomMatchMode.Single1v1);
        var options = new DuelEngineOptions
        {
            CoreKind = coreKind,
            Seed = Xoshiro256Seed.FromSingleSeed((ulong)Random.Shared.NextInt64(1, long.MaxValue)),
            StartLpTeamA = 8000,
            StartLpTeamB = 8000,
            StartHand = 5,
            DrawCount = 1,
        };

        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = string.Empty,
            ["utility.lua"] = string.Empty,
            ["procedure.lua"] = string.Empty,
        });

        string sessionId = $"mcp-{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8))}";
        string duelId = string.Create(CultureInfo.InvariantCulture, $"d-{sessionId}");
        IDuelEngineFactory factory = HostRoomSessionHelpers.ResolveEngineFactory(coreKind);

        var duel = new DuelInstance(duelId, factory, options, catalog, scripts, topology, [agentDeck, botDeck]);
        DuelAdvanceBatch batch = duel.Start();
        batch = DrivePracticeBotTurns(duel, batch);

        var session = new McpDuelSeatSession(sessionId, seatIndex: 0, duel);
        _sessions[sessionId] = session;

        return new
        {
            sessionId,
            duelId = duel.DuelId,
            seatIndex = 0,
            isCompleted = batch.IsCompleted,
            board = duel.ProjectBoardForSeat(0),
            prompt = duel.GetPromptForSeat(0),
        };
    }

    private object ExecuteGetSeatView(JsonElement args)
    {
        McpDuelSeatSession session = RequireSession(args);
        lock (session.SyncRoot)
        {
            return new
            {
                sessionId = session.SessionId,
                duelId = session.Duel.DuelId,
                seatIndex = session.SeatIndex,
                isCompleted = session.Duel.IsCompleted,
                winnerSide = session.Duel.WinnerTeamSide,
                board = session.Duel.ProjectBoardForSeat(session.SeatIndex),
                prompt = session.Duel.GetPromptForSeat(session.SeatIndex),
            };
        }
    }

    private object ExecuteSubmitSeatAnswer(JsonElement args)
    {
        McpDuelSeatSession session = RequireSession(args);
        string duelId = TryGetString(args, "duelId") ?? string.Empty;
        string? ticket = TryGetString(args, "ticket");
        string[]? optionIds = null;
        if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty("optionIds", out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
        {
            optionIds = arr.EnumerateArray().Select(e => e.GetString() ?? string.Empty).ToArray();
        }

        lock (session.SyncRoot)
        {
            DuelAnswerOutcome outcome = session.Duel.TrySubmitOptionAnswer(duelId, session.SeatIndex, ticket, optionIds);
            if (!outcome.Accepted)
            {
                return new { accepted = false, errorCode = outcome.ErrorCode ?? "stale_prompt" };
            }

            DuelAdvanceBatch batch = outcome.Batch!;
            batch = DrivePracticeBotTurns(session.Duel, batch);

            return new
            {
                accepted = true,
                isCompleted = batch.IsCompleted,
                winnerSide = batch.WinnerTeamSide,
                board = session.Duel.ProjectBoardForSeat(session.SeatIndex),
                prompt = session.Duel.GetPromptForSeat(session.SeatIndex),
            };
        }
    }

    private static DuelAdvanceBatch DrivePracticeBotTurns(DuelInstance duel, DuelAdvanceBatch batch)
    {
        DuelAdvanceBatch current = batch;
        for (int i = 0; i < 64 && !current.IsCompleted && !current.IsFaulted && current.ActivePrompt is not null; i++)
        {
            if (current.ActivePrompt.Issued.Ticket.SeatIndex != 1) break;
            ProjectedBoardDto botBoard = duel.ProjectBoardForSeat(1);
            string choice = HostRoomSessionHelpers.ChooseBotOptionId(current.ActivePrompt.Dto, botBoard, ownTeam: 1);
            DuelAnswerOutcome res = duel.TrySubmitOptionAnswer(duel.DuelId, 1, current.ActivePrompt.Dto.Ticket, [choice]);
            if (!res.Accepted || res.Batch is null) break;
            current = res.Batch;
        }

        return current;
    }

    private McpDuelSeatSession RequireSession(JsonElement args)
    {
        string? sessionId = TryGetString(args, "sessionId");
        if (string.IsNullOrWhiteSpace(sessionId) || !_sessions.TryGetValue(sessionId, out McpDuelSeatSession? session))
        {
            throw new ArgumentException("Invalid or expired MCP duel sessionId.");
        }

        return session;
    }

    private static string? TryGetString(JsonElement obj, string prop) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(prop, out JsonElement el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;

    private static object? ExtractId(JsonElement root)
    {
        if (!root.TryGetProperty("id", out JsonElement idEl)) return null;
        return idEl.ValueKind switch
        {
            JsonValueKind.Number when idEl.TryGetInt64(out long l) => l,
            JsonValueKind.String => idEl.GetString(),
            _ => null,
        };
    }

    private static string SerializeResult(object? id, object result) =>
        JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result }, CamelJson);

    private static string SerializeError(object? id, int code, string message) =>
        JsonSerializer.Serialize(new { jsonrpc = "2.0", id, error = new { code, message } }, CamelJson);

    private static object[] BuildToolSchemas() =>
    [
        new { name = "system_status", description = "Query engine availability and current immutable card snapshot ID.", inputSchema = new { type = "object", properties = new { } } },
        new { name = "search_cards", description = "Search public read-only cards.cdb snapshot without exposing hidden duel cards.", inputSchema = new { type = "object", properties = new { q = new { type = "string" }, limit = new { type = "integer" }, cursor = new { type = "string" } } } },
        new { name = "list_rooms", description = "List active public lobby rooms.", inputSchema = new { type = "object", properties = new { } } },
        new { name = "open_practice_seat", description = "Create an isolated fog-of-war seat against a declarative bot.", inputSchema = new { type = "object", properties = new { engine = new { type = "string", @enum = new[] { "ygo", "edo", "kcg", "ego" } } } } },
        new { name = "get_seat_view", description = "Read the SeatViewProjector-sanitized board and active prompt for your bound seat.", inputSchema = new { type = "object", required = new[] { "sessionId" }, properties = new { sessionId = new { type = "string" } } } },
        new { name = "submit_seat_answer", description = "Submit optionIds with a valid PromptTicket for your bound seat.", inputSchema = new { type = "object", required = new[] { "sessionId", "duelId", "ticket", "optionIds" }, properties = new { sessionId = new { type = "string" }, duelId = new { type = "string" }, ticket = new { type = "string" }, optionIds = new { type = "array", items = new { type = "string" } } } } },
    ];

    private sealed class McpDuelSeatSession(string sessionId, int seatIndex, DuelInstance duel)
    {
        public string SessionId { get; } = sessionId;
        public int SeatIndex { get; } = seatIndex;
        public DuelInstance Duel { get; } = duel;
        public Lock SyncRoot { get; } = new();
    }
}
