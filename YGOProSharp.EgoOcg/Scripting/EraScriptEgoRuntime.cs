using System.Collections.Frozen;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using NLua;
using NLua.Exceptions;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Formats;

#if EGOCG_HAS_ERASCRIPT
using EraScript;
using EraScript.Ast;
using EraScript.CodeGen;
using EraScript.Diagnostics;
using EraScript.LuaInterop;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;
#endif

namespace YGOProSharp.EgoOcg.Scripting;

/// <summary>
/// EraScript 编译结果抽象（隔离外置编译器依赖，即使未挂接本地 EraScript 仓库也保持稳定契约）。
/// </summary>
public sealed record EgoEraCompileResult(
    bool Success,
    string LuaCode,
    IReadOnlyList<string> Diagnostics);

/// <summary>
/// 统一工厂入口：底层统一使用移动端友好的原生 C Lua 5.4（<c>NLua</c>）运行全部 <c>.lua</c> 与编译后 <c>.ers</c> 脚本。
/// </summary>
public static class EraScriptEgoRuntimeFactory
{
    public static bool IsAvailable =>
#if EGOCG_HAS_ERASCRIPT
        true;
#else
        false;
#endif

    public static bool IsLuaAvailable => true;

    public static IEgoLuaRuntime TryCreate() => new EraScriptEgoRuntime();

    public static EgoEraCompileResult CompileToLua(
        string eraSource,
        EgoLuaApiTarget target = EgoLuaApiTarget.EdoCompat,
        string fileName = "card.ers")
    {
#if EGOCG_HAS_ERASCRIPT
        return EraScriptEgoRuntime.CompileEraScriptToLua(eraSource, target, fileName);
#else
        return new EgoEraCompileResult(false, string.Empty, ["EraScript 编译器未启用（未检测到本地 EraScript 仓库）。"]);
#endif
    }
}

/// <summary>
/// 基于原生 C <c>Lua 5.4</c>（<c>NLua</c>，支持 Android/iOS/桌面端）的 EgoOcg 统一脚本运行时：
/// 1) 原生支持 Lua 5.4 位运算符（<c>&amp; | ~ &lt;&lt; &gt;&gt; //</c>）、64 位整数、<c>goto</c>、<c>utf8</c> 与 <c>local x &lt;const&gt;</c>，彻底移除 Lua 5.2 转译器；
/// 2) 通过纯 Lua 词法闭包代理注册表与 <c>coroutine.yield</c> 蹦床桥接 <see cref="EgoInteractionGate"/>，实现零 C 调用边界冲突的选卡/YesNo/选项挂起；
/// 3) 内置严格安全沙箱（禁用 <c>os/io/package/debug/load/dofile/loadfile/luanet</c>、反射拦截、<c>string.rep</c> 64KB 上限与指令/耗时熔断）。
/// </summary>
public sealed partial class EraScriptEgoRuntime : IEgoLuaRuntime, IEgoScriptCallbackBinder
{
    internal const int ProxyKindCard = 1;
    internal const int ProxyKindGroup = 2;
    internal const int ProxyKindEffect = 3;

    internal readonly record struct HostReturn(
        int Tag,
        object? First = null,
        object? Second = null,
        int FirstProxyId = 0,
        int SecondProxyId = 0,
        object?[]? MultiValues = null,
        int[]? MultiProxyIds = null)
    {
        public static HostReturn Zero => new(0);
        public static HostReturn Yield => new(-1);
        public static HostReturn Single(object? val, int proxyId = 0) => new(1, First: val, FirstProxyId: proxyId);
        public static HostReturn Pair(object? a, object? b, int pa = 0, int pb = 0) => new(2, First: a, Second: b, FirstProxyId: pa, SecondProxyId: pb);
        public static HostReturn Many(object?[] values, int[]? proxyIds = null) => values.Length switch
        {
            0 => Zero,
            1 => Single(values[0], proxyIds is { Length: >= 1 } ? proxyIds[0] : 0),
            2 => Pair(values[0], values[1], proxyIds is { Length: >= 1 } ? proxyIds[0] : 0, proxyIds is { Length: >= 2 } ? proxyIds[1] : 0),
            _ => new(values.Length, MultiValues: values, MultiProxyIds: proxyIds)
        };
    }

    internal sealed class HostCallContext(EraScriptEgoRuntime runtime, object?[] args, bool isYieldable)
    {
        public EraScriptEgoRuntime Runtime { get; } = runtime;
        public object?[] Args { get; } = args;
        public bool IsYieldable { get; } = isYieldable;
        public int Count => Args.Length;

        public object? Get(int index) => (uint)index < (uint)Args.Length ? Args[index] : null;
        public bool GetBool(int index, bool defaultValue = false) =>
            (uint)index < (uint)Args.Length ? IsLuaTruthy(Args[index]) : defaultValue;
        public int GetInt32(int index, int defaultValue = 0) =>
            (uint)index < (uint)Args.Length && IsNumeric(Args[index]) ? ToInt32Unchecked(Args[index]!) : defaultValue;
        public uint GetUInt32(int index, uint defaultValue = 0U) =>
            (uint)index < (uint)Args.Length && IsNumeric(Args[index]) ? ToUInt32Unchecked(Args[index]!) : defaultValue;
        public long GetInt64(int index, long defaultValue = 0L) =>
            (uint)index < (uint)Args.Length && IsNumeric(Args[index]) ? ToInt64Unchecked(Args[index]!) : defaultValue;
        public ulong GetUInt64(int index, ulong defaultValue = 0UL) =>
            (uint)index < (uint)Args.Length && IsNumeric(Args[index]) ? ToUInt64Unchecked(Args[index]!) : defaultValue;
        public string? GetString(int index) =>
            (uint)index < (uint)Args.Length && Args[index] is not null ? Convert.ToString(Args[index], CultureInfo.InvariantCulture) : null;
        public object?[] Slice(int startIndex) =>
            startIndex >= Args.Length ? [] : Args[startIndex..];
    }

    private static readonly FrozenDictionary<string, FrozenDictionary<string, EgoLuaMethodSpec>> LibraryMethodIndex =
        EgoLuaBridge.GeneratedMethods
            .GroupBy(static m => m.Library, StringComparer.Ordinal)
            .ToFrozenDictionary(
                static g => g.Key,
                static g => g.ToFrozenDictionary(static m => m.LuaName, StringComparer.Ordinal),
                StringComparer.Ordinal);

    private readonly object _luaSync = new();
    private readonly Lua _lua;
    private readonly LuaFunction _makeCbFn;
    private readonly LuaFunction _ensureProxyFn;
    private readonly LuaFunction _updateCardCodeFn;
    private readonly LuaFunction _ensureCardTableFn;
    private readonly LuaFunction _installLibsFn;
    private readonly LuaFunction _callSyncFn;
    private readonly LuaFunction _coStartFn;
    private readonly LuaFunction _coStepFn;
    private readonly LuaFunction _newTableFn;
    private readonly LuaFunction _setMetatableFn;
    private readonly LuaFunction _lookupPidFn;
    private readonly LuaTable _retValsTable;
    private readonly LuaTable _retPidsTable;
    private readonly LuaTable _yieldSentinel;

    private readonly List<object?> _handleToObject = [null]; // 1-based handle table
    private readonly Dictionary<object, int> _objectToHandle = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<int, Func<HostCallContext, HostReturn>> _callbacks = [];
    private readonly Dictionary<uint, LuaTable> _cardScriptTables = [];
    private readonly Dictionary<uint, LuaFunction> _cardInitialEffects = [];
    private readonly Dictionary<EgoCardKey, LuaFunction> _cardInitialEffectsByKey = [];

    private int _nextCallbackId;
    private EgoDuel? _duel;
    private EgoLuaBridge? _bridge;
    private LuaTable? _cardLibTable;
    private LuaTable? _groupLibTable;
    private LuaTable? _effectLibTable;
    private LuaTable? _duelLibTable;
    private LuaTable? _debugLibTable;
    private (LuaTable ScriptTable, uint CardCode)? _activeGetIdContext;
    private Func<CancellationToken, ValueTask<HostReturn>>? _pendingAsyncOp;

