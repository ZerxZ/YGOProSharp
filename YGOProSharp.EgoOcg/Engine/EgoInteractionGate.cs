using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

/// <summary>
/// 脚本协程挂起响应载荷（强类型判别联合）。
/// </summary>
public abstract record EgoInteractionAnswer;
internal sealed record EgoDeclaredCardAnswer(uint Code) : EgoInteractionAnswer;
internal sealed record EgoSortedCardsAnswer(byte[]? Ranks) : EgoInteractionAnswer;
public sealed record EgoCardsSelectedAnswer(IReadOnlyList<EgoCard> Cards, bool Canceled = false) : EgoInteractionAnswer;
public sealed record EgoYesNoAnswer(bool Accepted) : EgoInteractionAnswer;
public sealed record EgoOptionSelectedAnswer(int SelectedIndex) : EgoInteractionAnswer;
public sealed record EgoPositionSelectedAnswer(CardPosition Position) : EgoInteractionAnswer;
public sealed record EgoPlaceSelectedAnswer(IReadOnlyList<EgoSelectedZone> Zones, uint SelectedMask, bool Canceled = false) : EgoInteractionAnswer;

/// <summary>
/// 无竞态异步协程交互门控：
/// 支撑新一代 <c>.ers</c> 卡脚（<c>ctx.select_card</c> / <c>ctx.ask_yes_no</c> / <c>ctx.choose_option</c>）
/// 与兼容 Lua（<c>Duel.SelectMatchingCard</c> / <c>Duel.SelectYesNo</c>）在函数体任意位置零 <c>await</c> 挂起，
/// 并与同步 <see cref="EgoDuel.Step"/> 及异步 <c>StepAsync</c> 双向无缝衔接。
/// </summary>
internal sealed class EgoInteractionGate
{
    private readonly object _sync = new();
    private bool _inCoroutine;
    private int _immediateDepth;
    private Task? _activeTask;
    private Action? _onCompleted;
    private TaskCompletionSource<EgoInteractionAnswer>? _pendingResume;
    private TaskCompletionSource<EgoPendingPrompt>? _pendingSuspendWaiter;
    private EgoPendingPrompt? _pendingPrompt;

    public bool HasActiveCoroutine
    {
        get { lock (_sync) return _inCoroutine || _activeTask is not null; }
    }

    public EgoPendingPrompt? PendingPrompt
    {
        get { lock (_sync) return _pendingPrompt; }
    }

    // 同步 API 也可能运行在外层 Lua 协程内。此时嵌套询问不能占用外层的恢复点，
    // 与顶层同步调用一样，采用已有的即时应答。
    internal readonly ref struct ImmediateScope
    {
        private readonly EgoInteractionGate _gate;

        internal ImmediateScope(EgoInteractionGate gate)
        {
            _gate = gate;
            lock (gate._sync) gate._immediateDepth++;
        }

        public void Dispose()
        {
            lock (_gate._sync) _gate._immediateDepth--;
        }
    }

    internal T RunImmediate<T>(Func<ValueTask<T>> operation)
    {
        using var scope = new ImmediateScope(this);
        var task = operation();
        return task.IsCompleted ? task.Result : task.AsTask().GetAwaiter().GetResult();
    }

    /// <summary>
    /// 启动一个可挂起的异步引擎步骤（如连锁结算），立即同步推进到“执行完毕”或“首次挂起”。
    /// </summary>
    public EgoPendingPrompt? StartAndPump(Func<CancellationToken, Task> coroutineFactory, Action? onCompleted = null)
    {
        lock (_sync)
        {
            if (_inCoroutine || _activeTask is not null)
                throw new InvalidOperationException("Cannot start a new EgoOcg interaction coroutine while another is active.");
            _inCoroutine = true;
            _onCompleted = onCompleted;
        }

        Task task;
        // Step 同步等待协程推进。若 await 捕获了客户端的单线程上下文，
        // 选卡后的续体会排到正在等待它的同一线程上。仅隔离引擎协程的启动范围。
        SynchronizationContext? caller = SynchronizationContext.Current;
        try
        {
            SynchronizationContext.SetSynchronizationContext(null);
            task = coroutineFactory(CancellationToken.None);
        }
        catch
        {
            lock (_sync)
            {
                _inCoroutine = false;
                _onCompleted = null;
            }
            throw;
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(caller);
        }

        lock (_sync)
            _activeTask = task;

        return PumpUntilSuspendOrComplete();
    }

