using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot.Game;

/// <summary>仅跟踪本客户端从自由行动窗口发起的一个效果。对方连锁期间暂停，不借用其他环的选卡。</summary>
internal sealed class EffectPlanTracker
{
    private enum Stage { Pending, Activating, Waiting, AwaitingAnswer, Resolving }

    private BotEffectIntent _intent;
    private Stage _stage;
    private int? _placedSlot;
    private int _link;
    private int _next;

    internal void Propose(BotEffectIntent intent)
    {
        Reset();
        _intent = intent;
    }

    // 从手牌发动的魔陷，两个内核都可能在入链包中写入放置后的区域。
    internal void PlacedFromHand(int code, int slot)
    {
        if (_stage == Stage.Pending && _intent?.SourceLocation == CardLocation.Hand && _intent.SourceCode == code)
            _placedSlot = slot;
    }

    internal void Confirm(int link, int player, int code, CardLocation location, int slot, int description)
    {
        if (_intent == null)
            return;
        if (_stage != Stage.Pending)
        {
            FinishActivation();
            return;
        }
        bool placed = location == CardLocation.SpellZone && slot == _placedSlot;
        if (link <= 0 || player != 0 || _intent.SourceCode != code || (!placed && _intent.SourceLocation != location)
            || _intent.Description.HasValue && _intent.Description != description)
        {
            Reset();
            return;
        }
        _link = link;
        _stage = Stage.Activating;
    }

    internal void FinishActivation(int? link = null)
    {
        if (_intent == null || _stage is not (Stage.Pending or Stage.Activating))
            return;
        if (_stage == Stage.Pending || (link.HasValue && link != _link)
            || _intent.Steps[_next].Timing != BotEffectTiming.Resolution)
            Reset();
        else
            _stage = Stage.Waiting;
    }

    internal void Resolve(int link)
    {
        FinishActivation();
        if (link != _link && _stage is Stage.AwaitingAnswer or Stage.Resolving)
            Reset();
        else if (_stage == Stage.Waiting && link == _link)
            _stage = _intent.Steps[_next].OptionalDescription.HasValue ? Stage.AwaitingAnswer : Stage.Resolving;
    }

    internal BotEffectIntent PendingQuestion => _stage == Stage.AwaitingAnswer ? _intent : null;

    internal void Answer(bool? accept)
    {
        if (_stage != Stage.AwaitingAnswer)
            return;
        if (accept == true)
            _stage = Stage.Resolving;
        else
            Reset();
    }

    internal void Cancel(int link)
    {
        if (_link == link)
            Reset();
    }

    internal void SkipSelection()
    {
        if (_stage != Stage.Waiting)
            Reset();
    }

    internal ImmutableArray<int>? Pick(BotObservation board, ReadOnlySpan<BotAction> cards)
    {
        if (_intent == null || _stage == Stage.Waiting)
            return null;

        // EgoOcg 先询问代价和取对象，Classic 先发 CHAINING。两者都必须等到本环 SOLVING 才能结算。
        var step = _intent.Steps[_next];
        bool resolving = step.Timing == BotEffectTiming.Resolution;
        if (resolving != (_stage == Stage.Resolving) || step.PickMany(board, cards) is not { } indices)
        {
            Reset();
            return null;
        }
        _next++;
        if (_next == _intent.Steps.Length)
            Reset();
        return indices;
    }

    internal void Reset()
    {
        _intent = null;
        _stage = Stage.Pending;
        _placedSlot = null;
        _link = 0;
        _next = 0;
    }
}
