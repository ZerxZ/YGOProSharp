using System.IO.Compression;
using Microsoft.Extensions.Logging;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Contracts.Logging;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Diy;
using YGOProSharp.Data.Scripts;
using YGOProSharp.Data.Sqlite;

namespace YGOProSharp.Host.Services;

/// <summary>
/// 运行期脚本目录、只读 ZIP/YPK 脚本归档（如 MDPro3 的 script.zip 与 Expansions/*.ypk）及已发布 DIY 脚本聚合提供器。
/// 优先级：已发布 DIY 覆写 > 散装脚本目录 > Expansions/*.ypk > Data/script.zip。
/// </summary>
public sealed class HostScriptCatalog(PublishedScriptOverlayStore publishedOverlays) : IDuelScriptProvider
{
    private readonly List<string> _scriptRoots = [];
    private readonly List<(string ArchivePath, Dictionary<string, string> Index)> _scriptArchives = [];
    private readonly Lock _archiveLock = new();

    public void AddScriptRootIfExists(string? path)
    {
        if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
        {
            string full = Path.GetFullPath(path);
            if (!_scriptRoots.Contains(full, StringComparer.OrdinalIgnoreCase))
            {
                _scriptRoots.Add(full);
            }
        }
    }

    public int AddScriptArchiveIfExists(string? archivePath)
    {
        if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath)) return 0;
        string full = Path.GetFullPath(archivePath);
        var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var zip = ZipFile.OpenRead(full);
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                if (!entry.FullName.EndsWith(".lua", StringComparison.OrdinalIgnoreCase)) continue;
                string normalized = entry.FullName.Replace('\\', '/').TrimStart('/');
                index[normalized] = entry.FullName;
                string fileName = Path.GetFileName(normalized);
                if (!string.IsNullOrEmpty(fileName))
                {
                    index.TryAdd(fileName, entry.FullName);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            return 0;
        }

        if (index.Count > 0)
        {
            lock (_archiveLock) _scriptArchives.Add((full, index));
        }

        return index.Count;
    }

    public ReadOnlyMemory<byte>? TryGetScript(string virtualPath)
    {
        string normalized = virtualPath.Replace('\\', '/').TrimStart('/');
        string fileName = Path.GetFileName(normalized);
        IReadOnlyDictionary<string, byte[]> overlays = publishedOverlays.Current;

        if (overlays.TryGetValue(normalized, out byte[]? exact)) return exact;
        if (overlays.TryGetValue(fileName, out byte[]? byName)) return byName;

        if (_scriptRoots.Count > 0)
        {
            var provider = new CompositeScriptProvider(null, _scriptRoots);
            ReadOnlyMemory<byte>? found = provider.TryGetScript(normalized) ?? provider.TryGetScript(fileName);
            if (found is not null) return found;
        }

        lock (_archiveLock)
        {
            for (int i = 0; i < _scriptArchives.Count; i++)
            {
                var (archivePath, index) = _scriptArchives[i];
                if (!index.TryGetValue(normalized, out string? entryName) &&
                    !index.TryGetValue(fileName, out entryName))
                {
                    continue;
                }

                try
                {
                    using var zip = ZipFile.OpenRead(archivePath);
                    ZipArchiveEntry? entry = zip.GetEntry(entryName);
                    if (entry is null) continue;
                    using Stream s = entry.Open();
                    using var ms = new MemoryStream((int)Math.Min(entry.Length, 0x100000));
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException)
                {
                }
            }
        }

        return null;
    }
}