    private int _execScopeDepth;
    private int _retStackTop;
    private int _currentBatches;
    private int _maxInstructionBatches = 500;
    private long _deadlineTickCount;
    private bool _budgetExceeded;
    private bool _eraIntrinsicsLoaded;
    private bool _disposed;

    public EraScriptEgoRuntime()
    {
        _lua = new Lua();
        _lua.State.Encoding = Encoding.UTF8;

        _lua["__ego_host_dispatch"] = (Func<int, object?, object?, int, bool, long>)HostDispatch;
        _lua["__ego_step_guard"] = (Action)CheckExecutionBudget;
        _lua["__ego_is_budget_exceeded"] = (Func<bool>)(() => _budgetExceeded);

        object[] boot = _lua.DoString(BootstrapLuaSource, "<ego_nlua_bootstrap>.lua")
            ?? throw new InvalidOperationException("Failed to initialize NLua 5.4 sandbox bootstrap.");

        _makeCbFn = (LuaFunction)boot[0];
        _ensureProxyFn = (LuaFunction)boot[1];
        _updateCardCodeFn = (LuaFunction)boot[2];
        _ensureCardTableFn = (LuaFunction)boot[3];
        _installLibsFn = (LuaFunction)boot[4];
        _callSyncFn = (LuaFunction)boot[5];
        _coStartFn = (LuaFunction)boot[6];
        _coStepFn = (LuaFunction)boot[7];
        _newTableFn = (LuaFunction)boot[8];
        _setMetatableFn = (LuaFunction)boot[9];
        _retValsTable = (LuaTable)boot[10];
        _retPidsTable = (LuaTable)boot[11];
        _yieldSentinel = (LuaTable)boot[12];
        _lookupPidFn = (LuaFunction)boot[13];

        InstallV2HookInterceptor();
    }

#if EGOCG_HAS_ERASCRIPT
    public static EgoEraCompileResult CompileEraScriptToLua(
        string eraSource,
        EgoLuaApiTarget target = EgoLuaApiTarget.EdoCompat,
        string fileName = "card.ers")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eraSource);
        HostTypeCatalog catalog = BuildEgoCatalog(target);
        EraCompiler compiler = new(catalog);
        compiler.DiagnosticOptions.EnableLuaCompatHints = false;

        LuaTarget luaTarget = target == EgoLuaApiTarget.YgoCompat ? LuaTarget.Lua53 : LuaTarget.Lua54;
        EraEmitOptions emitOptions = EraEmitOptions.ForTarget(luaTarget) with { EmitLuaAnnotations = true };
        EraCompileResult res = compiler.Compile(eraSource, fileName, emitOptions: emitOptions);

        string[] diagnostics = res.Diagnostics
            .Select(static d => $"[{d.Severity}:{d.Code}] L{d.Span.Line}: {d.Message}")
            .ToArray();

        return new EgoEraCompileResult(res.Success, res.Success ? EmitOcgLua(res, emitOptions) : string.Empty, diagnostics);
    }

    // LuaLS 的宿主表将静态函数和实例方法合在一起。仅为实例接收者补回方法信息，
    // 使 e.SetType(...) 发射为 e:SetType(...)，同时保留 Effect.CreateEffect(c) 等静态调用。
    internal static string EmitOcgLua(EraCompileResult result, EraEmitOptions options, EraScriptFile? rewritten = null)
    {
        // 常见卡脚把入口写在最前。Lua 的 local function 从声明处才可见，
        // 因此在后面只有辅助函数时，将入口移到这些函数之后。
        var source = rewritten ?? result.Ast!;
        if (source.Declarations.OfType<FunctionDecl>().FirstOrDefault(f => f.Name == "initial_effect") is { } start &&
            source.Declarations[^1] != start)
        {
            var ordered = source.Declarations.ToList();
            if (ordered.Skip(ordered.IndexOf(start) + 1).All(d => d is FunctionDecl))
            {
                ordered.Remove(start);
                ordered.Add(start);
                rewritten = source with { Declarations = ordered };
            }
        }
        TypeCheckResult types = result.TypeInfo!;
        Dictionary<string, InterfaceType> interfaces = new(StringComparer.Ordinal);
        var expressions = new Dictionary<EraExpr, EraType>(types.ExprTypes);
        foreach (var (expr, type) in types.ExprTypes)
        {
            if (type.UnwrapNullable() is not HostObjectType { Name: "Card" or "Effect" or "Group" } host ||
                expr is IdentExpr ident && ident.Name == host.Name)
                continue;
            if (!interfaces.TryGetValue(host.Name, out InterfaceType? instance))
            {
                var methods = new Dictionary<string, FunctionType>(StringComparer.Ordinal);
                foreach (var spec in EgoLuaApiGenerator.ScriptMethods)
                    if (spec.Library == host.Name && spec.IsInstanceMethod &&
                        host.Members.GetValueOrDefault(spec.LuaName) is FunctionType fn)
                        methods[spec.LuaName] = fn;
                interfaces.Add(host.Name, instance = new InterfaceType(host.Name, methods));
            }
            expressions[expr] = instance;
        }
        if (interfaces.Count == 0 && rewritten is null)
            return result.LuaCode;
        TypeCheckResult bound = new(types.Diagnostics, expressions, types.Classes, types.Records,
            types.ComptimeValues, types.UsingBindings, types.TypeHints, types.Functions, types.TopLevelSymbols, types.Exports);
        return LuaEmitter.Emit(rewritten ?? result.Ast!, bound, options).LuaCode;
    }

    internal static HostTypeCatalog BuildEgoCatalog(EgoLuaApiTarget target)
    {
        HostTypeCatalog catalog = HostTypeCatalog.CreateStandalone()
            .RegisterConfigKind(EgoErcLoader.RegisteredConfigKinds);

        LuaAnnotationLoader.LoadFromSource(catalog, EgoV2ApiDeclarations.GenerateCompilerDeclarations(), "ego/ego-v2.d.lua");
        foreach (string hookName in EgoV2ApiDeclarations.RegisteredHookNames)
            catalog.RegisterHookAttribute(hookName, defaultContextTypeName: "EffectContext", isKojoHook: false);

        string metaLua = EgoLuaApiGenerator.GenerateLuaLsDeclarations(target);
        LuaAnnotationLoader.LoadFromSource(catalog, metaLua, "ego-ocg.d.lua");
        return catalog;
    }
