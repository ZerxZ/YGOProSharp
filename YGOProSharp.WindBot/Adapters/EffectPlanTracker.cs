using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot.Game;

/// <summary>仅跟踪本客户端选中的一个主动或诱发效果。对方连锁期间暂停，不借用其他环的选卡。</summary>
internal sealed class EffectPlanTracker
{
    private enum Stage { Pending, Activating, Waiting, AwaitingAnswer, Resolving, Selected, Solved, Interrupted, Ready }

    private BotEffectIntent _intent;
    private BotContinuation _continuation;
    private BotContinuation _interrupted;
    private List<int> _pendingMoves;
    private CardLocation _resultSource;
    private Stage _stage;
    private int? _placedSlot;
    private int? _monsterSlot;
    private int _link;
    private int _next;
    private bool _fusionChosen;

    internal void Propose(BotEffectIntent intent, int? monsterSlot = null)
    {
        Reset();
        _intent = intent;
        _interrupted = intent.Interrupted;
        _monsterSlot = monsterSlot;
    }

    internal void OnOwnMove(int code, CardLocation from, CardLocation to, int slot)
    {
        // 从手牌发动的魔陷，两个内核都可能在入链包中写入放置后的区域。
        if (_stage == Stage.Pending && from == CardLocation.Hand && to == CardLocation.SpellZone
            && _intent?.SourceLocation == from && _intent.SourceCode == code)
            _placedSlot = slot;

        // 抽到或从其他区域拿到同名卡不能证明本环检索成功。每次移动只确认一张。
        if (_stage != Stage.Selected || from != _resultSource)
            return;
        var destination = from == CardLocation.Deck ? CardLocation.Hand : CardLocation.MonsterZone;
        if (to == destination)
            _pendingMoves.Remove(code);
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
            || _monsterSlot.HasValue && _monsterSlot != slot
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
            || (_next < _intent.Steps.Length && _intent.Steps[_next].Timing != BotEffectTiming.Resolution))
            Reset();
        else
            _stage = Stage.Waiting;
    }

    internal void Resolve(int link)
    {
        FinishActivation();
        if (link != _link && _stage is (Stage.AwaitingAnswer or Stage.Resolving or Stage.Selected))
            Reset();
        else if (_stage == Stage.Waiting && link == _link && _next < _intent.Steps.Length)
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

    // 选卡响应只表达意图。收到同一环的结算完成和连锁结束后，才能交给下一次行动。
    internal void Solved(int link)
    {
        if (_link != link || _stage == Stage.Interrupted)
            return;
        if (_stage == Stage.Selected && _pendingMoves.Count == 0)
            _stage = Stage.Solved;
        else
            Reset();
    }

    internal void EndChain()
    {
        if (_stage is Stage.Solved or Stage.Interrupted)
            _stage = Stage.Ready;
        else
            Reset();
    }

    internal BotContinuation BeginIdle()
    {
        var next = _stage == Stage.Ready ? _continuation : null;
        Reset();
        return next;
    }

    internal void Cancel(int link)
    {
        if (link <= 0 || _link != link || _stage is Stage.Interrupted or Stage.Solved or Stage.Ready)
            return;
        // 无效可以在另一环结算时发生，只有整个连锁结束后才能执行备用路线。
        var fallback = _interrupted;
        Reset();
        if (fallback != null)
        {
            _stage = Stage.Interrupted;
            _continuation = fallback;
        }
    }

    internal void SkipSelection()
    {
        if (_stage is not (Stage.Waiting or Stage.Interrupted))
            Reset();
    }

    internal BotMaterialPlan Materials
    {
        get
        {
            if (_stage != Stage.Resolving)
                return null;
            var step = _intent.Steps[_next];
            return _fusionChosen || step.Targets.IsEmpty ? step.Materials : null;
        }
    }

    internal ImmutableArray<int>? Pick(BotObservation board, ReadOnlySpan<BotAction> cards)
    {
        if (_intent == null || _stage == Stage.Waiting || _next == _intent.Steps.Length)
            return null;

        // EgoOcg 先询问代价和取对象，Classic 先发 CHAINING。两者都必须等到本环 SOLVING 才能结算。
        var step = _intent.Steps[_next];
        bool resolving = step.Timing == BotEffectTiming.Resolution;
        if (resolving != (_stage == Stage.Resolving))
        {
            Reset();
            return null;
        }
        var indices = resolving
            ? _intent.PickResolution(board, cards, out _continuation)
            : step.PickMany(board, cards);
        if (indices is not { } selected)
        {
            Reset();
            return null;
        }
        if (step.Materials != null)
            _fusionChosen = true;
        else if (_continuation != null)
        {
            _resultSource = step.Location;
            _pendingMoves = new List<int>(selected.Length);
            foreach (int i in selected)
                _pendingMoves.Add(cards[i].CardCode.Value);
            _intent = null;
            _stage = Stage.Selected;
        }
        else
        {
            _next++;
            if (_next == _intent.Steps.Length && (_intent.Interrupted == null || resolving))
                Reset();
        }
        return selected;
    }

    internal void Reset()
    {
        _intent = null;
        _continuation = null;
        _interrupted = null;
        _pendingMoves = null;
        _stage = Stage.Pending;
        _fusionChosen = false;
        _placedSlot = null;
        _monsterSlot = null;
        _link = 0;
        _next = 0;
    }
}
