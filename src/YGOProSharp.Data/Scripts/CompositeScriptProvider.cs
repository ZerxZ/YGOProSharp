using System.Collections.Frozen;
using System.Text;
using YGOProSharp.Contracts.Engines;

namespace YGOProSharp.Data.Scripts;

/// <summary>
/// 分层只读脚本提供器：支持内存脚本覆盖（工坊草稿单卡试玩）与受控本地脚本目录读取（严格阻断路径穿越与符号链接越界）。
/// </summary>
public sealed class CompositeScriptProvider : IDuelScriptProvider
{
    public const int MaxScriptFileBytes = 0x100000;

    private readonly FrozenDictionary<string, ReadOnlyMemory<byte>> _memoryOverrides;
    private readonly string[] _verifiedRoots;

    public CompositeScriptProvider(
        IReadOnlyDictionary<string, string>? utf8MemoryScripts = null,
        IEnumerable<string>? directoryRoots = null)
        : this(
            utf8MemoryScripts?.ToDictionary(
                kv => kv.Key,
                kv => (ReadOnlyMemory<byte>)Encoding.UTF8.GetBytes(kv.Value),
                StringComparer.OrdinalIgnoreCase),
            directoryRoots)
    {
    }

    public CompositeScriptProvider(
        IReadOnlyDictionary<string, ReadOnlyMemory<byte>>? binaryMemoryScripts,
        IEnumerable<string>? directoryRoots = null)
    {
        var map = new Dictionary<string, ReadOnlyMemory<byte>>(StringComparer.OrdinalIgnoreCase);
        if (binaryMemoryScripts is not null)
        {
            foreach (var (key, value) in binaryMemoryScripts)
            {
                string norm = NormalizeVirtualName(key);
                if (!string.IsNullOrEmpty(norm))
                {
                    map[norm] = value;
                    string baseName = Path.GetFileName(norm);
                    map.TryAdd(baseName, value);
                }
            }
        }

        _memoryOverrides = map.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
        _verifiedRoots = directoryRoots?
            .Where(d => !string.IsNullOrWhiteSpace(d) && Directory.Exists(d))
            .Select(d => EnsureTrailingSeparator(Path.GetFullPath(d)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray() ?? [];
    }

    public ReadOnlyMemory<byte>? TryGetScript(string virtualPath)
    {
        string normalized = NormalizeVirtualName(virtualPath);
        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }

        if (_memoryOverrides.TryGetValue(normalized, out ReadOnlyMemory<byte> mem))
        {
            return mem;
        }

        string fileName = Path.GetFileName(normalized);
        if (_memoryOverrides.TryGetValue(fileName, out ReadOnlyMemory<byte> byFile))
        {
            return byFile;
        }

        foreach (string root in _verifiedRoots)
        {
            foreach (string candidateRel in new[] { normalized, fileName })
            {
                string fullPath = Path.GetFullPath(Path.Combine(root, candidateRel));
                if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
                {
                    continue;
                }

                var info = new FileInfo(fullPath);
                if (info.LinkTarget is not null || info.Length <= 0 || info.Length > MaxScriptFileBytes)
                {
                    continue;
                }

                return File.ReadAllBytes(fullPath);
            }
        }

        return null;
    }

    private static string NormalizeVirtualName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string s = raw.Trim().Replace('\\', '/').TrimStart('.', '/');
        if (s.Length == 0 || s.Contains("..", StringComparison.Ordinal) || s.Contains(':', StringComparison.Ordinal))
        {
            return string.Empty;
        }

        return s;
    }

    private static string EnsureTrailingSeparator(string fullDir) =>
        fullDir.EndsWith(Path.DirectorySeparatorChar) ? fullDir : fullDir + Path.DirectorySeparatorChar;
}
