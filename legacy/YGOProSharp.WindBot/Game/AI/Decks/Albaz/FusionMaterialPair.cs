namespace WindBot.Game.AI.Decks;

/// <summary>只探测两张素材的组合。调用者确认融合目标后才记录实际选中的素材。</summary>
internal static class FusionMaterialPair
{
    // 有必选候选时优先遍历该组，否则每对只检查一次。两张素材可交换角色，但不能重复使用同一张。
    public static List<ClientCard> Find(
        List<ClientCard> candidates, List<ClientCard> required,
        Func<ClientCard, bool> first, Func<ClientCard, bool> second,
        Func<ClientCard, ClientCard, bool> accept)
    {
        bool needsRequired = required is { Count: > 0 };
        var pool = needsRequired ? required : candidates;
        for (int i = 0; i < pool.Count; ++i)
        {
            var a = pool[i];
            bool aFirst = first(a);
            bool aSecond = second(a);
            if (!aFirst && !aSecond) continue;

            for (int j = needsRequired ? 0 : i + 1; j < candidates.Count; ++j)
            {
                var b = candidates[j];
                if (ReferenceEquals(a, b)) continue;
                if (!(aFirst && second(b)) && !(aSecond && first(b))) continue;
                if (accept == null || accept(a, b)) return [a, b];
            }
        }
        return [];
    }
}
