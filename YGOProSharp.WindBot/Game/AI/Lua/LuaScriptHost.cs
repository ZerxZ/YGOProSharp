using System.Runtime.ExceptionServices;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot.Game.AI.Lua;

/// <summary>单个脚本的上下文、返回模块与函数的所有者。宿主自己决定向 Lua 暴露哪些全局对象。</summary>
internal sealed class LuaScriptHost : IDisposable
{
    private readonly List<ILuaFunction> _functions = [];
    private readonly HashSet<ILuaFunction> _owned = new(ReferenceEqualityComparer.Instance);

    private readonly string _chunkName;
    private int _callDepth;

    internal string Label { get; }
    internal ILuaScriptContext Context { get; }
    internal ILuaTable Module { get; private set; }
    internal bool IsDisposed { get; private set; }

    internal LuaScriptHost(ILuaRuntime runtime, string kind, string chunkName)
    {
        _chunkName = chunkName;
        Label = $"[{kind}:{chunkName}]";
        Context = runtime.CreateContext(chunkName)
            ?? throw new InvalidOperationException($"{Label} Lua 运行时返回了空上下文。");
    }

    internal void Execute(string source)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        _callDepth++;
        try
        {
            Module = Context.DoString(source, _chunkName) as ILuaTable;
        }
        finally
        {
            LeaveCall();
        }
        ObjectDisposedException.ThrowIf(IsDisposed, this);
    }

    internal object Call(ILuaFunction function, params object[] args)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        _callDepth++;
        try
        {
            var result = function.Call(args);
            return IsDisposed ? null : result;
        }
        finally
        {
            LeaveCall();
        }
    }

    private void LeaveCall()
    {
        // 脚本可以经宿主回调关闭自己。等最外层调用退出后再释放 Lua 虚拟机。
        if (--_callDepth == 0 && IsDisposed)
            CloseResources(throwOnError: false);
    }

    internal ILuaFunction FindFunction(string name)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (Module != null && Module.TryGetFunction(name, out var member) && member != null)
            return Own(member);
        return Context.TryGetFunction(name, out var global) ? Own(global) : null;
    }

    internal ILuaFunction Own(ILuaFunction function)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        // 同一实例可以被多个钩子共用，值相等的不同实例需要分别释放。
        if (function != null && _owned.Add(function))
            _functions.Add(function);
        return function;
    }

    public void Dispose() => Release(throwOnError: false);

    internal void Release(bool throwOnError)
    {
        if (IsDisposed)
            return;
        IsDisposed = true;
        if (_callDepth == 0)
            CloseResources(throwOnError);
    }

    private void CloseResources(bool throwOnError)
    {
        Exception firstError = null;
        for (int i = _functions.Count - 1; i >= 0; i--)
            Close(_functions[i]);
        _functions.Clear();
        _owned.Clear();
        Close(Module);
        Module = null;
        Close(Context);

        // 独立战术的显式 Dispose 保留原异常语义，等全部资源释放后再抛出。
        if (throwOnError && firstError != null)
            ExceptionDispatchInfo.Throw(firstError);

        void Close(IDisposable resource)
        {
            try
            {
                resource?.Dispose();
            }
            catch (Exception ex)
            {
                firstError ??= ex;
                Logger.WriteErrorLine($"{Label} 释放 {resource.GetType().Name} 失败。", ex);
            }
        }
    }
}
