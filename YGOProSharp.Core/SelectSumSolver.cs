namespace YGOProSharp.Core;

/// <summary>
/// <c>MSG_SELECT_SUM</c> 双候选数值条目（同调/仪式/连接素材常见：单张卡可在 <see cref="Value1"/> 与可选 <see cref="Value2"/> 间二选一）。
/// </summary>
public readonly record struct SelectSumCandidate(int Id, int Value1, int Value2 = 0)
{
    public static SelectSumCandidate FromPackedOpParam(int id, uint opParam)
    {
        int v1 = (int)(opParam & 0xFFFFU);
        int v2 = (int)((opParam >> 16) & 0xFFFFU);
        return new SelectSumCandidate(id, v1, v2);
    }
}

public enum SelectSumMode
{
    /// <summary>总和必须精确等于目标值（例如同调召唤星数求和）。</summary>
    Exact = 0,
    /// <summary>最小超额模式：总和大于等于目标值，且移除任意一张已选卡后总和严格小于目标值（例如仪式召唤）。</summary>
    MinimalOvershoot = 1
}

public sealed record SelectSumAnalysis(
    bool CanSubmitCurrent,
    bool HasAnyValidCompletion,
    IReadOnlyList<int> SelectableCandidateIds);

/// <summary>
/// 确定性 <c>MSG_SELECT_SUM</c> 组合合法性裁剪求解器（参考 EDOPro <c>CheckSelectSum</c> 机制 clean-room 实现）：
/// 支持双值素材（<c>lo16</c> / <c>hi16</c>）、必选素材集合以及精确/最小超额两种模式，
/// 返回当前是否已可直接提交，以及哪些剩余候选卡仍存在至少一条通往合法解的路径。
/// </summary>
public static class SelectSumSolver
{
    public static SelectSumAnalysis Analyze(
        int targetSum,
        int minCount,
        int maxCount,
        SelectSumMode mode,
        IReadOnlyList<SelectSumCandidate> mustSelect,
        IReadOnlyList<SelectSumCandidate> selected,
        IReadOnlyList<SelectSumCandidate> remaining)
    {
        ArgumentNullException.ThrowIfNull(mustSelect);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(remaining);

        if (targetSum <= 0)
            return new SelectSumAnalysis(false, false, []);

        int effectiveMin = Math.Max(0, minCount);
        int effectiveMax = maxCount <= 0 ? int.MaxValue : Math.Max(effectiveMin, maxCount);

        List<SelectSumCandidate> fixedCards = new(mustSelect.Count + selected.Count);
        fixedCards.AddRange(mustSelect);
        fixedCards.AddRange(selected);

        int currentOptionalCount = selected.Count;
        bool canSubmitCurrent = currentOptionalCount >= effectiveMin &&
                                currentOptionalCount <= effectiveMax &&
                                MatchesTarget(fixedCards, targetSum, mode);

        List<int> selectable = [];
        if (currentOptionalCount < effectiveMax)
        {
            for (int i = 0; i < remaining.Count; i++)
            {
                SelectSumCandidate candidate = remaining[i];
                List<SelectSumCandidate> withCandidate = new(fixedCards.Count + 1);
                withCandidate.AddRange(fixedCards);
                withCandidate.Add(candidate);

                List<SelectSumCandidate> rest = new(remaining.Count - 1);
                for (int j = 0; j < remaining.Count; j++)
                {
                    if (j != i)
                        rest.Add(remaining[j]);
                }

                if (CanComplete(withCandidate, rest, currentOptionalCount + 1, effectiveMin, effectiveMax, targetSum, mode))
                    selectable.Add(candidate.Id);
            }
        }

        bool hasAny = canSubmitCurrent || selectable.Count > 0;
        return new SelectSumAnalysis(canSubmitCurrent, hasAny, selectable);
    }

    /// <summary>检查一组卡是否存在合法取值组合满足精确或最小超额目标。</summary>
    public static bool MatchesTarget(IReadOnlyList<SelectSumCandidate> cards, int targetSum, SelectSumMode mode)
    {
        if (cards.Count == 0)
            return false;

        return mode == SelectSumMode.Exact
            ? CanHitExactSum(cards, 0, targetSum, new Dictionary<(int, int), bool>())
            : CanHitMinimalOvershoot(cards, 0, 0, int.MaxValue, targetSum, new Dictionary<(int, int, int), bool>());
    }

