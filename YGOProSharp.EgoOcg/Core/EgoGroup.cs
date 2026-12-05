using System.Collections;
using System.Numerics;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// EgoOcg 卡片集合（对应 ygopro-core / EDOPro 的 Group）。
/// </summary>
public sealed class EgoGroup : IEnumerable<EgoCard>
{
    private readonly List<EgoCard> _cards = new();
    private int _iteratorIndex;
    private bool _iteratorDirty = true;

    public EgoGroup()
    {
    }

    public EgoGroup(IEnumerable<EgoCard> cards)
    {
        foreach (EgoCard card in cards)
            AddCard(card);
    }

    public int Count => _cards.Count;

    public bool IsReadOnly { get; internal set; }

    public bool IsDeleted { get; internal set; }

    public int LuaRefId { get; internal set; }

    public EgoCard this[int index] => _cards[index];

    private void EnsureWritable()
    {
        if (IsReadOnly)
            throw new InvalidOperationException("Attempt to modify a read-only group.");
    }

    public void AddCard(EgoCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        EnsureWritable();
        _iteratorDirty = true;
        if (!_cards.Contains(card))
            _cards.Add(card);
    }

    public bool RemoveCard(EgoCard card)
    {
        EnsureWritable();
        _iteratorDirty = true;
        return _cards.Remove(card);
    }

    public bool Contains(EgoCard card) => _cards.Contains(card);

    public void Clear()
    {
        EnsureWritable();
        _cards.Clear();
        _iteratorIndex = 0;
        _iteratorDirty = true;
    }

    public EgoCard? GetFirst()
    {
        _iteratorDirty = false;
        _iteratorIndex = 0;
        return _cards.Count > 0 ? _cards[0] : null;
    }

    public EgoCard? GetNext()
    {
        if (_iteratorDirty)
            throw new InvalidOperationException("Called Group.GetNext without first calling Group.GetFirst.");
        if (_iteratorIndex >= _cards.Count)
            return null;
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
        EnsureWritable();
        _iteratorDirty = true;
        for (int i = 0; i < other._cards.Count; i++)
        {
            if (!_cards.Contains(other._cards[i]))
                _cards.Add(other._cards[i]);
        }
    }

    public void Sub(EgoGroup other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (ReferenceEquals(this, other))
            throw new InvalidOperationException("Attempting to remove a group from itself.");
        EnsureWritable();
        _iteratorDirty = true;
        for (int i = 0; i < other._cards.Count; i++)
            _cards.Remove(other._cards[i]);
    }

    public EgoGroup Clone() => new(_cards);

    /// <summary>原地按谓词筛选并保留满足条件的卡片，返回自身以支持链式调用（对齐 EDOPro <c>Group.Match</c>）。</summary>
    public EgoGroup Match(Func<EgoCard, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        EnsureWritable();
        _iteratorDirty = true;
        for (int i = _cards.Count - 1; i >= 0; i--)
        {
            if (!predicate(_cards[i]))
                _cards.RemoveAt(i);
        }
        _iteratorIndex = 0;
        return this;
    }

    /// <summary>单趟将集合拆分为（满足条件集合，剩余集合）（对齐 EDOPro <c>Group.Split</c>）。</summary>
    public (EgoGroup Matching, EgoGroup Remaining) Split(Func<EgoCard, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        EgoGroup matching = new();
        EgoGroup remaining = new();
        for (int i = 0; i < _cards.Count; i++)
        {
            if (predicate(_cards[i]))
                matching._cards.Add(_cards[i]);
            else
                remaining._cards.Add(_cards[i]);
        }
        return (matching, remaining);
    }

    /// <summary>判断本集合是否包含 <paramref name="subset"/> 中的全部卡片（对齐 EDOPro <c>Group.Includes</c>）。</summary>
    public bool Includes(EgoGroup subset)
    {
        ArgumentNullException.ThrowIfNull(subset);
        if (_cards.Count < subset._cards.Count)
            return false;
        for (int i = 0; i < subset._cards.Count; i++)
        {
            if (!_cards.Contains(subset._cards[i]))
                return false;
        }
        return true;
    }

    /// <summary>按 0 基索引只读读取指定位置的卡片，不修改原集合（严格对齐 EDOPro <c>libgroup.cpp:TakeatPos</c>）。</summary>
    public EgoCard? GetAt(int index) =>
        (uint)index < (uint)_cards.Count ? _cards[index] : null;

    /// <summary>按索引弹出并移除单张卡片（C# 宿主便捷方法）。</summary>
    public EgoCard? TakeAt(int index)
    {
        if ((uint)index >= (uint)_cards.Count)
            return null;
        EnsureWritable();
        _iteratorDirty = true;
        EgoCard card = _cards[index];
        _cards.RemoveAt(index);
        if (_iteratorIndex > index)
            _iteratorIndex--;
        return card;
    }

