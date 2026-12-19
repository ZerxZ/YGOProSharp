using System.IO.Compression;

namespace YGOProSharp.Data.Diy;

public sealed record ValidatedArchiveEntry(string NormalizedPath, byte[] Content);

public sealed record ArchiveValidationResult(
    bool IsValid,
    IReadOnlyList<string> Errors,
    IReadOnlyList<ValidatedArchiveEntry> Entries);

/// <summary>
/// DIY 扩展包（.ypk / .zip）安全校验器（ArchiveValidator）。
/// 严格阻断路径穿越、ZIP Slip、符号链接、重复条目、解压炸弹（大小/条数/压缩比）与 0x1B 预编译 Lua 字节码。
/// </summary>
public static class ArchiveValidator
{
    public const long MaxArchiveCompressedBytes = 10L * 1024 * 1024;
    public const long MaxTotalUncompressedBytes = 32L * 1024 * 1024;
    public const long MaxSingleEntryBytes = 8L * 1024 * 1024;
    public const int MaxEntryCount = 512;
    public const double MaxCompressionRatio = 100.0;

    private const uint UnixFileTypeMask = 0xF000u;
    private const uint UnixSymlinkMode = 0xA000u;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cdb", ".lua", ".ers", ".json", ".conf", ".png", ".jpg", ".jpeg", ".webp",
    };

    private static ReadOnlySpan<byte> LuaBytecodeSignature => [0x1B, (byte)'L', (byte)'u', (byte)'a'];

    public static ArchiveValidationResult Validate(Stream archiveStream)
    {
        ArgumentNullException.ThrowIfNull(archiveStream);
        var errors = new List<string>();
        var entries = new List<ValidatedArchiveEntry>();

        if (archiveStream.CanSeek && archiveStream.Length > MaxArchiveCompressedBytes)
        {
            errors.Add($"归档压缩体积超过上限（{MaxArchiveCompressedBytes / (1024 * 1024)} MiB）。");
            return new ArchiveValidationResult(false, errors, []);
        }

        try
        {
            using var zip = new ZipArchive(archiveStream, ZipArchiveMode.Read, leaveOpen: true);
            if (zip.Entries.Count == 0)
            {
                errors.Add("归档为空，不包含任何有效资产条目。");
                return new ArchiveValidationResult(false, errors, []);
            }

            if (zip.Entries.Count > MaxEntryCount)
            {
                errors.Add($"归档条目数（{zip.Entries.Count}）超过安全上限（{MaxEntryCount}）。");
                return new ArchiveValidationResult(false, errors, []);
            }

            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long totalUncompressed = 0;

            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                // 跳过纯目录条目但仍需先做路径穿越与符号链接校验
                if (IsUnixSymlink(entry))
                {
                    errors.Add($"检测到非法符号链接条目：{entry.FullName}");
                    continue;
                }

                if (!TryNormalizeArchivePath(entry.FullName, out string normalized, out string? pathErr))
                {
                    errors.Add(pathErr!);
                    continue;
                }

                if (string.IsNullOrEmpty(entry.Name) && entry.FullName.EndsWith('/'))
                {
                    continue;
                }

                if (!seenPaths.Add(normalized))
                {
                    errors.Add($"检测到重复归档条目路径（忽略大小写）：{normalized}");
                    continue;
                }

                string ext = Path.GetExtension(normalized);
                if (!AllowedExtensions.Contains(ext))
                {
                    errors.Add($"不允许的归档文件类型：{normalized}");
                    continue;
                }

                if (entry.Length > MaxSingleEntryBytes)
                {
                    errors.Add($"条目 {normalized} 解压体积超出单文件上限。");
                    continue;
                }

                if (entry.CompressedLength > 0 && (double)entry.Length / entry.CompressedLength > MaxCompressionRatio)
                {
                    errors.Add($"条目 {normalized} 压缩比异常，触发解压炸弹防护。");
                    continue;
                }

                byte[] content = ReadEntryWithCap(entry, MaxSingleEntryBytes, ref totalUncompressed, out bool capExceeded);
                if (capExceeded)
                {
                    errors.Add($"归档解压总体积超过安全上限（{MaxTotalUncompressedBytes / (1024 * 1024)} MiB）。");
                    break;
                }

                if (string.Equals(ext, ".lua", StringComparison.OrdinalIgnoreCase) && !IsSafeLuaScriptBytes(content))
                {
                    errors.Add($"脚本 {normalized} 含非法空字节或 0x1B 预编译 Lua 字节码，已拦截。");
                    continue;
                }

                entries.Add(new ValidatedArchiveEntry(normalized, content));
            }
        }
        catch (InvalidDataException)
        {
            errors.Add("无法解析 ZIP/YPK 归档格式，文件已损坏或非标准压缩包。");
        }

        return new ArchiveValidationResult(errors.Count == 0 && entries.Count > 0, errors, errors.Count == 0 ? entries : []);
    }

    public static bool IsSafeLuaScriptBytes(ReadOnlySpan<byte> scriptBytes)
    {
        if (scriptBytes.IsEmpty || scriptBytes.Length > 0x100000) return false;
        if (scriptBytes.Length >= 3 && scriptBytes[0] == 0xEF && scriptBytes[1] == 0xBB && scriptBytes[2] == 0xBF)
        {
            scriptBytes = scriptBytes[3..];
        }

        if (scriptBytes.IsEmpty || scriptBytes[0] == 0x1B || scriptBytes.StartsWith(LuaBytecodeSignature))
        {
            return false;
        }

        return scriptBytes.IndexOf((byte)0) < 0;
    }

    private static bool IsUnixSymlink(ZipArchiveEntry entry)
    {
        uint unixMode = unchecked((uint)entry.ExternalAttributes) >> 16;
        return (unixMode & UnixFileTypeMask) == UnixSymlinkMode;
    }

    private static bool TryNormalizeArchivePath(string rawPath, out string normalized, out string? error)
    {
        normalized = string.Empty;
        error = null;

        if (string.IsNullOrWhiteSpace(rawPath) || rawPath.IndexOf('\0') >= 0)
        {
            error = "归档条目路径为空或包含空字符。";
            return false;
        }

        if (rawPath.StartsWith('/') || rawPath.StartsWith('\\') || rawPath.Contains(':', StringComparison.Ordinal))
        {
            error = $"禁止绝对路径或盘符路径（ZIP Slip 防护）：{rawPath}";
            return false;
        }

        string unified = rawPath.Replace('\\', '/');
        string[] segments = unified.Split('/', StringSplitOptions.RemoveEmptyEntries);
        foreach (string seg in segments)
        {
            if (seg is "." or "..")
            {
                error = $"检测到路径穿越条目（ZIP Slip 防护）：{rawPath}";
                return false;
            }
        }

        normalized = string.Join('/', segments);
        return true;
    }

    private static byte[] ReadEntryWithCap(ZipArchiveEntry entry, long entryCap, ref long totalUncompressed, out bool exceeded)
    {
        exceeded = false;
        using Stream src = entry.Open();
        using var ms = new MemoryStream((int)Math.Min(entryCap, Math.Max(256, entry.Length)));
        byte[] buf = new byte[8192];
        long entryRead = 0;
        int read;

        while ((read = src.Read(buf, 0, buf.Length)) > 0)
        {
            entryRead += read;
            totalUncompressed += read;
            if (entryRead > entryCap || totalUncompressed > MaxTotalUncompressedBytes)
            {
                exceeded = true;
                return [];
            }

            ms.Write(buf, 0, read);
        }

        return ms.ToArray();
    }
}
