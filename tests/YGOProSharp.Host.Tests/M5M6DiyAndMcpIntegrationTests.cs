using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using YGOProSharp.Host.Mcp;

namespace YGOProSharp.Host.Tests;

/// <summary>
/// M5 双向静态逆向解析 + M6 Working Copy 原子发布管道 + M6 MCP（Streamable HTTP & stdio）端到端测试。
/// 使用独立 WebApplicationFactory 实例隔离快照变更，不干扰其他测试类的初始卡库状态。
/// </summary>
public sealed class M5M6DiyAndMcpIntegrationTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task M5_BidirectionalReverseParse_RoundTripsErsAndLuaLosslesslyAndRejectsUnsupportedWithoutExecution()
    {
        using HttpClient client = _factory.CreateClient();

        // 1. 正向编译蓝图 -> 获得 .ers 与纯 OCG .lua
        object originalBlueprint = new
        {
            dictionaryVersion = "d1",
            cardCode = 91001001,
            blocks = new object[]
            {
                new { id = "summon", args = new { } },
                new { id = "pay", args = new { amount = 500 } },
                new { id = "ally", args = new { } },
                new { id = "boost", args = new { amount = 800 } },
                new { id = "draw", args = new { amount = 2 } },
            },
        };

        HttpResponseMessage fwdResp = await client.PostAsJsonAsync("/api/diy/preview", new { source = "blueprint", blueprint = originalBlueprint });
        Assert.Equal(HttpStatusCode.OK, fwdResp.StatusCode);
        using JsonDocument fwdDoc = await JsonDocument.ParseAsync(await fwdResp.Content.ReadAsStreamAsync());
        string ersText = fwdDoc.RootElement.GetProperty("ers").GetString()!;
        string luaText = fwdDoc.RootElement.GetProperty("lua").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(ersText));
        Assert.False(string.IsNullOrWhiteSpace(luaText));

        // 2. .ers 静态逆向还原 -> 卡号、积木顺序与参数完全一致
        HttpResponseMessage ersRevResp = await client.PostAsJsonAsync("/api/diy/preview", new
        {
            source = "ers",
            cardCode = 91001001,
            text = ersText,
            dictionaryVersion = "d1",
        });
        Assert.Equal(HttpStatusCode.OK, ersRevResp.StatusCode);
        using JsonDocument ersRevDoc = await JsonDocument.ParseAsync(await ersRevResp.Content.ReadAsStreamAsync());
        JsonElement ersBlocks = ersRevDoc.RootElement.GetProperty("blueprint").GetProperty("blocks");
        Assert.Equal(["summon", "pay", "ally", "boost", "draw"], ersBlocks.EnumerateArray().Select(b => b.GetProperty("id").GetString()!).ToArray());
        Assert.Equal(500, ersBlocks[1].GetProperty("args").GetProperty("amount").GetInt32());
        Assert.Equal(800, ersBlocks[3].GetProperty("args").GetProperty("amount").GetInt32());
        Assert.Equal(2, ersBlocks[4].GetProperty("args").GetProperty("amount").GetInt32());

        // 3. OCG .lua 静态逆向还原 -> 无损一致
        HttpResponseMessage luaRevResp = await client.PostAsJsonAsync("/api/diy/preview", new
        {
            source = "lua",
            cardCode = 91001001,
            text = luaText,
            dictionaryVersion = "d1",
        });
        Assert.Equal(HttpStatusCode.OK, luaRevResp.StatusCode);
        using JsonDocument luaRevDoc = await JsonDocument.ParseAsync(await luaRevResp.Content.ReadAsStreamAsync());
        JsonElement luaBlocks = luaRevDoc.RootElement.GetProperty("blueprint").GetProperty("blocks");
        Assert.Equal(["summon", "pay", "ally", "boost", "draw"], luaBlocks.EnumerateArray().Select(b => b.GetProperty("id").GetString()!).ToArray());
        Assert.Equal(800, luaBlocks[3].GetProperty("args").GetProperty("amount").GetInt32());

        // 4. 含死循环/不支持控制流的 Lua 必须纯静态拒绝（绝不执行），保留原稿且 blueprint = null
        string unsupportedLua = "while true do end";
        HttpResponseMessage badLuaResp = await client.PostAsJsonAsync("/api/diy/preview", new
        {
            source = "lua",
            cardCode = 91001001,
            text = unsupportedLua,
            dictionaryVersion = "d1",
        });
        Assert.Equal(HttpStatusCode.OK, badLuaResp.StatusCode);
        using JsonDocument badLuaDoc = await JsonDocument.ParseAsync(await badLuaResp.Content.ReadAsStreamAsync());
        Assert.Equal(JsonValueKind.Null, badLuaDoc.RootElement.GetProperty("blueprint").ValueKind);
        Assert.Equal(unsupportedLua, badLuaDoc.RootElement.GetProperty("lua").GetString());
        Assert.NotEmpty(badLuaDoc.RootElement.GetProperty("diagnostics").EnumerateArray());

        // 5. 词典版本冲突返回 409
        HttpResponseMessage conflictResp = await client.PostAsJsonAsync("/api/diy/preview", new
        {
            source = "ers",
            cardCode = 91001001,
            text = ersText,
            dictionaryVersion = "d999",
        });
        Assert.Equal(HttpStatusCode.Conflict, conflictResp.StatusCode);
    }

    [Fact]
    public async Task M6_WorkingCopyPipeline_StagesCardsAndArchivesPreflightsAtomicallyPublishesAndInvalidatesOldCursors()
    {
        using HttpClient client = _factory.CreateClient();
        using JsonDocument status1 = await JsonDocument.ParseAsync(await client.GetStreamAsync("/api/system/status"));
        string baseSnap = status1.RootElement.GetProperty("snapshotId").GetString()!;

        // 先获取首页游标（用于验证发布后旧游标失效 409）
        using JsonDocument page1 = await JsonDocument.ParseAsync(await client.GetStreamAsync("/api/cards?limit=2"));
        string oldCursor = page1.RootElement.GetProperty("nextCursor").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(oldCursor));

        // 1. 创建工作副本
        HttpResponseMessage createResp = await client.PostAsJsonAsync("/api/diy/copies", new { baseSnapshotId = baseSnap });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        using JsonDocument copyDoc = await JsonDocument.ParseAsync(await createResp.Content.ReadAsStreamAsync());
        string copyId = copyDoc.RootElement.GetProperty("copyId").GetString()!;
        string rev1 = copyDoc.RootElement.GetProperty("revision").GetString()!;

        // 2. 写入自定义新卡草稿
        HttpResponseMessage putCardResp = await client.PutAsJsonAsync($"/api/diy/copies/{copyId}/cards/91009888", new
        {
            revision = rev1,
            blueprint = new
            {
                dictionaryVersion = "d1",
                cardCode = 91009888,
                blocks = new object[]
                {
                    new { id = "summon", args = new { } },
                    new { id = "free", args = new { } },
                    new { id = "none", args = new { } },
                    new { id = "draw", args = new { amount = 1 } },
                },
            },
        });
        Assert.Equal(HttpStatusCode.OK, putCardResp.StatusCode);
        using JsonDocument putCardDoc = await JsonDocument.ParseAsync(await putCardResp.Content.ReadAsStreamAsync());
        string rev2 = putCardDoc.RootElement.GetProperty("revision").GetString()!;
        Assert.NotEqual(rev1, rev2);

        // 3. 用过期 revision 写卡 -> 409
        HttpResponseMessage staleRevResp = await client.PutAsJsonAsync($"/api/diy/copies/{copyId}/cards/91009888", new
        {
            revision = rev1,
            blueprint = new
            {
                dictionaryVersion = "d1",
                cardCode = 91009888,
                blocks = new object[]
                {
                    new { id = "summon", args = new { } },
                    new { id = "free", args = new { } },
                    new { id = "none", args = new { } },
                    new { id = "draw", args = new { amount = 1 } },
                },
            },
        });
        Assert.Equal(HttpStatusCode.Conflict, staleRevResp.StatusCode);

        // 4. 上传含 ZIP Slip 的恶意归档 -> 422 拦截，工作副本保持 rev2
        HttpResponseMessage badZipResp = await UploadArchiveAsync(client, copyId, rev2, ("../evil.lua", "return 1"u8.ToArray()));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badZipResp.StatusCode);

        // 5. 上传合法文本 Lua 归档 -> 200 并推进到 rev3
        HttpResponseMessage goodZipResp = await UploadArchiveAsync(client, copyId, rev2, ("script/c91009889.lua", Encoding.UTF8.GetBytes("c91009889 = {}")));
        Assert.Equal(HttpStatusCode.OK, goodZipResp.StatusCode);
        using JsonDocument goodZipDoc = await JsonDocument.ParseAsync(await goodZipResp.Content.ReadAsStreamAsync());
        string rev3 = goodZipDoc.RootElement.GetProperty("revision").GetString()!;

        // 6. 预检 -> 返回 ready=true 与 preflightId
        HttpResponseMessage pfResp = await client.PostAsJsonAsync($"/api/diy/copies/{copyId}/preflight", new { revision = rev3 });
        Assert.Equal(HttpStatusCode.OK, pfResp.StatusCode);
        using JsonDocument pfDoc = await JsonDocument.ParseAsync(await pfResp.Content.ReadAsStreamAsync());
        Assert.True(pfDoc.RootElement.GetProperty("ready").GetBoolean());
        string preflightId = pfDoc.RootElement.GetProperty("preflightId").GetString()!;

        // 7. 原子发布 -> 200 返回新快照号
        HttpResponseMessage pubResp = await client.PostAsJsonAsync($"/api/diy/copies/{copyId}/publish", new
        {
            revision = rev3,
            baseSnapshotId = baseSnap,
            preflightId,
        });
        Assert.Equal(HttpStatusCode.OK, pubResp.StatusCode);
        using JsonDocument pubDoc = await JsonDocument.ParseAsync(await pubResp.Content.ReadAsStreamAsync());
        string newSnap = pubDoc.RootElement.GetProperty("snapshotId").GetString()!;
        Assert.NotEqual(baseSnap, newSnap);
        Assert.Equal(baseSnap, pubDoc.RootElement.GetProperty("previousSnapshotId").GetString());

        // 8. 新快照立即可检索到 91009888，旧快照游标返回 409 snapshot_changed
        using JsonDocument searchNew = await JsonDocument.ParseAsync(await client.GetStreamAsync("/api/cards?q=91009888"));
        Assert.Equal(newSnap, searchNew.RootElement.GetProperty("snapshotId").GetString());
        Assert.Single(searchNew.RootElement.GetProperty("items").EnumerateArray());

        HttpResponseMessage staleCursorResp = await client.GetAsync($"/api/cards?limit=2&cursor={Uri.EscapeDataString(oldCursor)}");
        Assert.Equal(HttpStatusCode.Conflict, staleCursorResp.StatusCode);

        // 9. 再建一个副本并显式丢弃 DELETE -> 204
        HttpResponseMessage tempCopy = await client.PostAsJsonAsync("/api/diy/copies", new { baseSnapshotId = newSnap });
        using JsonDocument tempDoc = await JsonDocument.ParseAsync(await tempCopy.Content.ReadAsStreamAsync());
        string tempId = tempDoc.RootElement.GetProperty("copyId").GetString()!;
        HttpResponseMessage delResp = await client.DeleteAsync($"/api/diy/copies/{tempId}");
        Assert.Equal(HttpStatusCode.NoContent, delResp.StatusCode);
    }

    [Fact]
    public async Task M6_McpStreamableHttpAndStdio_ExposeZeroPrivilegeToolsAndDriveTicketedDuelSeat()
    {
        using HttpClient client = _factory.CreateClient();

        // 1. Streamable HTTP: initialize -> tools/list -> open_practice_seat -> submit_seat_answer
        using JsonDocument initDoc = await PostMcpAsync(client, new { jsonrpc = "2.0", id = 1, method = "initialize", @params = new { } });
        Assert.Equal("YGOProSharp.Host.Mcp", initDoc.RootElement.GetProperty("result").GetProperty("serverInfo").GetProperty("name").GetString());

        using JsonDocument openDoc = await PostMcpAsync(client, new
        {
            jsonrpc = "2.0",
            id = 2,
            method = "tools/call",
            @params = new { name = "open_practice_seat", arguments = new { engine = "ego" } },
        });
        JsonElement opened = openDoc.RootElement.GetProperty("result").GetProperty("structuredContent");
        string sessionId = opened.GetProperty("sessionId").GetString()!;
        string duelId = opened.GetProperty("duelId").GetString()!;
        string ticket = opened.GetProperty("prompt").GetProperty("ticket").GetString()!;

        // 伪造过期票据提交被 PromptTicketGate 拒绝
        using JsonDocument staleDoc = await PostMcpAsync(client, new
        {
            jsonrpc = "2.0",
            id = 3,
            method = "tools/call",
            @params = new { name = "submit_seat_answer", arguments = new { sessionId, duelId, ticket = "p999", optionIds = new[] { "ep" } } },
        });
        Assert.False(staleDoc.RootElement.GetProperty("result").GetProperty("structuredContent").GetProperty("accepted").GetBoolean());

        // 合法票据提交结束回合 -> Bot 自动完成 Turn 2 并返回 Turn 3 脱敏盘面与新票据
        using JsonDocument okDoc = await PostMcpAsync(client, new
        {
            jsonrpc = "2.0",
            id = 4,
            method = "tools/call",
            @params = new { name = "submit_seat_answer", arguments = new { sessionId, duelId, ticket, optionIds = new[] { "ep" } } },
        });
        JsonElement step = okDoc.RootElement.GetProperty("result").GetProperty("structuredContent");
        Assert.True(step.GetProperty("accepted").GetBoolean());
        Assert.True(step.GetProperty("board").GetProperty("turn").GetInt32() >= 3);

        // 2. MCP stdio 模式帧纯净验证（无任何非 JSON-RPC 杂音）
        var dispatcher = _factory.Services.GetRequiredService<McpServerDispatcher>();
        string stdioInText =
            "{\"jsonrpc\":\"2.0\",\"id\":10,\"method\":\"tools/list\"}\n" +
            "{\"jsonrpc\":\"2.0\",\"id\":11,\"method\":\"tools/call\",\"params\":{\"name\":\"system_status\",\"arguments\":{}}}\n";
        using var inStream = new MemoryStream(Encoding.UTF8.GetBytes(stdioInText));
        using var outStream = new MemoryStream();
        await McpStdioTransportHost.RunAsync(dispatcher, inStream, outStream);

        string[] lines = Encoding.UTF8.GetString(outStream.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        using JsonDocument line1 = JsonDocument.Parse(lines[0]);
        using JsonDocument line2 = JsonDocument.Parse(lines[1]);
        Assert.Equal(10, line1.RootElement.GetProperty("id").GetInt32());
        Assert.True(line1.RootElement.GetProperty("result").GetProperty("tools").GetArrayLength() >= 6);
        Assert.Equal(11, line2.RootElement.GetProperty("id").GetInt32());
        Assert.Equal("2.0.0-m6", line2.RootElement.GetProperty("result").GetProperty("structuredContent").GetProperty("version").GetString());

        // 3. M4-F4: 跨站 Origin 访问 /api 与 /mcp 被 403 origin_forbidden 拦截，本机 loopback Origin 放行
        using var evilReq = new HttpRequestMessage(HttpMethod.Get, "/api/system/status");
        evilReq.Headers.Add("Origin", "https://evil.example");
        HttpResponseMessage evilResp = await client.SendAsync(evilReq);
        Assert.Equal(HttpStatusCode.Forbidden, evilResp.StatusCode);

        using var localReq = new HttpRequestMessage(HttpMethod.Get, "/api/system/status");
        localReq.Headers.Add("Origin", "http://localhost:5173");
        HttpResponseMessage localResp = await client.SendAsync(localReq);
        Assert.Equal(HttpStatusCode.OK, localResp.StatusCode);
    }

    private static async Task<JsonDocument> PostMcpAsync(HttpClient client, object rpc)
    {
        HttpResponseMessage resp = await client.PostAsJsonAsync("/mcp", rpc);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
    }

    private static async Task<HttpResponseMessage> UploadArchiveAsync(
        HttpClient client,
        string copyId,
        string revision,
        params (string Path, byte[] Content)[] entries)
    {
        using var zipMs = new MemoryStream();
        using (var zip = new ZipArchive(zipMs, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, content) in entries)
            {
                ZipArchiveEntry e = zip.CreateEntry(path);
                using Stream s = e.Open();
                s.Write(content, 0, content.Length);
            }
        }

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(revision), "revision");
        var fileContent = new ByteArrayContent(zipMs.ToArray());
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        form.Add(fileContent, "file", "pack.ypk");
        return await client.PutAsync($"/api/diy/copies/{copyId}/archive", form);
    }
}
