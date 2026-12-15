using Id = WindBot.Game.AI.DefaultExecutor._CardId;

namespace WindBot.Game.AI;

/// <summary>只在已知用途的询问中调整目标。顺序依据控制方和实体，不需要知道盖卡的卡号。</summary>
internal readonly struct FieldTargets
{
    internal bool Active { get; }

    private readonly Duel _negation;

    internal FieldTargets(bool active, Duel negation = null)
    {
        Active = active;
        _negation = negation;
    }

    internal static bool HasOneSidedAlternative(ClientField field, ClientCard card, IList<ClientCard> offered) =>
        card?.Id switch
        {
            Id.DarkHole => field.MonsterZone?.Any(c => c != null) == true
                && offered.Any(c => c?.Id == Id.Raigeki),
            Id.HeavyStorm => field.SpellZone?.Any(c => c != null && c != card) == true
                && offered.Any(c => c?.Id == Id.HarpiesFeatherDuster),
            _ => false
        };

    private int Rank(ClientCard card)
    {
        if (card.Controller == 1)
            return _negation != null && ChainInterruptions.Covered(_negation, card) ? 1 : 0;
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

    internal int[] Order(IList<ClientCard> cards, out int safe, IList<ClientCard> selected = null)
    {
        int Preference(int i) => selected?.IndexOf(cards[i]) is int index && index >= 0 ? index : int.MaxValue;
        var policy = this;
        var active = _negation == null ? null : ChainInterruptions.ActiveMonster(_negation);
        var order = Enumerable.Range(0, cards.Count)
            .OrderBy(i => policy.Rank(cards[i]))
            .ThenBy(Preference)
            .ThenByDescending(i => cards[i] == active)
            .ThenByDescending(i => Threat(cards[i]))
            .ToArray();
        safe = order.TakeWhile(i => policy.Rank(cards[i]) == 0).Count();
        return order;
    }

    internal IList<ClientCard> Choose(IList<ClientCard> cards, IList<ClientCard> selected, int min, bool cancelable,
        bool optionalDestroy = false)
    {
        // null 表示卡组没给意见，空列表表示主动放弃。
        if (selected != null && selected.All(Preferred))
            return selected;
        var order = Order(cards, out int safe, selected);
        if (safe < min && cancelable)
            return [];
        int wanted = selected?.Count ?? (optionalDestroy ? 1 : 0);
        int count = Math.Max(min, Math.Min(wanted, safe));
        return order.Take(count).Select(i => cards[i]).ToList();
    }

    private bool Preferred(ClientCard card) => Rank(card) == 0;
}
