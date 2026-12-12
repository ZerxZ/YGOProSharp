namespace YGOProSharp.Tests;

public sealed class ServerAssetReloadTests : IDisposable
{
    private readonly List<Banlist> _legacyBanlists = BanlistManager.Banlists;
    public void Dispose() => BanlistManager.Publish(_legacyBanlists);

    [Theory]
    [InlineData("banlist")]
    [InlineData("deck")]
    [InlineData("script")]
    [InlineData("archive")]
    public void FailedLoadKeepsWholeGenerationAndSubscribersOnlySeeCommittedAssets(string blocked)
    {
        string root = Directory.CreateTempSubdirectory("YgoAssets_").FullName;
        try
        {
            string deckDir = Directory.CreateDirectory(Path.Combine(root, "deck")).FullName;
            string expansions = Directory.CreateDirectory(Path.Combine(root, "expansions")).FullName;
            string scripts = Directory.CreateDirectory(Path.Combine(root, "script")).FullName;
            string lua = Path.Combine(scripts, "c1.lua");
            string list = Path.Combine(root, "lflist.conf");
            string deck = Path.Combine(deckDir, "cards.ydk");
            string archive = Path.Combine(expansions, "addon.zip");
            void Save(int n)
            {
                File.WriteAllText(lua, $"-- {n}");
                File.WriteAllText(list, $"!Rules{n}\n1 {n}\n");
                File.WriteAllText(deck, $"#main\n{n}\n#extra\n!side\n");
                CreateTestCardDb(Path.Combine(expansions, $"{n}.cdb"),
                    [(1, 1, 0, 0, (int)CardType.Monster, 4, 1, 1, n * 1000, 0, "test", "text")]);
            }
            Save(1);
            using var runtime = new ServerTestFakeOcgRuntime();
            using var host = YGOProSharpServer.CreateHost(new ServerOptions { RootPath = root }, runtime);
            var server = host.Server;
            (long Version, int Atk, int NativeAtk, string Lua, string Banlist, int Deck) Read()
            {
                var options = runtime.LastOptions!;
                server.CardRepository.TryGetCard(1, out var card);
                options.CardDataProvider.TryGetCardData(1, out var data);
                options.ScriptProvider.TryGetScript("script/c1.lua", out var script);
                return (server.ReloadableCards.CatalogVersion, card.Attack, data.Attack, Encoding.UTF8.GetString(script),
                    server.Banlists.Single().Name, server.PresetDecks.Entries.Single().Data.Main.Single());
            }

            var original = Read();
            Assert.Equal((1L, 1000, 1000, "-- 1", "Rules1", 1), original);
            var observed = original;
            List<long> notifications = [];
            server.ReloadableCards.Reloaded += _ => throw new InvalidOperationException("test subscriber");
            server.ReloadableCards.Reloaded += v =>
            {
                notifications.Add(v);
                observed = Read();
            };
            Save(2);
            if (blocked == "archive")
            {
                File.WriteAllText(archive, "broken");
                Assert.Throws<InvalidDataException>(() => server.ReloadAssets());
                File.Delete(archive);
            }
            else
            {
                string path = blocked switch { "banlist" => list, "deck" => deck, _ => lua };
                using var held = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                Assert.ThrowsAny<IOException>(() => server.ReloadAssets());
            }
            Assert.Empty(notifications);
            Assert.Equal(original, Read());
            Assert.Equal("Rules1", BanlistManager.Banlists.Single().Name);
            var reload = server.ReloadAssets();
            Assert.Equal(2, reload.CatalogVersion);
            Assert.Equal(2, reload.ScriptVersion);
            Assert.Equal([2L], notifications);
            Assert.Equal((2L, 2000, 2000, "-- 2", "Rules2", 2), observed);
            Assert.Equal(observed, Read());
            Assert.Same(server.PresetDecks, server.Options.PresetDeckPool);
            Directory.Delete(deckDir, true);
            server.ReloadAssets();
            Assert.Empty(server.PresetDecks.Entries);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void HostsKeepTheirOwnBanlistsWhenAnotherHostStartsOrReloads()
    {
        string root = Directory.CreateTempSubdirectory("YgoRules_").FullName;
        try
        {
            string a = Path.Combine(root, "a.conf"), b = Path.Combine(root, "b.conf");
            File.WriteAllText(a, "!Alpha\n1 1");
            File.WriteAllText(b, "!Beta\n2 1");
            ServerOptions opts = new() { RootPath = root, EnableMultiRoom = true };
            using var runtimeA = new ServerTestFakeOcgRuntime();
            using var runtimeB = new ServerTestFakeOcgRuntime();
            using var first = YGOProSharpServer.CreateHost(opts with { BanlistFile = a }, runtimeA);
            using var second = YGOProSharpServer.CreateHost(opts with { BanlistFile = b }, runtimeB);
            first.StartEmbedded();
            second.StartEmbedded();
            var previous = first.Server.CreateRoom("first");
            Assert.Equal("Alpha", previous.Banlist.Name);
            Assert.Equal("Beta", second.Server.CreateRoom("second").Banlist.Name);
            File.WriteAllText(a, "!Updated\n3 1");
            first.Server.ReloadAssets();
            Assert.Equal("Alpha", previous.Banlist.Name);
            Assert.Equal("Updated", first.Server.CreateRoom("new").Banlist.Name);
            Assert.Equal("Beta", second.Server.CreateRoom("other").Banlist.Name);
            Assert.Equal("Beta", Assert.Single(second.Server.Banlists).Name);
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
