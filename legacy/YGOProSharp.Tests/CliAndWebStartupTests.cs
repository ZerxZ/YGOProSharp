namespace YGOProSharp.Tests;

public sealed class CliAndWebStartupTests
{
    [Fact]
    public async Task ConfiguredWebRootServesBothPanelsAndLeavesApiRoutingIntact()
    {
        var root = Directory.CreateTempSubdirectory("YgoWebStartup_");
        try
        {
            string webRoot = root.CreateSubdirectory("spa").FullName;
            const string entry = "<!doctype html><title>YgoWebStartup</title>";
            await File.WriteAllTextAsync(Path.Combine(webRoot, "index.html"), entry);
            await using OperationalStore store = new(new PersistenceOptions
            {
                ConnectionString = $"Data Source={Path.Combine(root.FullName, "ops.db")};Pooling=False",
                ReplayDirectory = Path.Combine(root.FullName, "replays"),
                Argon2MemoryKb = 1024, Argon2Iterations = 1, Argon2Parallelism = 1
            });
            await store.InitializeAsync();
            using OperationalServerCoordinator coordinator = new(store);
            await using YGOProSharpServerHost server = new(duelFactory: null, cardRepository: TestRepository(TestCard(1)),
                options: new ServerOptions { RootPath = root.FullName, EnableNetworkListener = false });
            await using WebControlHost web = new(server, store, coordinator,
                new WebControlOptions { Host = "127.0.0.1", Port = 0, StaticFilesRoot = webRoot });
            await web.StartAsync();
            using HttpClient client = new() { BaseAddress = new Uri(web.BoundAddresses.First()) };
            Assert.Equal(entry, await client.GetStringAsync("/"));
            Assert.Equal(entry, await client.GetStringAsync("/admin"));
            using var unknown = await client.GetAsync("/api/missing");
            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

            await using UserPortalHost portal = new(server, store, coordinator,
                new UserPortalOptions { Host = "127.0.0.1", Port = 0, StaticFilesRoot = webRoot });
            await portal.StartAsync();
            Assert.Equal(entry, await client.GetStringAsync(portal.BoundAddresses.First() + "/"));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
