using Id = WindBot.Game.AI.DefaultExecutor._CardId;

namespace WindBot.Game.AI;

/// <summary>只在已知用途的询问中调整目标。顺序依据控制方和实体，不需要知道盖卡的卡号。</summary>
internal readonly struct FieldTargets
{
    internal bool Active { get; }

    private readonly Duel _negation;

    private FieldTargets(bool active, Duel negation = null)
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

    internal static FieldTargets For(GameAI ai, int hint)
    {
        if (ai.IsTag && hint == HintMsg.Disable)
            return new(true, ai.Duel);
        if (hint == HintMsg.Destroy)
            return new(true);

        // 通用取对象提示也可能是装备、强化或代价，不明用途时保留卡组决定。
        if (hint is not (0 or HintMsg.Select or HintMsg.Target or HintMsg.Faceup or HintMsg.Facedown))
            return default;
        int code = ai.Duel.GetCurrentSolvingChainInfo()?.ActivateId ?? ai.PendingEffectCode;
        if (ai.IsTag && TagInterruptions.TargetsMonster(code))
            return new(true, ai.Duel);
        return new(code is Id.MysticalSpaceTyphoon or Id.TwinTwisters or Id.GalaxyCyclone
            or Id.RaigekiBreak or Id.RingOfDestruction or Id.DogmatikaPunishment
            || ai.IsTag && code is Id.CosmicCyclone or Id.BookOfMoon);
    }

    internal int Priority(int controller, ClientCard card)
    {
        if (controller == 1)
            return _negation != null && TagInterruptions.Covered(_negation, card) ? 1 : 0;
        return TagCardSelection.Protected(card) ? 3 : 2;
    }

    internal IList<ClientCard> Choose(IList<ClientCard> cards, IList<ClientCard> selected, int min, bool cancelable)
    {
        if (selected.Count == 0 || selected.All(Preferred))
            return selected;

        // 同一优先级保留卡组的目标顺序，替换时只从本次合法候选中取，绝不补选额外的己方卡。
        var ordered = CardSelectionRules.Prefer(cards, selected);
        var ranked = ordered.OrderBy(Rank).ToList();
        int safe = ranked.TakeWhile(Preferred).Count();
        if (safe < min && cancelable)
            return [];
        int count = Math.Max(min, Math.Min(selected.Count, safe));
        return ranked.Take(count).ToList();
    }

    private bool Preferred(ClientCard card) => Rank(card) == 0;

    private int Rank(ClientCard card) => Priority(card.Controller, card);
}