    /// <summary>
    /// 投递玩家交互响应并恢复挂起中的脚本协程，推进到“下一次挂起”或“执行完毕”。
    /// </summary>
    public EgoPendingPrompt? ResumeAndPump(EgoInteractionAnswer answer)
    {
        TaskCompletionSource<EgoInteractionAnswer>? tcs;
        lock (_sync)
        {
            tcs = _pendingResume;
            _pendingResume = null;
            _pendingPrompt = null;
        }

        if (tcs is null)
            return null;

        tcs.TrySetResult(answer);
        return PumpUntilSuspendOrComplete();
    }

    /// <summary>
    /// 由脚本侧交互原语（<c>ctx.select_card</c> / <c>ctx.ask_yes_no</c> 等）在协程内调用以挂起执行。
    /// 若在非可挂起协程上下文（如顶层同步脚本检查）中调用，则立即返回确定性默认响应以杜绝线程死锁。
    /// </summary>
    public ValueTask<EgoInteractionAnswer> SuspendAsync(EgoPendingPrompt prompt, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        TaskCompletionSource<EgoInteractionAnswer>? resumeTcs = null;
        TaskCompletionSource<EgoPendingPrompt>? waiter = null;

        lock (_sync)
        {
            if (!_inCoroutine || _immediateDepth > 0)
                return ValueTask.FromResult(CreateImmediateFallbackAnswer(prompt));

            if (_pendingResume is not null)
                throw new InvalidOperationException("EgoInteractionGate is already suspended awaiting a response.");

            resumeTcs = new TaskCompletionSource<EgoInteractionAnswer>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pendingResume = resumeTcs;
            _pendingPrompt = prompt;
            waiter = _pendingSuspendWaiter;
            _pendingSuspendWaiter = null;
        }

        waiter?.TrySetResult(prompt);
        return new ValueTask<EgoInteractionAnswer>(resumeTcs.Task);
    }

    private static EgoInteractionAnswer CreateImmediateFallbackAnswer(EgoPendingPrompt prompt) => prompt switch
    {
        EgoAnnounceCardPrompt => new EgoDeclaredCardAnswer(0),
        EgoSortCardPrompt => new EgoSortedCardsAnswer(null),
        EgoCardSelectPrompt { UnselectCandidates: { } unselect } cs =>
            (cs.Candidates.Count - unselect.Count) > 0
                ? new EgoCardsSelectedAnswer([cs.Candidates[0]])
                : (cs.Finishable || cs.Cancelable
                    ? new EgoCardsSelectedAnswer([])
                    : new EgoCardsSelectedAnswer(cs.Candidates.Take(1).ToArray())),
        EgoCardSelectPrompt cs => new EgoCardsSelectedAnswer(
            cs.Candidates.Take(Math.Clamp(cs.MinCount > 0 ? cs.MinCount : 1, 0, Math.Min(cs.MaxCount, cs.Candidates.Count))).ToArray()),
        EgoYesNoPrompt => new EgoYesNoAnswer(true),
        EgoOptionPrompt => new EgoOptionSelectedAnswer(0),
        EgoPositionPrompt pp => new EgoPositionSelectedAnswer(
            (pp.AllowedPositions & CardPosition.FaceUpAttack) != 0 ? CardPosition.FaceUpAttack :
            (pp.AllowedPositions & CardPosition.FaceUpDefence) != 0 ? CardPosition.FaceUpDefence :
            (pp.AllowedPositions & CardPosition.FaceDownDefence) != 0 ? CardPosition.FaceDownDefence :
            CardPosition.FaceUpAttack),
        EgoPlacePrompt place => BuildImmediatePlaceFallback(place),
        _ => new EgoYesNoAnswer(true)
    };

