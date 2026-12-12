using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace YGOProSharp.Tests;

public sealed class WebDiyCardEditingTests
{
    [Fact]
    public async Task RenameRoundTripsBothMasksAndLeavesScriptsUntouched()
    {
        string root = Directory.CreateTempSubdirectory("YgoWebEditor_").FullName;
        try
        {
            await using OperationalStore store = new(new PersistenceOptions
            {
                DbProvider = OperationalDbProvider.Sqlite,
                ConnectionString = $"Data Source={Path.Combine(root, "ops.db")}",
                ReplayDirectory = Path.Combine(root, "replays"),
                Argon2MemoryKb = 1024,
                Argon2Iterations = 1,
                Argon2Parallelism = 1
            });
            BootstrapAdminResult boot = await store.InitializeAsync();
            await using YGOProSharpServerHost server = new(duelFactory: null, cardRepository: TestRepository(TestCard(1)),
                options: new ServerOptions { RootPath = root, EnableNetworkListener = false });
            await using WebControlHost web = new(server, store, new OperationalServerCoordinator(store),
                new WebControlOptions { Host = "127.0.0.1", Port = 0 });
            await web.StartAsync();
            using HttpClient client = new() { BaseAddress = new Uri(web.BoundAddresses.First()) };
            using HttpResponseMessage login = await client.PostAsJsonAsync("/api/v1/auth/login",
                new { username = "admin", password = boot.GeneratedOneTimePassword });
            JsonElement session = await login.Content.ReadFromJsonAsync<JsonElement>();
            client.DefaultRequestHeaders.Add("X-CSRF-Token", session.GetProperty("csrfToken").GetString()!);
            using HttpResponseMessage change = await client.PostAsJsonAsync("/api/v1/auth/change-password",
                new { currentPassword = boot.GeneratedOneTimePassword, newPassword = "Studio#RoundTrip2026!" });
            change.EnsureSuccessStatusCode();

            DiyPackageManager manager = new(Path.Combine(root, "diy"), new SqliteCardDatabaseManager(), root);
            manager.UpsertManifest(new DiyPackageManifest { Id = "studio", Name = "Studio" });
            const string path = "/api/v1/diy/packages/studio/cards/100101";
            foreach ((long setcode, long category, string? script) in new (long, long, string?)[]
            {
                (0x1001100210031001L, 16, null),
                (long.MinValue + 1, long.MaxValue, "-- existing"),
                (long.MaxValue, long.MinValue, "-- retained")
            })
            {
                DiyCardEntry source = new()
                {
                    Id = 100101, Type = (int)CardType.Spell, Name = "Original", Setcode = setcode,
                    Category = category, Alias = 802, Level = 0, Desc = "text", Strings = ["first", "", "third"]
                };
                Assert.True(manager.UpsertCard("studio", source, script).IsValid);
                DiyCardDetail before = manager.GetCardDetail("studio", source.Id)!;
                JsonNode? response = await client.GetFromJsonAsync<JsonNode>(path);
                JsonObject card = response!["detail"]!["card"]!.AsObject();
                Assert.Equal(setcode, card["setcode"]!.GetValue<long>());
                Assert.Equal(category, card["category"]!.GetValue<long>());
                Assert.Equal($"0x{setcode:x}", card["setcodeHex"]!.GetValue<string>());
                Assert.Equal($"0x{category:x}", card["categoryHex"]!.GetValue<string>());
                card.Remove("setcode");
                card.Remove("category");
                card["name"] = "Renamed";
                using HttpResponseMessage save = await client.PutAsJsonAsync(path, new { card, luaScript = (string?)null });
                save.EnsureSuccessStatusCode();
                DiyCardDetail after = manager.GetCardDetail("studio", source.Id)!;
                Assert.Equal(JsonSerializer.Serialize(before.Card with { Name = "Renamed" }), JsonSerializer.Serialize(after.Card));
                Assert.Equal(script, after.ScriptContent);
            }

            foreach (object bad in new object[]
            {
                new { id = 100102 }, new { setcode = 17, setcodeHex = "0x-8000000000000000" },
                new { categoryHex = "0x12345678901234567" }, new { categoryHex = "" }, new { setcodeHex = "0x" }
            })
            {
                using HttpResponseMessage rejected = await client.PutAsJsonAsync(path, new { card = bad, luaScript = "" });
                Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            }
            DiyCardDetail unchanged = manager.GetCardDetail("studio", 100101)!;
            Assert.Equal("Renamed", unchanged.Card.Name);
            Assert.Equal("-- retained", unchanged.ScriptContent);

            using HttpResponseMessage legacy = await client.PutAsJsonAsync(path,
                new { card = new { name = "Legacy", setcode = -1L }, luaScript = "" });
            legacy.EnsureSuccessStatusCode();
            DiyCardDetail oldClient = manager.GetCardDetail("studio", 100101)!;
            Assert.Equal(-1L, oldClient.Card.Setcode);
            Assert.Equal(long.MinValue, oldClient.Card.Category);
            Assert.Null(oldClient.ScriptContent);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
