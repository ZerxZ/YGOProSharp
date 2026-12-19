using System.Text.RegularExpressions;
using Xunit;

namespace YGOProSharp.Architecture.Tests;

public sealed partial class CodeHygieneAndBoundaryTests
{
    public const int HardMaxLinesPerFile = 500;

    [GeneratedRegex(@"\bConsole\s*\.\s*(Write|WriteLine|Error)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ForbiddenConsolePattern();

    [GeneratedRegex(@"\b(LibraryImport|DllImport|SafeHandle|SafeHandleZeroOrMinusOneIsInvalid)\b", RegexOptions.CultureInvariant)]
    private static partial Regex NativeInteropSymbolPattern();

    [Fact]
    public void AllV2SourceFiles_MustStayUnder500Lines()
    {
        string repoRoot = RepoWorkspaceLocator.FindRepositoryRoot();
        var violations = new List<string>();

        IEnumerable<string> files = RepoWorkspaceLocator.EnumerateCleanSourceFiles(Path.Combine(repoRoot, "src"), ".cs")
            .Concat(RepoWorkspaceLocator.EnumerateCleanSourceFiles(Path.Combine(repoRoot, "tests"), ".cs"))
            .Concat(RepoWorkspaceLocator.EnumerateCleanSourceFiles(Path.Combine(repoRoot, "web", "src"), ".ts", ".tsx"));

        foreach (string file in files)
        {
            if (Path.GetFileName(file).EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int lineCount = File.ReadLines(file).Count();
            if (lineCount > HardMaxLinesPerFile)
            {
                string rel = Path.GetRelativePath(repoRoot, file).Replace('\\', '/');
                violations.Add($"{rel} ({lineCount} lines > {HardMaxLinesPerFile})");
            }
        }

        Assert.True(violations.Count == 0, "Files exceeding 500-line ceiling:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void BackendAndTests_MustNeverUseConsoleWrite()
    {
        string repoRoot = RepoWorkspaceLocator.FindRepositoryRoot();
        var violations = new List<string>();

        IEnumerable<string> csFiles = RepoWorkspaceLocator.EnumerateCleanSourceFiles(Path.Combine(repoRoot, "src"), ".cs")
            .Concat(RepoWorkspaceLocator.EnumerateCleanSourceFiles(Path.Combine(repoRoot, "tests"), ".cs"));

        foreach (string file in csFiles)
        {
            if (string.Equals(Path.GetFileName(file), nameof(CodeHygieneAndBoundaryTests) + ".cs", StringComparison.Ordinal))
            {
                continue;
            }

            string codeOnly = StripSingleLineComments(File.ReadAllLines(file));
            if (ForbiddenConsolePattern().IsMatch(codeOnly))
            {
                violations.Add(Path.GetRelativePath(repoRoot, file).Replace('\\', '/'));
            }
        }

        Assert.True(violations.Count == 0, "Console output pollution detected in:\n" + string.Join('\n', violations));
    }

    private static string StripSingleLineComments(string[] lines) =>
        string.Join('\n', lines.Select(line =>
        {
            string trimmed = line.TrimStart();
            return trimmed.StartsWith("//", StringComparison.Ordinal) ? string.Empty : line;
        }));

    [Fact]
    public void NonNativeModules_MustNotContainPInvokeOrSafeHandleSymbols()
    {
        string srcRoot = Path.Combine(RepoWorkspaceLocator.FindRepositoryRoot(), "src");
        var violations = new List<string>();

        foreach (string file in RepoWorkspaceLocator.EnumerateCleanSourceFiles(srcRoot, ".cs"))
        {
            string rel = Path.GetRelativePath(srcRoot, file).Replace('\\', '/');
            if (rel.StartsWith("YGOProSharp.Engines.Native/", StringComparison.Ordinal))
            {
                continue;
            }

            string text = File.ReadAllText(file);
            if (NativeInteropSymbolPattern().IsMatch(text))
            {
                violations.Add(rel);
            }
        }

        Assert.True(violations.Count == 0, "Native interop leaked outside Engines.Native:\n" + string.Join('\n', violations));
    }
}
