using System.Collections.Immutable;
using WindBot.Game.AI;
using YGOProSharp.Core;

namespace WindBot.Game;

public partial class GameAI
{
    internal void SkipSelection() => _skills?.SkipSelection();

    internal ImmutableArray<int>? SelectSumWithSkills(ClassicSumPrompt prompt, int hint)
    {
        if (_skills == null || IsTag)
            return null;
        if (Selections.HasCardsFor(hint))
        {
            _skills.SkipSelection();
            return null;
        }
        return _skills.SelectSum(prompt, hint);
    }

    internal ImmutableArray<int>? SelectWithSkills(ClassicCardPrompt prompt, int hint, bool stepwise)
    {
        if (_skills == null || IsTag)
            return null;
        if (Selections.HasCardsFor(hint)
            || hint == HintMsg.AttackTarget && _attacks.HasPending
            || hint == HintMsg.SpSummon && _selectingPendulumSummon && Summons.Materials == null)
        {
            if (hint == HintMsg.AttackTarget)
                Battles.Reset();
            _skills.SkipSelection();
            return null;
        }
        if (hint == HintMsg.AttackTarget && !stepwise
            && Battles.PickTarget(prompt, _attacks.Rejected) is { } target)
            return target;
        return _skills.SelectCards(prompt, hint, stepwise);
    }

    public IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        => SelectCards(cards, min, max, hint, cancelable, EffectIntent.Targets(this, hint, cards));

    internal IList<ClientCard> SelectCards(IList<ClientCard> cards, int min, int max, int hint, bool cancelable,
        FieldTargets targets, IList<ClientCard> fallback = null, bool finishable = false)
    {
        bool protect = ShouldProtectCards(hint);
        bool materials = !finishable && SelectingTagMaterials(hint);
        if (materials && TagSummons.MustChoose)
            cancelable = false;
        fallback ??= ResourceSelection.Order(cards, hint);
        var selected = ChooseCards(cards, min, max, hint, cancelable, fallback);
        if (targets.Active)
            return targets.Choose(cards, selected, min, cancelable,
                optionalDestroy: min == 0 && max > 0 && hint == HintMsg.Destroy);
        selected ??= fallback.Count >= min ? fallback.Take(min).ToList() : [];
        if (protect)
            selected = TagCardSelection.Protect(fallback, selected, min, cancelable, hint);
        // 逐张选材的 -1 也可以表示完成。只有取消召唤才需要跳过原来的动作。
        if (materials && cancelable && selected.Count == 0)
            CancelTagSummon();
        return selected;
    }

    internal bool ShouldProtectCards(int hint) => IsTag &&
        (TagCardSelection.CanHarm(hint) || hint == 0 && Selections.MaterialsFor(hint) != null);

    internal bool SelectingTagMaterials(int hint) => IsTag && TagSummons.HasPending &&
        (ResourceSelection.IsMaterial(hint) || hint == 0 && Selections.MaterialsFor(hint) != null);

    private IList<ClientCard> ChooseCards(IList<ClientCard> cards, int min, int max, int hint, bool cancelable,
        IList<ClientCard> fallback)
    {
        // 每个回调可以独立过滤或重排列表。校验始终使用原始候选，即便回调取出选中项后将它移除。
        if (hint == HintMsg.SpSummon && _selectingPendulumSummon &&
            Accept(Executor.OnSelectPendulumSummon([.. cards], min, max)) is { } pendulum)
            return pendulum;

        if (hint == HintMsg.AttackTarget && min == 1 && max == 1
            && _attacks.SelectTarget(Executor, cards, cancelable) is { } target)
            return target;

        if (Accept(Executor.OnSelectCard([.. cards], min, max, hint, cancelable)) is { } chosen)
            return chosen;

        // 素材预选可跨多次询问复用，普通预选每次只取一组。
        if (Selections.MaterialsFor(hint) is { } preset)
            return preset.Select(fallback, min, max);

        if (hint is HintMsg.FusionMaterial or HintMsg.SynchroMaterial or HintMsg.XyzMaterial or HintMsg.LinkMaterial)
        {
            var selection = hint switch
            {
                HintMsg.FusionMaterial => Executor.OnSelectFusionMaterial([.. cards], min, max),
                HintMsg.SynchroMaterial => Executor.OnSelectSynchroMaterial([.. cards], [], 0, min, max),
                HintMsg.XyzMaterial => Executor.OnSelectXyzMaterial([.. cards], min, max),
                HintMsg.LinkMaterial => Executor.OnSelectLinkMaterial([.. cards], min, max),
                _ => null
            };
            if (Accept(selection) is { } materials)
                return materials;
        }

        return GetSelectedCards()?.Select(fallback, min, max);

        IList<ClientCard> Accept(IList<ClientCard> selection)
        {
            if (selection == null || CardSelectionRules.IsValid(selection, cards, min, max, cancelable))
                return selection;
            Logger.WriteErrorLine("Invalid card selection returned by executor, using default selection.");
            return null;
        }
    }

