using YGOProSharp.Abstractions.Ocg;

namespace YGOProSharp.Core;

/// <summary>
/// 基于本地目录的 Lua 卡脚本 provider，支持按优先级叠加多个目录（例如 DIY / expansions / script）。
/// </summary>
public sealed class FileScriptProvider : IScriptProvider
{
    private readonly string[] _scriptDirectories;

    public FileScriptProvider(string rootPath, string scriptDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(scriptDirectory);

        string resolved = Path.IsPathRooted(scriptDirectory)
            ? Path.GetFullPath(scriptDirectory)
            : Path.GetFullPath(Path.Combine(rootPath, scriptDirectory));
        _scriptDirectories = [resolved];
    }

    public FileScriptProvider(IEnumerable<string> scriptDirectories)
    {
        ArgumentNullException.ThrowIfNull(scriptDirectories);
        _scriptDirectories = scriptDirectories
            .Where(static dir => !string.IsNullOrWhiteSpace(dir))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public IReadOnlyList<string> ScriptDirectories => _scriptDirectories;

    /// <summary>在重载准备阶段固化目录中的脚本，避免磁盘改动越过重载边界直接影响当前对局。</summary>
    public IScriptProvider LoadSnapshot()
    {
        InMemoryScriptProvider snapshot = new();
        EnumerationOptions options = new()
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false
        };
        // 低优先级目录先写，保持 TryGetScript 对同名脚本的优先顺序。
        foreach (string directory in _scriptDirectories.Reverse())
        {
            if (!Directory.Exists(directory) || File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
                continue;
            FileScriptProvider source = new([directory]);
            foreach (string file in Directory.EnumerateFiles(directory, "*.lua", options))
            {
                string name = "script/" + Path.GetRelativePath(directory, file);
                if (source.TryGetScript(name, out var bytes))
                    snapshot.Register(name, bytes);
            }
        }
        return snapshot;
    }

    public bool TryGetScript(string scriptName, out byte[] script)
    {
        string? relativePath = NormalizeScriptRelativePath(scriptName);
        if (relativePath is null)
        {
            script = [];
            return false;
        }

        for (int i = 0; i < _scriptDirectories.Length; i++)
        {
            string baseDir = _scriptDirectories[i];
            string candidate = Path.GetFullPath(Path.Combine(baseDir, relativePath));
            if (!IsWithinDirectory(candidate, baseDir))
                continue;

            if (File.Exists(candidate))
            {
                if (HasReparsePointInRelativeChain(baseDir, candidate))
                    continue;

                FileInfo info = new(candidate);
                if (info.Length <= 0 || info.Length > OcgScriptSecurity.MaxScriptBytes)
                    continue;

                byte[] bytes = File.ReadAllBytes(candidate);
                if (!OcgScriptSecurity.IsSafeLuaScriptPayload(bytes, out _))
                    continue;

                script = bytes;
                return true;
            }
        }

        script = [];
        return false;
    }

    internal static string? NormalizeScriptRelativePath(string? scriptName)
    {
        if (string.IsNullOrWhiteSpace(scriptName))
            return null;

        string normalized = scriptName.Trim().Replace('\\', '/');
        while (normalized.StartsWith("./", StringComparison.Ordinal))
            normalized = normalized[2..];

        if (normalized.StartsWith("script/", StringComparison.OrdinalIgnoreCase))
            normalized = normalized["script/".Length..];

        normalized = normalized.TrimStart('/');
        if (normalized.Length == 0 || !OcgScriptSecurity.IsSafeLuaScriptName(normalized, requireLuaExtension: true))
            return null;

        return normalized;
    }

    private static bool IsWithinDirectory(string candidateFullPath, string baseDirectoryFullPath)
    {
        string baseWithSeparator = baseDirectoryFullPath.EndsWith(Path.DirectorySeparatorChar)
            ? baseDirectoryFullPath
            : baseDirectoryFullPath + Path.DirectorySeparatorChar;
        return candidateFullPath.StartsWith(baseWithSeparator, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(candidateFullPath, baseDirectoryFullPath, StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasReparsePointInRelativeChain(string baseDirFullPath, string candidateFullPath)
    {
        string normalizedBase = baseDirFullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string? current = candidateFullPath;
        while (!string.IsNullOrEmpty(current))
        {
            if (File.Exists(current) || Directory.Exists(current))
            {
                FileAttributes attrs = File.GetAttributes(current);
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                    return true;
            }

            if (string.Equals(current.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), normalizedBase, StringComparison.OrdinalIgnoreCase))
                break;

            string? parent = Path.GetDirectoryName(current);
            if (string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
                break;
            current = parent;
        }

        return false;
    }
}
