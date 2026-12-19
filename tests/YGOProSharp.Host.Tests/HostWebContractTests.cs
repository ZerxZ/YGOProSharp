using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using YGOProSharp.Host.Services;

namespace YGOProSharp.Host.Tests;

public sealed class HostWebContractTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public HostWebContractTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SystemStatusAndCards_ConformToFrontendApiContract()
    {
        using HttpClient client = _factory.CreateClient();

        using JsonDocument statusDoc = await JsonDocument.ParseAsync(await client.GetStreamAsync("/api/system/status"));
        JsonElement root = statusDoc.RootElement;
        Assert.StartsWith("assets-", root.GetProperty("snapshotId").GetString(), StringComparison.Ordinal);

        JsonElement engines = root.GetProperty("engines");
        Assert.Equal(4, engines.GetArrayLength());
        Assert.Equal(["ygo", "edo", "kcg", "ego"], engines.EnumerateArray().Select(e => e.GetProperty("id").GetString()!).ToArray());
        Assert.All(engines.EnumerateArray(), e => Assert.True(e.GetProperty("available").GetBoolean()));

        using JsonDocument cardsDoc = await JsonDocument.ParseAsync(await client.GetStreamAsync("/api/cards?q=91001001"));
        JsonElement items = cardsDoc.RootElement.GetProperty("items");
        Assert.Single(items.EnumerateArray());
        Assert.Equal(91001001u, items[0].GetProperty("code").GetUInt32());

        // Single-port Host serves built web/dist/index.html at GET /
        HttpResponseMessage rootResp = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, rootResp.StatusCode);
        string html = await rootResp.Content.ReadAsStringAsync();
        Assert.Contains("<!doctype html>", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RoomsAndWebSocket_EnforceSingleUseStreamTokenAndDiyPreviewValidatesScope()
    {
        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage createResp = await client.PostAsJsonAsync("/api/rooms", new
        {
            name = "星海练习场",
            mode = "single",
            engine = "ygo",
            allowSpectators = false,
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        using JsonDocument admDoc = await JsonDocument.ParseAsync(await createResp.Content.ReadAsStreamAsync());
        string roomId = admDoc.RootElement.GetProperty("room").GetProperty("id").GetString()!;
        string streamToken = admDoc.RootElement.GetProperty("streamToken").GetString()!;

        // Disallowed spectator join returns 403
        HttpResponseMessage specResp = await client.PostAsJsonAsync($"/api/rooms/{roomId}/join", new { role = "spectator" });
        Assert.Equal(HttpStatusCode.Forbidden, specResp.StatusCode);

        // First WebSocket bind succeeds and receives initial room summary frame
        using var wsTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        WebSocketClient wsClient = _factory.Server.CreateWebSocketClient();
        using WebSocket ws1 = await wsClient.ConnectAsync(new Uri(_factory.Server.BaseAddress, $"/ws/rooms/{roomId}"), wsTimeout.Token);
        byte[] bindBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { type = "bind", streamToken }));
        await ws1.SendAsync(bindBytes, WebSocketMessageType.Text, endOfMessage: true, wsTimeout.Token);

        byte[] recvBuf = new byte[2048];
        WebSocketReceiveResult firstEvent = await ws1.ReceiveAsync(recvBuf, wsTimeout.Token);
        Assert.Equal(WebSocketMessageType.Text, firstEvent.MessageType);
        using JsonDocument eventDoc = JsonDocument.Parse(recvBuf.AsMemory(0, firstEvent.Count));
        Assert.Equal("room", eventDoc.RootElement.GetProperty("type").GetString());
        Assert.Equal(1, eventDoc.RootElement.GetProperty("seq").GetInt32());

        // Premature or invalid upstream frame returns structured error frame instead of silent drop (F15)
        byte[] prematureAnswer = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { type = "answer", promptId = "none", option = 0 }));
        await ws1.SendAsync(prematureAnswer, WebSocketMessageType.Text, endOfMessage: true, wsTimeout.Token);
        WebSocketReceiveResult errEvent = await ws1.ReceiveAsync(recvBuf, wsTimeout.Token);
        Assert.Equal(WebSocketMessageType.Text, errEvent.MessageType);
        using JsonDocument errDoc = JsonDocument.Parse(recvBuf.AsMemory(0, errEvent.Count));
        Assert.Equal("error", errDoc.RootElement.GetProperty("type").GetString());
        Assert.Equal(2, errDoc.RootElement.GetProperty("seq").GetInt32());
        Assert.Equal("no_active_prompt", errDoc.RootElement.GetProperty("data").GetProperty("code").GetString());

        await ws1.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", wsTimeout.Token);

        // Reusing the consumed streamToken closes with PolicyViolation (1008)
        using WebSocket ws2 = await wsClient.ConnectAsync(new Uri(_factory.Server.BaseAddress, $"/ws/rooms/{roomId}"), wsTimeout.Token);
        await ws2.SendAsync(bindBytes, WebSocketMessageType.Text, endOfMessage: true, wsTimeout.Token);
        WebSocketReceiveResult rejected = await ws2.ReceiveAsync(recvBuf, wsTimeout.Token);
        Assert.Equal(WebSocketMessageType.Close, rejected.MessageType);
        Assert.Equal(WebSocketCloseStatus.PolicyViolation, rejected.CloseStatus);

        // Completing a room removes it from active ListRooms() and blocks late join with 404 (F14)
        var directory = _factory.Services.GetRequiredService<HostRoomDirectory>();
        Assert.True(directory.TryCompleteRoom(roomId));
        Assert.DoesNotContain(directory.ListRooms(), r => r.Id == roomId);
        HttpResponseMessage closedJoinResp = await client.PostAsJsonAsync($"/api/rooms/{roomId}/join", new { role = "player" });
        Assert.Equal(HttpStatusCode.NotFound, closedJoinResp.StatusCode);

        // DIY preview: standard blocks emit non-null Lua; Ego-only 'charge' hook sets lua = null
        HttpResponseMessage stdPreview = await client.PostAsJsonAsync("/api/diy/preview", new
        {
            source = "blueprint",
            blueprint = new
            {
                dictionaryVersion = "d1",
                cardCode = 91001001,
                blocks = new object[]
                {
                    new { id = "summon", args = new { } },
                    new { id = "pay", args = new { amount = 500 } },
                    new { id = "ally", args = new { } },
                    new { id = "boost", args = new { amount = 800 } },
                },
            },
        });
        Assert.Equal(HttpStatusCode.OK, stdPreview.StatusCode);
        using JsonDocument stdDoc = await JsonDocument.ParseAsync(await stdPreview.Content.ReadAsStreamAsync());
        Assert.False(string.IsNullOrWhiteSpace(stdDoc.RootElement.GetProperty("lua").GetString()));

        HttpResponseMessage egoPreview = await client.PostAsJsonAsync("/api/diy/preview", new
        {
            source = "blueprint",
            blueprint = new
            {
                dictionaryVersion = "d1",
                cardCode = 91001001,
                blocks = new object[]
                {
                    new { id = "summon", args = new { } },
                    new { id = "free", args = new { } },
                    new { id = "none", args = new { } },
                    new { id = "draw", args = new { amount = 1 } },
                    new { id = "charge", args = new { } },
                },
            },
        });
        Assert.Equal(HttpStatusCode.OK, egoPreview.StatusCode);
        using JsonDocument egoDoc = await JsonDocument.ParseAsync(await egoPreview.Content.ReadAsStreamAsync());
        Assert.Equal(JsonValueKind.Null, egoDoc.RootElement.GetProperty("lua").ValueKind);
    }

    [Fact]
    public async Task SandboxRun_ExecutesLiveDualCoreParityAcrossAllThreeNativeCoresAndEnforcesEgoOnlyAndSnapshotErrors()
    {
        using HttpClient client = _factory.CreateClient();
        using JsonDocument statusDoc = await JsonDocument.ParseAsync(await client.GetStreamAsync("/api/system/status"));
        string snapshotId = statusDoc.RootElement.GetProperty("snapshotId").GetString()!;

        // 1. Standard blueprint summon -> pay(500) -> ally -> boost(800) against ALL 3 native cores (ygo / edo / kcg) vs ego
        object summonBoostBlueprint = new
        {
            dictionaryVersion = "d1",
            cardCode = 91001001,
            blocks = new object[]
            {
                new { id = "summon", args = new { } },
                new { id = "pay", args = new { amount = 500 } },
                new { id = "ally", args = new { } },
                new { id = "boost", args = new { amount = 800 } },
            },
        };

        foreach (string nativeId in new[] { "ygo", "edo", "kcg" })
        {
            HttpResponseMessage runResp = await client.PostAsJsonAsync("/api/sandbox/run", new
            {
                snapshotId,
                cardCode = 91001001,
                native = nativeId,
                seed = new[] { "1", "2", "3", "4" },
                blueprint = summonBoostBlueprint,
            });
            Assert.Equal(HttpStatusCode.OK, runResp.StatusCode);
            using JsonDocument runDoc = await JsonDocument.ParseAsync(await runResp.Content.ReadAsStreamAsync());
            JsonElement frames = runDoc.RootElement.GetProperty("frames");
            Assert.True(frames.GetArrayLength() >= 6, $"Expected >= 6 aligned frames for {nativeId} vs ego.");
            Assert.All(frames.EnumerateArray(), row =>
            {
                Assert.True(row.GetProperty("equal").GetBoolean(), $"Frame divergence on {nativeId} vs ego: {row}");
            });
            Assert.Contains(frames.EnumerateArray(), row => row.GetProperty("ego").GetProperty("event").GetString() == "MSG_PAY_LPCOST");
        }

        // 2. Special summon blueprint special -> free -> none -> draw(2) -> recover(500) on edo vs ego
        HttpResponseMessage specialResp = await client.PostAsJsonAsync("/api/sandbox/run", new
        {
            snapshotId,
            cardCode = 91001001,
            native = "edo",
            seed = new[] { "9", "8", "7", "6" },
            blueprint = new
            {
                dictionaryVersion = "d1",
                cardCode = 91001001,
                blocks = new object[]
                {
                    new { id = "special", args = new { } },
                    new { id = "free", args = new { } },
                    new { id = "none", args = new { } },
                    new { id = "draw", args = new { amount = 2 } },
                    new { id = "recover", args = new { amount = 500 } },
                },
            },
        });
        Assert.Equal(HttpStatusCode.OK, specialResp.StatusCode);
        using JsonDocument spDoc = await JsonDocument.ParseAsync(await specialResp.Content.ReadAsStreamAsync());
        JsonElement spFrames = spDoc.RootElement.GetProperty("frames");
        Assert.All(spFrames.EnumerateArray(), row => Assert.True(row.GetProperty("equal").GetBoolean(), $"Special summon divergence: {row}"));
        Assert.Contains(spFrames.EnumerateArray(), row => row.GetProperty("ego").GetProperty("event").GetString() == "MSG_SPSUMMONED");
        Assert.Contains(spFrames.EnumerateArray(), row => row.GetProperty("ego").GetProperty("event").GetString() == "MSG_RECOVER");

        // 3. Ego-only hook 'charge' returns 422 ego_only
        HttpResponseMessage egoOnlyResp = await client.PostAsJsonAsync("/api/sandbox/run", new
        {
            snapshotId,
            cardCode = 91001001,
            native = "edo",
            seed = new[] { "1", "2", "3", "4" },
            blueprint = new
            {
                dictionaryVersion = "d1",
                cardCode = 91001001,
                blocks = new object[]
                {
                    new { id = "summon", args = new { } },
                    new { id = "free", args = new { } },
                    new { id = "none", args = new { } },
                    new { id = "draw", args = new { amount = 1 } },
                    new { id = "charge", args = new { } },
                },
            },
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, egoOnlyResp.StatusCode);
        using JsonDocument egoErrDoc = await JsonDocument.ParseAsync(await egoOnlyResp.Content.ReadAsStreamAsync());
        Assert.Equal("ego_only", egoErrDoc.RootElement.GetProperty("code").GetString());

        // 4. Stale snapshot returns 409 snapshot_changed; all-zero seed returns 400 invalid_seed
        HttpResponseMessage staleResp = await client.PostAsJsonAsync("/api/sandbox/run", new
        {
            snapshotId = "assets-stale-999",
            cardCode = 91001001,
            native = "edo",
            seed = new[] { "1", "2", "3", "4" },
        });
        Assert.Equal(HttpStatusCode.Conflict, staleResp.StatusCode);

        HttpResponseMessage zeroSeedResp = await client.PostAsJsonAsync("/api/sandbox/run", new
        {
            snapshotId,
            cardCode = 91001001,
            native = "edo",
            seed = new[] { "0", "0", "0", "0" },
        });
        Assert.Equal(HttpStatusCode.BadRequest, zeroSeedResp.StatusCode);
    }

    [Fact]
    public async Task LiveRoomWebSocket_StreamsSanitizedBoardPromptsRejectsSpectatorAndStaleTicketsAndDrivesBotTurn()
    {
        using HttpClient client = _factory.CreateClient();

        // 1. 创建开放观战的 ego 房间并添加一个声明式 Bot 占据席位 2
        HttpResponseMessage createResp = await client.PostAsJsonAsync("/api/rooms", new
        {
            name = "M4 实时决斗室",
            mode = "single",
            engine = "ego",
            allowSpectators = true,
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        using JsonDocument admDoc = await JsonDocument.ParseAsync(await createResp.Content.ReadAsStreamAsync());
        string roomId = admDoc.RootElement.GetProperty("room").GetProperty("id").GetString()!;
        string playerToken = admDoc.RootElement.GetProperty("streamToken").GetString()!;

        HttpResponseMessage addBotResp = await client.PostAsJsonAsync($"/api/rooms/{roomId}/bot", new { name = "EgoBot-Alpha" });
        Assert.Equal(HttpStatusCode.OK, addBotResp.StatusCode);

        HttpResponseMessage specJoinResp = await client.PostAsJsonAsync($"/api/rooms/{roomId}/join", new { role = "spectator" });
        Assert.Equal(HttpStatusCode.OK, specJoinResp.StatusCode);
        using JsonDocument specAdmDoc = await JsonDocument.ParseAsync(await specJoinResp.Content.ReadAsStreamAsync());
        string specToken = specAdmDoc.RootElement.GetProperty("streamToken").GetString()!;

        // 2. 同时绑定人类席位 0 与观战者 WebSocket
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        WebSocketClient wsClient = _factory.Server.CreateWebSocketClient();
        using WebSocket playerWs = await wsClient.ConnectAsync(new Uri(_factory.Server.BaseAddress, $"/ws/rooms/{roomId}"), timeout.Token);
        using WebSocket specWs = await wsClient.ConnectAsync(new Uri(_factory.Server.BaseAddress, $"/ws/rooms/{roomId}"), timeout.Token);

        await SendJsonAsync(playerWs, new { type = "bind", streamToken = playerToken }, timeout.Token);
        await SendJsonAsync(specWs, new { type = "bind", streamToken = specToken }, timeout.Token);

        using JsonDocument pInit = await ReceiveJsonAsync(playerWs, timeout.Token);
        using JsonDocument sInit = await ReceiveJsonAsync(specWs, timeout.Token);
        Assert.Equal("room", pInit.RootElement.GetProperty("type").GetString());
        Assert.Equal("room", sInit.RootElement.GetProperty("type").GetString());

        // 3. 人类发送 ready，房间立即开局并向双方推送脱敏 board，但仅向人类推送 prompt
        await SendJsonAsync(playerWs, new { type = "ready" }, timeout.Token);

        using JsonDocument pRoomUpd = await ReceiveJsonAsync(playerWs, timeout.Token);
        using JsonDocument pBoard1 = await ReceiveJsonAsync(playerWs, timeout.Token);
        using JsonDocument pPrompt1 = await ReceiveJsonAsync(playerWs, timeout.Token);
        Assert.Equal("room", pRoomUpd.RootElement.GetProperty("type").GetString());
        Assert.Equal("board", pBoard1.RootElement.GetProperty("type").GetString());
        Assert.Equal("prompt", pPrompt1.RootElement.GetProperty("type").GetString());

        string duelId = pPrompt1.RootElement.GetProperty("duelId").GetString()!;
        string ticket1 = pPrompt1.RootElement.GetProperty("data").GetProperty("ticket").GetString()!;

        using JsonDocument sRoomUpd = await ReceiveJsonAsync(specWs, timeout.Token);
        using JsonDocument sBoard1 = await ReceiveJsonAsync(specWs, timeout.Token);
        Assert.Equal("room", sRoomUpd.RootElement.GetProperty("type").GetString());
        Assert.Equal("board", sBoard1.RootElement.GetProperty("type").GetString());
        Assert.Equal(duelId, sBoard1.RootElement.GetProperty("duelId").GetString());

        // 4. 观战者企图提交 answer 必须被拒绝为 forbidden_spectator_answer
        await SendJsonAsync(specWs, new { type = "answer", duelId, ticket = ticket1, optionIds = new[] { "ep" } }, timeout.Token);
        using JsonDocument specErr = await ReceiveJsonAsync(specWs, timeout.Token);
        Assert.Equal("error", specErr.RootElement.GetProperty("type").GetString());
        Assert.Equal("forbidden_spectator_answer", specErr.RootElement.GetProperty("data").GetProperty("code").GetString());

        // 5. 人类提交过期/伪造票据必须被拒绝为 stale_prompt
        await SendJsonAsync(playerWs, new { type = "answer", duelId, ticket = "p999", optionIds = new[] { "ep" } }, timeout.Token);
        using JsonDocument staleErr = await ReceiveJsonAsync(playerWs, timeout.Token);
        Assert.Equal("error", staleErr.RootElement.GetProperty("type").GetString());
        Assert.Equal("stale_prompt", staleErr.RootElement.GetProperty("data").GetProperty("code").GetString());

        // 6. 人类提交合法结束回合 -> Bot 自动完成回合推进并交回 Turn 3 询问给人类
        await SendJsonAsync(playerWs, new { type = "answer", duelId, ticket = ticket1, optionIds = new[] { "ep" } }, timeout.Token);
        using JsonDocument pBoard2 = await ReceiveJsonAsync(playerWs, timeout.Token);
        using JsonDocument pPrompt2 = await ReceiveJsonAsync(playerWs, timeout.Token);
        Assert.Equal("board", pBoard2.RootElement.GetProperty("type").GetString());
        Assert.True(pBoard2.RootElement.GetProperty("data").GetProperty("turn").GetInt32() >= 3);
        Assert.Equal("prompt", pPrompt2.RootElement.GetProperty("type").GetString());
        Assert.NotEqual(ticket1, pPrompt2.RootElement.GetProperty("data").GetProperty("ticket").GetString());
    }

    private static Task SendJsonAsync(WebSocket ws, object payload, CancellationToken ct)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
        return ws.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, ct);
    }

    private static async Task<JsonDocument> ReceiveJsonAsync(WebSocket ws, CancellationToken ct)
    {
        byte[] buf = new byte[8192];
        WebSocketReceiveResult res = await ws.ReceiveAsync(buf, ct);
        Assert.Equal(WebSocketMessageType.Text, res.MessageType);
        return JsonDocument.Parse(buf.AsMemory(0, res.Count));
    }
}
