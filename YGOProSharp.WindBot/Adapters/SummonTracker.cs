using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot.Game;

/// <summary>仅跟踪本席选中的那个副本。任何一次离场、改位或失败都会撤销后续诱发。</summary>
internal sealed class SummonTracker(Duel duel)
{
    internal sealed record Trigger(BotSummonPlan Plan, int Slot);

    private enum Stage { Pending, Moved, Announced, Ready }

    private BotSummonPlan _plan;
    private ClientCard _card;
    private Stage _stage;
    private int _slot;

    internal BotMaterialPlan Materials { get; private set; }

    internal void Propose(BotSummonPlan plan, ClientCard card)
    {
        Reset();
        if (card?.Id != plan.Code || card.Controller != 0 || card.Location != plan.From)
            return;
        Materials = plan.Materials;
        if (plan.Trigger == null)
            return;
        _plan = plan;
        _card = card;
    }

    internal void Moved(ClientCard card, int previousController, CardLocation from)
    {
        if (_plan == null || !ReferenceEquals(card, _card))
            return;
        if (_stage != Stage.Pending || previousController != 0 || from != _plan.From
            || card.Location != CardLocation.MonsterZone || card.Controller != 0)
        {
            Reset();
            return;
        }
        Materials = null;
        _slot = card.Sequence;
        _stage = Stage.Moved;
    }

    internal void Announced(BotActionKind kind, ClientCard card, int code)
    {
        Materials = null;
        if (_plan == null)
            return;
        if (_stage != Stage.Moved || kind != _plan.Kind || code != _plan.Code || !ReferenceEquals(card, _card))
            Reset();
        else
            _stage = Stage.Announced;
    }

    internal void Completed(BotActionKind kind)
    {
        if (_stage != Stage.Announced || kind != _plan.Kind || !StillOnField())
            Reset();
        else
            _stage = Stage.Ready;
    }

    // 同时点的其他必发效果可能先入链。只消耗包含本次诱发的窗口，进入结算时统一清除。
    internal Trigger TakeForChain(BotAction[] actions)
    {
        if (_stage != Stage.Ready)
            return null;
        foreach (var action in actions)
        {
            if (_plan.MatchesSource(action, _slot, false))
                return TakeTrigger();
        }
        return null;
    }

    internal Trigger TakeForSource(int side, int code, CardLocation location, int slot)
    {
        if (_stage != Stage.Ready || side != 0 || code != _plan.Code || location != CardLocation.MonsterZone || slot != _slot)
            return null;
        return TakeTrigger();
    }

    private Trigger TakeTrigger()
    {
        var trigger = StillOnField() ? new Trigger(_plan, _slot) : null;
        Reset();
        return trigger;
    }

    private bool StillOnField() =>
        _card.Id == _plan.Code && _card.IsFaceup() && _card.Controller == 0
        && ReferenceEquals(_card, duel.GetCard(0, CardLocation.MonsterZone, _slot));

    internal void StopSelecting() => Materials = null;

    internal void Reset()
    {
        Materials = null;
        _stage = Stage.Pending;
        _plan = null;
        _card = null;
    }
}
