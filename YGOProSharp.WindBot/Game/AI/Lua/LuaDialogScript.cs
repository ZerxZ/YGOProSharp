using System;
using System.Collections.Generic;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot.Game.AI.Lua
{
    /// <summary>
    /// 基于泛用 Lua 抽象接口（<see cref="ILuaRuntime"/> / <see cref="ILuaScriptContext"/>）加载与执行的 WindBot 对话脚本宿主。
    /// 同时支持三种写法：
    /// 1) xmake 风格声明式 DSL（<c>dialog("...") ... add_summon(...) ... on_summon(...) ... dialog_end()</c>）；
    /// 2) 模块表返回式（<c>return { welcome = {...}, OnSummon = function(ctx, monster) ... end }</c>）；
    /// 3) 全局函数式（<c>function OnSummon(ctx, monster) ... end</c>）。
    /// </summary>
    [GenerateLuaDialogBindings]
    public sealed partial class LuaDialogScript : IDisposable
    {
        private readonly LuaScriptHost _host;
        private readonly ILuaScriptSourceProvider _scriptProvider;
        private readonly HashSet<string> _includedScripts = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ILuaFunction> _eventHooks = new(StringComparer.OrdinalIgnoreCase);
        private ILuaFunction _onInitHook;
        private ILuaFunction _onMessageHook;
        private ILuaFunction _onDisposeHook;
        private bool _initialized;
        private bool _disposed;

        /// <summary>
        /// 当前脚本块名，用于日志与排错定位。
        /// </summary>
        public string ScriptChunkName { get; }

        /// <summary>
        /// xmake 风格声明式 DSL 宿主，包含脚本声明的对话元数据与静态台词。
        /// </summary>
        public LuaDialogDsl Dsl { get; }

        /// <summary>
        /// 暴露给 Lua 回调的上下文实例。
        /// </summary>
        public LuaDialogContext Context { get; }

        /// <summary>
        /// 脚本声明的静态台词表（仅包含脚本显式定义或清空的事件键）。
        /// </summary>
        public IReadOnlyDictionary<string, string[]> DefinedLines { get; }

        /// <summary>
        /// 脚本声明的里侧怪兽称呼（未声明时为 <c>null</c>）。
        /// </summary>
        public string FacedownMonsterName { get; }

        /// <summary>
        /// 脚本声明的回退对话名（未声明时为 <c>null</c>）。
        /// </summary>
        public string FallbackDialog { get; }

        /// <summary>
        /// 是否存在需要在对局期间保持活跃的动态钩子。
        /// </summary>
        public bool HasDynamicHooks => _eventHooks.Count > 0 || _onMessageHook != null || _onDisposeHook != null;

        /// <summary>
        /// 是否已释放底层 Lua 资源。
        /// </summary>
        public bool IsDisposed => _disposed;

        internal LuaDialogScript(
            Dialogs dialogs,
            GameClient game,
            Duel duel,
            ILuaRuntime runtime,
            string scriptSource,
            string dialogName,
            string locale,
            string chunkName,
            bool throwOnScriptError,
            ILuaScriptSourceProvider scriptProvider = null)
        {
            ArgumentNullException.ThrowIfNull(dialogs);
            ArgumentNullException.ThrowIfNull(game);
            ArgumentNullException.ThrowIfNull(runtime);
            if (string.IsNullOrWhiteSpace(scriptSource))
                throw new ArgumentException("Lua dialog script source cannot be null or whitespace.", nameof(scriptSource));

            ScriptChunkName = string.IsNullOrWhiteSpace(chunkName) ? "LuaDialog.lua" : chunkName;
            _scriptProvider = scriptProvider;
            _includedScripts.Add(ScriptChunkName);
            _host = new LuaScriptHost(runtime, "LuaDialog", ScriptChunkName);

            try
            {
                Dsl = new LuaDialogDsl(_host, dialogName, locale, ExecuteInclude);
                Context = new LuaDialogContext(dialogs, game, duel, _host.Context, dialogName, locale, ScriptChunkName);

                BindHostGlobals(game, duel);
                Dsl.BindGlobals();

                _host.Execute(scriptSource);
                Dsl.ValidateTarget(ScriptChunkName);
                Dsl.Hooks.ThrowOnError = Dsl.DeclaredThrowOnError ?? throwOnScriptError;

                // 汇总静态台词与元数据（DSL 声明优先于返回表字段）
                Dictionary<string, string[]> definedLines = new(StringComparer.OrdinalIgnoreCase);
                string facedownName = Dsl.DeclaredFacedownMonsterName;
                string fallback = Dsl.DeclaredFallback;

                if (_host.Module != null)
                {
                    if (string.IsNullOrEmpty(facedownName) &&
                        _host.Module.TryGet(LuaDialogHookNames.FacedownMonsterName, out object tableFacedown) &&
                        tableFacedown != null)
                    {
                        facedownName = tableFacedown.ToString();
                    }

                    if (string.IsNullOrWhiteSpace(fallback) &&
                        _host.Module.TryGet("fallback", out object tableFallback) &&
                        tableFallback != null)
                    {
                        fallback = tableFallback.ToString()?.Trim();
                    }

                    foreach (string eventKey in AllEventKeys)
                    {
                        if (_host.Module.TryGet(eventKey, out object rawLines) && rawLines != null)
                        {
                            List<string> parsed = new List<string>();
                            Dsl.AppendResolvedStrings(parsed, rawLines);
                            definedLines[eventKey] = parsed.ToArray();
                        }
                    }
                }

                foreach (string eventKey in Dsl.DefinedEvents)
                {
                    definedLines[eventKey] = Dsl.LinesByEvent.TryGetValue(eventKey, out List<string> list)
                        ? list.ToArray()
                        : Array.Empty<string>();
                }

                DefinedLines = definedLines;
                FacedownMonsterName = facedownName;
                FallbackDialog = string.IsNullOrWhiteSpace(fallback) ? null : fallback;

                // 解析所有动态钩子（DSL -> 模块表 -> 全局函数）
                _onInitHook = Dsl.Hooks.Resolve(LuaDialogHookNames.OnInit);
                _onDisposeHook = Dsl.Hooks.Resolve(LuaDialogHookNames.OnDispose);
                _onMessageHook = Dsl.Hooks.Resolve(LuaDialogHookNames.OnMessage);

                foreach (string eventKey in AllEventKeys)
                {
                    string hookName = LuaDialogHookNames.GetHookNameForEvent(eventKey);
                    ILuaFunction invoker = Dsl.Hooks.Resolve(hookName);
                    if (invoker != null)
                        _eventHooks[eventKey] = invoker;
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>
        /// 在 <see cref="Dialogs"/> 完成回退合并与静态台词装配后触发 <c>on_init</c>，并在纯静态脚本场景下立即释放底层 Lua 上下文。
        /// </summary>
        internal void RunInitAndFinalizeLoad()
        {
            if (_disposed || _initialized)
                return;

            _initialized = true;

            try
            {
                if (_onInitHook != null)
                {
                    ILuaFunction initHook = _onInitHook;
                    _onInitHook = null;
                    Dsl.Hooks.Invoke(initHook, LuaDialogHookNames.OnInit, [Context]);
                }

                // 若脚本为纯静态台词声明（无任何运行期钩子），加载完毕即可释放底层 Lua 上下文，避免未手动 Dispose 时残留资源。
                if (!HasDynamicHooks)
                    _host.Dispose();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>
        /// 尝试通过动态 Lua 钩子解析事件台词。
        /// 约定：返回 <c>nil</c> 回退静态台词池；返回 <c>false</c> 或空字符串静默跳过；返回非空字符串或字符串数组则发送。
        /// </summary>
        public bool TryResolveEventMessage(string eventKey, object[] args, out bool suppressMessage, out string message)
        {
            suppressMessage = false;
            message = null;

            if (_disposed || !_eventHooks.TryGetValue(eventKey, out ILuaFunction hook))
                return false;

            object[] invokeArgs = BuildInvokeArgs(args);
            object rawResult = Dsl.Hooks.Invoke(hook, LuaDialogHookNames.GetHookNameForEvent(eventKey), invokeArgs);
            return InterpretHookResult(rawResult, out suppressMessage, out message);
        }

        /// <summary>
        /// 若脚本注册了 <c>on_message(ctx, eventName, text)</c>，在最终发送前进行拦截或改写。
        /// </summary>
        public bool TryTransformOutgoingMessage(string eventKey, string currentMessage, out string transformedMessage)
        {
            transformedMessage = currentMessage;
            if (_disposed || _onMessageHook == null)
                return true;

            object rawResult = Dsl.Hooks.Invoke(
                _onMessageHook,
                LuaDialogHookNames.OnMessage,
                [Context, eventKey, currentMessage]);

            if (rawResult == null)
                return true;

            if (rawResult is bool b && !b)
                return false;

            if (InterpretHookResult(rawResult, out bool suppress, out string nextMessage))
            {
                if (suppress || string.IsNullOrEmpty(nextMessage))
                    return false;

                transformedMessage = nextMessage;
                return true;
            }

            return true;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;

            // 回退层只提供静态定义，未初始化的脚本不调用清理钩子。
            if (_initialized && _onDisposeHook != null)
            {
                try
                {
                    Dsl.Hooks.Invoke(_onDisposeHook, LuaDialogHookNames.OnDispose, [Context]);
                }
                catch (Exception) when (Dsl.Hooks.ThrowOnError)
                {
                    // Invoke 已记录异常。台词清理不能阻止剩余资源释放或覆盖初始化异常。
                }
            }

            _eventHooks.Clear();
            _onInitHook = null;
            _onMessageHook = null;
            _onDisposeHook = null;
            _host.Dispose();
        }

        private void ExecuteInclude(string includeName)
        {
            if (_scriptProvider == null)
                throw new InvalidOperationException($"Cannot include '{includeName}' without an ILuaScriptSourceProvider.");

            if (!_scriptProvider.TryGetScriptSource(includeName, out string includeSource, out string includeChunk))
                throw new System.IO.FileNotFoundException($"Included Lua dialog script '{includeName}' not found.", includeName);

            string normalizedKey = string.IsNullOrWhiteSpace(includeChunk) ? includeName : includeChunk;
            if (!_includedScripts.Add(normalizedKey))
                return;

            object includeResult = _host.Context.DoString(includeSource, normalizedKey);
            if (includeResult is ILuaTable disposableTable)
                disposableTable.Dispose();
        }

        private void BindHostGlobals(GameClient game, Duel duel)
        {
            _host.Context.SetGlobal("Self", Context);
            _host.Context.SetGlobal("Dialog", Context);
            _host.Context.SetGlobal("Game", game);
            _host.Context.SetGlobal("Duel", duel);
            _host.Context.SetGlobal("Bot", Context.BotField);
            _host.Context.SetGlobal("Enemy", Context.EnemyField);
            _host.Context.SetGlobal("I18n", new LuaI18nHelper(game, Context.Locale));
        }

        private object[] BuildInvokeArgs(object[] eventArgs)
        {
            if (eventArgs == null || eventArgs.Length == 0)
                return [Context];

            object[] invokeArgs = new object[eventArgs.Length + 1];
            invokeArgs[0] = Context;
            Array.Copy(eventArgs, 0, invokeArgs, 1, eventArgs.Length);
            return invokeArgs;
        }

        private bool InterpretHookResult(object rawResult, out bool suppressMessage, out string message)
        {
            suppressMessage = false;
            message = null;

            if (rawResult == null)
                return false;

            if (rawResult is bool flag)
            {
                if (!flag)
                {
                    suppressMessage = true;
                    return true;
                }

                return false;
            }

            if (rawResult is string text)
            {
                if (text.Length == 0)
                {
                    suppressMessage = true;
                    return true;
                }

                message = text;
                return true;
            }

            // 其他标量不构成消息，继续走静态台词。
            List<string> candidates = [];
            LuaValueConverter.AppendStrings(_host.Context, rawResult, candidates, allowScalar: false);
            if (candidates.Count > 0)
            {
                string picked = candidates[Context.Game.Runtime.Random.Next(candidates.Count)];
                if (string.IsNullOrEmpty(picked))
                {
                    suppressMessage = true;
                    return true;
                }

                message = picked;
                return true;
            }

            return false;
        }
    }
}
