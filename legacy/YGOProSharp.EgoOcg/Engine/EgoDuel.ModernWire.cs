using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

public sealed partial class EgoDuel
{
    // 批量移动以操作的生命周期为边界。被替代或被阻止的移动不消耗首张标记。
    private bool? _firstInMoveBatch;

    private readonly struct MoveBatchScope(EgoDuel duel, bool? previous) : IDisposable
    {
        public void Dispose() => duel._firstInMoveBatch = previous;
    }

    private MoveBatchScope BeginMoveBatch()
    {
        var scope = new MoveBatchScope(this, _firstInMoveBatch);
        _firstInMoveBatch = true;
        return scope;
    }

    private EgoDuelEvent MarkMoveBatch(EgoDuelEvent evt)
    {
        if (_firstInMoveBatch is not { } first || evt is not EgoCardMovedEvent moved)
            return evt;
        _firstInMoveBatch = false;
        return first ? moved : moved with { FirstInBatch = false };
    }

    internal int MoveGroup(EgoGroup group, Func<EgoCard, int> move)
    {
        using var batch = BeginMoveBatch();
        return group.ToList().Sum(move);
    }
}
