using System.Net.Http.Json;
using System.Security.Cryptography;

namespace YGOProSharp.Tests;

public sealed class PackageAndReplayPublicationTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("YgoPublication_").FullName;
    private const string Package = "demo";
    private static readonly DiyCardEntry Original = new() { Id = 99000101, Name = "Original", Type = (int)CardType.Spell };
    private static readonly DiyCardEntry Changed = Original with { Name = "Changed" };
    private DiyPackageManager Manager => new(Path.Combine(_root, "diy"), new SqliteCardDatabaseManager(), _root);
    private PersistenceOptions Options => new()
    {
        DbProvider = OperationalDbProvider.Sqlite,
        ConnectionString = $"Data Source={Path.Combine(_root, "store.db")};Pooling=False",
        ReplayDirectory = Path.Combine(_root, "replays"),
        Argon2MemoryKb = 1024, Argon2Iterations = 1, Argon2Parallelism = 1
    };

    private static string[] Snapshot(string directory) =>
        Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(directory, f) + "=" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))))
            .Order().ToArray();

    [Theory]
    [InlineData("script")]
    [InlineData("manifest")]
    [InlineData("preflight")]
    public void FailedSingleCardEditLeavesEveryFileUntouched(string failure)
    {
        var manager = Manager;
        Assert.True(manager.UpsertCard(Package, Original).IsValid);
        string directory = manager.GetPackageDirectory(Package);
        manager.SaveStringsConf(Package, "!setname 0x100 Example");
        if (failure == "script")
            Directory.CreateDirectory(Path.Combine(directory, "script", $"c{Original.Id}.lua"));
        if (failure == "manifest")
        {
            File.Delete(Path.Combine(directory, "manifest.json"));
            Directory.CreateDirectory(Path.Combine(directory, "manifest.json"));
        }
        if (failure == "preflight")
        {
            Directory.CreateDirectory(Path.Combine(directory, "script"));
            File.WriteAllText(Path.Combine(directory, "script", "constant.lua"), "-- protected script");
        }

        string[] before = Snapshot(directory);
        var error = Record.Exception(() => { manager.UpsertCard(Package, Changed, "-- changed"); });
        Assert.True(error is IOException or UnauthorizedAccessException or InvalidDataException, error?.ToString());
        Assert.Equal(before, Snapshot(directory));
        Assert.Equal(Original.Name, Manager.GetCardDetail(Package, Original.Id)?.Card.Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultUpdatesAndDeletesOnlyTheEffectiveDatabase(bool duplicate)
    {
        var manager = Manager;
        if (duplicate) Assert.True(manager.UpsertCard(Package, Original, "-- shared", "cards.cdb").IsValid);
        const string expansion = "z-expansion.cdb";
        Assert.True(manager.UpsertCard(Package, Original, null, expansion).IsValid);
        var initial = Assert.Single(manager.ListPackageCards(Package));
        Assert.Equal(expansion, initial.SourceCdb);
        Assert.Equal(duplicate ? 2 : 1, initial.SourceCount);
        Assert.True(manager.UpsertCard(Package, Changed).IsValid);
        var detail = Manager.GetCardDetail(Package, Original.Id)!;
        Assert.Equal(expansion, detail.SourceCdb);
        Assert.Equal(Changed.Name, detail.Card.Name);
        string directory = manager.GetPackageDirectory(Package);
        var db = new SqliteCardDatabaseManager();
        var paths = Directory.GetFiles(directory, "*.cdb").Order(StringComparer.OrdinalIgnoreCase);
        var loaded = db.LoadNamedCards(paths);
        Assert.True(loaded.TryGetCard(Original.Id, out var saved));
        Assert.Equal(Changed.Name, saved.Name);
        Assert.Equal(duplicate, File.Exists(Path.Combine(directory, "cards.cdb")));

        using var archive = new ZipArchive(new MemoryStream(manager.ExportPackageAsYpk(Package)));
        string exported = Path.Combine(_root, "exported.cdb");
        archive.GetEntry(expansion)!.ExtractToFile(exported);
        Assert.Equal(Changed.Name, Assert.Single(db.LoadEditableCards(exported)).Name);
        if (duplicate)
        {
            string baseFile = Path.Combine(_root, "base.cdb");
            archive.GetEntry(Package + ".cdb")!.ExtractToFile(baseFile);
            Assert.Equal(Original.Name, Assert.Single(db.LoadEditableCards(baseFile)).Name);
        }
        Assert.True(manager.DeleteCard(Package, Original.Id, expectedSourceCdb: detail.SourceCdb));
        var remaining = manager.GetCardDetail(Package, Original.Id);
        if (duplicate)
        {
            Assert.Equal("cards.cdb", remaining!.SourceCdb);
            Assert.Equal(Original.Name, remaining.Card.Name);
            Assert.Equal("-- shared", remaining.ScriptContent);
            Assert.Throws<InvalidOperationException>(() => manager.DeleteCard(Package, Original.Id, expectedSourceCdb: expansion));
            Assert.Throws<InvalidOperationException>(() => manager.UpsertCard(Package, Changed, expectedSourceCdb: expansion));
        }
        else
            Assert.Null(remaining);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecoveryUsesDurableApprovalDecision(bool approved)
    {
        var manager = Manager;
        Assert.True(manager.UpsertCard(Package, Original).IsValid);
        Guid id = Guid.NewGuid();
        using (var edit = manager.BeginPackageEdit(Package, id))
        {
            Assert.Throws<IOException>(() => Manager.SaveStringsConf(Package, "changed"));
            edit.WorkingCopy.UpsertCard(Package, Changed);
            edit.Publish();
            Assert.Equal(Changed.Name, Manager.GetCardDetail(Package, Original.Id)?.Card.Name);
            edit.DeferRecovery();
        }
        Assert.True(await Manager.RecoverEditsAsync(proposal => Task.FromResult(proposal == id && approved)));
        Assert.Equal(approved ? Changed.Name : Original.Name, Manager.GetCardDetail(Package, Original.Id)?.Card.Name);
        Assert.False(await Manager.RecoverEditsAsync(_ => Task.FromResult(!approved)));
    }

    [Fact]
    public async Task OnlyOneConcurrentReviewerCanApply()
    {
        await using var store = new OperationalStore(Options);
        await store.InitializeAsync();
        var proposal = await store.CreateDiyProposalAsync(Package, "Change", "{}", null, "author");
        AuthenticatedPrincipal reviewer = new(Guid.NewGuid(), Guid.NewGuid(), "reviewer", "Reviewer", false, "", [],
            new HashSet<string> { RbacPermissions.DiyReviewProposal });
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = store.ReviewDiyProposalAsync(reviewer, proposal.Id, true, null, async (_, ct) =>
        {
            entered.SetResult();
            await finish.Task.WaitAsync(ct);
            return (true, null);
        }, null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            var rejected = await store.ReviewDiyProposalAsync(reviewer, proposal.Id, false, null, null, null);
            Assert.False(rejected.Success);
            var duplicate = await store.ReviewDiyProposalAsync(reviewer, proposal.Id, true, null,
                (_, _) => throw new InvalidOperationException("重复审批"), null);
            Assert.False(duplicate.Success);
        }
        finally { finish.SetResult(); }
        Assert.True((await first).Success);
        Assert.Equal("approved", (await store.GetDiyProposalByIdAsync(proposal.Id))?.Status);
        Assert.False((await store.ReviewDiyProposalAsync(reviewer, proposal.Id, false, null, null, null)).Success);
        Assert.Single(await store.QueryAuditLogsAsync(actionFilter: "diy.proposal_approve", resultFilter: "ok"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApprovalRollsBackOnLaterFileOrDatabaseFailure(bool failDatabase)
    {
        await using var store = new OperationalStore(Options);
        var boot = await store.InitializeAsync();
        await using YGOProSharpServerHost server = new(duelFactory: null, cardRepository: TestRepository(TestCard(1)),
            options: new ServerOptions { RootPath = _root, EnableNetworkListener = false });
        await using WebControlHost web = new(server, store, new OperationalServerCoordinator(store),
            new WebControlOptions { Host = "127.0.0.1", Port = 0 });
        await web.StartAsync();
        using HttpClient client = new() { BaseAddress = new Uri(web.BoundAddresses.First()) };
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { username = "admin", password = boot.GeneratedOneTimePassword });
        var session = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Add("X-CSRF-Token", session.GetProperty("csrfToken").GetString()!);
        using var change = await client.PostAsJsonAsync("/api/v1/auth/change-password",
            new { currentPassword = boot.GeneratedOneTimePassword, newPassword = "Publish#RoundTrip2026!" });
        change.EnsureSuccessStatusCode();

        var manager = Manager;
        Assert.True(manager.UpsertCard(Package, Original).IsValid);
        string directory = manager.GetPackageDirectory(Package);
        string scriptPath = Path.Combine(directory, "script", "second.lua");
        if (!failDatabase)
            Directory.CreateDirectory(scriptPath);
        else
        {
            // 在文件发布后的最终审计记录写入点注入数据库失败。
            using var connection = new SqliteConnection(Options.ConnectionString);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TRIGGER interrupt_review BEFORE INSERT ON audit_logs
                WHEN NEW.Action = 'diy.proposal_approve'
                BEGIN SELECT RAISE(ABORT, 'simulate final save failure'); END;
                """;
            command.ExecuteNonQuery();
        }
        string[] before = Snapshot(directory);
        var proposal = await store.CreateDiyProposalAsync(Package, "Change", JsonSerializer.Serialize(new
        {
            stringsConf = "!setname 0x100 Test",
            cards = new[] { new { card = new { id = Original.Id, name = Changed.Name }, luaScript = "-- first" } },
            scripts = new[] { new { fileName = "second.lua", content = "-- second" } }
        }), null, "author");
        using var review = await client.PostAsJsonAsync($"/api/v1/diy/proposals/{proposal.Id}/review", new { approve = true });
        Assert.Equal(failDatabase ? HttpStatusCode.InternalServerError : HttpStatusCode.BadRequest, review.StatusCode);
        Assert.Equal(before, Snapshot(directory));
        Assert.Equal("pending", (await store.GetDiyProposalByIdAsync(proposal.Id))?.Status);
        Assert.Empty(await store.QueryAuditLogsAsync(actionFilter: "diy.proposal_approve", resultFilter: "ok"));
    }

    private static SaveDuelRecordRequest Replay() => new(
        "FinalTable", "M#FinalTable", 1, 0, 5, 8000, "{}", "None", false, 2, 7, 0, 1, 42,
        DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow, [0x59, 0x52, 0x50, 0x32], [1, 2, 3], []);

    [Theory]
    [InlineData("yrp")]
    [InlineData("obs")]
    public async Task FailedReplayWriteDoesNotPublishRecordAndRetryIsIdempotent(string extension)
    {
        await using var store = new OperationalStore(Options);
        await store.InitializeAsync();
        var request = Replay();
        string blocked = Path.Combine(Options.ReplayDirectory, "replay_1." + extension);
        Directory.CreateDirectory(blocked);
        var error = await Record.ExceptionAsync(async () => { await store.SaveDuelRecordAsync(request); });
        Assert.True(error is IOException or UnauthorizedAccessException, error?.ToString());
        Assert.Empty(await store.ListDuelRecordsAsync());
        Assert.Null(await store.GetDuelRecordByIdAsync(1));
        Assert.Null(await store.GetReplayYrpBytesAsync(1));
        Assert.Empty(Directory.GetFiles(Options.ReplayDirectory));
        Assert.Empty(Directory.GetDirectories(Options.ReplayDirectory, ".pending-*"));
        Directory.Delete(blocked);
        var saved = await store.SaveDuelRecordAsync(request);
        var duplicate = await store.SaveDuelRecordAsync(request with { EndedAt = DateTime.UtcNow, RoomIdentifier = "later" });
        Assert.Equal(saved.Id, duplicate.Id);
        Assert.Single(await store.ListDuelRecordsAsync());
        Assert.Equal(request.YrpBytes, await store.GetReplayYrpBytesAsync(saved.Id));
        Assert.Equal(request.ObserverPacketFrames, await store.GetReplayObserverFramesAsync(saved.Id));
        var another = await store.SaveDuelRecordAsync(request with { Seed = 43 });
        Assert.NotEqual(saved.Id, another.Id);
    }

    [Fact]
    public async Task SimultaneousSavesReuseOneRecord()
    {
        await using var store = new OperationalStore(Options);
        await store.InitializeAsync();
        var request = Replay();
        var results = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => Task.Run(() => store.SaveDuelRecordAsync(request))));
        Assert.Single(results.Select(r => r.Id).Distinct());
        Assert.Single(await store.ListDuelRecordsAsync());
        Assert.Equal(2, Directory.GetFiles(Options.ReplayDirectory).Length);
        Assert.Empty(Directory.GetDirectories(Options.ReplayDirectory, ".pending-*"));
    }

    [Fact]
    public async Task InterruptedReplayIsCleanedUpWithoutRemovingCommittedFiles()
    {
        await using var store = new OperationalStore(Options);
        await store.InitializeAsync();
        var request = Replay();
        var saved = await store.SaveDuelRecordAsync(request);
        foreach (long id in new[] { saved.Id, saved.Id + 1 })
        {
            string workspace = Path.Combine(Options.ReplayDirectory, $".pending-{Guid.NewGuid():N}");
            Directory.CreateDirectory(workspace);
            using var journal = new BinaryWriter(File.Create(Path.Combine(workspace, "journal")));
            journal.Write(true);
            journal.Write(false);
            journal.Write(id);
        }
        string orphan = Path.Combine(Options.ReplayDirectory, $"replay_{saved.Id + 1}.yrp");
        File.WriteAllBytes(orphan, [1]);
        await using var restarted = new OperationalStore(Options);
        await restarted.InitializeAsync();
        Assert.False(File.Exists(orphan));
        Assert.Equal(request.YrpBytes, await restarted.GetReplayYrpBytesAsync(saved.Id));
        Assert.Empty(Directory.GetDirectories(Options.ReplayDirectory, ".pending-*"));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
