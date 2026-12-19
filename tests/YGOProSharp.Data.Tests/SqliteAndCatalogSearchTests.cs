using Microsoft.Data.Sqlite;
using Xunit;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Sqlite;

namespace YGOProSharp.Data.Tests;

public sealed class SqliteAndCatalogSearchTests
{
    [Fact]
    public void SqliteLoaderAndSearch_HandleNegativeLevelsLinkMarkersCursorPaginationAndSnapshotConflicts()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"ygoprosharp_cdb_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string cdbPath = Path.Combine(tempDir, "test_cards.cdb");

        try
        {
            SeedSqliteCdb(cdbPath);
            IReadOnlyList<CardDefinition> loaded = SqliteCardCatalogLoader.LoadFromFile(cdbPath);
            Assert.Equal(4, loaded.Count);

            var snapshotV1 = new CardCatalogSnapshot(loaded, version: 1);
            Assert.Equal("assets-1", snapshotV1.SnapshotId);

            CardDefinition darkSynchro = snapshotV1.TryGetCard(91009002)!;
            Assert.Equal(-8, darkSynchro.Level);
            Assert.Equal(0u, darkSynchro.LeftScale);
            Assert.Equal(0u, darkSynchro.RightScale);

            CardDefinition linkMonster = snapshotV1.TryGetCard(91009003)!;
            Assert.Equal(0, linkMonster.Defense);
            Assert.Equal(0x05u, linkMonster.LinkMarker);
            CardSummaryDto linkSummary = CardDisplayFormatter.ToSummary(linkMonster);
            Assert.Null(linkSummary.Def);

            CardDefinition quickSpell = snapshotV1.TryGetCard(91009004)!;
            CardSummaryDto spellSummary = CardDisplayFormatter.ToSummary(quickSpell);
            Assert.Equal("速攻魔法", spellSummary.Type);
            Assert.Null(spellSummary.Level);
            Assert.Null(spellSummary.Atk);
            Assert.Null(spellSummary.Def);

            // Exact code search prioritizes exact hit
            CardSearchResult exact = CardCatalogSearch.Execute(snapshotV1, "91009002", limit: 2);
            Assert.Equal(CardSearchStatus.Success, exact.Status);
            Assert.Equal(91009002u, exact.Items[0].Code);

            // Cursor pagination across 2 pages of size 2
            CardSearchResult page1 = CardCatalogSearch.Execute(snapshotV1, rawQuery: "", limit: 2);
            Assert.Equal(2, page1.Items.Count);
            Assert.NotNull(page1.NextCursor);

            CardSearchResult page2 = CardCatalogSearch.Execute(snapshotV1, rawQuery: "", limit: 2, cursor: page1.NextCursor);
            Assert.Equal(2, page2.Items.Count);
            Assert.Null(page2.NextCursor);
            Assert.Empty(page1.Items.Select(x => x.Code).Intersect(page2.Items.Select(x => x.Code)));

            // Multiline query inside cursor round-trips without splitting corruption (F16)
            string multilineQuery = "第一行\n怪兽";
            var multilineSnapshot = new CardCatalogSnapshot(
            [
                new CardDefinition { Code = 91009101, Type = 0x21, Name = "星夜第一行\n怪兽甲", Description = "测试" },
                new CardDefinition { Code = 91009102, Type = 0x21, Name = "星夜第一行\n怪兽乙", Description = "测试" },
            ], version: 1);
            CardSearchResult mlPage1 = CardCatalogSearch.Execute(multilineSnapshot, multilineQuery, limit: 1);
            Assert.Single(mlPage1.Items);
            Assert.NotNull(mlPage1.NextCursor);
            CardSearchResult mlPage2 = CardCatalogSearch.Execute(multilineSnapshot, multilineQuery, limit: 1, cursor: mlPage1.NextCursor);
            Assert.Equal(CardSearchStatus.Success, mlPage2.Status);
            Assert.Single(mlPage2.Items);

            // Rotating snapshot invalidates old cursor with SnapshotChanged (HTTP 409)
            var snapshotV2 = new CardCatalogSnapshot(loaded, version: 2);
            CardSearchResult stale = CardCatalogSearch.Execute(snapshotV2, rawQuery: "", limit: 2, cursor: page1.NextCursor);
            Assert.Equal(CardSearchStatus.SnapshotChanged, stale.Status);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static void SeedSqliteCdb(string path)
    {
        using var conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE datas (
                id INTEGER PRIMARY KEY, ot INTEGER, alias INTEGER, setcode INTEGER, type INTEGER,
                atk INTEGER, def INTEGER, level INTEGER, race INTEGER, attribute INTEGER, category INTEGER
            );
            CREATE TABLE texts (
                id INTEGER PRIMARY KEY, name TEXT, desc TEXT,
                str1 TEXT, str2 TEXT, str3 TEXT, str4 TEXT, str5 TEXT, str6 TEXT, str7 TEXT, str8 TEXT,
                str9 TEXT, str10 TEXT, str11 TEXT, str12 TEXT, str13 TEXT, str14 TEXT, str15 TEXT, str16 TEXT
            );
            INSERT INTO datas VALUES (91009001, 3, 0, 221, 33, 1800, 1200, 4, 2, 16, 0);
            INSERT INTO texts (id, name, desc) VALUES (91009001, '星轨巡礼者', '通常召唤成功时发动。');

            INSERT INTO datas VALUES (91009002, 4, 0, 0, 8225, 2800, 2000, -8, 8192, 32, 0);
            INSERT INTO texts (id, name, desc) VALUES (91009002, '极夜暗同调龙', '负数等级暗同调怪兽。');

            INSERT INTO datas VALUES (91009003, 3, 0, 0, 67108897, 1600, 5, 2, 16777216, 16, 0);
            INSERT INTO texts (id, name, desc) VALUES (91009003, '星网连接者', '连接 2 电子界族怪兽。');

            INSERT INTO datas VALUES (91009004, 3, 0, 0, 65538, 0, 0, 0, 0, 0, 0);
            INSERT INTO texts (id, name, desc) VALUES (91009004, '星尘闪击', '速攻魔法示例。');
            """;
        cmd.ExecuteNonQuery();
    }
}
