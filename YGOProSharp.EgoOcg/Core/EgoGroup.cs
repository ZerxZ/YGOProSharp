using System.Collections;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// EgoOcg 卡片集合（对应 ygopro-core / EDOPro 的 Group）。
/// </summary>
public sealed class EgoGroup : IEnumerable<EgoCard>
{
    private readonly List<EgoCard> _cards = new();
    private int _iteratorIndex;

    public EgoGroup()
    {
    }

    public EgoGroup(IEnumerable<EgoCard> cards)
    {
        foreach (EgoCard card in cards)
            AddCard(card);
    }

    public int Count => _cards.Count;

    public EgoCard this[int index] => _cards[index];

    public void AddCard(EgoCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (!_cards.Contains(card))
            _cards.Add(card);
    }

    public bool RemoveCard(EgoCard card) => _cards.Remove(card);

    public bool Contains(EgoCard card) => _cards.Contains(card);

    public void Clear()
    {
        _cards.Clear();
        _iteratorIndex = 0;
    }

    public EgoCard? GetFirst()
    {
        _iteratorIndex = 0;
        return _cards.Count > 0 ? _cards[0] : null;
    }

    public EgoCard? GetNext()
    {
        _iteratorIndex++;
        return _iteratorIndex < _cards.Count ? _cards[_iteratorIndex] : null;
    }

    public EgoGroup Filter(Func<EgoCard, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        EgoGroup result = new();
        for (int i = 0; i < _cards.Count; i++)
        {
            if (predicate(_cards[i]))
                result._cards.Add(_cards[i]);
        }
        return result;
    }

    public int FilterCount(Func<EgoCard, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        int count = 0;
        for (int i = 0; i < _cards.Count; i++)
        {
            if (predicate(_cards[i]))
                count++;
        }
        return count;
    }

    public bool IsExists(Func<EgoCard, bool> predicate, int minCount = 1, EgoCard? except = null)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        int found = 0;
        for (int i = 0; i < _cards.Count; i++)
        {
            EgoCard card = _cards[i];
            if (ReferenceEquals(card, except))
                continue;
            if (predicate(card) && ++found >= minCount)
                return true;
        }
        return false;
    }

    public void Merge(EgoGroup other)
    {
        ArgumentNullException.ThrowIfNull(other);
        for (int i = 0; i < other._cards.Count; i++)
            AddCard(other._cards[i]);
    }

    public void Sub(EgoGroup other)
    {
        ArgumentNullException.ThrowIfNull(other);
        for (int i = 0; i < other._cards.Count; i++)
            _cards.Remove(other._cards[i]);
    }

    public EgoGroup Clone() => new(_cards);

    public IEnumerator<EgoCard> GetEnumerator() => _cards.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
