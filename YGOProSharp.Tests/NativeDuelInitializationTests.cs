namespace YGOProSharp.Tests;

public sealed class NativeDuelInitializationTests
{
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

    private static void RequireRuntime(string library)
    {
        string file = OperatingSystem.IsWindows() ? library + ".dll" :
            OperatingSystem.IsMacOS() ? $"lib{library}.dylib" : $"lib{library}.so";
        Assert.SkipUnless(File.Exists(Path.Combine(AppContext.BaseDirectory, file)) ||
            File.Exists(Path.Combine(AppContext.BaseDirectory, "runtimes", RuntimeInformation.RuntimeIdentifier, "native", file)),
            $"当前平台未部署 {file}。");
    }
}