    /// <summary>统计去重类别数（对应 <c>Group.GetClassCount</c>）。</summary>
    public int GetClassCount<TKey>(Func<EgoCard, TKey> keySelector)
    {
        ArgumentNullException.ThrowIfNull(keySelector);
        HashSet<TKey> distinct = [];
        for (int i = 0; i < _cards.Count; i++)
            distinct.Add(keySelector(_cards[i]));
        return distinct.Count;
    }

    /// <summary>将每张卡的 64 位掩码按位或后统计置位比特数（对齐 EDOPro <c>Group.GetBinClassCount</c>）。</summary>
    public int GetBinClassCount(Func<EgoCard, ulong> bitSelector) => BitOperations.PopCount(GetBitwiseOr(bitSelector));

    /// <summary>计算集合内所有卡片 64 位属性的按位或（对齐 EDOPro <c>Group.GetBitwiseOr</c>）。</summary>
    public ulong GetBitwiseOr(Func<EgoCard, ulong> bitSelector)
    {
        ArgumentNullException.ThrowIfNull(bitSelector);
        ulong acc = 0UL;
        for (int i = 0; i < _cards.Count; i++)
            acc |= bitSelector(_cards[i]);
        return acc;
    }

    /// <summary>计算集合内所有卡片 64 位属性的按位与（严格对齐 EDOPro <c>libgroup.cpp:GetBitwiseAnd</c>，空集合起始值为 <see cref="ulong.MaxValue"/>）。</summary>
    public ulong GetBitwiseAnd(Func<EgoCard, ulong> bitSelector)
    {
        ArgumentNullException.ThrowIfNull(bitSelector);
        ulong acc = ulong.MaxValue;
        for (int i = 0; i < _cards.Count; i++)
            acc &= bitSelector(_cards[i]);
        return acc;
    }

    /// <summary>
    /// 精确求和子集检查（对齐 EDOPro 2-boolean <c>Group.CheckWithSumEqual</c>）：
    /// 返回 <c>(Found, ShouldContinue)</c>，其中 <c>ShouldContinue</c> 为 <c>false</c> 时表示已超界可提前剪枝。
    /// </summary>
    public (bool Found, bool ShouldContinue) CheckWithSumEqual(
        Func<EgoCard, (int Val1, int Val2)> valueSelector,
        int targetSum,
        int minCount = 1,
        int maxCount = 99,
        IEnumerable<EgoCard>? mustUse = null)
    {
        ArgumentNullException.ThrowIfNull(valueSelector);
        if (targetSum <= 0)
            return (false, false);

        List<EgoCard> forced = mustUse is null ? [] : [.. mustUse.Distinct()];
        List<EgoCard> optional = [];
        for (int i = 0; i < _cards.Count; i++)
        {
            if (!forced.Contains(_cards[i]))
                optional.Add(_cards[i]);
        }

        int effMin = Math.Max(0, minCount);
        int effMax = Math.Max(effMin, maxCount);

        int forcedMinSum = 0;
        List<(int V1, int V2)> forcedVals = new(forced.Count);
        for (int i = 0; i < forced.Count; i++)
        {
            (int v1, int v2) = valueSelector(forced[i]);
            forcedVals.Add((v1, v2));
            forcedMinSum += MinPositive(v1, v2);
        }

        // 若必选卡的最小可能和已经超过目标值，任何扩展都无解 -> 通知上层停止搜索
        if (forcedMinSum > targetSum)
            return (false, false);

        List<(int V1, int V2)> optionalVals = new(optional.Count);
        for (int i = 0; i < optional.Count; i++)
            optionalVals.Add(valueSelector(optional[i]));

        List<(int V1, int V2)> chosen = [.. forcedVals];
        bool found = SearchExactSum(chosen, optionalVals, 0, forced.Count, effMin, effMax, targetSum, forcedMinSum);
        return (found, forcedMinSum < targetSum);
    }

