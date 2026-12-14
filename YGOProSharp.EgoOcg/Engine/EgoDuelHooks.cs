using Microsoft.Extensions.Logging;
using YGOProSharp.Abstractions.Logging;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

/// <summary>抽卡、伤害或回复的待结算数值。Amount 是前一个钩子处理后的值。</summary>
public readonly record struct EgoAmountRequest(
    int Player, int Amount, EgoReason Reason, int ReasonPlayer, EgoEffect? ReasonEffect, bool IsStep);

/// <summary>即将交给原有校验器的答案。通过整数提交时 IsByteResponse 为 false。</summary>
public readonly struct EgoResponseRequest
{
    private readonly byte[]? _bytes;

    internal EgoResponseRequest(EgoPendingPrompt prompt, int value, byte[]? bytes)
    {
        Prompt = prompt;
        Value = value;
        _bytes = bytes;
    }

    public EgoPendingPrompt Prompt { get; }
    public int Value { get; }
    public bool IsByteResponse => _bytes is not null;
    public ReadOnlySpan<byte> Bytes => _bytes;
}

/// <summary>
/// 受信任的 C# 宿主扩展点。与本局在同一线程执行，优先级高的先执行，同优先级按注册顺序。
/// 释放返回的订阅可注销回调。分发期间的增删从下一次分发生效，嵌套调用跳过正在执行的回调。
/// </summary>
public sealed class EgoDuelHooks
{
    private readonly EgoDuel _duel;
    private readonly HookList<EgoDuelEvent> _events = new(nameof(On));
    private readonly HookList<EgoRuleEvent> _rules = new(nameof(OnRule));
    private readonly HookList<EgoDuel> _starting = new(nameof(OnStarting));
    private readonly HookList<EgoDuel> _disposing = new(nameof(OnDisposing));
    private readonly HookList<EgoAmountRequest> _draw = new(nameof(BeforeDraw));
    private readonly HookList<EgoAmountRequest> _damage = new(nameof(BeforeDamage));
    private readonly HookList<EgoAmountRequest> _recover = new(nameof(BeforeRecover));
    private readonly HookList<EgoResponseRequest?> _responses = new(nameof(BeforeResponse));
    private bool _closed;

    internal EgoDuelHooks(EgoDuel duel) => _duel = duel;

    /// <summary>规则已确定、尚未洗牌或抽起手。每局仅一次。</summary>
    public IDisposable OnStarting(Action<EgoDuel> handler, int priority = 0) =>
        Observe(_starting, handler, priority);

    /// <summary>释放脚本和交互资源前执行，也覆盖未决出胜负就中止的对局。</summary>
    public IDisposable OnDisposing(Action<EgoDuel> handler, int priority = 0) =>
        Observe(_disposing, handler, priority);

    /// <summary>按类型订阅已写入消息缓冲区的领域事件。用 EgoDuelEvent 可订阅全部。</summary>
    public IDisposable On<TEvent>(Action<EgoDuel, TEvent> handler, int priority = 0) where TEvent : EgoDuelEvent
    {
        ArgumentNullException.ThrowIfNull(handler);
        return Observe(_events, ev =>
        {
            if (ev is TEvent typed)
                handler(_duel, typed);
        }, priority);
    }