    public IList<ClientCard> OnSelectSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
        int sum, int min, int max, int hint, bool exactEqual)
    {
        var selected = ChooseSum(cards, mandatoryCards, sum, min, max, hint, exactEqual);
        if (!IsTag || !selected.Any(TagCardSelection.Protected))
            return selected;
        return TagCardSelection.Sum(cards, mandatoryCards, sum, min, max, exactEqual, selected) ?? selected;
    }

    private IList<ClientCard> ChooseSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
        int sum, int min, int max, int hint, bool exactEqual)
    {
        var selected = Executor.OnSelectSum([.. cards], [.. mandatoryCards], sum, min, max, hint, exactEqual);
        if (IsValidSumSelection(selected, cards, mandatoryCards, sum, min, max, exactEqual))
            return selected;

        if (hint is HintMsg.Release or HintMsg.SynchroMaterial)
        {
            if (Selections.MaterialsFor(hint) is { } preset)
                selected = preset.Select(cards, min, max);
            else if (hint == HintMsg.SynchroMaterial)
                selected = Executor.OnSelectSynchroMaterial([.. cards], [.. mandatoryCards], sum, min, max);
            else
                selected = Executor.OnSelectRitualTribute([.. cards], [.. mandatoryCards], sum, min, max, exactEqual);

            if (IsValidSumSelection(selected, cards, mandatoryCards, sum, min, max, exactEqual))
                return selected;
        }

        var ordered = CardSelectionRules.Prefer(ResourceSelection.Order(cards, hint), selected);
        return FindSumSelection(ordered, mandatoryCards, sum, min, max, exactEqual) ?? [];
    }

    public IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (IsTag && TagSummons.MustChoose)
            cancelable = false;
        var selected = ChooseTributes(cards, min, max, hint, cancelable);
        if (IsTag && selected.Any(TagCardSelection.Protected))
            selected = TagCardSelection.Tribute(cards, min, max, selected) ?? (cancelable ? [] : selected);
        if (IsTag && cancelable && selected.Count == 0)
            CancelTagSummon();
        return selected;
    }

    internal void CancelTagSummon()
    {
        if (TagSummons.TryCancel())
            Selections = default;
    }

    private IList<ClientCard> ChooseTributes(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var selected = Executor.OnSelectTribute([.. cards], min, max, hint, cancelable);
        if (CardSelectionRules.IsValid(selected, cards, min, max, cancelable, tribute: true))
            return selected;

        var sorted = ResourceSelection.Order(cards, HintMsg.Tribute);
        if (sorted == cards)
            sorted = cards.OrderBy(card => card.Attack).ToList();
        if (Selections.MaterialsFor(hint == 0 ? HintMsg.Release : hint) is { } preset)
            sorted = CardSelectionRules.Prefer(sorted, preset.Select(cards, 0, max));
        return FindTributeSelection(sorted, min, max) ?? [];
    }

    public bool IsValidSumSelection(IList<ClientCard> selected, IList<ClientCard> cards,
        IList<ClientCard> mandatoryCards, int sum, int min, int max, bool exactEqual) =>
        CardSelectionRules.IsValidSumSelection(selected, cards, mandatoryCards, sum, min, max, exactEqual);

    public IList<ClientCard> FindSumSelection(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
        int sum, int min, int max, bool exactEqual) =>
        CardSelectionRules.FindSumSelection(cards, mandatoryCards, sum, min, max, exactEqual);

    public bool IsValidTributeSelection(IList<ClientCard> selected, int min, int max) =>
        CardSelectionRules.IsValidTributeSelection(selected, min, max);

    public IList<ClientCard> FindTributeSelection(IList<ClientCard> cards, int min, int max, bool preferMaximumCount = false) =>
        CardSelectionRules.FindTributeSelection(cards, min, max, preferMaximumCount);
}
