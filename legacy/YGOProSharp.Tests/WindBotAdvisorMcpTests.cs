using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using WindBot;
using WindBot.Game.AI;
using YGOProSharp.Mcp.Tools;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotAdvisorMcpTests
{
    private const string Room = "Practice";
    private const string Read = "windbot_get_context";
    private const string Submit = "windbot_submit_advice";

    [Fact]
    public void GrantIsOptInAndRequiresAllScopeFields()
    {
        string token = $"BotAdvisorTokenId={Guid.NewGuid()}";
        const string enabled = "EnableBotAdvisor=true", web = "EnableWeb=true",
            room = "BotAdvisorRoom=Practice", seat = "BotAdvisorSeat=1";
        static WindBotAdvisorGrant? Load(params string[] args) =>
            CliOptionsFactory.CreateWindBotAdvisor(CliConfiguration.Load(args));
        Assert.Null(Load(web, token, room, seat));
        Assert.Throws<ArgumentException>(() => Load(enabled, token, room, seat));
        Assert.Throws<ArgumentException>(() => Load(enabled, web, room, seat));
        Assert.Throws<ArgumentException>(() => Load(enabled, web, token, seat));
        Assert.Throws<ArgumentException>(() => Load(enabled, web, token, room));
        Assert.Throws<ArgumentException>(() => Load(enabled, web, token, room, "BotAdvisorSeat=2"));
        Assert.Throws<ArgumentException>(() => Load(enabled, web, token, "BotAdvisorRoom=NS#Practice", seat));
        var grant = Load(enabled, web, token, room, seat)!;
        Assert.Null(grant.ForRoom("Other"));
        Assert.Equal(1, grant.ForRoom(Room)!.Seat);
    }

    [Fact]
    public void RoleRoomTokenApprovalAndSeatAreIndependentlyChecked()
    {
        var token = new ValidatedMcpToken(Guid.NewGuid(), Guid.NewGuid(), "test", "bot", McpRoleCodes.Player,
            [Room], 1, false);
        var grant = new WindBotAdvisorGrant(token.TokenId, Room, 0);
        var channel = grant.ForRoom(Room)!;
        using var match = new WindBotTestMatch(null, advisor: channel, seat: 0);
        var tools = new WindBotAdvisorTools(grant);
        var context = channel.GetContext();
        foreach (var other in new[]
        {
            token with { TokenId = Guid.NewGuid() }, token with { AllowedRooms = ["Other"] },
            token with { RequireApproval = true }, token with { McpRole = McpRoleCodes.Spectator },
            token with { McpRole = McpRoleCodes.Admin, TokenId = Guid.NewGuid() }
        })
        {
            using var denied = McpCallerScope.Push(other, null);
            Assert.True(tools.GetContext(Room, 0).IsError);
            Assert.True(tools.SubmitAdvice(Room, 0, context.DuelId.ToString(), context.Version, "battle_plan").IsError);
        }
        using var allowed = McpCallerScope.Push(token, null);
        Assert.True(tools.GetContext("Other", 0).IsError);
        Assert.True(tools.GetContext(Room, 1).IsError);
        Assert.True(tools.SubmitAdvice("Other", 0, context.DuelId.ToString(), context.Version, "battle_plan").IsError);
        Assert.True(tools.SubmitAdvice(Room, 1, context.DuelId.ToString(), context.Version, "battle_plan").IsError);
        Assert.Null(channel.GetContext().PendingTactic);
        Assert.False(tools.GetContext(Room, 0).IsError);
    }

    [Fact]
    public async Task AuthorizedHttpToolAffectsOnlyTheNextMatchingBotMenu()
    {
        var root = Directory.CreateTempSubdirectory("ygp-advisor-");
        try
        {
            CreateTestCdb(Path.Combine(root.FullName, "cards.cdb"), [TestCdbRow(Source, 17, 4, 800, "测试")]);
            await using var store = new OperationalStore(new PersistenceOptions
            {
                DbProvider = OperationalDbProvider.Sqlite,
                ConnectionString = $"Data Source={Path.Combine(root.FullName, "ops.db")};Pooling=False",
                BootstrapAdminUser = "admin", BootstrapAdminPassword = "AdminPass123",
                Argon2MemoryKb = 1024, Argon2Iterations = 1, Argon2Parallelism = 1
            });
            await store.InitializeAsync();
            var admin = (await store.LoginAsync("admin", "AdminPass123", "127.0.0.1", "Test")).Principal!;
            var (_, _, issued) = await store.IssueMcpTokenAsync(admin, "Coach", McpRoleCodes.Player, [Room], 1, false, 1, "127.0.0.1");
            var (_, _, other) = await store.IssueMcpTokenAsync(admin, "Peer", McpRoleCodes.Player, [Room], 1, false, 1, "127.0.0.1");
            var token = (await store.ValidateMcpTokenAsync(issued!.RawToken))!;
            var grant = new WindBotAdvisorGrant(token.TokenId, Room, 0);
            using var coordinator = new OperationalServerCoordinator(store);
            using var runtime = new ServerTestFakeOcgRuntime();
            await using var server = YGOProSharpServerHost.Create(new ServerOptions
            {
                RootPath = root.FullName, DatabaseFile = "cards.cdb", EnableNetworkListener = false, EnableMultiRoom = true
            }, runtime);
            server.StartBackgroundLoop(embedded: true);
            await using var web = new WebControlHost(server, store, coordinator,
                new WebControlOptions { Host = "127.0.0.1", Port = 0, WindBotAdvisor = grant });
            await using var portal = new UserPortalHost(server, store, coordinator,
                new UserPortalOptions { Host = "127.0.0.1", Port = 0, WindBotAdvisor = grant });
            await web.StartAsync();
            await portal.StartAsync();
            using var client = new HttpClient { BaseAddress = new Uri(web.BoundAddresses.First()) };
            using var peer = new HttpClient { BaseAddress = new Uri(portal.BoundAddresses.First()) };
            var list = new { jsonrpc = "2.0", id = 1, method = "tools/list" };
            using (var anonymous = await client.PostAsJsonAsync("/mcp", list))
                Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issued.RawToken);
            peer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", other!.RawToken);
            Assert.DoesNotContain(Read, (await Request(peer, list)).ToJsonString());
            Assert.True((await Call(peer, Read, new { room = Room, seat = 0 })).Error);
            peer.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;
            foreach (var surface in new[] { client, peer })
            {
                var catalog = (await Request(surface, list)).ToJsonString();
                Assert.Contains(Read, catalog);
                Assert.Contains(Submit, catalog);
            }

            var scope = new { room = Room, seat = 0 };
            Assert.True((await Call(client, Read, scope)).Error);
            using var match = new WindBotTestMatch(null, advisor: grant.ForRoom(Room), seat: 0);
            match.Feed([(byte)GameMessage.NewTurn, 0]);
            match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
            match.Feed([(byte)GameMessage.Draw, 0, 2, .. Code(Source), .. Code(Target)]);
            var result = await Call(client, Read, scope);
            Assert.False(result.Error, result.Body.ToJsonString());
            var context = result.Body["context"]!;
            string duelId = context["duelId"]!.GetValue<string>();
            long version = context["version"]!.GetValue<long>();
            Assert.Equal(2, context["self"]!["handCount"]!.GetValue<int>());
            Assert.Equal(BotAdvisor.LifetimeSeconds, result.Body["lifetimeSeconds"]!.GetValue<int>());
            Assert.DoesNotContain("remainingDeck", result.Body.ToJsonString());
            var advice = new { room = Room, seat = 0, duelId, version, tactic = "summon_strongest" };
            Assert.True((await Call(client, Submit, new { room = Room, seat = 0, duelId, version, advice.tactic, index = 1 })).Error);
            Assert.True((await Call(client, Submit, new { room = Room, seat = 0, duelId, version, tactic = "other" })).Error);
            var accepted = await Call(peer, Submit, advice);
            Assert.False(accepted.Error, accepted.Body.ToJsonString());
            Assert.True((await Call(client, Submit, advice)).Error);
            Assert.Empty(match.Bot.DrainCtosPackets());
            var packet = match.Ask([(byte)GameMessage.SelectIdleCmd, 0, 2,
                .. Code(Source), 0, (byte)CardLocation.Hand, 0, .. Code(Target), 0, (byte)CardLocation.Hand, 1,
                0, 0, 0, 0, 0, 0, 1, 0]);
            Assert.Equal((1 << 16) | (int)ClassicIdleCommand.Summon, BinaryPrimitives.ReadInt32LittleEndian(packet));
            match.Bot.FeedStocPacket(StocMessage.DuelEnd, []);
            Assert.True((await Call(client, Read, scope)).Error);
            Assert.True(await store.RevokeMcpTokenAsync(admin, token.TokenId, "127.0.0.1"));
            using var revoked = await client.PostAsJsonAsync("/mcp", list);
            Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            root.Delete(recursive: true);
        }
    }

    private static async Task<JsonNode> Request(HttpClient client, object request)
    {
        using var response = await client.PostAsJsonAsync("/mcp", request);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonNode>();
        Assert.NotNull(body?["result"]);
        return body["result"]!;
    }

    private static async Task<(bool Error, JsonNode Body)> Call(HttpClient client, string name, object arguments)
    {
        var response = await Request(client, new { jsonrpc = "2.0", id = 2,
            method = "tools/call", @params = new { name, arguments } });
        return (response["isError"]?.GetValue<bool>() ?? false,
            JsonNode.Parse(response["content"]![0]!["text"]!.GetValue<string>())!);
    }
}
