using System.Reflection;
using System.Runtime.ExceptionServices;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot.Game.AI.Lua;

/// <summary>卡组和台词共用的 DSL 钩子。先记录声明，脚本执行完再查找模块和全局函数。</summary>
internal sealed class LuaHookBindings(LuaScriptHost host, Func<bool> isActive, Func<string, Exception> missingFunction)
{
    private readonly Dictionary<string, object> _declarations = new(StringComparer.OrdinalIgnoreCase);
    internal bool ThrowOnError { get; set; }

    internal void Bind(string dslName, string hookName)
    {
        // NLua 通过方法参数元数据识别可选参数。省略回调与传 nil 都撤销本次覆盖。
        host.Context.SetGlobal(dslName, (LuaDslAction1)Register);
        void Register(object callback = null)
        {
            if (!isActive())
                return;
            if (callback == null)
                _declarations.Remove(hookName);
            else
            {
                TrackDirectFunction(callback);
                _declarations[hookName] = callback;
            }
        }
    }

    // 直接交给 DSL 的函数从声明起就由脚本持有，后续装载失败也要释放。
    internal void TrackDirectFunction(object callback)
    {
        if (callback is ILuaFunction direct)
            host.Own(direct);
    }

    internal ILuaFunction Resolve(string hookName) =>
        _declarations.TryGetValue(hookName, out var callback)
            ? ResolveCallback(callback, hookName)
            : host.FindFunction(hookName);

    internal ILuaFunction ResolveCallback(object callback, string label)
    {
        if (callback is string name)
            return host.FindFunction(name.Trim()) ??
                throw missingFunction($"{host.Label} 钩子 {label} 引用了不存在的 Lua 函数 {name}。");
        if (callback is ILuaFunction direct)
            return host.Own(direct);
        if (callback is Delegate managed)
            return new ManagedCallback(managed);
        if (host.Context.TryWrapFunction(callback, out var wrapped) && wrapped != null)
            return host.Own(wrapped);
        throw new ArgumentException($"{host.Label} 钩子 {label} 不支持回调类型 {callback?.GetType().Name}。", nameof(callback));
    }

    internal object Invoke(ILuaFunction function, string name, params object[] args)
    {
        if (host.IsDisposed || function == null)
            return null;
        try
        {
            return host.Call(function, args);
        }
        catch (Exception ex)
        {
            Logger.WriteErrorLine($"{host.Label} 调用 {name} 失败。", ex);
            if (ThrowOnError)
                throw;
            return null;
        }
    }

    private sealed class ManagedCallback : ILuaFunction
    {
        private readonly Delegate _callback;
        private readonly ParameterInfo[] _parameters;

        internal ManagedCallback(Delegate callback)
        {
            _callback = callback;
            // 闭合静态方法和开放实例方法的签名与委托不同，以委托的实参数量为准。
            var signature = callback.GetType().GetMethod("Invoke")!.GetParameters();
            var method = callback.Method.GetParameters();
            _parameters = signature;
            if (method.Length == signature.Length)
                for (int i = 0; i < method.Length; i++)
                    if (method[i].HasDefaultValue)
                        _parameters[i] = method[i];
        }

        public object Call(params object[] args)
        {
            if (args.Length != _parameters.Length)
            {
                var fitted = new object[_parameters.Length];
                Array.Copy(args, fitted, Math.Min(args.Length, fitted.Length));
                for (int i = args.Length; i < fitted.Length; i++)
                    if (_parameters[i].HasDefaultValue)
                        fitted[i] = _parameters[i].DefaultValue;
                args = fitted;
            }

            try
            {
                return _callback.DynamicInvoke(args);
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                ExceptionDispatchInfo.Throw(ex.InnerException);
                throw;
            }
        }

        public void Dispose() { }
    }
}
