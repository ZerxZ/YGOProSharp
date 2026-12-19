namespace WindBot.Game.AI;

/// <summary>一次询问只按公开场面排一次序。首答、技能和重试都使用原包下标。</summary>
internal readonly struct FieldTargets
{
    internal bool Active => Order != null;
    internal int[] Order { get; }
    internal int SafeCount { get; }
    private readonly int[] _ranks;

    internal FieldTargets(IList<ClientCard> cards, Duel negation = null)
    {
        var active = negation == null ? null : ChainInterruptions.ActiveMonster(negation);
        var ranks = cards.Select(card => Rank(card, negation)).ToArray();
        _ranks = ranks;
        SafeCount = ranks.Count(rank => rank == 0);
        Order = Enumerable.Range(0, cards.Count)
            .OrderBy(i => ranks[i])
            .ThenByDescending(i => cards[i] == active)
            .ThenByDescending(i => Threat(cards[i]))
            .ThenBy(i => ranks[i] >= 2 ? ResourceSelection.KeepValue(cards[i]) : default)
            .ToArray();
    }

    private static int Rank(ClientCard card, Duel negation)
    {
        if (card.Controller == 1)
            return negation != null && ChainInterruptions.Covered(negation, card) ? 1 : 0;
        return TagCardSelection.Protected(card) ? 3 : 2;
    }

    // 仅为未指定的目标排优先级。匿名、里侧或已无效的卡不享受封锁卡加权。
    private static (int Importance, int Attack) Threat(ClientCard card)
    {
        if (card.Controller != 1 || !card.IsOnField() || !card.IsFaceup() || card.Id <= 0)
            return default;

        bool monster = card.Location == CardLocation.MonsterZone;
        int attack = monster ? Math.Max(0, card.Attack) : 0;
        if (!card.IsDisabled() && card.IsFloodgate())
            return (3, attack);
        if (monster && card.IsMonsterShouldBeDisabledBeforeItUseEffect())
            return (2, attack);
        if (!monster && !card.IsDisabled() && card.HasType(CardType.Continuous | CardType.Field))
            return (1, 0);
        return (0, attack);
    }

    internal IList<ClientCard> Choose(IList<ClientCard> cards, IList<ClientCard> selected, int min, bool cancelable,
        bool optionalDestroy = false)
    {
        // null 表示卡组没给意见，空列表表示主动放弃。
        if (SafeCount < min && cancelable)
            return [];
        int wanted = selected?.Count ?? (optionalDestroy ? 1 : 0);
        int count = Math.Max(min, Math.Min(wanted, SafeCount));
        if (selected == null)
            return Order.Take(count).Select(i => cards[i]).ToList();

        // 卡组预选优先于同档的通用评分，不能把己方卡提前到对方目标之前。
        var ranks = _ranks;
        var preferred = selected.Select(cards.IndexOf).Where(i => i >= 0).ToArray();
        if (preferred.Length == selected.Count && preferred.All(i => ranks[i] == 0))
            return selected;
        return Order.GroupBy(i => ranks[i])
            .SelectMany(group => preferred.Where(i => ranks[i] == group.Key).Union(group))
            .Take(count).Select(i => cards[i]).ToList();
    }
}
