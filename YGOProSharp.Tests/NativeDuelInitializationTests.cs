using YGOProSharp.NativeApi.Edo;
using YGOProSharp.NativeApi.Kcg;

namespace YGOProSharp.Tests;

public sealed class NativeDuelInitializationTests
{
    [Fact]
    public void PlayerConstructorsUseStandardRulesAndKeepExplicitZeros()
    {
        EdoDuelOptions edo = new() { CardReader = _ => null, ScriptReader = _ => null };
        KcgDuelOptions kcg = new() { CardReader = _ => null, ScriptReader = _ => null };

        Assert.Equal(new EdoPlayerOptions(8000, 5, 1), new EdoPlayerOptions());
        Assert.Equal(edo.Team1, new EdoPlayerOptions());
        Assert.Equal(edo.Team2, new EdoPlayerOptions());
        Assert.Equal(new EdoPlayerOptions(8000, 0, 1), new EdoPlayerOptions(startingDrawCount: 0));
        Assert.Equal(new EdoPlayerOptions(0, 0, 0), default(EdoPlayerOptions));

        Assert.Equal(new KcgPlayerOptions(8000, 5, 1), new KcgPlayerOptions());
        Assert.Equal(kcg.Team1, new KcgPlayerOptions());
        Assert.Equal(kcg.Team2, new KcgPlayerOptions());
        Assert.Equal(new KcgPlayerOptions(8000, 0, 1), new KcgPlayerOptions(startingDrawCount: 0));
        Assert.Equal(new KcgPlayerOptions(0, 0, 0), default(KcgPlayerOptions));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EdoOpeningUsesBothTeamsOptions(bool custom)
    {
        RequireRuntime("ocgcore_edo");
        using var duel = EdoDuelSession.Create(new EdoDuelOptions
        {
            Team1 = custom ? new(startingDrawCount: 0) : new(),
            Team2 = custom ? new(9200, 3, 2) : new(),
            CardReader = id => new EdoCardData { Code = id, Type = EdoCardType.Monster | EdoCardType.Normal, Level = 4 },
            ScriptReader = _ => null
        });
        CheckOpening(custom, (id, p) => duel.AddCard(id, p, p, EdoLocation.Deck), duel.Start,
            () => duel.Process() == EdoDuelStatus.Awaiting, duel.QueryField, p => duel.QueryCount(p, EdoLocation.Hand));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KcgOpeningUsesBothTeamsOptions(bool custom)
    {
        RequireRuntime("ocgcore_kcg");
        using var duel = KcgDuelSession.Create(new KcgDuelOptions
        {
            Team1 = custom ? new(startingDrawCount: 0) : new(),
            Team2 = custom ? new(9200, 3, 2) : new(),
            CardReader = id => new KcgCardData { Code = id, Type = KcgCardType.Monster | KcgCardType.Normal, Level = 4 },
            ScriptReader = _ => null
        });
        CheckOpening(custom, (id, p) => duel.AddCard(id, p, p, KcgLocation.Deck), duel.Start,
            () => duel.Process() == KcgDuelStatus.Awaiting, duel.QueryField, p => duel.QueryCount(p, KcgLocation.Hand));
    }

    private static void CheckOpening(bool custom, Action<uint, byte> add, Action start, Func<bool> step,
        Func<byte[]> queryField, Func<byte, uint> handSize)
    {
        for (byte p = 0; p < 2; p++)
            for (uint id = 1; id <= 10; id++)
                add(98500000U + id, p);

        start();
        bool awaiting = false;
        for (int i = 0; i < 64 && !awaiting; i++)
            awaiting = step();
        Assert.True(awaiting, "未到达首次操作提示。");
        // 空场 QueryField 先写 4 字节选项，每队依次为 LP、7 + 8 个空格标记和 6 个区域计数。
        const int teamBytes = 4 + 7 + 8 + 6 * 4;
        byte[] field = queryField();
        Assert.Equal(8000U, BinaryPrimitives.ReadUInt32LittleEndian(field.AsSpan(4)));
        Assert.Equal(custom ? 9200U : 8000U, BinaryPrimitives.ReadUInt32LittleEndian(field.AsSpan(4 + teamBytes)));
        Assert.Equal(custom ? 0U : 5U, handSize(0));
        Assert.Equal(custom ? 3U : 5U, handSize(1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClassicReplaysEachEarlyDiagnosticOnceForItsOwnSession(bool legacy)
    {
        RequireRuntime("ocgcore");
        InMemoryScriptProvider scripts = new();
        scripts.RegisterText("constant.lua", "\nlocal = 1");
        scripts.RegisterText("utility.lua", "\n\nlocal = 2");
        using NativeOcgRuntime runtime = new();
        runtime.Initialize(new OcgRuntimeOptions(".", ".", "", new RepositoryCardDataProvider(TestRepository()), scripts));
        using IDuelSession first = Create();
        scripts.Remove("constant.lua");
        scripts.Remove("utility.lua");
        scripts.RegisterText("procedure.lua", "\n\n\nlocal = 3");
        using IDuelSession second = Create();
        scripts.RegisterText("late.lua", "\nlocal = 4");
        first.PreloadScript("late.lua");

        List<string> secondErrors = [], firstErrors = [], replacement = [];
        second.SetErrorHandler(secondErrors.Add);
        first.SetErrorHandler(firstErrors.Add);
        first.SetErrorHandler(replacement.Add);
        Assert.Empty(replacement);
        first.PreloadScript("late.lua");
        Assert.Collection(firstErrors,
            error => CheckDiagnostic(error, "constant.lua", 2),
            error => CheckDiagnostic(error, "utility.lua", 3),
            error => CheckDiagnostic(error, "late.lua", 2));
        CheckDiagnostic(Assert.Single(secondErrors), "procedure.lua", 4);
        CheckDiagnostic(Assert.Single(replacement), "late.lua", 2);

        using IDuelSession abandoned = Create();
        abandoned.Dispose();
        Assert.Throws<ObjectDisposedException>(() => abandoned.SetErrorHandler(firstErrors.Add));
        using IDuelSession interrupted = Create();
        interrupted.PreloadScript("late.lua");
        List<string> partial = [];
        interrupted.SetErrorHandler(error =>
        {
            partial.Add(error);
            interrupted.Dispose();
        });
        CheckDiagnostic(Assert.Single(partial), "procedure.lua", 4);

        scripts.Remove("procedure.lua");
        using IDuelSession clean = Create();
        List<string> cleanErrors = [];
        clean.SetErrorHandler(cleanErrors.Add);
        Assert.Empty(cleanErrors);

        IDuelSession Create() => legacy ? runtime.DuelFactory.CreateLegacy(1234) : runtime.DuelFactory.Create(1234);

        static void CheckDiagnostic(string message, string file, int line)
        {
            Assert.Contains(file, message);
            Assert.Contains($":{line}:", message);
        }
    }

    [Fact]
    public void ClassicBoundsUnobservedErrorsAndQueuesNewMessagesBehindTheReplay()
    {
        RequireRuntime("ocgcore");
        InMemoryScriptProvider scripts = new();
        scripts.RegisterText("constant.lua", "local = 1");
        scripts.RegisterText("late.lua", "local = 2");
        scripts.RegisterText("live.lua", "local = 3");
        using NativeOcgRuntime runtime = new();
        runtime.Initialize(new OcgRuntimeOptions(".", ".", "", new RepositoryCardDataProvider(TestRepository()), scripts));
        using IDuelSession session = runtime.DuelFactory.Create(1234);
        for (int i = 0; i < 80; i++)
            session.PreloadScript("late.lua");

        List<string> first = [], rest = [];
        session.SetErrorHandler(message =>
        {
            first.Add(message);
            session.SetErrorHandler(rest.Add);
            session.PreloadScript("live.lua");
        });
        Assert.Contains("constant.lua", Assert.Single(first));
        Assert.Equal(65, rest.Count);
        Assert.All(rest.Take(63), message => Assert.Contains("late.lua", message));
        Assert.Contains("64", rest[^2]);
        Assert.Contains("live.lua", rest[^1]);
    }

    [Fact]
    public void ClassicRestoresOuterDiagnosticsAfterNestedCreation()
    {
        RequireRuntime("ocgcore");
        using NativeOcgRuntime outer = new(), inner = new();
        var cards = new RepositoryCardDataProvider(TestRepository());
        InMemoryScriptProvider innerScripts = new();
        innerScripts.RegisterText("utility.lua", "local = 1");
        inner.Initialize(new OcgRuntimeOptions(".", ".", "", cards, innerScripts));
        List<string> innerErrors = [], outerErrors = [];
        outer.Initialize(new OcgRuntimeOptions(".", ".", "", cards, new NestedScripts(() =>
        {
            using var nested = inner.DuelFactory.CreateLegacy(4321);
            nested.SetErrorHandler(innerErrors.Add);
        })));

        using var session = outer.DuelFactory.Create(1234);
        session.SetErrorHandler(outerErrors.Add);
        Assert.Contains("utility.lua", Assert.Single(innerErrors));
        Assert.Collection(outerErrors,
            error => Assert.Contains("constant.lua", error),
            error => Assert.Contains("procedure.lua", error));
    }

    private sealed class NestedScripts(Action createNested) : IScriptProvider
    {
        public bool TryGetScript(string scriptName, out byte[] script)
        {
            // 在外层两次报错之间，通过另一个运行时建局，验证退出时恢复外层捕获。
            if (Path.GetFileName(scriptName) == "utility.lua")
            {
                createNested();
                script = [];
                return false;
            }
            script = "local = 1"u8.ToArray();
            return true;
        }
    }

    private static void RequireRuntime(string library)
    {
        string file = OperatingSystem.IsWindows() ? library + ".dll" :
            OperatingSystem.IsMacOS() ? $"lib{library}.dylib" : $"lib{library}.so";
        Assert.SkipUnless(File.Exists(Path.Combine(AppContext.BaseDirectory, file)) ||
            File.Exists(Path.Combine(AppContext.BaseDirectory, "runtimes", RuntimeInformation.RuntimeIdentifier, "native", file)),
            $"当前平台未部署 {file}。");
    }
}