    /// <summary>
    /// 最小超额求和子集检查（对齐 EDOPro 2-boolean <c>Group.CheckWithSumGreater</c>）：
    /// 总和需大于等于 <paramref name="targetSum"/> 且去除任意单张卡后严格小于 <paramref name="targetSum"/>。
    /// </summary>
    public (bool Found, bool ShouldContinue) CheckWithSumGreater(
        Func<EgoCard, (int Val1, int Val2)> valueSelector,
        int targetSum,
        IEnumerable<EgoCard>? mustUse = null)
    {
        ArgumentNullException.ThrowIfNull(valueSelector);
        if (targetSum <= 0)
            return (false, false);

        List<EgoCard> forced = mustUse is null ? [] : [.. mustUse.Distinct()];
        List<EgoCard> optional = [];
        for (int i = 0; i < _cards.Count; i++)
        {
            if (!forced.Contains(_cards[i]))
                optional.Add(_cards[i]);
        }

        List<(int V1, int V2)> forcedVals = new(forced.Count);
        int forcedMinSum = 0;
        int forcedSmallest = int.MaxValue;
        for (int i = 0; i < forced.Count; i++)
        {
            (int v1, int v2) = valueSelector(forced[i]);
            forcedVals.Add((v1, v2));
            int mp = MinPositive(v1, v2);
            forcedMinSum += mp;
            if (mp > 0 && mp < forcedSmallest)
                forcedSmallest = mp;
        }

        bool forcedAlreadyOvershot = forcedSmallest != int.MaxValue && forcedMinSum - forcedSmallest >= targetSum;
        if (forcedAlreadyOvershot)
            return (false, false);

        List<(int V1, int V2)> optionalVals = new(optional.Count);
        for (int i = 0; i < optional.Count; i++)
            optionalVals.Add(valueSelector(optional[i]));

        List<(int V1, int V2)> chosen = [.. forcedVals];
        bool found = SearchMinimalOvershoot(chosen, optionalVals, 0, targetSum);
        bool canContinue = forcedMinSum < targetSum;
        return (found, canContinue);
    }

    private static bool SearchExactSum(
        List<(int V1, int V2)> chosen,
        List<(int V1, int V2)> optional,
        int startIndex,
        int pickedCount,
        int minCount,
        int maxCount,
        int targetSum,
        int minSumSoFar)
    {
        if (pickedCount >= minCount && CanHitExact(chosen, 0, targetSum))
            return true;
        if (pickedCount >= maxCount || startIndex >= optional.Count || minSumSoFar >= targetSum)
            return false;

        for (int i = startIndex; i < optional.Count; i++)
        {
            (int v1, int v2) = optional[i];
            int mp = MinPositive(v1, v2);
            if (mp <= 0 || minSumSoFar + mp > targetSum)
                continue;
            chosen.Add((v1, v2));
            if (SearchExactSum(chosen, optional, i + 1, pickedCount + 1, minCount, maxCount, targetSum, minSumSoFar + mp))
                return true;
            chosen.RemoveAt(chosen.Count - 1);
        }
        return false;
    }

    private static bool CanHitExact(List<(int V1, int V2)> vals, int idx, int rem)
    {
        if (rem < 0)
            return false;
        if (idx == vals.Count)
            return rem == 0;
        (int v1, int v2) = vals[idx];
        return (v1 > 0 && CanHitExact(vals, idx + 1, rem - v1)) ||
               (v2 > 0 && v2 != v1 && CanHitExact(vals, idx + 1, rem - v2));
    }

    private static bool SearchMinimalOvershoot(
        List<(int V1, int V2)> chosen,
        List<(int V1, int V2)> optional,
        int startIndex,
        int targetSum)
    {
        if (chosen.Count > 0 && CanHitOvershoot(chosen, 0, 0, int.MaxValue, targetSum))
            return true;
        if (startIndex >= optional.Count)
            return false;

        for (int i = startIndex; i < optional.Count; i++)
        {
            (int v1, int v2) = optional[i];
            if (MinPositive(v1, v2) <= 0)
                continue;
            chosen.Add((v1, v2));
            if (SearchMinimalOvershoot(chosen, optional, i + 1, targetSum))
                return true;
            chosen.RemoveAt(chosen.Count - 1);
        }
        return false;
    }

    private static bool CanHitOvershoot(List<(int V1, int V2)> vals, int idx, int sum, int minVal, int targetSum)
    {
        if (idx == vals.Count)
            return sum >= targetSum && minVal != int.MaxValue && (sum - minVal) < targetSum;
        if (minVal != int.MaxValue && sum - minVal >= targetSum)
            return false;
        (int v1, int v2) = vals[idx];
        return (v1 > 0 && CanHitOvershoot(vals, idx + 1, sum + v1, Math.Min(minVal, v1), targetSum)) ||
               (v2 > 0 && v2 != v1 && CanHitOvershoot(vals, idx + 1, sum + v2, Math.Min(minVal, v2), targetSum));
    }

    private static int MinPositive(int v1, int v2) =>
        v1 > 0 && v2 > 0 ? Math.Min(v1, v2) : Math.Max(v1, v2);

    public IEnumerator<EgoCard> GetEnumerator() => _cards.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
