using Microsoft.Data.Sqlite;
using YGOProSharp.Contracts.Cards;

namespace YGOProSharp.Data.Sqlite;

/// <summary>
/// 只读 SQLite cards.cdb 加载器。全仓唯一允许引用 Microsoft.Data.Sqlite 的边界模块。
/// </summary>
public static class SqliteCardCatalogLoader
{
    private const uint TypeLinkFlag = 0x4000000u;

    public static IReadOnlyList<CardDefinition> LoadFromFile(string cdbPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cdbPath);
        if (!File.Exists(cdbPath))
        {
            throw new FileNotFoundException("Card database file not found.", cdbPath);
        }

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(cdbPath),
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        };

        using var connection = new SqliteConnection(builder.ToString());
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                d.id, d.ot, d.alias, d.setcode, d.type, d.atk, d.def, d.level, d.race, d.attribute, d.category,
                t.name, t.desc,
                t.str1, t.str2, t.str3, t.str4, t.str5, t.str6, t.str7, t.str8,
                t.str9, t.str10, t.str11, t.str12, t.str13, t.str14, t.str15, t.str16
            FROM datas AS d
            INNER JOIN texts AS t ON d.id = t.id
            ORDER BY d.id ASC;
            """;

        using var reader = command.ExecuteReader();
        var results = new List<CardDefinition>();
        while (reader.Read())
        {
            uint code = unchecked((uint)reader.GetInt64(0));
            uint ot = unchecked((uint)reader.GetInt64(1));
            uint alias = unchecked((uint)reader.GetInt64(2));
            ulong rawSetCode = unchecked((ulong)reader.GetInt64(3));
            uint type = unchecked((uint)reader.GetInt64(4));
            int atk = reader.GetInt32(5);
            int rawDef = reader.GetInt32(6);
            long rawLevelField = reader.GetInt64(7);
            ulong race = unchecked((ulong)reader.GetInt64(8));
            uint attribute = unchecked((uint)reader.GetInt64(9));
            uint category = reader.IsDBNull(10) ? 0u : unchecked((uint)reader.GetInt64(10));

            bool isLink = (type & TypeLinkFlag) != 0;
            bool hasPackedScales = rawLevelField >= 0;
            uint packedLevelWord = hasPackedScales ? unchecked((uint)rawLevelField) : 0u;
            uint rawLevelLow = unchecked((uint)rawLevelField) & 0xFFFFu;
            int signedLevel = rawLevelField < 0 && rawLevelField >= short.MinValue
                ? (int)rawLevelField
                : (short)rawLevelLow;

            var effectTexts = new string[16];
            for (int i = 0; i < 16; i++)
            {
                int col = 13 + i;
                effectTexts[i] = reader.IsDBNull(col) ? string.Empty : reader.GetString(col);
            }

            results.Add(new CardDefinition
            {
                Code = code,
                Ot = ot,
                Alias = alias,
                SetCodes = UnpackSetCodes(rawSetCode),
                Type = type,
                Attack = atk,
                Defense = isLink ? 0 : rawDef,
                LinkMarker = isLink ? unchecked((uint)rawDef) : 0u,
                Level = signedLevel,
                LeftScale = (packedLevelWord >> 24) & 0xFFu,
                RightScale = (packedLevelWord >> 16) & 0xFFu,
                Race = race,
                Attribute = attribute,
                Category = category,
                Name = reader.IsDBNull(11) ? string.Empty : reader.GetString(11),
                Description = reader.IsDBNull(12) ? string.Empty : reader.GetString(12),
                EffectTexts = effectTexts,
            });
        }

        return results;
    }

    public static ushort[] UnpackSetCodes(ulong packed)
    {
        if (packed == 0)
        {
            return [];
        }

        Span<ushort> buffer = stackalloc ushort[4];
        int count = 0;
        for (int shift = 0; shift < 64; shift += 16)
        {
            ushort part = (ushort)((packed >> shift) & 0xFFFFUL);
            if (part != 0)
            {
                buffer[count++] = part;
            }
        }

        return buffer[..count].ToArray();
    }
}
