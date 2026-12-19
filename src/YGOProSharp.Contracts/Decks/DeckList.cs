namespace YGOProSharp.Contracts.Decks;

/// <summary>
/// 不可变卡组清单模型。保持纯粹领域模型职责，不耦合 SQLite、文件系统或网络协议。
/// </summary>
public sealed record DeckList(
    string Id,
    string Name,
    IReadOnlyList<uint> Main,
    IReadOnlyList<uint> Extra,
    IReadOnlyList<uint> Side)
{
    public const int StandardMinMain = 40;
    public const int StandardMaxMain = 60;
    public const int StandardMaxExtra = 15;
    public const int StandardMaxSide = 15;
    public const int StandardMaxCopiesPerCard = 3;

    public bool IsStandardDuelSize() =>
        Main.Count is >= StandardMinMain and <= StandardMaxMain &&
        Extra.Count <= StandardMaxExtra &&
        Side.Count <= StandardMaxSide;

    /// <summary>
    /// 按同名基准卡号（CanonicalCode 解析器可选）校验全卡组同名上限。
    /// </summary>
    public bool HasValidCopyCounts(Func<uint, uint>? canonicalCodeResolver = null, int maxCopies = StandardMaxCopiesPerCard)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCopies, 1);
        var counts = new Dictionary<uint, int>();
        return Accumulate(Main, counts, canonicalCodeResolver, maxCopies)
            && Accumulate(Extra, counts, canonicalCodeResolver, maxCopies)
            && Accumulate(Side, counts, canonicalCodeResolver, maxCopies);
    }

    private static bool Accumulate(
        IReadOnlyList<uint> section,
        Dictionary<uint, int> counts,
        Func<uint, uint>? resolver,
        int maxCopies)
    {
        for (int i = 0; i < section.Count; i++)
        {
            uint raw = section[i];
            if (raw == 0)
            {
                return false;
            }

            uint key = resolver is not null ? resolver(raw) : raw;
            int next = counts.TryGetValue(key, out int existing) ? existing + 1 : 1;
            if (next > maxCopies)
            {
                return false;
            }

            counts[key] = next;
        }

        return true;
    }
}
