using System.Collections.Immutable;

namespace WindBot.Game;

/// <summary>仅跟踪本席位的卡号和剩余张数，不记录牌序。异画关系在拿到卡片资料时保存。</summary>
internal sealed class DeckTracker
{
    private readonly Dictionary<int, int> _counts = [];
    private readonly Dictionary<int, int> _alternateArt = [];
    private ImmutableDictionary<int, int> _snapshot;
    private bool _reliable = true;

    internal int Total { get; private set; }

    internal DeckTracker(IEnumerable<NamedCard> cards)
    {
        foreach (var card in cards)
            Add(card.Id, card);
    }

    internal bool IsSynchronized(int actualCount) => _reliable && Total == actualCount;

    internal void ValidateCount(int actualCount)
    {
        if (_reliable && Total != actualCount)
            Logger.WriteErrorLine($"WindBot 牌堆张数不同步，记录 {Total}，实际 {actualCount}。");
    }

    internal ImmutableDictionary<int, int> Snapshot() => _snapshot ??= _counts.ToImmutableDictionary();

    internal int Count(int id)
    {
        int count = _counts.GetValueOrDefault(id);
        foreach (var (art, original) in _alternateArt)
            if (original == id)
                count += _counts.GetValueOrDefault(art);
        return count;
    }

    internal int Count(IList<int> ids)
    {
        // 按牌堆中的实体卡号计数，调用方同时传入异画及原卡时也只累加一次。
        int count = 0;
        foreach (var (id, copies) in _counts)
            if (ids.Contains(id) || _alternateArt.TryGetValue(id, out int original) && ids.Contains(original))
                count += copies;
        return count;
    }

    internal void Add(int id, NamedCard data)
    {
        if (id <= 0)
        {
            Invalidate("未知卡片进入牌堆");
            return;
        }
        if (data != null && id != data.Alias && NamedCard.IsAltartAlias(id, data.Alias))
            _alternateArt[id] = data.Alias;
        _counts[id] = _counts.GetValueOrDefault(id) + 1;
        Total++;
        _snapshot = null;
    }

    internal void Remove(int id)
    {
        if (!_counts.TryGetValue(id, out int count))
        {
            Invalidate("未知或未登记的卡片离开牌堆");
            return;
        }
        if (count == 1)
            _counts.Remove(id);
        else
            _counts[id] = count - 1;
        Total--;
        _snapshot = null;
    }

    internal void Replace(IEnumerable<ClientCard> cards)
    {
        _counts.Clear();
        Total = 0;
        _snapshot = null;
        _reliable = true;
        foreach (var card in cards)
            Add(card?.Id ?? 0, card?.Data);
    }

    private void Invalidate(string reason)
    {
        if (_reliable)
            Logger.WriteErrorLine($"WindBot 牌堆计数失效：{reason}。");
        _reliable = false;
        _snapshot = null;
    }
}
