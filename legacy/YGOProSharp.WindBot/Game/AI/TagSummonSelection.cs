using static WindBot.Game.MainPhaseAction;

namespace WindBot.Game.AI;

/// <summary>双打取消选材后，内核会重新发主要阶段菜单。场面不变时不重复同一召唤。</summary>
internal sealed class TagSummonSelection
{
    // 通召和盖放共用解放候选，特召另算。按实体区分同名卡，不依赖下一份菜单的下标。
    private readonly HashSet<(ClientCard Card, bool Special)> _declined = [];
    private (ClientCard Card, bool Special) _pending;

    private static bool IsSummon(MainAction action) =>
        action is MainAction.Summon or MainAction.SetMonster or MainAction.SpSummon;

    internal bool Declined(MainAction action, ClientCard card) =>
        IsSummon(action) && _declined.Contains((card, action == MainAction.SpSummon));

    internal void Remember(MainAction action, ClientCard card) =>
        _pending = IsSummon(action) ? (card, action == MainAction.SpSummon) : default;

    internal void RememberFallback(MainPhase main, int response)
    {
        var action = (MainAction)(response & 0xffff);
        Remember(action, IsSummon(action) ? main?.CardAt(action, response >>> 16) : null);
    }

    internal bool HasPending => _pending.Card != null;

    // 可用的安全动作都已耗尽，兜底再次选中同一召唤时必须推进对局。
    internal bool MustChoose => HasPending && _declined.Contains(_pending);

    internal bool TryCancel()
    {
        if (!HasPending)
            return false;
        _declined.Add(_pending);
        _pending = default;
        return true;
    }

    internal void Reset()
    {
        _pending = default;
        _declined.Clear();
    }
}
