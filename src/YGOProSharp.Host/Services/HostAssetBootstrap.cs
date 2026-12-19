using Microsoft.Extensions.Logging;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Logging;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Sqlite;

namespace YGOProSharp.Host.Services;

/// <summary>
/// 启动期只读卡库快照装载器。优先加载显式配置的 cards.cdb，未配置外部卡库时提供内置原创基准样卡快照。
/// </summary>
public static class HostAssetBootstrap
{
    public static void InitializeCatalog(CardCatalogStore store, IConfiguration configuration, string contentRootPath)
    {
        ArgumentNullException.ThrowIfNull(store);
        ILogger logger = AppLog.CreateLogger("YGOProSharp.Host.Bootstrap");

        string? configuredPath = configuration["CdbPath"] ?? Environment.GetEnvironmentVariable("YGOPROSHARP_CDB_PATH");
        string defaultPath = Path.Combine(contentRootPath, "..", "..", "data", "cards.cdb");
        string? candidate = !string.IsNullOrWhiteSpace(configuredPath)
            ? configuredPath
            : (File.Exists(defaultPath) ? defaultPath : null);

        if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
        {
            IReadOnlyList<CardDefinition> loaded = SqliteCardCatalogLoader.LoadFromFile(candidate);
            var snapshot = new CardCatalogSnapshot(loaded, version: 1);
            store.Swap(snapshot);
            logger.LogInformation("Loaded {Count} cards into immutable snapshot {SnapshotId}.", snapshot.Count, snapshot.SnapshotId);
            return;
        }

        var starter = new CardCatalogSnapshot(CreateStarterSampleCards(), version: 1);
        store.Swap(starter);
        logger.LogInformation("Initialized starter catalog snapshot {SnapshotId} with {Count} sample cards.", starter.SnapshotId, starter.Count);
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
