using System.Globalization;
using Microsoft.Data.Sqlite;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Sqlite;

namespace YGOProSharp.Data.Diy;

/// <summary>
/// 隔离 DIY 工作副本（CdbWorkingCopy）。
/// 严格在独立临时 SQLite .cdb 文件上以参数化事务写入草稿，绝不触碰主只读卡库；
/// 每次编辑校验 revision 并递增新版本、同时废弃旧预检凭证。
/// </summary>
public sealed class CdbWorkingCopy : IDisposable
{
    private readonly Lock _gate = new();
    private readonly string _tempDbPath;
    private readonly Dictionary<string, byte[]> _stagedScripts = new(StringComparer.OrdinalIgnoreCase);
    private int _revisionCounter = 1;
    private bool _disposed;

    public CdbWorkingCopy(string copyId, CardCatalogSnapshot baseSnapshot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(copyId);
        ArgumentNullException.ThrowIfNull(baseSnapshot);

        CopyId = copyId;
        BaseSnapshotId = baseSnapshot.SnapshotId;
        Revision = "r1";

        string dir = Path.Combine(Path.GetTempPath(), "ygoprosharp-diy-copies");
        Directory.CreateDirectory(dir);
        _tempDbPath = Path.Combine(dir, $"{copyId}.cdb");

        InitializeDatabase(baseSnapshot.AllCards);
    }

    public string CopyId { get; }
    public string BaseSnapshotId { get; }
    public string Revision { get; private set; }
    public string? ValidatedPreflightId { get; private set; }
    public string? ValidatedPreflightRevision { get; private set; }

