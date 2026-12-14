using System.Net.Http.Json;

namespace YGOProSharp.Tests;

public sealed class WebHistoryTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("YgoWebHistory_").FullName;

    private OperationalStore CreateStore() => new(new PersistenceOptions
    {
        DbProvider = OperationalDbProvider.Sqlite,
        ConnectionString = $"Data Source={Path.Combine(_root, "store.db")};Pooling=False",
        ReplayDirectory = Path.Combine(_root, "replays"),
        Argon2MemoryKb = 1024, Argon2Iterations = 1, Argon2Parallelism = 1
    });

    private YGOProSharpServerHost CreateServer() => new(duelFactory: null, cardRepository: TestRepository(TestCard(1)),
        options: new ServerOptions { RootPath = _root, EnableNetworkListener = false });

    [Fact]
    public async Task OlderPendingProposalRemainsCountedAndItsArchiveAndEntryAreReadable()
    {
        await using var store = CreateStore();
        var boot = await store.InitializeAsync();
        DiyPackageManager manager = new(Path.Combine(_root, "diy"), new SqliteCardDatabaseManager(), _root);
        string archive = Path.Combine(_root, "sample.ypk");
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
        using (var writer = new StreamWriter(zip.CreateEntry("script/c123.lua").Open()))
            writer.Write("-- sample");
        string payload = JsonSerializer.Serialize(new { stagedYpkFileName = manager.SaveStagedProposalYpk(archive) });
        var oldest = await store.CreateDiyProposalAsync("demo", "Oldest", payload, null, "Guest");
        await using (var db = store.Database.CreateDbContext())
        {
            for (int i = 0; i < 200; i++)
                db.DiyProposals.Add(new DiyProposalEntity
                {
                    PackageId = "demo", Title = $"New {i}", Status = "rejected",
                    CreatedAt = oldest.CreatedAt.AddMinutes(1)
                });
            await db.SaveChangesAsync();
        }

        await using var server = CreateServer();
        await using WebControlHost web = new(server, store, new OperationalServerCoordinator(store),
            new WebControlOptions { Host = "127.0.0.1", Port = 0 });
        await web.StartAsync();
        using HttpClient client = new() { BaseAddress = new Uri(web.BoundAddresses.First()) };
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { username = "admin", password = boot.GeneratedOneTimePassword });
        var session = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Add("X-CSRF-Token", session.GetProperty("csrfToken").GetString()!);
        using var change = await client.PostAsJsonAsync("/api/v1/auth/change-password",
            new { currentPassword = boot.GeneratedOneTimePassword, newPassword = "History#RoundTrip2026!" });
        change.EnsureSuccessStatusCode();

        const string url = "/api/v1/diy/proposals";
        var counts = await client.GetFromJsonAsync<JsonElement>($"{url}?status=pending&countOnly=true");
        Assert.Equal(1, counts.GetProperty("pendingCount").GetInt32());
        Assert.Empty(counts.GetProperty("proposals").EnumerateArray());
        var recent = await client.GetFromJsonAsync<JsonElement>($"{url}?limit=50");
        Assert.Equal(201, recent.GetProperty("total").GetInt32());
        Assert.Equal(1, recent.GetProperty("pendingCount").GetInt32());
        Assert.All(recent.GetProperty("proposals").EnumerateArray(), p => Assert.Equal("rejected", p.GetProperty("status").GetString()));
        var last = await client.GetFromJsonAsync<JsonElement>($"{url}?limit=50&offset=200");
        Assert.Equal(oldest.Id, Assert.Single(last.GetProperty("proposals").EnumerateArray()).GetProperty("id").GetGuid());
        var pending = await client.GetFromJsonAsync<JsonElement>($"{url}?status=pending&limit=1");
        Assert.Equal(1, pending.GetProperty("total").GetInt32());
        Assert.Equal(oldest.Id, Assert.Single(pending.GetProperty("proposals").EnumerateArray()).GetProperty("id").GetGuid());
        var inspection = await client.GetFromJsonAsync<JsonElement>($"{url}/{oldest.Id}/inspect-ypk");
        Assert.Equal(oldest.Id, inspection.GetProperty("proposalId").GetGuid());
        var entry = await client.GetFromJsonAsync<JsonElement>($"{url}/{oldest.Id}/ypk-entry?path=script%2Fc123.lua");
        Assert.Equal("-- sample", entry.GetProperty("content").GetString());

        await store.CreateDiyProposalAsync("other", "Newest", "{}", null, "Guest");
        var second = await client.GetFromJsonAsync<JsonElement>($"{url}?status=pending&limit=1&offset=1");
        Assert.Equal(2, second.GetProperty("pendingCount").GetInt32());
        Assert.Equal(oldest.Id, Assert.Single(second.GetProperty("proposals").EnumerateArray()).GetProperty("id").GetGuid());
        var scoped = await client.GetFromJsonAsync<JsonElement>($"{url}?status=rejected&packageId=demo&limit=1");
        Assert.Equal(1, scoped.GetProperty("pendingCount").GetInt32());
        Assert.Equal(200, scoped.GetProperty("total").GetInt32());
        using var invalid = await client.GetAsync($"{url}?offset=-1");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task PortalFindsReplayOutsideFirstPageByPlayerRoomCursorAndNumber()
    {
        await using var store = CreateStore();
        await store.InitializeAsync();
        await using (var db = store.Database.CreateDbContext())
        {
            for (int i = 1; i <= 31; i++)
                db.DuelRecords.Add(new DuelRecordEntity
                {
                    Id = i, RoomName = i == 1 ? "Finals Élite" : "Lobby",
                    Players = [new DuelRecordPlayerEntity { PlayerName = i == 1 ? "Alice蓝Ω.+" : "Bob" }]
                });
            await db.SaveChangesAsync();
        }

        await using var server = CreateServer();
        await using UserPortalHost portal = new(server, store, new OperationalServerCoordinator(store),
            new UserPortalOptions { Host = "127.0.0.1", Port = 0 });
        await portal.StartAsync();
        using HttpClient client = new() { BaseAddress = new Uri(portal.BoundAddresses.First()) };
        const string url = "/api/portal/replays";
        var first = await client.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(30, first.GetProperty("replays").GetArrayLength());
        Assert.Equal(2, first.GetProperty("nextBeforeId").GetInt64());
        foreach (var filter in new[] { "beforeId=2", "player=alice蓝", "player=FINALS", "player=élite", "player=ω.%2B" })
        {
            var result = await client.GetFromJsonAsync<JsonElement>($"{url}?{filter}");
            var only = Assert.Single(result.GetProperty("replays").EnumerateArray());
            Assert.Equal(1, only.GetProperty("id").GetInt64());
            Assert.False(result.TryGetProperty("nextBeforeId", out var cursor) && cursor.ValueKind != JsonValueKind.Null);
        }
        var empty = await client.GetFromJsonAsync<JsonElement>($"{url}?player=bob&beforeId=2");
        Assert.Empty(empty.GetProperty("replays").EnumerateArray());
        var literal = await client.GetFromJsonAsync<JsonElement>($"{url}?player=ω.*");
        Assert.Empty(literal.GetProperty("replays").EnumerateArray());
        var detail = await client.GetFromJsonAsync<JsonElement>($"{url}/1/detail");
        Assert.Equal("R#1", detail.GetProperty("replayCode").GetString());
        Assert.Equal("Alice蓝Ω.+", detail.GetProperty("players")[0].GetProperty("playerName").GetString());
        using var invalid = await client.GetAsync($"{url}?beforeId=0");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
