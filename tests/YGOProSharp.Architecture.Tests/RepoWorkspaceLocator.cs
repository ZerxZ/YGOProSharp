namespace YGOProSharp.Architecture.Tests;

internal static class RepoWorkspaceLocator
{
    public static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            string slnx = Path.Combine(current.FullName, "YGOProSharp.slnx");
            string srcDir = Path.Combine(current.FullName, "src");
            if (File.Exists(slnx) && Directory.Exists(srcDir))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate YGOProSharp v2 repository root.");
    }

    public static IEnumerable<string> EnumerateCleanSourceFiles(string rootDir, params string[] extensions)
    {
        if (!Directory.Exists(rootDir))
        {
            yield break;
        }

        var extSet = new HashSet<string>(extensions, StringComparer.OrdinalIgnoreCase);
        foreach (string file in Directory.EnumerateFiles(rootDir, "*.*", SearchOption.AllDirectories))
        {
            if (!extSet.Contains(Path.GetExtension(file)))
            {
                continue;
            }

            string relative = Path.GetRelativePath(rootDir, file).Replace('\\', '/');
            if (relative.StartsWith("bin/", StringComparison.OrdinalIgnoreCase) ||
                relative.StartsWith("obj/", StringComparison.OrdinalIgnoreCase) ||
                relative.StartsWith("node_modules/", StringComparison.OrdinalIgnoreCase) ||
                relative.StartsWith("dist/", StringComparison.OrdinalIgnoreCase) ||
                relative.Contains("/bin/", StringComparison.OrdinalIgnoreCase) ||
                relative.Contains("/obj/", StringComparison.OrdinalIgnoreCase) ||
                relative.Contains("/node_modules/", StringComparison.OrdinalIgnoreCase) ||
                relative.Contains("/dist/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            yield return file;
        }
    }
}