    public IReadOnlyDictionary<string, byte[]> SnapshotStagedScripts()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _stagedScripts.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
        }
    }

    public bool TryStageCardAndScript(
        string expectedRevision,
        CardDefinition card,
        string? scriptVirtualPath,
        byte[]? scriptBytes,
        out string newRevision)
    {
        ArgumentNullException.ThrowIfNull(card);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!string.Equals(Revision, expectedRevision, StringComparison.Ordinal))
            {
                newRevision = Revision;
                return false;
            }

            UpsertCardsLocked([card]);
            if (!string.IsNullOrWhiteSpace(scriptVirtualPath) && scriptBytes is not null)
            {
                _stagedScripts[scriptVirtualPath.Replace('\\', '/')] = scriptBytes.ToArray();
            }

            newRevision = AdvanceRevisionLocked();
            return true;
        }
    }

    public bool TryStageArchiveEntries(
        string expectedRevision,
        IReadOnlyList<ValidatedArchiveEntry> entries,
        out string newRevision,
        out int importedCardCount,
        out int importedScriptCount,
        out string? errorMessage)
    {
        importedCardCount = 0;
        importedScriptCount = 0;
        errorMessage = null;

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!string.Equals(Revision, expectedRevision, StringComparison.Ordinal))
            {
                newRevision = Revision;
                return false;
            }

            var cardsToUpsert = new List<CardDefinition>();
            var scriptsToStage = new List<(string Path, byte[] Bytes)>();

            foreach (ValidatedArchiveEntry entry in entries)
            {
                if (entry.NormalizedPath.EndsWith(".cdb", StringComparison.OrdinalIgnoreCase))
                {
                    if (!TryLoadCdbBytes(entry.Content, out IReadOnlyList<CardDefinition> loaded, out string? cdbErr))
                    {
                        newRevision = Revision;
                        errorMessage = $"归档内卡库 {entry.NormalizedPath} 无效：{cdbErr}";
                        return false;
                    }

                    cardsToUpsert.AddRange(loaded);
                }
                else if (entry.NormalizedPath.EndsWith(".lua", StringComparison.OrdinalIgnoreCase))
                {
                    scriptsToStage.Add((entry.NormalizedPath, entry.Content));
                }
            }

            if (cardsToUpsert.Count > 0)
            {
                UpsertCardsLocked(cardsToUpsert);
                importedCardCount = cardsToUpsert.Count;
            }

            foreach (var (path, bytes) in scriptsToStage)
            {
                _stagedScripts[path] = bytes.ToArray();
                importedScriptCount++;
            }

            newRevision = AdvanceRevisionLocked();
            return true;
        }
    }

    public IReadOnlyList<CardDefinition> ReadStagedCards()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return SqliteCardCatalogLoader.LoadFromFile(_tempDbPath);
        }
    }

    public bool TryRecordPreflight(string expectedRevision, string preflightId)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!string.Equals(Revision, expectedRevision, StringComparison.Ordinal))
            {
                return false;
            }

            ValidatedPreflightId = preflightId;
            ValidatedPreflightRevision = expectedRevision;
            return true;
        }
    }

    public bool MatchesPublishToken(string revision, string preflightId)
    {
        lock (_gate)
        {
            return !_disposed
                && string.Equals(Revision, revision, StringComparison.Ordinal)
                && string.Equals(ValidatedPreflightRevision, revision, StringComparison.Ordinal)
                && string.Equals(ValidatedPreflightId, preflightId, StringComparison.Ordinal);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                if (File.Exists(_tempDbPath)) File.Delete(_tempDbPath);
            }
            catch (IOException)
            {
            }
        }
    }

    private string AdvanceRevisionLocked()
    {
        ValidatedPreflightId = null;
        ValidatedPreflightRevision = null;
        Revision = string.Create(CultureInfo.InvariantCulture, $"r{++_revisionCounter}");
        return Revision;
    }

    private void InitializeDatabase(IReadOnlyList<CardDefinition> seedCards)
    {
        using var conn = OpenReadWrite();
        using var create = conn.CreateCommand();
        create.CommandText = """
            CREATE TABLE datas (
                id INTEGER PRIMARY KEY, ot INTEGER, alias INTEGER, setcode INTEGER, type INTEGER,
                atk INTEGER, def INTEGER, level INTEGER, race INTEGER, attribute INTEGER, category INTEGER
            );
            CREATE TABLE texts (
                id INTEGER PRIMARY KEY, name TEXT, desc TEXT,
                str1 TEXT, str2 TEXT, str3 TEXT, str4 TEXT, str5 TEXT, str6 TEXT, str7 TEXT, str8 TEXT,
                str9 TEXT, str10 TEXT, str11 TEXT, str12 TEXT, str13 TEXT, str14 TEXT, str15 TEXT, str16 TEXT
            );
            """;
        create.ExecuteNonQuery();

        if (seedCards.Count > 0)
        {
            UpsertCardsOnConnection(conn, seedCards);
        }
    }

    private void UpsertCardsLocked(IReadOnlyList<CardDefinition> cards)
    {
        using var conn = OpenReadWrite();
        UpsertCardsOnConnection(conn, cards);
    }

    private static void UpsertCardsOnConnection(SqliteConnection conn, IReadOnlyList<CardDefinition> cards)
    {
        using SqliteTransaction tx = conn.BeginTransaction();
        using var upsertData = conn.CreateCommand();
        upsertData.Transaction = tx;
        upsertData.CommandText = """
            INSERT INTO datas (id, ot, alias, setcode, type, atk, def, level, race, attribute, category)
            VALUES ($id, $ot, $alias, $setcode, $type, $atk, $def, $level, $race, $attr, $cat)
            ON CONFLICT(id) DO UPDATE SET
                ot=excluded.ot, alias=excluded.alias, setcode=excluded.setcode, type=excluded.type,
                atk=excluded.atk, def=excluded.def, level=excluded.level, race=excluded.race,
                attribute=excluded.attribute, category=excluded.category;
            """;

        using var upsertText = conn.CreateCommand();
        upsertText.Transaction = tx;
        upsertText.CommandText = """
            INSERT INTO texts (id, name, desc, str1, str2, str3, str4, str5, str6, str7, str8, str9, str10, str11, str12, str13, str14, str15, str16)
            VALUES ($id, $name, $desc, $s1, $s2, $s3, $s4, $s5, $s6, $s7, $s8, $s9, $s10, $s11, $s12, $s13, $s14, $s15, $s16)
            ON CONFLICT(id) DO UPDATE SET
                name=excluded.name, desc=excluded.desc,
                str1=excluded.str1, str2=excluded.str2, str3=excluded.str3, str4=excluded.str4,
                str5=excluded.str5, str6=excluded.str6, str7=excluded.str7, str8=excluded.str8,
                str9=excluded.str9, str10=excluded.str10, str11=excluded.str11, str12=excluded.str12,
                str13=excluded.str13, str14=excluded.str14, str15=excluded.str15, str16=excluded.str16;
            """;

        foreach (CardDefinition c in cards)
        {
            bool isLink = (c.Type & 0x4000000u) != 0;
            long packedLevel = c.Level < 0
                ? c.Level
                : (long)(((uint)(c.Level & 0xFFFF)) | ((c.LeftScale & 0xFFu) << 24) | ((c.RightScale & 0xFFu) << 16));

            upsertData.Parameters.Clear();
            upsertData.Parameters.AddWithValue("$id", (long)c.Code);
            upsertData.Parameters.AddWithValue("$ot", (long)c.Ot);
            upsertData.Parameters.AddWithValue("$alias", (long)c.Alias);
            upsertData.Parameters.AddWithValue("$setcode", unchecked((long)PackSetCodes(c.SetCodes)));
            upsertData.Parameters.AddWithValue("$type", (long)c.Type);
            upsertData.Parameters.AddWithValue("$atk", c.Attack);
            upsertData.Parameters.AddWithValue("$def", isLink ? unchecked((int)c.LinkMarker) : c.Defense);
            upsertData.Parameters.AddWithValue("$level", packedLevel);
            upsertData.Parameters.AddWithValue("$race", unchecked((long)c.Race));
            upsertData.Parameters.AddWithValue("$attr", (long)c.Attribute);
            upsertData.Parameters.AddWithValue("$cat", (long)c.Category);
            upsertData.ExecuteNonQuery();

            upsertText.Parameters.Clear();
            upsertText.Parameters.AddWithValue("$id", (long)c.Code);
            upsertText.Parameters.AddWithValue("$name", c.Name);
            upsertText.Parameters.AddWithValue("$desc", c.Description);
            for (int i = 0; i < 16; i++)
            {
                string val = i < c.EffectTexts.Count ? c.EffectTexts[i] : string.Empty;
                upsertText.Parameters.AddWithValue($"$s{i + 1}", val);
            }

            upsertText.ExecuteNonQuery();
        }

        tx.Commit();
    }

    private SqliteConnection OpenReadWrite()
    {
        var csb = new SqliteConnectionStringBuilder
        {
            DataSource = _tempDbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        };
        var conn = new SqliteConnection(csb.ToString());
        conn.Open();
        return conn;
    }

    private static bool TryLoadCdbBytes(byte[] rawCdb, out IReadOnlyList<CardDefinition> cards, out string? error)
    {
        string tmp = Path.Combine(Path.GetTempPath(), $"ygoprosharp-import-{Guid.NewGuid():N}.cdb");
        try
        {
            File.WriteAllBytes(tmp, rawCdb);
            cards = SqliteCardCatalogLoader.LoadFromFile(tmp);
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is SqliteException or IOException or InvalidDataException)
        {
            cards = [];
            error = ex.Message;
            return false;
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch (IOException) { }
        }
    }

    private static ulong PackSetCodes(IReadOnlyList<ushort> codes)
    {
        ulong packed = 0;
        for (int i = 0; i < Math.Min(4, codes.Count); i++)
        {
            packed |= (ulong)codes[i] << (i * 16);
        }

        return packed;
    }
}