    /// <summary>在永续效果结算前观察规则时点。code 为 null 时匹配全部时点。</summary>
    public IDisposable OnRule(EgoEffectCode? code, Action<EgoDuel, EgoRuleEvent> handler, int priority = 0)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return Observe(_rules, ev =>
        {
            if (code is null || code == ev.Code)
                handler(_duel, ev with { EventGroup = ev.EventGroup?.Clone() });
        }, priority);
    }

    /// <summary>包括规则抽卡及起手。返回新张数，非正值取消本次抽卡。</summary>
    public IDisposable BeforeDraw(Func<EgoDuel, EgoAmountRequest, int> handler, int priority = 0) =>
        Modify(_draw, handler, priority);

    /// <summary>在反转、反射及卡片效果改写后调整伤害。返回非正值取消。</summary>
    public IDisposable BeforeDamage(Func<EgoDuel, EgoAmountRequest, int> handler, int priority = 0) =>
        Modify(_damage, handler, priority);

    /// <summary>在反转后调整回复量。返回非正值取消。支付 LP 及直接设置 LP 不受影响。</summary>
    public IDisposable BeforeRecover(Func<EgoDuel, EgoAmountRequest, int> handler, int priority = 0) =>
        Modify(_recover, handler, priority);

    /// <summary>消费答案时检查。返回 false 保留原提示并发出 Retry，true 仍须通过内核校验。</summary>
    public IDisposable BeforeResponse(Func<EgoDuel, EgoResponseRequest, bool> handler, int priority = 0)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return Register(_responses, request => request is { } r && handler(_duel, r) ? r : null, priority);
    }

    internal void Starting() => _starting.Run(_duel, _duel);
    internal void Emit(EgoDuelEvent ev) => _events.Run(_duel, ev);
    internal void Raise(EgoRuleEvent ev) => _rules.Run(_duel, ev);

    internal int Draw(EgoAmountRequest request) => _draw.Run(_duel, request, static r => r.Amount <= 0).Amount;
    internal int ChangeLp(EgoAmountRequest request, bool recover) =>
        (recover ? _recover : _damage).Run(_duel, request, static r => r.Amount <= 0).Amount;

    internal bool AcceptResponse(EgoResponseRequest response) =>
        _responses.Run(_duel, response, static r => r is null) is not null;

    internal void Close()
    {
        _closed = true;
        _disposing.Run(_duel, _duel);
        _starting.Clear();
        _disposing.Clear();
        _events.Clear();
        _rules.Clear();
        _draw.Clear();
        _damage.Clear();
        _recover.Clear();
        _responses.Clear();
    }

    private IDisposable Observe<T>(HookList<T> hooks, Action<T> handler, int priority)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return Register(hooks, value => { handler(value); return value; }, priority);
    }

    private IDisposable Modify(HookList<EgoAmountRequest> hooks, Func<EgoDuel, EgoAmountRequest, int> handler, int priority)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return Register(hooks, request => request with { Amount = handler(_duel, request) }, priority);
    }

    private IDisposable Register<T>(HookList<T> hooks, Func<T, T> handler, int priority)
    {
        ObjectDisposedException.ThrowIf(_closed, this);
        return hooks.Add(handler, priority);
    }

    // 仅增删时替换数组，结算热路径沿用当前快照，不为每条消息分配订阅副本。
    private sealed class HookList<T>(string name)
    {
        private sealed class Subscription(HookList<T> owner) : IDisposable
        {
            private HookList<T>? _owner = owner;
            public void Dispose() => Interlocked.Exchange(ref _owner, null)?.Remove(this);
        }

        private sealed class Entry(Subscription subscription, Func<T, T> handler, int priority)
        {
            public readonly Subscription Subscription = subscription;
            public readonly Func<T, T> Handler = handler;
            public readonly int Priority = priority;
            public bool Running;
        }

        private Entry[] _entries = [];

        public IDisposable Add(Func<T, T> handler, int priority)
        {
            var subscription = new Subscription(this);
            var entry = new Entry(subscription, handler, priority);
            int index = 0;
            while (index < _entries.Length && _entries[index].Priority >= priority)
                index++;
            _entries = [.. _entries.AsSpan(0, index), entry, .. _entries.AsSpan(index)];
            return subscription;
        }

        private void Remove(Subscription subscription) =>
            _entries = Array.FindAll(_entries, e => e.Subscription != subscription);

        public void Clear() => _entries = [];

        public T Run(EgoDuel duel, T value, Func<T, bool>? stop = null)
        {
            foreach (var entry in _entries)
            {
                if (entry.Running)
                    continue;
                entry.Running = true;
                try { value = entry.Handler(value); }
                catch (Exception ex)
                {
                    string hook = value switch
                    {
                        EgoDuelEvent ev => $"{name}<{ev.GetType().Name}>",
                        EgoRuleEvent rule => $"{name}({rule.Code})",
                        _ => name
                    };
                    try { duel.Log($"EgoOcg 钩子 {hook} 执行失败，{ex.Message}", EgoLogType.Error); }
                    catch (Exception logError)
                    {
                        AppLog.For<EgoDuelHooks>().LogError(logError, "无法报告钩子异常 {HookError}", ex.Message);
                    }
                }
                finally { entry.Running = false; }
                if (stop?.Invoke(value) == true)
                    break;
            }
            return value;
        }
    }
}
