using System.Collections.Frozen;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Engines;

namespace YGOProSharp.Data.Catalog;

/// <summary>
/// 不可变卡片目录快照。进行中的对局固定持有开局时刻快照，避免 DIY 热重载污染局中状态。
/// </summary>
public sealed class CardCatalogSnapshot : IDuelCardProvider
{
    public static CardCatalogSnapshot Empty { get; } = new([], version: 0);

    private readonly FrozenDictionary<uint, CardDefinition> _byCode;
    private readonly CardDefinition[] _sortedByCode;

    public CardCatalogSnapshot(IEnumerable<CardDefinition> cards, long version = 1)
    {
        ArgumentNullException.ThrowIfNull(cards);
        var map = new Dictionary<uint, CardDefinition>();
        foreach (CardDefinition card in cards)
        {
            map[card.Code] = card;
        }

        _byCode = map.ToFrozenDictionary();
        _sortedByCode = map.Values.OrderBy(c => c.Code).ToArray();
        Version = version;
        SnapshotId = $"assets-{version}";
    }

    public long Version { get; }
    public string SnapshotId { get; }
    public int Count => _byCode.Count;
    public IReadOnlyList<CardDefinition> AllCards => _sortedByCode;

    public CardDefinition? TryGetCard(uint code) =>
        _byCode.TryGetValue(code, out CardDefinition? card) ? card : null;

    public IEnumerable<CardDefinition> EnumerateKnownCards() => _sortedByCode;
}

/// <summary>原子无锁卡片快照容器，供大厅与热重载管道无锁切换最新卡库。</summary>
public sealed class CardCatalogStore
{
    private CardCatalogSnapshot _current = CardCatalogSnapshot.Empty;

    public CardCatalogSnapshot Current => Volatile.Read(ref _current);

    public CardCatalogSnapshot Swap(CardCatalogSnapshot next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return Interlocked.Exchange(ref _current, next);
    }
}
