namespace WindBot.Game.AI;

/// <summary>按候选下标组合连接素材。卡号相同的不同卡片可分别使用。</summary>
internal static class LinkMaterialSearch
{
    internal static bool CanMakeRating(IList<ClientCard> materials, int rating)
    {
        if (materials == null || materials.Count == 0 || materials.Count > rating)
            return false;

        for (int i = 0; i < materials.Count; i++)
            if (materials[i] == null || materials.IndexOf(materials[i]) != i)
                return false;

        return ReachesRating(materials, rating);
    }

    // 每张至少算 1。连接怪兽可以额外贡献 LinkCount - 1，不能任取中间的数值。
    private static bool ReachesRating(IList<ClientCard> group, int rating)
    {
        int needed = rating - group.Count;
        if (needed == 0)
            return true;
        if (needed >= 64)
            return ReachesLargeRating(group, needed);

        ulong reachable = 1;
        for (int i = 0; i < group.Count; i++)
        {
            int extra = Contribution(group[i]) - 1;
            if (extra > 0 && extra <= needed)
                reachable |= reachable << extra;
        }
        return (reachable & (1UL << needed)) != 0;
    }

    // 自定义卡的连接值可能超过位集宽度，只存实际可达的和。
    private static bool ReachesLargeRating(IList<ClientCard> group, int needed)
    {
        HashSet<int> reachable = [0];
        foreach (var card in group)
        {
            int extra = Contribution(card) - 1;
            if (extra == 0 || extra > needed)
                continue;
            foreach (int previous in reachable.ToArray())
                if (previous <= needed - extra)
                    reachable.Add(previous + extra);
            if (reachable.Contains(needed))
                return true;
        }
        return false;
    }

    private static int Contribution(ClientCard card) =>
        card.HasType(CardType.Link) ? Math.Max(1, card.LinkCount) : 1;

    internal static IEnumerable<List<ClientCard>> Enumerate(IList<ClientCard> candidateMaterials, int linkRating,
        int minCount, int maxCount = 0, Func<ClientCard, bool> materialFilter = null)
    {
        if (candidateMaterials == null || minCount <= 0 || linkRating < minCount)
            yield break;

        var pool = candidateMaterials.Where(card => card != null && (materialFilter == null || materialFilter(card)))
            .Distinct().ToList();
        int limit = Math.Min(pool.Count, maxCount > 0 ? Math.Min(maxCount, linkRating) : linkRating);
        if (limit < minCount)
            yield break;

        // 每个前缀的最大贡献用于跳过即使全选也不够的分支。
        var capacity = new long[pool.Count + 1];
        int largest = 1;
        for (int i = 0; i < pool.Count; i++)
        {
            int value = Contribution(pool[i]);
            capacity[i + 1] = capacity[i] + value;
            largest = Math.Max(largest, value);
        }
        minCount = Math.Max(minCount, 1 + (linkRating - 1) / largest);
        if (minCount > limit)
            yield break;

        // 先枚举组内最大下标，再依次选择更小的下标，沿用旧掩码升序的优先级。
        // 深度只取决于允许的素材数量，不再把候选下标压进一个 int。
        var chosen = new List<ClientCard>(limit);
        foreach (var group in Search(pool.Count, 0))
            yield return group;

        IEnumerable<List<ClientCard>> Search(int end, long possible)
        {
            if (chosen.Count >= minCount && possible >= linkRating && ReachesRating(chosen, linkRating))
            {
                var result = new List<ClientCard>(chosen);
                result.Reverse();
                yield return result;
            }

            if (chosen.Count == limit || chosen.Count + end < minCount || possible + capacity[end] < linkRating)
                yield break;
            for (int i = Math.Max(0, minCount - chosen.Count - 1); i < end; i++)
            {
                if (possible + capacity[i + 1] < linkRating)
                    continue;
                chosen.Add(pool[i]);
                foreach (var group in Search(i, possible + Contribution(pool[i])))
                    yield return group;
                chosen.RemoveAt(chosen.Count - 1);
            }
        }
    }
}
