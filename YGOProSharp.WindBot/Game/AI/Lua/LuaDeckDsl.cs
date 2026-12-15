using System;
using System.Collections;
using System.Collections.Generic;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot.Game.AI.Lua
{
    /// <summary>
    /// 面向 Lua 卡组脚本的声明式 DSL 委托（兼顾固定参数与变参，确保 XLua/MoonSharp/NLua/Lua-CSharp 按 0~3 参数均可无障碍调用）。
    /// </summary>
    public delegate void LuaDslAction0();
    public delegate void LuaDslAction1(object arg1 = null);
    public delegate void LuaDslAction2(object arg1 = null, object arg2 = null);
    public delegate void LuaDslAction3(object arg1 = null, object arg2 = null, object arg3 = null);
    public delegate void LuaDslVarArgs(params object[] args);

    /// <summary>
    /// 类似 xmake.lua 的声明式 Lua 卡组 DSL 宿主。
    /// 支持 <c>deck("Name") ... deck_end()</c> 作用域、<c>set_*</c> 元数据配置、
    /// <c>add_executor</c>/<c>add_executors</c>/<c>add_default</c> 规则注册、
    /// <c>on_activate</c>/<c>on_summon</c> 等动作简写，以及 <c>on_new_turn</c>/<c>on_select_card</c> 等全套生命周期钩子。
    /// </summary>
    public sealed partial class LuaDeckDsl
    {
        private readonly LuaDeckExecutor _executor;
        private readonly ILuaScriptContext _context;
        private readonly string _targetDeckName;

        private bool _hasDeckScopes;
        private bool _activeScope = true;
        internal LuaStrategyDsl Plans { get; }
        private readonly Dictionary<string, ILuaFunction> _components = new(StringComparer.Ordinal);
        private readonly HashSet<string> _applying = new(StringComparer.Ordinal);

        private List<Action> _pendingRules = [];
        internal LuaHookBindings Hooks { get; }

        /// <summary>
        /// 脚本中通过 <c>deck("...")</c> 声明的生效卡组名称。
        /// </summary>
        public string DeclaredDeckName { get; private set; }

        /// <summary>
        /// 脚本中通过 <c>set_deckfile("...")</c> 声明的默认 .ydk 文件名。
        /// </summary>
        public string DeclaredDeckFile { get; private set; }

        /// <summary>
        /// 脚本中通过 <c>set_level("...")</c> 声明的难度等级。
        /// </summary>
        public string DeclaredLevel { get; private set; }

        /// <summary>
        /// 脚本中通过 <c>set_override(bool)</c> 声明的覆盖标记。
        /// </summary>
        public bool? DeclaredAllowOverride { get; private set; }

        /// <summary>
        /// 脚本中通过 <c>set_description("...")</c> 声明的说明文本。
        /// </summary>
        public string DeclaredDescription { get; private set; }

        /// <summary>
        /// 脚本中通过 <c>set_author("...")</c> 声明的作者信息。
        /// </summary>
        public string DeclaredAuthor { get; private set; }

        /// <summary>
        /// 脚本中通过 <c>set_throw_on_error(bool)</c> 覆盖的异常处理策略。
        /// </summary>
        public bool? DeclaredThrowOnError { get; private set; }

        internal LuaDeckDsl(LuaDeckExecutor executor, LuaScriptHost host, string targetDeckName)
        {
            _executor = executor ?? throw new ArgumentNullException(nameof(executor));
            _context = host.Context;
            Hooks = new LuaHookBindings(host, () => _activeScope, message => new InvalidOperationException(message));
            Plans = new LuaStrategyDsl(_context, () => _activeScope);
            _targetDeckName = string.IsNullOrWhiteSpace(targetDeckName) ? null : targetDeckName.Trim();
            if (_targetDeckName != null && DeckScriptNames.HasExtension(_targetDeckName))
                _targetDeckName = DeckScriptNames.LogicalName(_targetDeckName);
        }

        /// <summary>
        /// 将 xmake 风格的全局 DSL 函数注入到当前 Lua 上下文。
        /// </summary>
        internal void BindGlobals()
        {
            _context.SetGlobal("Dsl", this);
            Plans.Bind();

            // 作用域与元数据（类似 xmake 的 target / target_end / set_*）
            _context.SetGlobal("deck", (LuaDslAction1)Deck);
            _context.SetGlobal("deck_end", (LuaDslAction0)DeckEnd);
            _context.SetGlobal("component", (LuaDslAction2)DefineComponent);
            _context.SetGlobal("add_component", (LuaDslAction2)AddComponent);
            _context.SetGlobal("set_deckfile", (LuaDslAction1)SetDeckFile);
            _context.SetGlobal("set_level", (LuaDslAction1)SetLevel);
            _context.SetGlobal("set_override", (LuaDslAction1)SetOverride);
            _context.SetGlobal("set_description", (LuaDslAction1)SetDescription);
            _context.SetGlobal("set_author", (LuaDslAction1)SetAuthor);
            _context.SetGlobal("set_throw_on_error", (LuaDslAction1)SetThrowOnError);

            // 规则注册（类似 xmake 的 add_*；使用具名带默认参数的方法以确保反射绑定保留 Optional 参数元数据）
            _context.SetGlobal("add_executor", (LuaDslAction3)AddExecutorRule);
            _context.SetGlobal("add_executors", (LuaDslAction3)AddExecutorsRule);
            _context.SetGlobal("add_rule_group", (LuaDslAction1)AddRuleGroup);
            _context.SetGlobal("add_default", (LuaDslAction3)AddDefaultRule);

            // 按 ExecutorType 提供的动作简写（具名默认参数方法，兼容 NLua/XLua/MoonSharp 1~2 参数调用）
            _context.SetGlobal("on_activate", (LuaDslAction2)OnActivateRule);
            _context.SetGlobal("on_summon", (LuaDslAction2)OnSummonRule);
            _context.SetGlobal("on_spsummon", (LuaDslAction2)OnSpSummonRule);
            _context.SetGlobal("on_repos", (LuaDslAction2)OnReposRule);
            _context.SetGlobal("on_monster_set", (LuaDslAction2)OnMonsterSetRule);
            _context.SetGlobal("on_spell_set", (LuaDslAction2)OnSpellSetRule);
            _context.SetGlobal("on_summon_or_set", (LuaDslAction2)OnSummonOrSetRule);
            _context.SetGlobal("on_goto_battle", (LuaDslAction1)OnGoToBattleRule);
            _context.SetGlobal("on_goto_main2", (LuaDslAction1)OnGoToMain2Rule);
            _context.SetGlobal("on_goto_end", (LuaDslAction1)OnGoToEndRule);
            _context.SetGlobal("on_surrender", (LuaDslAction1)OnSurrenderRule);
            _context.SetGlobal("emit_thought", (LuaDslAction1)EmitThoughtGlobal);
            _context.SetGlobal("ask_external_agent", (Func<object, object, object>)AskExternalAgentGlobal);

            // 生命周期与决策钩子（由 YGOProSharp.Generators 从 Executor 虚方法编译期自动生成绑定）
            BindGeneratedHooks();
        }

        private void DefineComponent(object name, object apply)
        {
            if (!_activeScope)
                return;
            if (name is not string key || string.IsNullOrWhiteSpace(key) || apply == null ||
                _components.ContainsKey(key))
                throw new ArgumentException($"无效或重复的卡组组件 '{name}'。");
            _components.Add(key, Hooks.ResolveCallback(apply, key));
        }

        private void AddComponent(object name, object options = null)
        {
            if (!_activeScope)
                return;
            if (name is not string key || !_components.TryGetValue(key, out ILuaFunction apply))
                throw new ArgumentException($"未知卡组组件 '{name}'。");
            if (_applying.Count >= 32 || !_applying.Add(key))
                throw new InvalidOperationException($"卡组组件嵌套过深或存在循环引用 '{key}'。");
            try
            {
                apply.Call(options);
            }
            finally
            {
                _applying.Remove(key);
            }
        }

        public void Deck(object name)
        {
            string scopeName = name?.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(scopeName))
                throw new ArgumentException("deck(name) requires a non-empty deck name.", nameof(name));

            Plans.EndGroup();
            _hasDeckScopes = true;
            // 未指定目标时，选中第一次声明的卡组，允许同一作用域分段声明。
            string target = _targetDeckName ?? DeclaredDeckName ?? scopeName;
            _activeScope = string.Equals(target, scopeName, StringComparison.OrdinalIgnoreCase);
            if (_activeScope)
                DeclaredDeckName = scopeName;
        }

        public void DeckEnd()
        {
            Plans.EndGroup();
            _activeScope = true;
        }

        internal void ValidateTarget(string chunkName)
        {
            if (_hasDeckScopes && DeclaredDeckName == null)
                throw new InvalidOperationException($"卡组脚本 {chunkName} 未声明目标 deck({_targetDeckName})。");
        }

        public void SetDeckFile(object fileName)
        {
            if (!_activeScope)
                return;

            string text = fileName?.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(text))
                return;

            DeclaredDeckFile = text;
            _executor.Deck = text;
        }

        public void SetLevel(object level)
        {
            if (!_activeScope)
                return;

            string text = level?.ToString()?.Trim();
            if (!string.IsNullOrWhiteSpace(text))
                DeclaredLevel = text;
        }

        public void SetOverride(object allowOverride)
        {
            if (!_activeScope)
                return;

            if (LuaValueConverter.TryToBoolean(allowOverride, out bool value))
                DeclaredAllowOverride = value;
        }

        public void SetDescription(object description)
        {
            if (!_activeScope)
                return;

            DeclaredDescription = description?.ToString();
        }

        public void SetAuthor(object author)
        {
            if (!_activeScope)
                return;

            DeclaredAuthor = author?.ToString();
        }

        public void EmitThoughtGlobal(object summary = null)
        {
            if (summary != null)
                _executor.EmitThought(summary.ToString());
        }

        public object AskExternalAgentGlobal(object reason = null, object candidates = null)
        {
            return _executor.AskExternalAgent(reason?.ToString() ?? string.Empty, candidates);
        }

        public void SetThrowOnError(object enable)
        {
            if (!_activeScope)
                return;

            if (LuaValueConverter.TryToBoolean(enable, out bool value))
                DeclaredThrowOnError = value;
        }

        // 即使规则引用了脚本末尾的函数，仍按声明顺序注册，规则组不能越过具名回调。
        private void RegisterRule(Action register, object callback = null)
        {
            ObjectDisposedException.ThrowIf(_executor.IsDisposed, _executor);
            Hooks.TrackDirectFunction(callback);
            if (_pendingRules == null)
                register();
            else
                _pendingRules.Add(register);
        }

        internal void FlushRules()
        {
            var pending = _pendingRules;
            _pendingRules = null;
            foreach (var register in pending)
                register();
        }

        public void AddExecutorRule(object type, object cardIdOrCallback = null, object callback = null)
        {
            if (!_activeScope)
                return;

            ExecutorType executorType = ParseExecutorType(type);
            AddTypedRule(executorType, cardIdOrCallback, callback);
        }

        public void AddExecutorsRule(object type, object cardIds, object callback = null)
        {
            if (!_activeScope)
                return;

            ExecutorType executorType = ParseExecutorType(type);
            var ids = ResolveCardIds(cardIds);
            if (ids.Length == 0)
                throw new ArgumentException("add_executors 需要非空的卡号列表。", nameof(cardIds));
            RegisterRule(() => _executor.AddLuaExecutors(executorType, ids, callback), callback);
        }

        public void AddRuleGroup(object name)
        {
            if (!_activeScope)
                return;
            if (name is not string text || !Enum.TryParse<DeckRuleGroup>(text, true, out var group)
                || !string.Equals(Enum.GetName(group), text, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"未知规则组 '{name}'。可用组为 {string.Join(", ", Enum.GetNames<DeckRuleGroup>())}。");
            RegisterRule(() => _executor.AddRuleGroup(group));
        }

        public void AddDefaultRule(object type, object cardIdOrRuleName, object ruleName = null)
        {
            if (!_activeScope)
                return;

            ExecutorType executorType = ParseExecutorType(type);

            if (ruleName == null && cardIdOrRuleName is string directRuleName)
            {
                RegisterRule(() => _executor.AddDefaultExecutor(executorType, -1, directRuleName));
                return;
            }

            if (!LuaValueConverter.TryToInt32(cardIdOrRuleName, out int cardId))
            {
                throw new ArgumentException(
                    "add_default(type, cardId, ruleName) or add_default(type, ruleName) received invalid arguments.",
                    nameof(cardIdOrRuleName));
            }

            string resolvedRuleName = ruleName?.ToString();
            if (string.IsNullOrWhiteSpace(resolvedRuleName))
                throw new ArgumentException("add_default requires a non-empty DefaultExecutor rule name.", nameof(ruleName));

            RegisterRule(() => _executor.AddDefaultExecutor(executorType, cardId, resolvedRuleName));
        }

        public void OnActivateRule(object cardIdOrCallback = null, object callback = null) => AddTypedRule(ExecutorType.Activate, cardIdOrCallback, callback);
        public void OnSummonRule(object cardIdOrCallback = null, object callback = null) => AddTypedRule(ExecutorType.Summon, cardIdOrCallback, callback);
        public void OnSpSummonRule(object cardIdOrCallback = null, object callback = null) => AddTypedRule(ExecutorType.SpSummon, cardIdOrCallback, callback);
        public void OnReposRule(object cardIdOrCallback = null, object callback = null) => AddTypedRule(ExecutorType.Repos, cardIdOrCallback, callback);
        public void OnMonsterSetRule(object cardIdOrCallback = null, object callback = null) => AddTypedRule(ExecutorType.MonsterSet, cardIdOrCallback, callback);
        public void OnSpellSetRule(object cardIdOrCallback = null, object callback = null) => AddTypedRule(ExecutorType.SpellSet, cardIdOrCallback, callback);
        public void OnSummonOrSetRule(object cardIdOrCallback = null, object callback = null) => AddTypedRule(ExecutorType.SummonOrSet, cardIdOrCallback, callback);
        public void OnGoToBattleRule(object callback = null) => AddTypedRule(ExecutorType.GoToBattlePhase, callback, null);
        public void OnGoToMain2Rule(object callback = null) => AddTypedRule(ExecutorType.GoToMainPhase2, callback, null);
        public void OnGoToEndRule(object callback = null) => AddTypedRule(ExecutorType.GoToEndPhase, callback, null);
        public void OnSurrenderRule(object callback = null) => AddTypedRule(ExecutorType.Surrender, callback, null);

        private void AddTypedRule(ExecutorType executorType, object cardIdOrCallback, object callback)
        {
            if (!_activeScope)
                return;

            // 1 参（无 cardId 与回调）：等价于 Executor.AddExecutor(type)
            if (cardIdOrCallback == null && callback == null)
            {
                RegisterRule(() => _executor.AddExecutor(executorType));
                return;
            }

            if (LuaValueConverter.TryToInt32(cardIdOrCallback, out int cardId))
            {
                RegisterRule(() => _executor.AddLuaExecutor(executorType, cardId, callback), callback);
                return;
            }
            if (callback != null || cardIdOrCallback is double or float or long or uint)
                throw new ArgumentException($"{executorType} 的卡号需要 32 位整数。", nameof(cardIdOrCallback));

            // 2 参且实参是回调（不限卡号）
            RegisterRule(() => _executor.AddLuaExecutor(executorType, -1, cardIdOrCallback), cardIdOrCallback);
        }

        private void BindHook(string dslName, string hookName) => Hooks.Bind(dslName, hookName);

        private static ExecutorType ParseExecutorType(object type)
        {
            if (LuaValueConverter.TryToEnum(type, out ExecutorType parsed))
                return parsed;

            throw new ArgumentException($"Invalid ExecutorType value '{type}'.", nameof(type));
        }

        private int[] ResolveCardIds(object cardIds)
        {
            if (cardIds is IList<int> ids)
                return ids.ToArray();
            if (LuaValueConverter.TryToInt32(cardIds, out int single))
                return [single];

            // 优先读取原值。直接转换成 int 列表可能截断小数或跳过无效项。
            IEnumerable items;
            if (_context.TryConvertList(cardIds, out IList<object> raw) && raw != null)
                items = raw;
            else if (_context.TryConvertList(cardIds, out IList<int> converted) && converted != null)
                return converted.ToArray();
            else if (cardIds is IEnumerable sequence && cardIds is not string)
                items = sequence;
            else
                throw new ArgumentException("add_executors 需要整数卡号或卡号列表。", nameof(cardIds));

            List<int> result = [];
            foreach (object item in items)
            {
                if (!LuaValueConverter.TryToInt32(item, out int id))
                    throw new ArgumentException($"add_executors 第 {result.Count + 1} 个卡号不是 32 位整数。", nameof(cardIds));
                result.Add(id);
            }
            return result.ToArray();
        }
    }
}