/// <summary>
/// 启动期只读卡库快照与官方脚本资源装载器。
/// Production 模式下自动发现配置路径、C:\Game\MDPro3 与 .external 中的中文 cards.cdb、script.zip 及 Expansions/*.ypk，并保留工坊基准样卡。
/// </summary>
public static class HostAssetBootstrap
{
    public static void InitializeCatalog(
        CardCatalogStore store,
        IConfiguration configuration,
        string contentRootPath,
        HostScriptCatalog? scriptCatalog = null,
        bool isProduction = false)
    {
        ArgumentNullException.ThrowIfNull(store);
        ILogger logger = AppLog.CreateLogger("YGOProSharp.Host.Bootstrap");

        string? mdPro3Dir = ResolveMdPro3Directory(configuration, isProduction);
        ConfigureScripts(scriptCatalog, configuration, contentRootPath, mdPro3Dir, isProduction, logger);

        var merged = new Dictionary<uint, CardDefinition>();
        foreach (CardDefinition card in CreateStarterSampleCards()) merged[card.Code] = card;

        string? primaryCdb = ResolvePrimaryCdbPath(configuration, contentRootPath, mdPro3Dir, isProduction);
        int loadedSources = 0;
        if (!string.IsNullOrWhiteSpace(primaryCdb) && File.Exists(primaryCdb))
        {
            foreach (CardDefinition card in SqliteCardCatalogLoader.LoadFromFile(primaryCdb))
            {
                merged[card.Code] = card;
            }

            loadedSources++;
            logger.LogInformation("Loaded base cards.cdb from '{Path}' ({Count} total cards).", primaryCdb, merged.Count);
        }

        if (isProduction && !string.IsNullOrWhiteSpace(mdPro3Dir))
        {
            string expDir = Path.Combine(mdPro3Dir, "Expansions");
            if (Directory.Exists(expDir))
            {
                foreach (string ypk in Directory.GetFiles(expDir, "*.ypk").OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                {
                    int added = LoadCdbEntriesFromArchive(ypk, merged);
                    if (added > 0)
                    {
                        loadedSources++;
                        logger.LogInformation("Loaded {Count} expansion cards from '{Archive}'.", added, Path.GetFileName(ypk));
                    }
                }
            }
        }

        var snapshot = new CardCatalogSnapshot(merged.Values, version: 1);
        store.Swap(snapshot);
        if (loadedSources == 0)
        {
            logger.LogInformation("Initialized starter catalog snapshot {SnapshotId} with {Count} sample cards.", snapshot.SnapshotId, snapshot.Count);
        }
        else
        {
            logger.LogInformation("Published immutable snapshot {SnapshotId} with {Count} total cards.", snapshot.SnapshotId, snapshot.Count);
        }
    }

    private static string? ResolveMdPro3Directory(IConfiguration configuration, bool isProduction)
    {
        string? configured = configuration["MdPro3Dir"] ?? Environment.GetEnvironmentVariable("YGOPROSHARP_MDPRO3_DIR");
        if (!string.IsNullOrWhiteSpace(configured) && Directory.Exists(configured)) return configured;
        if (!isProduction) return null;
        return Directory.Exists(@"C:\Game\MDPro3") ? @"C:\Game\MDPro3" : null;
    }

    private static string? ResolvePrimaryCdbPath(IConfiguration configuration, string contentRootPath, string? mdPro3Dir, bool isProduction)
    {
        string? configured = configuration["CdbPath"] ?? Environment.GetEnvironmentVariable("YGOPROSHARP_CDB_PATH");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured)) return configured;

        string repoRoot = Path.GetFullPath(Path.Combine(contentRootPath, "..", ".."));
        string dataCdb = Path.Combine(repoRoot, "data", "cards.cdb");
        if (File.Exists(dataCdb)) return dataCdb;

        if (!isProduction) return null;

        string[] candidates =
        [
            mdPro3Dir is not null ? Path.Combine(mdPro3Dir, "Data", "locales", "zh-CN", "cards.cdb") : string.Empty,
            Path.Combine(repoRoot, ".external", "MDPro3-master", "MDPro3-master", "Data", "locales", "zh-CN", "cards.cdb"),
            Path.Combine(repoRoot, ".external", "ygopro-scripting-workflow", "ygopro", "cards.cdb"),
        ];