#endif

    public void Attach(EgoDuel duel, EgoLuaBridge bridge)
    {
        lock (_luaSync)
        {
            _duel = duel ?? throw new ArgumentNullException(nameof(duel));
            _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
            _bridge.SetCallbackBinder(this);

            EnsureEraIntrinsicsBootstrapped();
            InstallGeneratedConstants();
            InstallGeneratedLibraries();
            InstallCardEffectDebugCallbacks();
            InstallDuelAndGroupCallbacks();
            _installLibsFn.Call(_cardLibTable, _groupLibTable, _effectLibTable, _duelLibTable, _debugLibTable);
            InstallAuxiliaryHelpers();
        }
    }

    public bool ExecuteCardEraScript(EgoCardKey cardKey, string scriptName, ReadOnlySpan<byte> scriptBytes)
    {
        ThrowIfDisposed();
        return ExecuteScriptCore(scriptName, scriptBytes, explicitCardKey: cardKey);
    }

    public bool ExecuteScript(string scriptName, ReadOnlySpan<byte> scriptBytes)
    {
        ThrowIfDisposed();
        uint extracted = TryExtractCardCode(scriptName);
        EgoCardKey? inferredKey = extracted != 0 ? EgoCardKey.FromLegacyCode(extracted) : (EgoCardKey?)null;
        return ExecuteScriptCore(scriptName, scriptBytes, explicitCardKey: inferredKey);
    }

    public bool InvokeCardInitialEffect(EgoCard card)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(card);

        lock (_luaSync)
        {
            bool invokedAny = InvokeV2InitialHooksAndSetup(card);
            if (invokedAny)
                return true;

            uint code = card.OriginalCode;
            LuaFunction? initFn = null;
            if (!_cardInitialEffectsByKey.TryGetValue(card.CardKey, out initFn) &&
                !_cardInitialEffects.TryGetValue(code, out initFn) &&
                GetOrCreateCardScriptTable(code) is { } tbl)
            {
                initFn = tbl["initial_effect"] as LuaFunction;
            }

            if (initFn is null)
                return false;

            EnterExecutionScope();
            try
            {
                _ = InvokeLuaSync(initFn, [card]);
                return true;
            }
            catch (TimeoutException)
            {
                _duel?.Log($"initial_effect timed out (c{code}).", EgoLogType.Error);
                return false;
            }
            catch (Exception ex)
            {
                _duel?.Log($"[LuaError] initial_effect (c{code}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
                return false;
            }
            finally
            {
                ExitExecutionScope();
            }
        }
    }

    // ==================== IEgoScriptCallbackBinder ====================

    public Func<EgoEffectContext, bool> BindPredicate(object callable, bool passCheckFlag) =>
        ctx =>
        {
            if (callable is not LuaFunction fn)
                return false;
            if (passCheckFlag)
            {
                object?[] checkRes = InvokeLegacyEffectSync(fn, ctx, chk: 0, isCondition: false);
                if (!IsLuaTruthy(checkRes.Length > 0 ? checkRes[0] : true))
                    return false;
                object?[] execRes = InvokeLegacyEffectSync(fn, ctx, chk: 1, isCondition: false);
                return execRes.Length == 0 || execRes[0] is null || IsLuaTruthy(execRes[0]);
            }

            object?[] condRes = InvokeLegacyEffectSync(fn, ctx, chk: null, isCondition: true);
            return condRes.Length > 0 && IsLuaTruthy(condRes[0]);
        };

    public Func<EgoEffectContext, bool> BindCheckPredicate(object callable) =>
        ctx =>
        {
            if (callable is not LuaFunction fn)
                return false;
            object?[] checkRes = InvokeLegacyEffectSync(fn, ctx, chk: 0, isCondition: false);
            return checkRes.Length > 0 && IsLuaTruthy(checkRes[0]);
        };

    public Action<EgoEffectContext> BindOperation(object callable) =>
        ctx =>
        {
            if (callable is LuaFunction fn)
                _ = InvokeLegacyEffectSync(fn, ctx, chk: null, isCondition: false);
        };

    public Func<EgoEffectContext, CancellationToken, ValueTask<bool>> BindAsyncPredicate(object callable, bool passCheckFlag) =>
        async (ctx, ct) =>
        {
            if (callable is not LuaFunction fn)
                return false;
            if (passCheckFlag)
            {
                object?[] checkRes = InvokeLegacyEffectSync(fn, ctx, chk: 0, isCondition: false);
                if (!IsLuaTruthy(checkRes.Length > 0 ? checkRes[0] : true))
                    return false;
                object?[] execRes = await InvokeLegacyEffectCoroutineAsync(fn, ctx, chk: 1, ct);
                return execRes.Length == 0 || execRes[0] is null || IsLuaTruthy(execRes[0]);
            }

            object?[] condRes = InvokeLegacyEffectSync(fn, ctx, chk: null, isCondition: true);
            return condRes.Length > 0 && IsLuaTruthy(condRes[0]);
        };

    public Func<EgoEffectContext, CancellationToken, ValueTask<bool>> BindAsyncExecPredicate(object callable) =>
        async (ctx, ct) =>
        {
            if (callable is not LuaFunction fn)
                return false;
            object?[] execRes = await InvokeLegacyEffectCoroutineAsync(fn, ctx, chk: 1, ct);
            return execRes.Length == 0 || execRes[0] is null || IsLuaTruthy(execRes[0]);
        };

    public Func<EgoEffectContext, CancellationToken, ValueTask> BindAsyncOperation(object callable) =>
        async (ctx, ct) =>
        {
            if (callable is LuaFunction fn)
                _ = await InvokeLegacyEffectCoroutineAsync(fn, ctx, chk: null, ct);
        };

    public Func<EgoEffect, EgoCard, bool> BindTargetFilter(object callable) =>
        (eff, card) =>
        {
            if (callable is not LuaFunction fn)
                return false;
            try
            {
                object?[] res = InvokeLuaSyncLocked(fn, [eff, card]);
                return res.Length > 0 && IsLuaTruthy(res[0]);
            }
            catch (Exception ex)
            {
                _duel?.Log($"[LuaError] TargetFilter (c{eff.Handler.OriginalCode}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
                return false;
            }
        };

    public Func<EgoEffect, EgoCard?, int> BindValueInt(object callable) =>
        (eff, card) =>
        {
            if (callable is not LuaFunction fn)
                return 0;
            try
            {
                object?[] args = card is not null ? [eff, card] : [eff];
                object?[] res = InvokeLuaSyncLocked(fn, args);
                if (res.Length == 0 || res[0] is null)
                    return 0;
                if (res[0] is bool b)
                    return b ? 1 : 0;
                return IsNumeric(res[0]) ? ToInt32Unchecked(res[0]!) : 0;
            }
            catch (Exception ex)
            {
                _duel?.Log($"[LuaError] Value (c{eff.Handler.OriginalCode}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
                return 0;
            }
        };

    public Func<EgoEffect, EgoEffect, bool> BindImmuneFilter(object callable) =>
        (eff, sourceEffect) =>
        {
            if (callable is not LuaFunction fn)
                return false;
            try
            {
                object?[] res = InvokeLuaSyncLocked(fn, [eff, sourceEffect]);
                return res.Length > 0 && IsLuaTruthy(res[0]);
            }
            catch (Exception ex)
            {
                _duel?.Log($"[LuaError] ImmuneFilter (c{eff.Handler.OriginalCode}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
                return false;
            }
        };

    public Func<EgoEffect, int, int, bool> BindChainLimit(object callable) =>
        (eff, rp, tp) =>
        {
            if (callable is not LuaFunction fn)
                return true;
            try
            {
                object?[] res = InvokeLuaSyncLocked(fn, [eff, (long)rp, (long)tp]);
                return res.Length == 0 || IsLuaTruthy(res[0]);
            }
            catch (Exception ex)
            {
                _duel?.Log($"[LuaError] ChainLimit: {ExtractLuaMessage(ex)}", EgoLogType.Error);
                return true;
            }
        };

    public bool EvaluateCustomPredicate(object callable, ReadOnlySpan<object?> args)
    {
        if (callable is not LuaFunction fn)
            return false;
        try
        {
            object?[] res = InvokeLuaSyncLocked(fn, args);
            return res.Length > 0 && IsLuaTruthy(res[0]);
        }
        catch (Exception ex)
        {
            _duel?.Log($"[LuaError] CustomPredicate: {ExtractLuaMessage(ex)}", EgoLogType.Error);
            return false;
        }
    }

    public void Dispose()
    {
        lock (_luaSync)
        {
            if (_disposed)
                return;
            _disposed = true;
            _pendingAsyncOp = null;
            foreach (var script in _dslCards.Values)
                script.Dispose();
            _dslCards.Clear();
            _sharedComponents.Clear();
            _makeCbFn.Dispose();
            _ensureProxyFn.Dispose();
            _updateCardCodeFn.Dispose();
            _ensureCardTableFn.Dispose();
            _installLibsFn.Dispose();
            _callSyncFn.Dispose();
            _coStartFn.Dispose();
            _coStepFn.Dispose();
            _newTableFn.Dispose();
            _setMetatableFn.Dispose();
            _lookupPidFn.Dispose();
            _retValsTable.Dispose();
            _retPidsTable.Dispose();
            _yieldSentinel.Dispose();
            // NLua 1.7.9 的 Dispose 会清空翻译器，可能与 LuaBase 终结器的入队操作竞争。
            // Close 同步关闭虚拟机并移出全局池，翻译器留给 NLua.Lua 自身的终结器串行释放。
            _lua.Close();
        }
    }

    // ==================== 脚本执行、代理与协程内核 ====================

    private bool ExecuteScriptCore(string scriptName, ReadOnlySpan<byte> scriptBytes, EgoCardKey? explicitCardKey)
    {
        if (_duel is null || _bridge is null || scriptBytes.IsEmpty)
            return false;

        if (!OcgScriptSecurity.IsSafeLuaScriptPayload(scriptBytes, out string? rejectionReason))
        {
            _duel.Log($"Rejected unsafe script payload ({scriptName}): {rejectionReason}", EgoLogType.Error);
            return false;
        }

        lock (_luaSync)
        {
            EnsureEraIntrinsicsBootstrapped();

            string source = Encoding.UTF8.GetString(scriptBytes);
            uint cardCode = TryExtractCardCode(scriptName);
            if (cardCode == 0 && explicitCardKey is { IsEmpty: false } key)
                cardCode = key.TryGetLegacyCode(out uint legacy) ? legacy : key.ComputeSyntheticWireCode();

            bool isEraScript = scriptName.EndsWith(".ers", StringComparison.OrdinalIgnoreCase);
            LuaTable scriptTable = cardCode != 0 ? GetOrCreateCardScriptTable(cardCode) : CreateLuaTable();

            if (cardCode != 0)
            {
                _lua["self_table"] = scriptTable;
                _lua["self_code"] = (long)cardCode;
            }

            // Duel.LoadScript 可嵌套执行，内层组件库不能取代外层卡片的注册上下文。
            var previousContext = _activeGetIdContext;
            var previousDsl = _currentDsl;
            var previousHooks = _loadingHooks;
            _activeGetIdContext = (scriptTable, cardCode);
            _currentDsl = new EgoCardDsl(cardCode, _sharedComponents);
            _loadingHooks = [];
            EnterExecutionScope();
            try
            {
                string luaSourceToRun;
                if (isEraScript)
                {
#if EGOCG_HAS_ERASCRIPT
                    HostTypeCatalog catalog = BuildEgoCatalog(EgoLuaApiTarget.EgoUnified);
                    EraCompiler compiler = new(catalog);
                    compiler.DiagnosticOptions.EnableLuaCompatHints = false;
                    var emit = EraEmitOptions.ForTarget(LuaTarget.Lua54);
                    EraCompileResult compiled = compiler.Compile(source, scriptName, emitOptions: emit);
                    if (!compiled.Success)
                    {
                        foreach (EraDiagnostic diag in compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error))
                            _duel.Log($"EraScript [{diag.Code}] {scriptName}:{diag.Span.Line} {diag.Message}", EgoLogType.Error);
                        return false;
                    }
                    luaSourceToRun = EmitOcgLua(compiled, emit);
#else
                    _duel.Log($"EraScript compiler is not available ({scriptName}).", EgoLogType.Error);
                    return false;
#endif
                }
                else
                {
                    luaSourceToRun = source;
                }

                object[] returns = _lua.DoString(luaSourceToRun, scriptName) ?? [];
                if (_budgetExceeded)
                    throw new TimeoutException($"Script execution timed out ({scriptName}).");

                EgoLuaCard? blueprint = _currentDsl.Finish();
                LuaTable? exportedModule = returns.Length > 0 ? returns[0] as LuaTable : null;

                if (cardCode != 0 && _lua[$"c{cardCode}"] is LuaTable globalCardTbl)
                {
                    scriptTable = (LuaTable)_ensureCardTableFn.Call((long)cardCode, globalCardTbl)[0];
                    _cardScriptTables[cardCode] = scriptTable;
                }

                if (explicitCardKey is { IsEmpty: false } v2Key)
                {
                    if (blueprint is not null)
                    {
                        // 与导出的卡脚共用原生 Lua 回调。选卡通过已有协程挂起，不在宿主中代选第一张卡。
                        string initializer = EgoCardLuaGenerator.GenerateLua(blueprint, EgoLuaApiTarget.EdoCompat, initializer: true);
                        var script = (LuaFunction)_lua.DoString(initializer, $"{scriptName}.components.lua")[0];
                        if (_dslCards.Remove(v2Key, out var previous))
                            previous.Dispose();
                        _dslCards[v2Key] = script;
                    }
                    if (_loadingHooks.Count > 0)
                        _cardV2Hooks[v2Key] = _loadingHooks;
                    LuaFunction? setupFn = (exportedModule?["setup"] as LuaFunction) ?? (_lua["setup"] as LuaFunction);
                    if (setupFn is not null)
                    {
                        _cardV2SetupFunctions[v2Key] = setupFn;
                        _lua["setup"] = null;
                    }
                }
                else
                {
                    foreach (var (name, actions) in _currentDsl.Components)
                        _sharedComponents[name] = actions;
                }

                LuaFunction? initFn = (exportedModule?["initial_effect"] as LuaFunction)
                    ?? (scriptTable["initial_effect"] as LuaFunction)
                    ?? (_lua["initial_effect"] as LuaFunction);

                if (initFn is not null)
                {
                    if (explicitCardKey is { IsEmpty: false } initKey)
                        _cardInitialEffectsByKey[initKey] = initFn;
                    if (cardCode != 0)
                        _cardInitialEffects[cardCode] = initFn;
                    _lua["initial_effect"] = null;
                }

                return true;
            }
            catch (TimeoutException)
            {
                _duel.Log($"Script execution timed out ({scriptName}).", EgoLogType.Error);
                return false;
            }
            catch (Exception ex)
            {
                if (_budgetExceeded)
                {
                    _duel.Log($"Script execution timed out ({scriptName}).", EgoLogType.Error);
                    return false;
                }
                _duel.Log($"Script error ({scriptName}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
                return false;
            }
            finally
            {
                ExitExecutionScope();
                _currentDsl = previousDsl;
                _loadingHooks = previousHooks;
                _activeGetIdContext = previousContext;
                if (cardCode != 0)
                {
                    _lua["self_table"] = previousContext?.ScriptTable;
                    _lua["self_code"] = previousContext?.CardCode;
                }
            }
        }
    }

    private object?[] BuildLegacyEffectArgs(EgoEffectContext ctx, int? chk, bool isCondition)
    {
        if (ctx.SummonArguments is { } arguments)
        {
            // 召唤手续的 target/operation 在标准事件参数后接召唤卡和手续参数，不插入发动效果的 chk。
            return isCondition
                ? [ctx.Effect, ctx.Handler, .. arguments]
                : [ctx.Effect, (long)ctx.TriggerPlayer, ctx.EventGroup, (long)ctx.EventPlayer,
                    (long)ctx.EventValue, ctx.ReasonEffect, (long)(uint)ctx.Reason, (long)ctx.ReasonPlayer,
                    ctx.Handler, .. arguments];
        }

        bool isSummonProc = ctx.Effect.Code is EgoEffectCode.SpSummonProc or EgoEffectCode.SummonProc or EgoEffectCode.SetProc or EgoEffectCode.SpSummonProcG or EgoEffectCode.LimitSummonProc or EgoEffectCode.LimitSetProc;
        if (isSummonProc && isCondition && !chk.HasValue)
            return [ctx.Effect, ctx.Handler];

        if (chk.HasValue)
        {
            return isSummonProc
                ? [ctx.Effect, (long)ctx.TriggerPlayer, ctx.EventGroup, (long)ctx.EventPlayer, (long)ctx.EventValue, ctx.ReasonEffect, (long)(uint)ctx.Reason, (long)ctx.ReasonPlayer, (long)chk.Value, ctx.Handler]
                : [ctx.Effect, (long)ctx.TriggerPlayer, ctx.EventGroup, (long)ctx.EventPlayer, (long)ctx.EventValue, ctx.ReasonEffect, (long)(uint)ctx.Reason, (long)ctx.ReasonPlayer, (long)chk.Value];
        }

        return isSummonProc
            ? [ctx.Effect, (long)ctx.TriggerPlayer, ctx.EventGroup, (long)ctx.EventPlayer, (long)ctx.EventValue, ctx.ReasonEffect, (long)(uint)ctx.Reason, (long)ctx.ReasonPlayer, ctx.Handler]
            : [ctx.Effect, (long)ctx.TriggerPlayer, ctx.EventGroup, (long)ctx.EventPlayer, (long)ctx.EventValue, ctx.ReasonEffect, (long)(uint)ctx.Reason, (long)ctx.ReasonPlayer];
    }

    private object?[] InvokeLegacyEffectSync(LuaFunction fn, EgoEffectContext ctx, int? chk, bool isCondition)
    {
        try
        {
            return InvokeLuaSyncLocked(fn, BuildLegacyEffectArgs(ctx, chk, isCondition));
        }
        catch (Exception ex)
        {
            _duel?.Log($"[LuaError] Effect callback (c{ctx.Handler.OriginalCode}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
            return [false];
        }
    }

    private async ValueTask<object?[]> InvokeLegacyEffectCoroutineAsync(LuaFunction fn, EgoEffectContext ctx, int? chk, CancellationToken ct)
    {
        try
        {
            return await InvokeLuaCoroutineAsync(fn, BuildLegacyEffectArgs(ctx, chk, isCondition: false), $"c{ctx.Handler.OriginalCode}", ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _duel?.Log($"[LuaError] Async effect callback (c{ctx.Handler.OriginalCode}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
            return [false];
        }
    }

    internal object?[] InvokeLuaSyncLocked(LuaFunction fn, ReadOnlySpan<object?> args)
    {
        lock (_luaSync)
        {
            EnterExecutionScope();
            try
            {
                return InvokeLuaSync(fn, args);
            }
            finally
            {
                ExitExecutionScope();
            }
        }
    }

    internal object?[] InvokeLuaSync(LuaFunction fn, ReadOnlySpan<object?> args)
    {
        using LuaTable valsTbl = CreateLuaTable();
        using LuaTable pidsTbl = CreateLuaTable();
        for (int i = 0; i < args.Length; i++)
        {
            (object? raw, int pid) = PrepareForLua(args[i]);
            if (pid != 0)
                pidsTbl[i + 1] = (long)pid;
            else if (raw is not null)
                valsTbl[i + 1] = raw;
        }

        object[] rawRes = _callSyncFn.Call(fn, valsTbl, pidsTbl, (long)args.Length) ?? [];
        object?[] res = new object?[rawRes.Length];
        for (int i = 0; i < rawRes.Length; i++)
            res[i] = NormalizeFromLua(rawRes[i]);
        return res;
    }

    internal async ValueTask<object?[]> InvokeLuaCoroutineAsync(LuaFunction fn, object?[] args, string label, CancellationToken ct)
    {
        object? coroutineThread;
        object[] stepResult;

        lock (_luaSync)
        {
            EnterExecutionScope();
            try
            {
                using LuaTable valsTbl = CreateLuaTable();
                using LuaTable pidsTbl = CreateLuaTable();
                for (int i = 0; i < args.Length; i++)
                {
                    (object? raw, int pid) = PrepareForLua(args[i]);
                    if (pid != 0)
                        pidsTbl[i + 1] = (long)pid;
                    else if (raw is not null)
                        valsTbl[i + 1] = raw;
                }

                stepResult = _coStartFn.Call(fn, valsTbl, pidsTbl, (long)args.Length) ?? [];
                coroutineThread = stepResult.Length > 0 ? stepResult[0] : null;
            }
            finally
            {
                ExitExecutionScope();
            }
        }

        int offset = 1; // coStart 返回 (co, ok, ...)；coStep 返回 (ok, ...)
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            bool ok = stepResult.Length > offset && stepResult[offset] is true;
            if (!ok)
            {
                string errMsg = stepResult.Length > offset + 1 ? Convert.ToString(stepResult[offset + 1], CultureInfo.InvariantCulture) ?? "unknown error" : "unknown error";
                _duel?.Log($"[LuaError] Coroutine ({label}): {errMsg}", EgoLogType.Error);
                return [false];
            }

            bool isSuspendedOnPrompt = stepResult.Length > offset + 1 &&
                                       stepResult[offset + 1] is LuaTable yieldedTbl &&
                                       yieldedTbl.Equals(_yieldSentinel);

            if (!isSuspendedOnPrompt)
            {
                int retLen = Math.Max(0, stepResult.Length - (offset + 1));
                object?[] finalReturns = new object?[retLen];
                lock (_luaSync)
                {
                    for (int i = 0; i < retLen; i++)
                        finalReturns[i] = NormalizeFromLua(stepResult[offset + 1 + i]);
                }
                return finalReturns;
            }

            Func<CancellationToken, ValueTask<HostReturn>>? pendingOp;
            lock (_luaSync)
            {
                pendingOp = _pendingAsyncOp;
                _pendingAsyncOp = null;
            }

            HostReturn resumed = pendingOp is not null ? await pendingOp(ct) : HostReturn.Zero;

            lock (_luaSync)
            {
                EnterExecutionScope();
                try
                {
                    long code = EncodeHostReturnCode(in resumed);
                    stepResult = _coStepFn.Call(coroutineThread, code) ?? [];
                    offset = 0;
                }
                finally
                {
                    ExitExecutionScope();
                }
            }
        }
    }

    internal HostReturn ScheduleOrRunImmediate(bool isYieldable, Func<CancellationToken, ValueTask<HostReturn>> asyncOp)
    {
        if (!isYieldable)
        {
            if (_duel is not null)
                return _duel.Interactions.RunImmediate(() => asyncOp(CancellationToken.None));
            ValueTask<HostReturn> vt = asyncOp(CancellationToken.None);
            return vt.IsCompleted ? vt.Result : vt.AsTask().GetAwaiter().GetResult();
        }

        _pendingAsyncOp = asyncOp;
        return HostReturn.Yield;
    }

    internal LuaFunction CreateLuaCallback(Func<HostCallContext, HostReturn> callback)
    {
        int id = ++_nextCallbackId;
        _callbacks[id] = callback;
        return (LuaFunction)_makeCbFn.Call((long)id)[0];
    }

    private long HostDispatch(
        int id,
        object? packedObj,
        object? pidsObj,
        int argCount,
        bool isYieldable)
    {
        if (!_callbacks.TryGetValue(id, out Func<HostCallContext, HostReturn>? cb))
            return 0L;

        LuaTable? packed = packedObj as LuaTable;
        LuaTable? pids = pidsObj as LuaTable;
        object?[] args = argCount > 0 ? new object?[argCount] : [];
        for (int i = 1; i <= argCount; i++)
        {
            object? pidVal = pids?[i];
            if (pidVal is not null && IsNumeric(pidVal))
            {
                int hid = ToInt32Unchecked(pidVal);
                args[i - 1] = (uint)hid < (uint)_handleToObject.Count ? _handleToObject[hid] : null;
            }
            else
            {
                args[i - 1] = NormalizeFromLua(packed?[i]);
            }
        }

        packed?.Dispose();
        pids?.Dispose();

        HostReturn ret = cb(new HostCallContext(this, args, isYieldable));
        return EncodeHostReturnCode(in ret);
    }

    private long EncodeHostReturnCode(in HostReturn ret)
    {
        if (ret.Tag < 0)
            return -1L;
        if (ret.Tag == 0)
            return 0L;

        if (ret.Tag == 1)
        {
            if (ret.FirstProxyId != 0)
                return ((long)ret.FirstProxyId << 3) | 1L;

            (object? raw, int pid) = PrepareForLua(ret.First);
            if (pid != 0)
                return ((long)pid << 3) | 1L;
            if (raw is null)
                return 4L;
            if (raw is bool b)
                return b ? 3L : 2L;
            if (raw is long l && l >= int.MinValue && l <= int.MaxValue)
                return ((l + 0x8000_0000L) << 3) | 5L;

            int singleBase = _retStackTop;
            _retStackTop += 1;
            _retPidsTable[singleBase + 1] = null;
            _retValsTable[singleBase + 1] = raw;
            return ((long)singleBase << 15) | (1L << 3) | 6L;
        }

        int count = ret.Tag;
        int baseIdx = _retStackTop;
        _retStackTop += count;

        if (count == 2)
        {
            (object? r0, int p0) = ret.FirstProxyId != 0 ? (null, ret.FirstProxyId) : PrepareForLua(ret.First);
            (object? r1, int p1) = ret.SecondProxyId != 0 ? (null, ret.SecondProxyId) : PrepareForLua(ret.Second);
            _retPidsTable[baseIdx + 1] = p0 != 0 ? (long)p0 : null;
            _retValsTable[baseIdx + 1] = p0 != 0 ? null : r0;
            _retPidsTable[baseIdx + 2] = p1 != 0 ? (long)p1 : null;
            _retValsTable[baseIdx + 2] = p1 != 0 ? null : r1;
            return ((long)baseIdx << 15) | (2L << 3) | 6L;
        }

        object?[] vals = ret.MultiValues ?? [];
        for (int i = 0; i < count; i++)
        {
            int explicitPid = ret.MultiProxyIds is not null && i < ret.MultiProxyIds.Length ? ret.MultiProxyIds[i] : 0;
            (object? raw, int pid) = explicitPid != 0 ? (null, explicitPid) : PrepareForLua(i < vals.Length ? vals[i] : null);
            if (pid != 0)
            {
                _retPidsTable[baseIdx + i + 1] = (long)pid;
                _retValsTable[baseIdx + i + 1] = null;
            }
            else
            {
                _retPidsTable[baseIdx + i + 1] = null;
                _retValsTable[baseIdx + i + 1] = raw;
            }
        }
        return ((long)baseIdx << 15) | ((long)count << 3) | 6L;
    }

    internal int EnsureObjectHandle(object target)
    {
        if (_objectToHandle.TryGetValue(target, out int existing))
            return existing;

        int id = _handleToObject.Count;
        _handleToObject.Add(target);
        _objectToHandle[target] = id;

        (int kind, uint cardCode) = target switch
        {
            EgoCard c => (ProxyKindCard, c.OriginalCode),
            EgoGroup => (ProxyKindGroup, 0U),
            EgoEffect => (ProxyKindEffect, 0U),
            _ => (0, 0U)
        };

        if (kind != 0)
            _ensureProxyFn.Call((long)id, (long)kind, (long)cardCode);

        return id;
    }

    internal (object? Raw, int ProxyId) PrepareForLua(object? value) => value switch
    {
        null => (null, 0),
        EgoCard c => (null, EnsureObjectHandle(c)),
        EgoGroup g => (null, EnsureObjectHandle(g)),
        EgoEffect e => (null, EnsureObjectHandle(e)),
        bool b => (b, 0),
        string s => (s, 0),
        int i => ((long)i, 0),
        uint u => ((long)u, 0),
        long l => (l, 0),
        ulong ul => (unchecked((long)ul), 0),
        short s => ((long)s, 0),
        ushort us => ((long)us, 0),
        byte by => ((long)by, 0),
        sbyte sb => ((long)sb, 0),
        float f => ((double)f, 0),
        double d => (d, 0),
        Enum e => (Convert.ToInt64(e, CultureInfo.InvariantCulture), 0),
        Func<HostCallContext, HostReturn> cb => (CreateLuaCallback(cb), 0),
        _ => (value, 0)
    };

    internal object? NormalizeFromLua(object? value)
    {
        if (value is null)
            return null;
        if (value is LuaTable tbl)
        {
            // 若 LuaTable 自身是一个代理（例如从表元素中直接读取），反解为宿主对象
            object[] raw = _lookupPidFn.Call(tbl);
            if (raw.Length > 0 && raw[0] is long hid && hid > 0 && hid < _handleToObject.Count)
            {
                tbl.Dispose();
                return _handleToObject[(int)hid];
            }
        }
        return value;
    }

    internal LuaTable CreateLuaTable() => (LuaTable)_newTableFn.Call()[0];

    internal LuaTable GetOrCreateCardScriptTable(uint cardCode)
    {
        if (cardCode != 0 && _cardScriptTables.TryGetValue(cardCode, out LuaTable? cached))
            return cached;

        LuaTable created = (LuaTable)_ensureCardTableFn.Call((long)cardCode, null)[0];
        if (cardCode != 0)
            _cardScriptTables[cardCode] = created;
        return created;
    }

    private void InstallGeneratedConstants()
    {
        EgoLuaApiTarget target = _duel!.Options.Profile switch
        {
            EgoApiProfile.Edo => EgoLuaApiTarget.EdoCompat,
            EgoApiProfile.Kcg => EgoLuaApiTarget.KcgCompat,
            _ => EgoLuaApiTarget.YgoCompat
        };
        foreach (EgoLuaConstantSpec spec in EgoLuaConstantCatalog.All)
            _lua[spec.LuaName] = unchecked((long)EgoLuaConstantCatalog.ScriptValue(spec, target));
    }

    private void InstallGeneratedLibraries()
    {
        foreach ((string libraryName, FrozenDictionary<string, EgoLuaMethodSpec> methods) in LibraryMethodIndex)
        {
            LuaTable libTable = CreateLuaTable();
            foreach (EgoLuaMethodSpec spec in methods.Values)
            {
                libTable[spec.LuaName] = CreateLuaCallback(ctx => DispatchBridgeCall(spec, ctx.Args));
            }

            switch (libraryName)
            {
                case "Card": _cardLibTable = libTable; break;
                case "Group": _groupLibTable = libTable; break;
                case "Effect": _effectLibTable = libTable; break;
                case "Duel": _duelLibTable = libTable; break;
                case "Debug": _debugLibTable = libTable; break;
            }
            _lua[libraryName] = libTable;
        }
    }

    private HostReturn DispatchBridgeCall(EgoLuaMethodSpec spec, object?[] rawArgs)
    {
        if (_bridge is null)
            return HostReturn.Zero;

        object?[] clrArgs = rawArgs;
        if (spec.Library == "Duel" && spec.LuaName is "GetMatchingGroup" or "GetFieldGroupCount" && clrArgs.Length >= 4 && !IsNumeric(clrArgs[0]))
            clrArgs = [clrArgs[1], clrArgs[2], clrArgs[3]];

        // Lua 用 select('#', ...) 区分无返回值和返回一个 nil 的查询。
        return _bridge.TryInvoke(spec.Library, spec.LuaName, clrArgs, out object? result) && spec.ReturnLuaType != "nil"
            ? HostReturn.Single(result)
            : HostReturn.Zero;
    }

    private void InstallAuxiliaryHelpers()
    {
        _lua["GetID"] = CreateLuaCallback(_ =>
        {
            (LuaTable tbl, uint code) = _activeGetIdContext ?? (CreateLuaTable(), 0U);
            long offset = code < 100_000_000U ? 1L : 100L;
            return HostReturn.Many([tbl, (long)code, offset]);
        });

        LuaTable aux = CreateLuaTable();
        aux["TRUE"] = CreateLuaCallback(static _ => HostReturn.Single(true));
        _lua["aux"] = aux;
        _lua["Auxiliary"] = aux;

        _lua.DoString("""
            if Auxiliary.FALSE == nil then
                Auxiliary.FALSE = function() return false end
            end
            if Auxiliary.Stringid == nil then
                function Auxiliary.Stringid(code, id)
                    return id + code * 16
                end
            end
            if Auxiliary.tgoval == nil then
                function Auxiliary.tgoval(e, re, rp)
                    return rp == 1 - e:GetHandlerPlayer()
                end
            end
            function Auxiliary.Next(g)
                local first = true
                return function()
                    if first then
                        first = false
                        return g:GetFirst()
                    else
                        return g:GetNext()
                    end
                end
            end
            function Auxiliary.GetValueType(v)
                local t = type(v)
                if t == "userdata" then
                    local mt = getmetatable(v)
                    if mt == Group then return "Group"
                    elseif mt == Effect then return "Effect"
                    else return "Card" end
                end
                return t
            end
            if Group and Group.Iter == nil then
                Group.Iter = Auxiliary.Next
            end
            """, "<ego_aux_bootstrap>.lua");
    }

    private void EnsureEraIntrinsicsBootstrapped()
    {
        if (_eraIntrinsicsLoaded)
            return;
        _eraIntrinsicsLoaded = true;
#if EGOCG_HAS_ERASCRIPT
        _lua.DoString(EraRuntimeBootstrap.PureLuaIntrinsicsChunk, "<era_pure_intrinsics>.lua");
#endif
        _lua.DoString("""
            __era_tick = function() end
            __era_panic = error
            __era_str = tostring
            __era_str_contains = function(s, sub)
                return type(s) == "string" and type(sub) == "string" and string.find(s, sub, 1, true) ~= nil
            end
            __era_len = function(x) return x ~= nil and #x or 0 end
            __era_say = function() end
            __era_register_config = function() end
            """, "<era_host_intrinsics>.lua");
    }

    private void EnterExecutionScope()
    {
        if (_execScopeDepth == 0)
        {
            TimeSpan timeout = _duel?.Options.ScriptExecutionTimeout ?? TimeSpan.FromSeconds(2);
            int timeoutMs = timeout > TimeSpan.Zero ? (int)Math.Clamp(timeout.TotalMilliseconds, 25, 30000) : 2000;
            _maxInstructionBatches = Math.Max(20, timeoutMs * 4);
            _currentBatches = 0;
            _budgetExceeded = false;
            _deadlineTickCount = Environment.TickCount64 + timeoutMs;
        }
        _execScopeDepth++;
    }

    private void ExitExecutionScope()
    {
        if (_execScopeDepth > 0)
        {
            _execScopeDepth--;
            if (_execScopeDepth == 0)
                _retStackTop = 0;
        }
    }

    private void CheckExecutionBudget()
    {
        if (_execScopeDepth <= 0)
            return;
        _currentBatches++;
        if (_currentBatches > _maxInstructionBatches || Environment.TickCount64 > _deadlineTickCount)
        {
            _budgetExceeded = true;
            throw new TimeoutException("Lua execution budget exceeded.");
        }
    }

    internal static string ExtractLuaMessage(Exception ex) =>
        ex is LuaException le ? le.Message : ex.Message;

    internal static bool IsNumeric(object? value) =>
        value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

    internal static bool IsLuaTruthy(object? value) => value is not null && value is not false;

    internal static long ToInt64Unchecked(object value) => value switch
    {
        long l => l,
        int i => i,
        uint u => u,
        ulong ul => unchecked((long)ul),
        double d => double.IsFinite(d) ? unchecked((long)d) : 0L,
        float f => float.IsFinite(f) ? unchecked((long)f) : 0L,
        short s => s,
        ushort us => us,
        byte b => b,
        sbyte sb => sb,
        Enum e => Convert.ToInt64(e, CultureInfo.InvariantCulture),
        _ => Convert.ToInt64(value, CultureInfo.InvariantCulture)
    };

    internal static ulong ToUInt64Unchecked(object value) => value switch
    {
        ulong ul => ul,
        long l => unchecked((ulong)l),
        uint u => u,
        int i => unchecked((ulong)i),
        double d => double.IsFinite(d) ? (d >= 0.0 ? unchecked((ulong)d) : unchecked((ulong)(long)d)) : 0UL,
        _ => unchecked((ulong)ToInt64Unchecked(value))
    };

    internal static int ToInt32Unchecked(object value) => unchecked((int)ToInt64Unchecked(value));
    internal static uint ToUInt32Unchecked(object value) => unchecked((uint)ToInt64Unchecked(value));

    private static uint TryExtractCardCode(string scriptName)
    {
        Match match = CardCodeFileRegex().Match(Path.GetFileNameWithoutExtension(scriptName));
        return match.Success && uint.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint code)
            ? code
            : 0U;
    }

    [GeneratedRegex(@"^c?(\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex CardCodeFileRegex();

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private const string BootstrapLuaSource = """
        local _raw_type = type
        local _raw_getmt = getmetatable
        local _raw_setmt = setmetatable
        local _raw_rawget = rawget
        local _raw_rawset = rawset
        local _raw_equal = rawequal
        local _raw_pcall = pcall
        local _raw_xpcall = xpcall
        local _select = select
        local _unpack = table.unpack
        local _co_create = coroutine.create
        local _co_resume = coroutine.resume
        local _co_yield = coroutine.yield
        local _co_isyieldable = coroutine.isyieldable
        local _dispatch = __ego_host_dispatch
        local _step_guard = __ego_step_guard
        local _is_exceeded = __ego_is_budget_exceeded

        __ego_host_dispatch = nil
        __ego_step_guard = nil
        __ego_is_budget_exceeded = nil

        local _proxies = {}
        local _proxy_to_id = _raw_setmt({}, { __mode = "k" })
        local _proxy_kind = _raw_setmt({}, { __mode = "k" })
        local _card_codes = {}
        local _card_tables = {}
        local _bound_cache = _raw_setmt({}, { __mode = "k" })
        local _protected_tables = _raw_setmt({}, { __mode = "k" })
        local _ret_vals = {}
        local _ret_pids = {}
        local _yield_sentinel = {}

        local _card_lib, _group_lib, _effect_lib
        local _card_mt, _group_mt, _effect_mt = {}, {}, {}

        local function lookup_pid(t)
            return _proxy_to_id[t] or 0
        end

        local function ensure_card_table(code, explicit_tbl)
            if code == 0 then
                local anon = explicit_tbl or {}
                _raw_rawset(anon, "__index", anon)
                if _card_lib ~= nil then _raw_setmt(anon, _card_lib) end
                return anon
            end
            local key = "c" .. tostring(code)
            local tbl = explicit_tbl or _raw_rawget(_G, key)
            if _raw_type(tbl) ~= "table" then
                tbl = _card_tables[code] or {}
                _raw_rawset(_G, key, tbl)
            end
            _raw_rawset(tbl, "__index", tbl)
            if _card_lib ~= nil then _raw_setmt(tbl, _card_lib) end
            _card_tables[code] = tbl
            return tbl
        end

        local function ensure_proxy(id, kind, card_code)
            local p = _proxies[id]
            if p ~= nil then
                if kind == 1 and card_code ~= 0 then _card_codes[id] = card_code end
                return p
            end
            p = {}
            local mt = (kind == 1 and _card_mt) or (kind == 2 and _group_mt) or _effect_mt
            _raw_setmt(p, mt)
            _proxies[id] = p
            _proxy_to_id[p] = id
            _proxy_kind[p] = kind
            if kind == 1 then _card_codes[id] = card_code end
            return p
        end

        local function update_card_code(id, new_code)
            _card_codes[id] = new_code
        end

        local function bind_method(self, lib, k)
            local fn = _raw_rawget(lib, k)
            if fn == nil then return nil end
            if _raw_type(fn) ~= "function" then return fn end
            local per_self = _bound_cache[self]
            if per_self == nil then
                per_self = {}
                _bound_cache[self] = per_self
            end
            local cached = per_self[k]
            if cached ~= nil then return cached end
            cached = function(...)
                -- Group 的 __eq 比较数量，绑定方法必须用代理本身判断是否已传入 self。
                if _raw_equal((_select(1, ...)), self) then
                    return fn(...)
                else
                    return fn(self, ...)
                end
            end
            per_self[k] = cached
            return cached
        end

        _card_mt.__index = function(self, k)
            local pid = _proxy_to_id[self]
            if pid ~= nil then
                local code = _card_codes[pid] or 0
                if code ~= 0 then
                    local st = ensure_card_table(code, nil)
                    local sv = _raw_rawget(st, k)
                    if sv ~= nil then return sv end
                end
            end
            if _card_lib == nil then return nil end
            return bind_method(self, _card_lib, k)
        end

        _card_mt.__newindex = function(self, k, v)
            local pid = _proxy_to_id[self]
            if pid ~= nil then
                local code = _card_codes[pid] or 0
                if code ~= 0 then
                    local st = ensure_card_table(code, nil)
                    _raw_rawset(st, k, v)
                end
            end
        end

        _card_mt.__tostring = function(self)
            local pid = _proxy_to_id[self] or 0
            local code = _card_codes[pid] or 0
            return "Card: c" .. tostring(code)
        end

        _group_mt.__index = function(self, k)
            if _group_lib == nil then return nil end
            return bind_method(self, _group_lib, k)
        end

        _effect_mt.__index = function(self, k)
            if _effect_lib == nil then return nil end
            return bind_method(self, _effect_lib, k)
        end

        local function install_libs(card_lib, group_lib, effect_lib, duel_lib, debug_lib)
            _card_lib = card_lib
            _group_lib = group_lib
            _effect_lib = effect_lib
            _raw_rawset(card_lib, "__index", card_lib)
            _raw_rawset(group_lib, "__index", group_lib)
            _raw_rawset(effect_lib, "__index", effect_lib)

            _protected_tables[card_lib] = true
            _protected_tables[group_lib] = true
            _protected_tables[effect_lib] = true
            if duel_lib ~= nil then _protected_tables[duel_lib] = true end
            if debug_lib ~= nil then _protected_tables[debug_lib] = true end

            for _, mname in ipairs({ "__len", "__add", "__bor", "__sub", "__band", "__bxor", "__eq", "__lt", "__le" }) do
                local mfn = _raw_rawget(group_lib, mname)
                if mfn ~= nil then
                    _group_mt[mname] = mfn
                    if mname == "__add" or mname == "__bor" or mname == "__sub" or mname == "__band" or mname == "__bxor" then
                        _card_mt[mname] = mfn
                    end
                end
            end
        end

        local function unpack_ret(code)
            if code == 0 then return end
            local kind = code & 7
            if kind == 1 then return _proxies[code >> 3] end
            if kind == 2 then return false end
            if kind == 3 then return true end
            if kind == 4 then return nil end
            if kind == 5 then return (code >> 3) - 0x80000000 end
            local count = (code >> 3) & 0xFFF
            local base = code >> 15
            if count == 1 then
                local idx = base + 1
                local pid = _ret_pids[idx]
                if pid ~= nil then
                    _ret_pids[idx] = nil
                    return _proxies[pid]
                end
                local v = _ret_vals[idx]
                _ret_vals[idx] = nil
                return v
            end
            local out = {}
            for i = 1, count do
                local idx = base + i
                local pid = _ret_pids[idx]
                if pid ~= nil then
                    out[i] = _proxies[pid]
                    _ret_pids[idx] = nil
                else
                    out[i] = _ret_vals[idx]
                    _ret_vals[idx] = nil
                end
            end
            return _unpack(out, 1, count)
        end

        local function make_cb(id)
            return function(...)
                local n = _select('#', ...)
                local packed, pids
                if n > 0 then
                    packed = {}
                    for i = 1, n do
                        local v = _select(i, ...)
                        local pid = _proxy_to_id[v]
                        if pid ~= nil then
                            if pids == nil then pids = {} end
                            pids[i] = pid
                        else
                            packed[i] = v
                        end
                    end
                end
                local code = _dispatch(id, packed, pids, n, _co_isyieldable())
                if code == -1 then
                    local rcode = _co_yield(_yield_sentinel)
                    return unpack_ret(rcode)
                end
                return unpack_ret(code)
            end
        end

        local function hydrate_args(args, pids, n)
            for i = 1, n do
                local pid = pids[i]
                if pid ~= nil and pid ~= 0 then
                    args[i] = _proxies[pid]
                end
            end
        end

        local function call_sync(fn, args, pids, n)
            hydrate_args(args, pids, n)
            return fn(_unpack(args, 1, n))
        end

        local function co_start(fn, args, pids, n)
            hydrate_args(args, pids, n)
            local co = _co_create(fn)
            return co, _co_resume(co, _unpack(args, 1, n))
        end

        local function co_step(co, rcode)
            return _co_resume(co, rcode)
        end

        local function new_tbl() return {} end
        local function set_mt_internal(t, mt) return _raw_setmt(t, mt) end

        -- 兼容旧版 Lua 5.2 / bit 库调用
        unpack = _unpack
        bit = {
            band = function(a, b) return (a or 0) & (b or 0) end,
            bor = function(a, b) return (a or 0) | (b or 0) end,
            bxor = function(a, b) return (a or 0) ~ (b or 0) end,
            bnot = function(a) return ~(a or 0) end,
            lshift = function(a, b) return (a or 0) << (b or 0) end,
            rshift = function(a, b) return (a or 0) >> (b or 0) end
        }
        bit32 = bit

        -- 沙箱化 type / getmetatable / setmetatable / string / pcall / xpcall
        type = function(v)
            if _proxy_to_id[v] ~= nil then return "userdata" end
            return _raw_type(v)
        end

        getmetatable = function(v)
            local kind = _proxy_kind[v]
            if kind ~= nil then
                if kind == 2 then return _group_lib end
                if kind == 3 then return _effect_lib end
                local pid = _proxy_to_id[v] or 0
                return ensure_card_table(_card_codes[pid] or 0, nil)
            end
            if _raw_type(v) ~= "table" then return nil end
            return _raw_getmt(v)
        end

        setmetatable = function(t, mt)
            if _raw_type(t) ~= "table" or _proxy_to_id[t] ~= nil or _protected_tables[t] then
                error("Sandbox violation: modifying protected or userdata metatable is forbidden.", 2)
            end
            return _raw_setmt(t, mt)
        end

        if string ~= nil then
            string.dump = nil
            local raw_rep = string.rep
            string.rep = function(s, n, sep)
                local slen = _raw_type(s) == "string" and #s or 0
                local seplen = _raw_type(sep) == "string" and #sep or 0
                local count = tonumber(n) or 0
                if count > 0 and (slen * count + seplen * math.max(0, count - 1)) > 65536 then
                    error("Sandbox violation: string.rep output exceeds 64 KB limit.", 2)
                end
                return raw_rep(s, n, sep)
            end
        end

        pcall = function(f, ...)
            local res = { _raw_pcall(f, ...) }
            if _is_exceeded() then
                error(res[2] or "Lua execution budget exceeded.", 0)
            end
            return _unpack(res, 1, #res)
        end

        xpcall = function(f, msgh, ...)
            local res = { _raw_xpcall(f, function(err)
                if _is_exceeded() then return err end
                return msgh and msgh(err) or err
            end, ...) }
            if _is_exceeded() then
                error(res[2] or "Lua execution budget exceeded.", 0)
            end
            return _unpack(res, 1, #res)
        end

        if debug ~= nil and debug.sethook ~= nil then
            debug.sethook(function() _step_guard() end, "", 2000)
        end

        print = function() end
        os = nil
        io = nil
        package = nil
        debug = nil
        dofile = nil
        loadfile = nil
        load = nil
        loadstring = nil
        require = nil
        luanet = nil
        import = nil
        collectgarbage = nil
        warn = nil

        return make_cb, ensure_proxy, update_card_code, ensure_card_table, install_libs,
               call_sync, co_start, co_step, new_tbl, set_mt_internal, _ret_vals, _ret_pids, _yield_sentinel, lookup_pid
        """;
}