    private static bool CanComplete(
        List<SelectSumCandidate> chosen,
        List<SelectSumCandidate> pool,
        int optionalPicked,
        int minOptional,
        int maxOptional,
        int targetSum,
        SelectSumMode mode)
    {
        if (optionalPicked >= minOptional && optionalPicked <= maxOptional && MatchesTarget(chosen, targetSum, mode))
            return true;
        if (optionalPicked >= maxOptional || pool.Count == 0)
            return false;

        // 对固定部分计算最小可能和做快速剪枝
        int minFixedSum = 0;
        for (int i = 0; i < chosen.Count; i++)
            minFixedSum += MinPositive(chosen[i]);

        if (mode == SelectSumMode.Exact && minFixedSum >= targetSum)
            return false;

        return SearchExtensions(chosen, pool, 0, optionalPicked, minOptional, maxOptional, targetSum, mode, minFixedSum);
    }

    private static bool SearchExtensions(
        List<SelectSumCandidate> chosen,
        List<SelectSumCandidate> pool,
        int startIndex,
        int optionalPicked,
        int minOptional,
        int maxOptional,
        int targetSum,
        SelectSumMode mode,
        int minChosenSum)
    {
        if (optionalPicked >= minOptional && MatchesTarget(chosen, targetSum, mode))
            return true;
        if (optionalPicked >= maxOptional || startIndex >= pool.Count)
            return false;
        if (mode == SelectSumMode.Exact && minChosenSum >= targetSum)
            return false;

        // 若即使拿完剩余卡也凑不够 minOptional 则提前剪枝
        if (optionalPicked + (pool.Count - startIndex) < minOptional)
            return false;

        for (int i = startIndex; i < pool.Count; i++)
        {
            SelectSumCandidate next = pool[i];
            int nextMin = MinPositive(next);
            if (mode == SelectSumMode.Exact && minChosenSum + nextMin > targetSum)
                continue;

            chosen.Add(next);
            bool ok = SearchExtensions(chosen, pool, i + 1, optionalPicked + 1, minOptional, maxOptional, targetSum, mode, minChosenSum + nextMin);
            chosen.RemoveAt(chosen.Count - 1);
            if (ok)
                return true;
        }

        return false;
    }

    private static bool CanHitExactSum(IReadOnlyList<SelectSumCandidate> cards, int index, int remaining, Dictionary<(int, int), bool> memo)
    {
        if (remaining < 0)
            return false;
        if (index == cards.Count)
            return remaining == 0;

        (int, int) key = (index, remaining);
        if (memo.TryGetValue(key, out bool cached))
            return cached;

        SelectSumCandidate c = cards[index];
        bool ok = (c.Value1 > 0 && CanHitExactSum(cards, index + 1, remaining - c.Value1, memo)) ||
                  (c.Value2 > 0 && c.Value2 != c.Value1 && CanHitExactSum(cards, index + 1, remaining - c.Value2, memo));
        memo[key] = ok;
        return ok;
    }

    private static bool CanHitMinimalOvershoot(
        IReadOnlyList<SelectSumCandidate> cards,
        int index,
        int sum,
        int minPickedValue,
        int targetSum,
        Dictionary<(int, int, int), bool> memo)
    {
        if (index == cards.Count)
            return sum >= targetSum && minPickedValue != int.MaxValue && (sum - minPickedValue) < targetSum;

        // 若当前和减去当前最小值就已经 >= targetSum，后续再加正数只会更大，直接剪枝
        if (minPickedValue != int.MaxValue && sum - minPickedValue >= targetSum)
            return false;

        (int, int, int) key = (index, sum, minPickedValue);
        if (memo.TryGetValue(key, out bool cached))
            return cached;

        SelectSumCandidate c = cards[index];
        bool ok = false;
        if (c.Value1 > 0)
            ok = CanHitMinimalOvershoot(cards, index + 1, sum + c.Value1, Math.Min(minPickedValue, c.Value1), targetSum, memo);
        if (!ok && c.Value2 > 0 && c.Value2 != c.Value1)
            ok = CanHitMinimalOvershoot(cards, index + 1, sum + c.Value2, Math.Min(minPickedValue, c.Value2), targetSum, memo);

        memo[key] = ok;
        return ok;
    }

    private static int MinPositive(SelectSumCandidate c)
    {
        if (c.Value1 > 0 && c.Value2 > 0)
            return Math.Min(c.Value1, c.Value2);
        return Math.Max(c.Value1, c.Value2);
    }
}