        return candidates.FirstOrDefault(p => !string.IsNullOrEmpty(p) && File.Exists(p));
    }

    private static void ConfigureScripts(
        HostScriptCatalog? scriptCatalog,
        IConfiguration configuration,
        string contentRootPath,
        string? mdPro3Dir,
        bool isProduction,
        ILogger logger)
    {
        if (scriptCatalog is null) return;
        string? configured = configuration["ScriptDir"] ?? Environment.GetEnvironmentVariable("YGOPROSHARP_SCRIPT_DIR");
        scriptCatalog.AddScriptRootIfExists(configured);

        string repoRoot = Path.GetFullPath(Path.Combine(contentRootPath, "..", ".."));
        scriptCatalog.AddScriptRootIfExists(Path.Combine(repoRoot, "data", "script"));

        if (!isProduction) return;

        if (!string.IsNullOrWhiteSpace(mdPro3Dir))
        {
            string expDir = Path.Combine(mdPro3Dir, "Expansions");
            if (Directory.Exists(expDir))
            {
                foreach (string ypk in Directory.GetFiles(expDir, "*.ypk").OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                {
                    int n = scriptCatalog.AddScriptArchiveIfExists(ypk);
                    if (n > 0) logger.LogInformation("Indexed {Count} Lua scripts from '{Archive}'.", n, Path.GetFileName(ypk));
                }
            }

            string scriptZip = Path.Combine(mdPro3Dir, "Data", "script.zip");
            int baseScripts = scriptCatalog.AddScriptArchiveIfExists(scriptZip);
            if (baseScripts > 0) logger.LogInformation("Indexed {Count} official Lua scripts from '{Archive}'.", baseScripts, scriptZip);
        }

        string extScript = Path.Combine(repoRoot, ".external", "ygopro-scripting-workflow", "ygopro", "script");
        if (Directory.Exists(extScript))
        {
            scriptCatalog.AddScriptRootIfExists(extScript);
            logger.LogInformation("Mounted fallback Lua script directory '{Path}'.", extScript);
        }
    }

    private static int LoadCdbEntriesFromArchive(string ypkPath, Dictionary<uint, CardDefinition> dest)
    {
        int added = 0;
        try
        {
            using var zip = ZipFile.OpenRead(ypkPath);
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                if (!entry.FullName.EndsWith(".cdb", StringComparison.OrdinalIgnoreCase)) continue;
                string tmp = Path.Combine(Path.GetTempPath(), $"ygoprosharp-exp-{Guid.NewGuid():N}.cdb");
                try
                {
                    entry.ExtractToFile(tmp, overwrite: true);
                    foreach (CardDefinition card in SqliteCardCatalogLoader.LoadFromFile(tmp))
                    {
                        dest[card.Code] = card;
                        added++;
                    }
                }
                finally
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch (IOException) { }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
        }

        return added;
    }

    private static CardDefinition[] CreateStarterSampleCards() =>
    [
        new() { Code = 91001001, Type = 0x21, Attribute = 0x10, Race = 0x2UL, Level = 4, Attack = 1800, Defense = 1200, Name = "星轨巡礼者", Description = "这张卡通常召唤成功时，可以强化场上的伙伴。" },
        new() { Code = 91001002, Type = 0x21, Attribute = 0x20, Race = 0x2000UL, Level = 7, Attack = 2600, Defense = 2100, Name = "月蚀的守望龙", Description = "这张卡特殊召唤成功时，可以破坏对方场上 1 只表侧表示怪兽。" },
        new() { Code = 91001003, Type = 0x21, Attribute = 0x08, Race = 0x1UL, Level = 5, Attack = 2100, Defense = 1600, Name = "极光翼骑士", Description = "这张卡登场时，可以提升自身攻击力直到回合结束。" },
        new() { Code = 91001004, Type = 0x21, Attribute = 0x04, Race = 0x4000UL, Level = 3, Attack = 1300, Defense = 600, Name = "焰心灵狐", Description = "这张卡通常召唤成功时，可以从卡组抽 1 张卡。" },
        new() { Code = 91001005, Type = 0x21, Attribute = 0x02, Race = 0x2UL, Level = 4, Attack = 1500, Defense = 1800, Name = "深海观星师", Description = "这张卡通常召唤成功时，可以回复 500 基本分。" },
        new() { Code = 91001006, Type = 0x21, Attribute = 0x01, Race = 0x100UL, Level = 2, Attack = 300, Defense = 1900, Name = "寂静石像", Description = "以高守备力镇守前线的古老石像。" },
    ];
}
