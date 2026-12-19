using System.Globalization;
using System.Text.Json;
using YGOProSharp.Contracts.Cards;

namespace YGOProSharp.Data.Catalog;

public enum CardSearchStatus
{
    Success = 0,
    SnapshotChanged = 1,
    InvalidCursor = 2,
}

public sealed record CardSearchResult(
    CardSearchStatus Status,
    string SnapshotId,
    IReadOnlyList<CardSummaryDto> Items,
    string? NextCursor);

/// <summary>
/// 绑定不可变快照的公开卡库只读检索引擎。
/// 游标内嵌规范化查询词与快照 ID，热重载导致快照切换时明确返回 SnapshotChanged（对应 HTTP 409）。
/// </summary>
public static class CardCatalogSearch
{
    public const int DefaultLimit = 30;
    public const int MaxLimit = 100;

    public static CardSearchResult Execute(
        CardCatalogSnapshot snapshot,
        string? rawQuery,
        int limit = DefaultLimit,
        string? cursor = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        int clampedLimit = Math.Clamp(limit <= 0 ? DefaultLimit : limit, 1, MaxLimit);
        string normalizedQuery = NormalizeQuery(rawQuery);

        int? cursorScore = null;
        uint? cursorCode = null;
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            if (!TryDecodeCursor(cursor, out string? cursorSnapshotId, out string? cursorQuery, out int decodedScore, out uint decodedCode))
            {
                return new CardSearchResult(CardSearchStatus.InvalidCursor, snapshot.SnapshotId, [], null);
            }

            if (!string.Equals(cursorSnapshotId, snapshot.SnapshotId, StringComparison.Ordinal))
            {
                return new CardSearchResult(CardSearchStatus.SnapshotChanged, snapshot.SnapshotId, [], null);
            }

            if (!string.Equals(cursorQuery, normalizedQuery, StringComparison.Ordinal))
            {
                return new CardSearchResult(CardSearchStatus.InvalidCursor, snapshot.SnapshotId, [], null);
            }

            cursorScore = decodedScore;
            cursorCode = decodedCode;
        }

        bool hasNumericCode = uint.TryParse(normalizedQuery, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint parsedCode);
        var matches = new List<(int Score, CardDefinition Card)>();

        foreach (CardDefinition card in snapshot.AllCards)
        {
            int score = ScoreCard(card, normalizedQuery, hasNumericCode, parsedCode);
            if (score < 0)
            {
                continue;
            }

            matches.Add((score, card));
        }

        matches.Sort(static (a, b) =>
        {
            int scoreCmp = b.Score.CompareTo(a.Score);
            return scoreCmp != 0 ? scoreCmp : a.Card.Code.CompareTo(b.Card.Code);
        });

        var pageItems = new List<CardSummaryDto>(clampedLimit);
        int lastScore = 0;
        uint lastCode = 0;
        bool hasMore = false;

        for (int i = 0; i < matches.Count; i++)
        {
            var (score, card) = matches[i];
            if (cursorScore is int cs && cursorCode is uint cc)
            {
                if (score > cs || (score == cs && card.Code <= cc))
                {
                    continue;
                }
            }

            if (pageItems.Count == clampedLimit)
            {
                hasMore = true;
                break;
            }

            pageItems.Add(CardDisplayFormatter.ToSummary(card));
            lastScore = score;
            lastCode = card.Code;
        }

        string? nextCursor = hasMore
            ? EncodeCursor(snapshot.SnapshotId, normalizedQuery, lastScore, lastCode)
            : null;

        return new CardSearchResult(CardSearchStatus.Success, snapshot.SnapshotId, pageItems, nextCursor);
    }

    private static int ScoreCard(CardDefinition card, string query, bool hasNumericCode, uint parsedCode)
    {
        if (query.Length == 0)
        {
            return 0;
        }

        if (hasNumericCode && card.Code == parsedCode)
        {
            return 1000;
        }

        if (card.Name.Equals(query, StringComparison.OrdinalIgnoreCase))
        {
            return 800;
        }

        if (card.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase))
        {
            return 600;
        }

        if (card.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            return 400;
        }

        if (hasNumericCode && card.Code.ToString(CultureInfo.InvariantCulture).Contains(query, StringComparison.Ordinal))
        {
            return 300;
        }

        string typeLabel = CardDisplayFormatter.FormatTypeLabel(card);
        if (typeLabel.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            return 200;
        }

        if (card.Description.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            return 100;
        }

        return -1;
    }

    private static string NormalizeQuery(string? raw) =>
        string.IsNullOrWhiteSpace(raw) ? string.Empty : raw.Trim();

    private static string EncodeCursor(string snapshotId, string query, int lastScore, uint lastCode)
    {
        byte[] jsonBytes = JsonSerializer.SerializeToUtf8Bytes(new CursorPayload(snapshotId, lastScore, lastCode, query));
        return Convert.ToBase64String(jsonBytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static bool TryDecodeCursor(
        string cursor,
        out string? snapshotId,
        out string? query,
        out int lastScore,
        out uint lastCode)
    {
        snapshotId = null;
        query = null;
        lastScore = 0;
        lastCode = 0;

        try
        {
            string padded = cursor.Replace('-', '+').Replace('_', '/');
            int mod = padded.Length % 4;
            if (mod == 2) padded += "==";
            else if (mod == 3) padded += "=";
            else if (mod == 1) return false;

            byte[] rawBytes = Convert.FromBase64String(padded);
            CursorPayload? parsed = JsonSerializer.Deserialize<CursorPayload>(rawBytes);
            if (parsed is not { } payload || string.IsNullOrWhiteSpace(payload.S) || payload.Q is null)
            {
                return false;
            }

            snapshotId = payload.S;
            lastScore = payload.R;
            lastCode = payload.C;
            query = payload.Q;
            return true;
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return false;
        }
    }

    private readonly record struct CursorPayload(string S, int R, uint C, string Q);
}
