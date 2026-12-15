using System;
using System.Collections.Generic;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot.Game.AI.Lua
{
    /// <summary>
    /// 基于泛用 Lua 抽象接口（<see cref="ILuaRuntime"/> / <see cref="ILuaScriptContext"/>）实现的 WindBot 卡组执行器。
    /// 继承自 <see cref="DefaultExecutor"/>；生命周期/决策覆写方法、内置规则映射与枚举常量表均由 <c>YGOProSharp.Generators</c> 在编译期增量生成。
    /// </summary>
    [GenerateLuaExecutorBindings]
    public partial class LuaDeckExecutor : DefaultExecutor, IDisposable
    {
        private readonly LuaScriptHost _host;
        private readonly ILuaScriptContext _context;
        private readonly List<LuaThoughtEntry> _thoughts = [];
        private bool _disposeStarted;

        /// <summary>
        /// 当前脚本块名，用于日志与排错定位。
        /// </summary>
        public string ScriptChunkName { get; }

        /// <summary>
        /// xmake 风格声明式 DSL 宿主，包含脚本声明的卡组元数据。
        /// </summary>
        public LuaDeckDsl Dsl { get; }
        public override WindBotPlayer DeclaredStrategy { get; }

        /// <summary>
        /// 是否已释放底层 Lua 资源。
        /// </summary>
        public bool IsDisposed => _host.IsDisposed;

        // 将 Executor 中的 protected 状态以公开属性暴露，便于各类 Lua 引擎直接读取。
        public ExecutorType CurrentType => Type;
        public ClientCard CurrentCard => Card;
        public int CurrentActivateDescription => ActivateDescription;
        public int CurrentEffectTiming => CurrentTiming;
        public ClientField BotField => Bot;
        public ClientField EnemyField => Enemy;

        /// <summary>
        /// 全局 Lua 思考事件（用于自博弈复盘与围观气泡订阅）。
        /// </summary>
        public static event Action<LuaThoughtEntry> GlobalThoughtEmitted;

        /// <summary>
        /// 当前执行器实例的思考事件。
        /// </summary>
        public event Action<LuaThoughtEntry> ThoughtEmitted;

        /// <summary>
        /// 可选全局双脑慢思考决策提供器（仅在脚本主动调用 <see cref="AskExternalAgent"/> 时触发）。
        /// </summary>
        public static Func<ExternalAgentDecisionRequest, int?> GlobalExternalAgentHandler { get; set; }

        /// <summary>
        /// 可选单实例双脑慢思考决策提供器。
        /// </summary>
        public Func<ExternalAgentDecisionRequest, int?> ExternalAgentHandler { get; set; }

        /// <summary>
        /// 最近输出的思考记录（最多保留 64 条）。
        /// </summary>
        public IReadOnlyList<LuaThoughtEntry> ThoughtHistory => _thoughts;

        public LuaDeckExecutor(
            GameAI ai,
            Duel duel,
            ILuaRuntime runtime,
            string scriptSource,
            string chunkName = null,
            bool throwOnScriptError = false,
            string targetDeckName = null)
            : this(ai, duel, runtime, scriptSource, chunkName, throwOnScriptError, targetDeckName, null)
        {
        }

        internal LuaDeckExecutor(GameAI ai, Duel duel, ILuaRuntime runtime, string scriptSource,
            string chunkName, bool throwOnScriptError, string targetDeckName, string defaultFile)
            : base(ai, duel)
        {
            ArgumentNullException.ThrowIfNull(runtime);
            if (string.IsNullOrWhiteSpace(scriptSource))
                throw new ArgumentException("Lua deck script source cannot be null or whitespace.", nameof(scriptSource));

            ScriptChunkName = string.IsNullOrWhiteSpace(chunkName) ? "LuaDeck.lua" : chunkName;
            // 装载脚本和 OnInit 都能读取默认文件，set_deckfile 仍可覆盖。
            Deck = defaultFile;

            _host = new LuaScriptHost(runtime, "LuaDeck", ScriptChunkName);
            _context = _host.Context;

            try
            {
                scriptSource = DeckScriptSource.ToLua(runtime, _context, scriptSource, ScriptChunkName);

                Dsl = new LuaDeckDsl(this, _host, targetDeckName);
                BindHostGlobals();
                Dsl.BindGlobals();

                _host.Execute(scriptSource);
                Dsl.ValidateTarget(ScriptChunkName);
                Dsl.Hooks.ThrowOnError = Dsl.DeclaredThrowOnError ?? throwOnScriptError;

                DeclaredStrategy = Dsl.Plans.Build();
                Dsl.FlushRules();
                ResolveGeneratedHooks();

                if (_onInit != null)
                    InvokeVoid(_onInit, LuaDeckHookNames.OnInit, this);
                ThrowIfDisposed();
                if (string.IsNullOrWhiteSpace(Deck))
                    Deck = defaultFile;
            }
            catch
            {
                try
                {
                    Dispose();
                }
                catch (Exception cleanupError)
                {
                    LogError($"初始化失败后清理执行器时发生异常 {cleanupError}");
                }
                throw;
            }
        }

        public void AddLuaExecutor(ExecutorType type, int cardId, object callback = null)
        {
            ThrowIfDisposed();
            Func<bool> resolved = ResolveExecutorCallback(callback);
            AddExecutor(type, cardId, resolved);
        }

        internal void AddLuaExecutors(ExecutorType type, int[] cardIds, object callback)
        {
            ThrowIfDisposed();
            // 一条 add_executors 声明只绑定一次，所有卡号共用同一回调。
            var rule = ResolveExecutorCallback(callback);
            foreach (int id in cardIds)
                AddExecutor(type, id, rule);
        }

        public void AddLuaExecutor(int type, int cardId, object callback = null) =>
            AddLuaExecutor((ExecutorType)type, cardId, callback);

        public void AddLuaExecutor(string typeName, int cardId, object callback = null)
        {
            if (!Enum.TryParse(typeName, ignoreCase: true, out ExecutorType parsed))
                throw new ArgumentException($"Unknown ExecutorType '{typeName}'.", nameof(typeName));

            AddLuaExecutor(parsed, cardId, callback);
        }

        public void AddLuaExecutor(ExecutorType type, object callback) =>
            AddLuaExecutor(type, -1, callback);

        public void AddLuaExecutor(string typeName, object callback) =>
            AddLuaExecutor(typeName, -1, callback);

        public void AddDefaultExecutor(ExecutorType type, int cardId, string defaultRuleName)
        {
            ThrowIfDisposed();
            if (!TryGetDefaultRule(defaultRuleName, out Func<bool> rule))
                throw new ArgumentException($"Unknown DefaultExecutor rule '{defaultRuleName}'.", nameof(defaultRuleName));

            AddExecutor(type, cardId, rule);
        }

        public void AddDefaultExecutor(string typeName, int cardId, string defaultRuleName)
        {
            if (!Enum.TryParse(typeName, ignoreCase: true, out ExecutorType parsed))
                throw new ArgumentException($"Unknown ExecutorType '{typeName}'.", nameof(typeName));

            AddDefaultExecutor(parsed, cardId, defaultRuleName);
        }

        public void AddDefaultExecutor(ExecutorType type, string defaultRuleName) =>
            AddDefaultExecutor(type, -1, defaultRuleName);

        public void AddDefaultExecutor(string typeName, string defaultRuleName) =>
            AddDefaultExecutor(typeName, -1, defaultRuleName);

        public bool CallDefaultRule(string defaultRuleName)
        {
            if (string.IsNullOrWhiteSpace(defaultRuleName))
                return false;

            if (DefaultRuleMap.TryGetValue(defaultRuleName, out Func<LuaDeckExecutor, bool> rule))
                return rule(this);

            Logger.WriteErrorLine($"[LuaDeck:{ScriptChunkName}] Unknown DefaultExecutor rule '{defaultRuleName}'.");
            return false;
        }

        public bool TryGetDefaultRule(string defaultRuleName, out Func<bool> rule)
        {
            if (!string.IsNullOrWhiteSpace(defaultRuleName) &&
                DefaultRuleMap.TryGetValue(defaultRuleName, out Func<LuaDeckExecutor, bool> entry))
            {
                rule = () => entry(this);
                return true;
            }

            rule = null;
            return false;
        }

        public bool CheckCardIsNegated(ClientCard card) => DefaultCheckWhetherCardIsNegated(card);
        public bool CheckCardIdIsNegated(int cardId) => DefaultCheckWhetherCardIdIsNegated(cardId);
        public int GetCalledByTheGraveCount(int cardId) => GetCalledbytheGraveIdCount(cardId);
        public bool CheckSpellActivateWillBeNegated(ClientCard card) => DefaultCheckWhetherSpellActivateWillBeNegated(card);

        public void LogInfo(string message) => Logger.WriteLine($"[LuaDeck:{ScriptChunkName}] {message}");
        public void LogDebug(string message) => Logger.DebugWriteLine($"[LuaDeck:{ScriptChunkName}] {message}");
        public void LogError(string message) => Logger.WriteErrorLine($"[LuaDeck:{ScriptChunkName}] {message}");

        public void EmitThought(string summary)
        {
            if (string.IsNullOrWhiteSpace(summary))
                return;

            string clean = summary.Trim();
            if (clean.Length > 240)
                clean = clean.Substring(0, 240);

            LuaThoughtEntry entry = new LuaThoughtEntry(
                ScriptChunkName,
                Duel?.Turn ?? 0,
                Duel?.Phase.ToString() ?? "Lobby",
                clean,
                DateTime.UtcNow,
                AI?.Game?.RoomInfo);

            if (_thoughts.Count >= 64)
                _thoughts.RemoveAt(0);
            _thoughts.Add(entry);

            Logger.DebugWriteLine($"[Thought:{ScriptChunkName} T{entry.Turn} {entry.Phase}] {clean}");
            ThoughtEmitted?.Invoke(entry);
            if (AI?.Game?.IsLocalDuel != true)
                GlobalThoughtEmitted?.Invoke(entry);
        }

        public object AskExternalAgent(string reason, object candidates = null)
        {
            Func<ExternalAgentDecisionRequest, int?> handler = ExternalAgentHandler ??
                (AI?.Game?.IsLocalDuel == true ? null : GlobalExternalAgentHandler);
            if (handler == null)
                return null;

            List<string> candidateList = new List<string>();
            if (candidates is IEnumerable<string> strSeq)
            {
                candidateList.AddRange(strSeq);
            }
            else if (_context != null && _context.TryConvertList(candidates, out IList<string> luaStrings) && luaStrings != null)
            {
                candidateList.AddRange(luaStrings);
            }
            else if (candidates != null)
            {
                candidateList.Add(candidates.ToString());
            }

            ExternalAgentDecisionRequest req = new ExternalAgentDecisionRequest(
                ScriptChunkName,
                Duel?.Turn ?? 0,
                Duel?.Phase.ToString() ?? "Unknown",
                Bot?.LifePoints ?? 0,
                Enemy?.LifePoints ?? 0,
                reason ?? string.Empty,
                candidateList);

            try
            {
                int? chosen = handler(req);
                return chosen.HasValue ? (object)chosen.Value : null;
            }
            catch (Exception ex)
            {
                Logger.WriteErrorLine($"[LuaDeck:{ScriptChunkName}] AskExternalAgent failed: {ex.Message}");
                return null;
            }
        }

        public void Dispose()
        {
            if (_disposeStarted)
                return;

            // OnDispose 可以再次调用 Self:Dispose()，此时上下文还必须可用。
            _disposeStarted = true;
            try
            {
                if (_onDispose != null)
                    InvokeVoid(_onDispose, LuaDeckHookNames.OnDispose, this);
            }
            finally
            {
                Executors.Clear();
                _host.Dispose();
            }
        }

        private void BindHostGlobals()
        {
            _context.SetGlobal("Self", this);
            _context.SetGlobal("Executor", this);
            _context.SetGlobal("Duel", Duel);
            _context.SetGlobal("AI", AI);
            _context.SetGlobal("Util", Util);
            _context.SetGlobal("Bot", Bot);
            _context.SetGlobal("Enemy", Enemy);
            _context.SetGlobal("I18n", new LuaI18nHelper(AI?.Game));

            BindGeneratedEnumGlobals();
        }

        private ILuaFunction ResolveHook(string name) => Dsl.Hooks.Resolve(name);

        private Func<bool> ResolveExecutorCallback(object callback)
        {
            if (callback == null)
                return null;

            if (callback is Func<bool> directDelegate)
                return directDelegate;

            if (callback is Func<LuaDeckExecutor, bool> selfDelegate)
                return () => selfDelegate(this);

            if (callback is string name)
            {
                name = name.Trim();
                if (name.Length == 0)
                    return null;
                if (_host.FindFunction(name) is { } named)
                    return CreateLuaRuleDelegate(named, name);
                if (TryGetDefaultRule(name, out var rule))
                    return rule;
                throw new InvalidOperationException($"脚本 {ScriptChunkName} 未定义 Lua 函数或内置规则 {name}。");
            }

            return CreateLuaRuleDelegate(Dsl.Hooks.ResolveCallback(callback, "executor"), "<inline>");
        }

        private Func<bool> CreateLuaRuleDelegate(ILuaFunction function, string label) =>
            () => !IsDisposed && TryInvokeBool(function, label, out bool result, this) && result;

        private void InvokeVoid(ILuaFunction function, string hookName, params object[] args) =>
            TryInvokeObject(function, hookName, out _, args);

        private bool TryInvokeObject(ILuaFunction function, string hookName, out object result, params object[] args)
        {
            result = Dsl.Hooks.Invoke(function, hookName, args);
            return result != null;
        }

        private bool TryInvokeBool(ILuaFunction function, string hookName, out bool result, params object[] args)
        {
            if (TryInvokeObject(function, hookName, out object raw, args) &&
                LuaValueConverter.TryToBoolean(raw, out result))
            {
                return true;
            }

            result = false;
            return false;
        }

        private bool TryInvokeInt(ILuaFunction function, string hookName, out int result, params object[] args)
        {
            if (TryInvokeObject(function, hookName, out object raw, args) &&
                LuaValueConverter.TryToInt32(raw, out result))
            {
                return true;
            }

            result = 0;
            return false;
        }

        private bool TryInvokeCardList(ILuaFunction function, string hookName, out IList<ClientCard> result, params object[] args)
        {
            if (TryInvokeObject(function, hookName, out object raw, args))
            {
                result = LuaValueConverter.TryToCardList(_context, raw);
                return result != null;
            }

            result = null;
            return false;
        }

        private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(IsDisposed, this);
    }

    public sealed record LuaThoughtEntry(
        string ScriptChunkName,
        int Turn,
        string Phase,
        string Summary,
        DateTime TimestampUtc,
        string RoomInfo = null);

    public sealed record ExternalAgentDecisionRequest(
        string ScriptChunkName,
        int Turn,
        string Phase,
        int BotLp,
        int EnemyLp,
        string Reason,
        IReadOnlyList<string> Candidates);
}