    internal static EgoPlaceSelectedAnswer BuildImmediatePlaceFallback(EgoPlacePrompt place)
    {
        uint selectable = ~place.DisabledZoneMask;
        int required = Math.Max(1, (int)place.Count);
        List<EgoSelectedZone> zones = [];
        uint mask = 0U;
        uint usedWithMirrors = 0U;

        for (int z = 0; z < 32 && zones.Count < required; z++)
        {
            int seq = z & 0xF;
            if (seq == 7)
                continue;
            uint bit = 1U << z;
            if ((selectable & bit) == 0U || (usedWithMirrors & bit) != 0U)
                continue;

            uint mark = bit;
            if ((bit & (1U << 5)) != 0U) mark |= 1U << (16 + 6);
            if ((bit & (1U << 6)) != 0U) mark |= 1U << (16 + 5);
            if ((bit & (1U << (16 + 5))) != 0U) mark |= 1U << 6;
            if ((bit & (1U << (16 + 6))) != 0U) mark |= 1U << 5;

            usedWithMirrors |= mark;
            mask |= bit;
            int p = (z >> 4) == 0 ? place.Player : (1 - place.Player);
            CardLocation loc = seq < 7 ? CardLocation.MonsterZone : CardLocation.SpellZone;
            int realSeq = seq < 7 ? seq : (seq - 8);
            zones.Add(new EgoSelectedZone(p, loc, realSeq));
        }

        return new EgoPlaceSelectedAnswer(zones, mask, Canceled: zones.Count == 0 && place.Count == 0);
    }

    public void CancelAll()
    {
        Task? active;
        TaskCompletionSource<EgoInteractionAnswer>? tcs;
        TaskCompletionSource<EgoPendingPrompt>? waiter;
        lock (_sync)
        {
            active = _activeTask;
            tcs = _pendingResume;
            waiter = _pendingSuspendWaiter;
            _inCoroutine = false;
            _pendingResume = null;
            _pendingSuspendWaiter = null;
            _pendingPrompt = null;
            _activeTask = null;
            _onCompleted = null;
        }
        tcs?.TrySetCanceled();
        waiter?.TrySetCanceled();

        if (active is { IsCompleted: false })
        {
            try
            {
                active.Wait(TimeSpan.FromMilliseconds(250));
            }
            catch
            {
                // 取消中的协程异常或超时均可安全忽略
            }
        }
    }

    private EgoPendingPrompt? PumpUntilSuspendOrComplete()
    {
        while (true)
        {
            Task? active;
            Task<EgoPendingPrompt>? suspendTask = null;
            EgoPendingPrompt? alreadyPending;

            lock (_sync)
            {
                active = _activeTask;
                alreadyPending = _pendingPrompt;
                if (active is null)
                    return null;

                if (alreadyPending is not null)
                    return alreadyPending;

                if (!active.IsCompleted)
                {
                    _pendingSuspendWaiter ??= new TaskCompletionSource<EgoPendingPrompt>(TaskCreationOptions.RunContinuationsAsynchronously);
                    suspendTask = _pendingSuspendWaiter.Task;
                }
            }

            if (active.IsCompleted)
            {
                Action? done;
                lock (_sync)
                {
                    _inCoroutine = false;
                    _activeTask = null;
                    _pendingSuspendWaiter = null;
                    done = _onCompleted;
                    _onCompleted = null;
                }

                // 传播脚本协程内部未捕获异常（若有）
                active.GetAwaiter().GetResult();
                done?.Invoke();
                return null;
            }

            if (suspendTask is not null)
            {
                Task.WhenAny(active, suspendTask).GetAwaiter().GetResult();
            }
        }
    }
}
