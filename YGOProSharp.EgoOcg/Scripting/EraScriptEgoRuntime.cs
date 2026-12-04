using System.Collections.Frozen;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Formats;

#if EGOCG_HAS_ERASCRIPT
using EraScript;
using EraScript.CodeGen;
using EraScript.Diagnostics;
using EraScript.LuaInterop;
using EraScript.Runtime;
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
/// 统一工厂入口：自动感知本地 EraScript 编译器与纯 C# 沙箱后端是否可用，避免调用侧写条件编译分支。
/// </summary>
public static class EraScriptEgoRuntimeFactory
{
    public static bool IsAvailable =>
#if EGOCG_HAS_ERASCRIPT
        true;
#else
        false;
#endif

    public static IEgoLuaRuntime? TryCreate() =>
#if EGOCG_HAS_ERASCRIPT
        new EraScriptEgoRuntime();
#else
        null;
#endif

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

#if EGOCG_HAS_ERASCRIPT
/// <summary>
/// 基于真实 <c>EraScript</c>（<see cref="EraEngine"/> + 纯 C# 零原生 <see cref="LuaCSharpBackend"/>）的 EgoOcg 双代脚本运行时：
/// 1) 新一代 EgoScript v2（隔离在 <c>ego/</c> 目录的 <c>.ers</c>）：同时支持声明式 <c>@Activate/@Quick/@Ignition/@Trigger/@Continuous</c> 装饰器
///    与组合式 <c>export function setup(card: EgoCardDef)</c>，单参 <c>ctx: EffectContext</c> + 原生零 <c>await</c> 协程选卡/YesNo/选项挂起；
/// 2) 传统兼容层（<c>script/*.lua</c>）：完整支持 YGOPro <c>c&lt;id&gt;.lua</c> 与 EDOPro <c>local s,id=GetID()</c>，自动投影 Roslyn 生成的全部常量与 5 大库，
///    并同步补齐 <c>Duel.SelectYesNo</c> / <c>Duel.SelectOption</c> / <c>Duel.SelectMatchingCard</c> 协程挂起。
/// </summary>
public sealed partial class EraScriptEgoRuntime : IEgoLuaRuntime, IEgoScriptCallbackBinder
{
    private sealed record V2HookRegistration(
        string HookKind,
        string FunctionName,
        IReadOnlyDictionary<string, object?> Options,
        object Handler);

    private static readonly FrozenDictionary<string, FrozenDictionary<string, EgoLuaMethodSpec>> LibraryMethodIndex =
        EgoLuaBridge.GeneratedMethods
            .GroupBy(static m => m.Library, StringComparer.Ordinal)
            .ToFrozenDictionary(
                static g => g.Key,
                static g => g.ToFrozenDictionary(static m => m.LuaName, StringComparer.Ordinal),
                StringComparer.Ordinal);

    private readonly IEraLuaBackend _backend;
    private readonly EraEngine _engine;
    // 不可伪造的宿主代理对象身份映射（按 CLR 引用身份 O(1) 反解，无需 Lua 表整数句柄字段，杜绝伪造句柄窃取暗牌）
    private readonly ConditionalWeakTable<object, object> _proxyToObject = new();
    private readonly Dictionary<object, object> _objectToProxy = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<uint, object> _cardScriptTables = [];
    private readonly Dictionary<uint, object> _cardInitialEffects = [];
    private readonly Dictionary<EgoCardKey, object> _cardInitialEffectsByKey = [];
    private readonly Dictionary<EgoCardKey, object> _cardV2SetupFunctions = [];
    private readonly Dictionary<EgoCardKey, List<V2HookRegistration>> _cardV2Hooks = [];

    private EgoDuel? _duel;
    private EgoLuaBridge? _bridge;
    private (object ScriptTable, uint CardCode)? _activeGetIdContext;
    private EgoCardKey? _activeEraCardKey;
    private bool _bootstrapped;
    private bool _disposed;

    public IEraLuaBackend Backend => _backend;
    public EraEngine Engine => _engine;

    public EraScriptEgoRuntime(IEraLuaBackend? backend = null)
    {
        _backend = backend ?? new LuaCSharpBackend(LuaTarget.Lua52);
        HostTypeCatalog catalog = BuildEgoCatalog(EgoLuaApiTarget.EgoUnified);
        _engine = new EraEngine(_backend, catalog)
            .UseCoreStd()
            .SuppressHints("ERA401");

        InstallV2HookInterceptor();
    }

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

        return new EgoEraCompileResult(res.Success, res.LuaCode ?? string.Empty, diagnostics);
    }

    public void Attach(EgoDuel duel, EgoLuaBridge bridge)
    {
        _duel = duel ?? throw new ArgumentNullException(nameof(duel));
        _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
        _bridge.SetCallbackBinder(this);

        EnsureEraIntrinsicsBootstrapped();
        InstallGeneratedConstants();
        InstallGeneratedLibraries();
        InstallAsyncDuelCompatPrimitives();
        InstallAuxiliaryHelpers();
    }

    public bool ExecuteCardEraScript(EgoCardKey cardKey, string scriptName, ReadOnlySpan<byte> scriptBytes)
    {
        ThrowIfDisposed();
        _activeEraCardKey = cardKey;
        try
        {
            return ExecuteScriptCore(scriptName, scriptBytes, explicitCardKey: cardKey);
        }
        finally
        {
            _activeEraCardKey = null;
        }
    }

    public bool ExecuteScript(string scriptName, ReadOnlySpan<byte> scriptBytes)
    {
        ThrowIfDisposed();
        uint extracted = TryExtractCardCode(scriptName);
        EgoCardKey? inferredKey = extracted != 0 ? EgoCardKey.FromLegacyCode(extracted) : (EgoCardKey?)null;
        _activeEraCardKey = inferredKey;
        try
        {
            return ExecuteScriptCore(scriptName, scriptBytes, explicitCardKey: inferredKey);
        }
        finally
        {
            _activeEraCardKey = null;
        }
    }

    public bool InvokeCardInitialEffect(EgoCard card)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(card);

        bool invokedAny = false;

        // 1. EgoScript v2 风格 A：声明式 @Activate / @Quick / @Ignition / @Trigger / @Continuous 钩子
        if (TryGetV2Hooks(card, out List<V2HookRegistration>? hooks) && hooks is { Count: > 0 })
        {
            foreach (V2HookRegistration hook in hooks)
                RegisterV2HookEffect(card, hook);
            invokedAny = true;
        }

        // 2. EgoScript v2 风格 B：组合式 `export function setup(card: EgoCardDef)`
        if (TryGetV2Setup(card, out object? setupFn) && setupFn is not null)
        {
            using CancellationTokenSource? timeoutCts = CreateSyncExecutionTimeoutSource();
            try
            {
                object cardBuilder = BuildV2CardBuilderTable(card);
                _backend.CallAsync(setupFn, [cardBuilder], timeoutCts?.Token ?? CancellationToken.None).AsTask().GetAwaiter().GetResult();
                invokedAny = true;
            }
            catch (OperationCanceledException)
            {
                _duel?.Log($"EgoV2 setup timed out ({card.CardKey}).", EgoLogType.Error);
            }
            catch (Exception ex)
            {
                string? luaErr = _backend.TryExtractRuntimeError(ex);
                _duel?.Log($"EgoV2 setup error ({card.CardKey}): {luaErr ?? ex.Message}", EgoLogType.Error);
            }
        }

        if (invokedAny)
            return true;

        // 3. 传统 YGOPro / EDOPro 兼容入口：`initial_effect(c)`（同时支持按 EgoCardKey 与按数字卡密查找）
        uint code = card.OriginalCode;
        object? initFn = null;
        if (!_cardInitialEffectsByKey.TryGetValue(card.CardKey, out initFn) &&
            !_cardInitialEffects.TryGetValue(code, out initFn) &&
            _cardScriptTables.TryGetValue(code, out object? tbl))
        {
            initFn = TryReadFunctionField(tbl, "initial_effect");
        }

        if (initFn is null)
            return false;

        using CancellationTokenSource? initTimeoutCts = CreateSyncExecutionTimeoutSource();
        try
        {
            object cardProxy = WrapValue(card)!;
            _backend.CallAsync(initFn, [cardProxy], initTimeoutCts?.Token ?? CancellationToken.None).AsTask().GetAwaiter().GetResult();
            return true;
        }
        catch (OperationCanceledException)
        {
            _duel?.Log($"initial_effect timed out (c{code}).", EgoLogType.Error);
            return false;
        }
        catch (Exception ex)
        {
            string? luaErr = _backend.TryExtractRuntimeError(ex);
            _duel?.Log($"initial_effect error (c{code}): {luaErr ?? ex.Message}", EgoLogType.Error);
            return false;
        }
    }

    // ==================== IEgoScriptCallbackBinder（兼容旧 Lua 与异步协程挂起） ====================

    public Func<EgoEffectContext, bool> BindPredicate(object callable, bool passCheckFlag) =>
        ctx => BindAsyncPredicate(callable, passCheckFlag)(ctx, CancellationToken.None).AsTask().GetAwaiter().GetResult();

    public Action<EgoEffectContext> BindOperation(object callable) =>
        ctx => BindAsyncOperation(callable)(ctx, CancellationToken.None).AsTask().GetAwaiter().GetResult();

    public Func<EgoEffectContext, CancellationToken, ValueTask<bool>> BindAsyncPredicate(object callable, bool passCheckFlag)
    {
        return async (ctx, ct) =>
        {
            if (passCheckFlag)
            {
                object?[] checkRes = await InvokeLegacyEffectCallbackAsync(callable, ctx, chk: 0, ct);
                if (!IsLuaTruthy(checkRes.Length > 0 ? checkRes[0] : true))
                    return false;

                object?[] execRes = await InvokeLegacyEffectCallbackAsync(callable, ctx, chk: 1, ct);
                return execRes.Length == 0 || execRes[0] is null || IsLuaTruthy(execRes[0]);
            }

            object?[] condRes = await InvokeLegacyEffectCallbackAsync(callable, ctx, chk: null, ct);
            return condRes.Length > 0 && IsLuaTruthy(condRes[0]);
        };
    }

    public Func<EgoEffectContext, CancellationToken, ValueTask> BindAsyncOperation(object callable) =>
        async (ctx, ct) => _ = await InvokeLegacyEffectCallbackAsync(callable, ctx, chk: null, ct);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        try
        {
            _engine.Dispose();
        }
        catch (InvalidOperationException)
        {
            // 若 LuaCSharp VM 在取消/超时竞态下仍处于退栈尾声，容错跳过避免析构二次抛异常
        }
    }

    // ==================== 内部执行与 EgoScript v2 双风格绑定 ====================

    private bool ExecuteScriptCore(string scriptName, ReadOnlySpan<byte> scriptBytes, EgoCardKey? explicitCardKey)
    {
        if (_duel is null || _bridge is null || scriptBytes.IsEmpty)
            return false;

        if (!OcgScriptSecurity.IsSafeLuaScriptPayload(scriptBytes, out string? rejectionReason))
        {
            _duel.Log($"Rejected unsafe script payload ({scriptName}): {rejectionReason}", EgoLogType.Error);
            return false;
        }

        EnsureEraIntrinsicsBootstrapped();

        string source = Encoding.UTF8.GetString(scriptBytes);
        uint cardCode = TryExtractCardCode(scriptName);
        if (cardCode == 0 && explicitCardKey is { IsEmpty: false } key)
            cardCode = key.TryGetLegacyCode(out uint legacy) ? legacy : key.ComputeSyntheticWireCode();

        bool isEraScript = scriptName.EndsWith(".ers", StringComparison.OrdinalIgnoreCase);

        object scriptTable = _backend.CreateTable();
        if (cardCode != 0)
        {
            _backend.SetGlobal($"c{cardCode}", scriptTable);
            _cardScriptTables[cardCode] = scriptTable;
        }

        _activeGetIdContext = (scriptTable, cardCode);
        using CancellationTokenSource? timeoutCts = CreateSyncExecutionTimeoutSource();
        CancellationToken execToken = timeoutCts?.Token ?? CancellationToken.None;
        try
        {
            object?[] returns;
            if (isEraScript)
            {
                EraCompileResult compiled = _engine.Compiler.Compile(
                    source,
                    scriptName,
                    emitOptions: EraEmitOptions.ForTarget(_backend.TargetLua));

                if (!compiled.Success)
                {
                    foreach (EraDiagnostic diag in compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error))
                        _duel.Log($"EraScript [{diag.Code}] {scriptName}:{diag.Span.Line} {diag.Message}", EgoLogType.Error);
                    return false;
                }

                returns = _backend.ExecuteLuaAsync(compiled.LuaCode!, scriptName, execToken).AsTask().GetAwaiter().GetResult();
            }
            else
            {
                returns = _backend.ExecuteLuaAsync(source, scriptName, execToken).AsTask().GetAwaiter().GetResult();
            }

            object? exportedModule = returns.Length > 0 ? returns[0] : null;

            // 捕获 EgoScript v2 `export function setup(card: EgoCardDef)`
            if (explicitCardKey is { IsEmpty: false } v2Key)
            {
                object? setupFn = TryReadFunctionField(exportedModule, "setup") ?? _backend.GetGlobal("setup");
                if (setupFn is not null)
                    _cardV2SetupFunctions[v2Key] = setupFn;
            }

            // 捕获传统 `initial_effect(c)`（同时按 EgoCardKey 与 cardCode 双索引存储）
            object? initFn = TryReadFunctionField(exportedModule, "initial_effect")
                ?? TryReadFunctionField(scriptTable, "initial_effect")
                ?? _backend.GetGlobal("initial_effect");

            if (initFn is not null)
            {
                if (explicitCardKey is { IsEmpty: false } initKey)
                    _cardInitialEffectsByKey[initKey] = initFn;
                if (cardCode != 0)
                    _cardInitialEffects[cardCode] = initFn;
            }

            return true;
        }
        catch (OperationCanceledException)
        {
            _duel.Log($"Script execution timed out ({scriptName}).", EgoLogType.Error);
            return false;
        }
        catch (Exception ex)
        {
            string? luaErr = _backend.TryExtractRuntimeError(ex);
            _duel.Log($"Script error ({scriptName}): {luaErr ?? ex.Message}", EgoLogType.Error);
            return false;
        }
        finally
        {
            _activeGetIdContext = null;
        }
    }

    private void InstallV2HookInterceptor()
    {
        _backend.RegisterFunction("__era_register_hook", (args, _) =>
        {
            string attrName = args.Length > 0 && args[0] is not null ? args[0]!.ToString()! : string.Empty;
            string fnName = args.Length > 1 && args[1] is not null ? args[1]!.ToString()! : string.Empty;
            object? argsTbl = args.Length > 2 ? args[2] : null;
            object? handler = args.Length > 3 ? args[3] : null;

            if (handler is null || _activeEraCardKey is not { IsEmpty: false } cardKey)
                return ValueTask.FromResult<object?>(null);

            Dictionary<string, object?> options = new(StringComparer.OrdinalIgnoreCase);
            if (argsTbl is not null && IsBackendTable(argsTbl))
            {
                foreach ((object k, object? v) in _backend.ReadDictionary(argsTbl))
                {
                    if (k is string ks)
                        options[ks] = v;
                }
            }

            if (!_cardV2Hooks.TryGetValue(cardKey, out List<V2HookRegistration>? list))
            {
                list = [];
                _cardV2Hooks[cardKey] = list;
            }

            list.Add(new V2HookRegistration(attrName, fnName, options, handler));
            return ValueTask.FromResult<object?>(null);
        });
    }

    private void RegisterV2HookEffect(EgoCard card, V2HookRegistration hook)
    {
        if (_duel is null)
            return;

        EgoEffectType effType = hook.HookKind.ToLowerInvariant() switch
        {
            "quick" => EgoEffectType.QuickOptional,
            "ignition" => EgoEffectType.Ignition,
            "trigger" => ReadBoolOption(hook.Options, "forced") ? (EgoEffectType.Single | EgoEffectType.TriggerForced) : (EgoEffectType.Single | EgoEffectType.TriggerOptional),
            "continuous" => EgoEffectType.Continuous | EgoEffectType.Field,
            _ => EgoEffectType.Activate
        };

        EgoEffectCode effCode = hook.Options.TryGetValue("event", out object? evObj) && evObj is string evName
            ? ParseEventCode(evName)
            : EgoEffectCode.FreeChain;

        RegisterV2EffectSpec(card, effType, effCode, hook.Options, explicitResolve: hook.Handler);
    }

    private object BuildV2CardBuilderTable(EgoCard card)
    {
        object tbl = _backend.CreateTable();
        _backend.SetTableField(tbl, "key", card.CardKey.Value);
        _backend.SetTableField(tbl, "code", (double)card.Code);
        _backend.SetTableField(tbl, "name", card.DisplayName ?? card.CardKey.Value);

        void BindRegistrar(string methodName, EgoEffectType defaultType, bool expectsEventName)
        {
            Func<object?[], CancellationToken, ValueTask<object?>> fn = (rawArgs, _) =>
            {
                int argOffset = rawArgs.Length > 0 && ReferenceEquals(rawArgs[0], tbl) ? 1 : 0;
                EgoEffectCode code = EgoEffectCode.FreeChain;
                object? specObj;

                if (expectsEventName)
                {
                    string evName = rawArgs.Length > argOffset ? rawArgs[argOffset]?.ToString() ?? string.Empty : string.Empty;
                    code = ParseEventCode(evName);
                    specObj = rawArgs.Length > argOffset + 1 ? rawArgs[argOffset + 1] : null;
                }
                else
                {
                    specObj = rawArgs.Length > argOffset ? rawArgs[argOffset] : null;
                }

                if (specObj is not null && IsBackendTable(specObj))
                {
                    Dictionary<string, object?> opts = new(StringComparer.OrdinalIgnoreCase);
                    foreach ((object k, object? v) in _backend.ReadDictionary(specObj))
                    {
                        if (k is string ks)
                            opts[ks] = v;
                    }

                    EgoEffectType resolvedType = defaultType;
                    if (expectsEventName && ReadBoolOption(opts, "forced"))
                        resolvedType = EgoEffectType.Single | EgoEffectType.TriggerForced;

                    RegisterV2EffectSpec(card, resolvedType, code, opts, explicitResolve: null);
                }
                return ValueTask.FromResult<object?>(null);
            };
            _backend.SetTableField(tbl, methodName, fn);
        }

        BindRegistrar("on_activate", EgoEffectType.Activate, expectsEventName: false);
        BindRegistrar("on_quick", EgoEffectType.QuickOptional, expectsEventName: false);
        BindRegistrar("on_ignition", EgoEffectType.Ignition, expectsEventName: false);
        BindRegistrar("on_trigger", EgoEffectType.Single | EgoEffectType.TriggerOptional, expectsEventName: true);
        BindRegistrar("on_continuous", EgoEffectType.Continuous | EgoEffectType.Field, expectsEventName: false);
        return tbl;
    }

    private void RegisterV2EffectSpec(
        EgoCard card,
        EgoEffectType effectType,
        EgoEffectCode effectCode,
        IReadOnlyDictionary<string, object?> opts,
        object? explicitResolve)
    {
        if (_duel is null)
            return;

        EgoEffect eff = _duel.CreateEffect(card);
        eff.Type = effectType;
        eff.Code = effectCode;

        if (opts.TryGetValue("range", out object? rangeObj) && rangeObj is string rangeStr)
            eff.Range = ParseLocationRange(rangeStr);
        else if ((effectType & (EgoEffectType.TriggerOptional | EgoEffectType.TriggerForced)) != 0)
            eff.Range = CardLocation.MonsterZone | CardLocation.SpellZone | CardLocation.Grave | CardLocation.Hand;

        if (ReadBoolOption(opts, "once") || ReadBoolOption(opts, "once_per_turn"))
        {
            eff.CountLimit = 1;
            eff.CountLimitCode = card.OriginalCode;
        }
        else if (opts.TryGetValue("count_limit", out object? cl) && cl is not null && IsNumeric(cl))
        {
            eff.CountLimit = Convert.ToInt32(cl, CultureInfo.InvariantCulture);
            eff.CountLimitCode = card.OriginalCode;
        }

        if (opts.TryGetValue("desc", out object? descObj) && descObj is not null && IsNumeric(descObj))
            eff.Description = Convert.ToUInt32(descObj, CultureInfo.InvariantCulture);

        int costLp = opts.TryGetValue("cost_lp", out object? lpObj) && lpObj is not null && IsNumeric(lpObj)
            ? Convert.ToInt32(lpObj, CultureInfo.InvariantCulture)
            : 0;

        object? whenFn = opts.TryGetValue("when", out object? w) ? w : null;
        if (whenFn is not null || costLp > 0)
        {
            eff.Condition = ctx =>
            {
                if (costLp > 0 && ctx.Duel.GetPlayerField(ctx.TriggerPlayer).LifePoints < costLp)
                    return false;
                if (whenFn is null)
                    return true;
                object?[] res = _backend.CallAsync(whenFn, [BuildV2EffectContextTable(ctx)]).AsTask().GetAwaiter().GetResult();
                return res.Length > 0 && IsLuaTruthy(res[0]);
            };
        }

        object? costFn = opts.TryGetValue("cost", out object? c) ? c : null;
        if (costFn is not null || costLp > 0)
        {
            eff.AsyncCost = async (ctx, ct) =>
            {
                if (costLp > 0 && !ctx.Duel.PayLpCost(ctx.TriggerPlayer, costLp))
                    return false;
                if (costFn is null)
                    return true;
                object?[] res = await _backend.CallAsync(costFn, [BuildV2EffectContextTable(ctx)], ct);
                return res.Length == 0 || res[0] is null || IsLuaTruthy(res[0]);
            };
        }

        object? resolveFn = explicitResolve ?? (opts.TryGetValue("resolve", out object? r) ? r : null);
        if (resolveFn is not null)
        {
            eff.AsyncOperation = async (ctx, ct) =>
            {
                _ = await _backend.CallAsync(resolveFn, [BuildV2EffectContextTable(ctx)], ct);
            };
        }

        card.RegisterEffect(eff);
    }

    private object BuildV2EffectContextTable(EgoEffectContext ctx)
    {
        object tbl = _backend.CreateTable();
        _backend.SetTableField(tbl, "self", BuildV2PlayerViewTable(ctx.Duel, ctx.TriggerPlayer));
        _backend.SetTableField(tbl, "opponent", BuildV2PlayerViewTable(ctx.Duel, 1 - ctx.TriggerPlayer));
        _backend.SetTableField(tbl, "card", BuildV2CardViewTable(ctx.Handler));
        _backend.SetTableField(tbl, "chain_link", (double)ctx.ChainLinkNumber);
        _backend.SetTableField(tbl, "turn", (double)ctx.Duel.TurnCount);
        _backend.SetTableField(tbl, "phase", (double)(int)ctx.Duel.CurrentPhase);

        // 零 await 协程挂起：单卡选择
        _backend.SetTableField(tbl, "select_card", (Func<object?[], CancellationToken, ValueTask<object?>>)(async (args, ct) =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            List<EgoCard> candidates = ExtractCardList(args.Length > off ? args[off] : null);
            string? prompt = args.Length > off + 1 ? args[off + 1]?.ToString() : null;
            if (candidates.Count == 0) return null;
            IReadOnlyList<EgoCard> chosen = await ctx.Duel.SelectCardsAsync(ctx.TriggerPlayer, candidates, 1, 1, cancelable: false, prompt, ct);
            return chosen.Count > 0 ? BuildV2CardViewTable(chosen[0]) : null;
        }));

        // 零 await 协程挂起：多卡选择
        _backend.SetTableField(tbl, "select_cards", (Func<object?[], CancellationToken, ValueTask<object?>>)(async (args, ct) =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            List<EgoCard> candidates = ExtractCardList(args.Length > off ? args[off] : null);
            int min = args.Length > off + 1 && IsNumeric(args[off + 1]) ? Convert.ToInt32(args[off + 1], CultureInfo.InvariantCulture) : 1;
            int max = args.Length > off + 2 && IsNumeric(args[off + 2]) ? Convert.ToInt32(args[off + 2], CultureInfo.InvariantCulture) : min;
            bool cancelable = args.Length > off + 3 && args[off + 3] is bool b && b;
            string? prompt = args.Length > off + 4 ? args[off + 4]?.ToString() : null;
            IReadOnlyList<EgoCard> chosen = await ctx.Duel.SelectCardsAsync(ctx.TriggerPlayer, candidates, min, max, cancelable, prompt, ct);
            return BuildCardViewArray(chosen);
        }));

        // 零 await 协程挂起：Yes / No 确认
        _backend.SetTableField(tbl, "ask_yes_no", (Func<object?[], CancellationToken, ValueTask<object?>>)(async (args, ct) =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            string prompt = args.Length > off ? args[off]?.ToString() ?? string.Empty : string.Empty;
            bool accepted = await ctx.Duel.SelectYesNoAsync(ctx.TriggerPlayer, prompt, 0, ct);
            return accepted;
        }));

        // 零 await 协程挂起：多选项
        _backend.SetTableField(tbl, "choose_option", (Func<object?[], CancellationToken, ValueTask<object?>>)(async (args, ct) =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            List<string> options = [];
            if (args.Length > off && args[off] is not null)
            {
                foreach (object? item in _backend.ReadArray(args[off]!))
                {
                    if (item is not null)
                        options.Add(item.ToString() ?? string.Empty);
                }
            }
            string? prompt = args.Length > off + 1 ? args[off + 1]?.ToString() : null;
            int idx = await ctx.Duel.SelectOptionAsync(ctx.TriggerPlayer, options, prompt, ct);
            return (double)idx;
        }));

        // 领域动作
        _backend.SetTableField(tbl, "destroy", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            List<EgoCard> targets = ExtractCardList(args.Length > off ? args[off] : null);
            int total = 0;
            foreach (EgoCard c in targets) total += ctx.Duel.Destroy(c, EgoReason.Effect);
            return (double)total;
        }));

        _backend.SetTableField(tbl, "banish", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            List<EgoCard> targets = ExtractCardList(args.Length > off ? args[off] : null);
            int total = 0;
            foreach (EgoCard c in targets) total += ctx.Duel.Remove(c, CardPosition.FaceUpAttack, EgoReason.Effect);
            return (double)total;
        }));

        _backend.SetTableField(tbl, "send_to_grave", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            List<EgoCard> targets = ExtractCardList(args.Length > off ? args[off] : null);
            int total = 0;
            foreach (EgoCard c in targets) total += ctx.Duel.SendToGrave(c, EgoReason.Effect);
            return (double)total;
        }));

        _backend.SetTableField(tbl, "send_to_hand", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            List<EgoCard> targets = ExtractCardList(args.Length > off ? args[off] : null);
            int total = 0;
            foreach (EgoCard c in targets) total += ctx.Duel.SendToHand(c, EgoReason.Effect);
            return (double)total;
        }));

        _backend.SetTableField(tbl, "special_summon", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            EgoCard? target = TryUnwrapCard(args.Length > off ? args[off] : null);
            int targetPlayer = args.Length > off + 1 && IsNumeric(args[off + 1])
                ? Convert.ToInt32(args[off + 1], CultureInfo.InvariantCulture)
                : ctx.TriggerPlayer;
            return target is not null && ctx.Duel.SpecialSummon(target, targetPlayer, CardPosition.FaceUpAttack);
        }));

        _backend.SetTableField(tbl, "boost_atk", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            EgoCard? target = TryUnwrapCard(args.Length > off ? args[off] : null);
            int delta = args.Length > off + 1 && IsNumeric(args[off + 1]) ? Convert.ToInt32(args[off + 1], CultureInfo.InvariantCulture) : 0;
            if (target is not null) ctx.Duel.AddAttackModifier(target, delta, EgoResetFlags.PhaseEnd);
            return null;
        }));

        _backend.SetTableField(tbl, "boost_def", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            EgoCard? target = TryUnwrapCard(args.Length > off ? args[off] : null);
            int delta = args.Length > off + 1 && IsNumeric(args[off + 1]) ? Convert.ToInt32(args[off + 1], CultureInfo.InvariantCulture) : 0;
            if (target is not null) ctx.Duel.AddDefenseModifier(target, delta, EgoResetFlags.PhaseEnd);
            return null;
        }));

        _backend.SetTableField(tbl, "negate_previous", WrapSync(_ =>
            ctx.ChainLinkNumber > 1 && ctx.Duel.NegateActivation(ctx.ChainLinkNumber - 1)));

        _backend.SetTableField(tbl, "load_script", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            string path = args.Length > off ? args[off]?.ToString() ?? string.Empty : string.Empty;
            return ctx.Duel.LoadEraScript(path);
        }));

        _backend.SetTableField(tbl, "log", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            ctx.Duel.Log(args.Length > off ? args[off]?.ToString() ?? string.Empty : string.Empty, EgoLogType.FromScript);
            return null;
        }));

        return tbl;
    }

    private object BuildV2PlayerViewTable(EgoDuel duel, int player)
    {
        EgoPlayerField field = duel.GetPlayerField(player);
        object tbl = _backend.CreateTable();

        // 动态属性元表，确保多次读 ctx.self.lp 或 ctx.opponent.monsters 总是实时反映最新场况
        object mt = _backend.CreateTable();
        _backend.SetTableField(mt, "__index", WrapSync(args =>
        {
            string? key = args.Length > 1 ? args[1]?.ToString() : null;
            return key switch
            {
                "id" => (double)player,
                "lp" => (double)field.LifePoints,
                "hand_count" => (double)field.Hand.Count,
                "deck_count" => (double)field.MainDeck.Count,
                "monster_count" => (double)field.GetMainMonsterCount(),
                "spell_count" => (double)field.GetSpellZoneCount(),
                "grave_count" => (double)field.Grave.Count,
                "hand" => BuildCardViewArray(field.Hand),
                "monsters" => BuildCardViewArray([.. field.EnumerateMonsters()]),
                "spells" => BuildCardViewArray([.. field.EnumerateSpells()]),
                "grave" => BuildCardViewArray(field.Grave),
                _ => null
            };
        }));
        _backend.SetMetatable(tbl, mt);

        _backend.SetTableField(tbl, "draw", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            int n = args.Length > off && IsNumeric(args[off]) ? Convert.ToInt32(args[off], CultureInfo.InvariantCulture) : 1;
            return (double)duel.Draw(player, n, EgoReason.Effect);
        }));

        _backend.SetTableField(tbl, "damage", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            int n = args.Length > off && IsNumeric(args[off]) ? Convert.ToInt32(args[off], CultureInfo.InvariantCulture) : 0;
            return (double)duel.Damage(player, n, EgoReason.Effect);
        }));

        _backend.SetTableField(tbl, "recover", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            int n = args.Length > off && IsNumeric(args[off]) ? Convert.ToInt32(args[off], CultureInfo.InvariantCulture) : 0;
            return (double)duel.Recover(player, n, EgoReason.Effect);
        }));

        _backend.SetTableField(tbl, "pay_lp", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            int cost = args.Length > off && IsNumeric(args[off]) ? Convert.ToInt32(args[off], CultureInfo.InvariantCulture) : 0;
            return duel.PayLpCost(player, cost);
        }));

        _backend.SetTableField(tbl, "can_pay_lp", WrapSync(args =>
        {
            int off = args.Length > 0 && ReferenceEquals(args[0], tbl) ? 1 : 0;
            int cost = args.Length > off && IsNumeric(args[off]) ? Convert.ToInt32(args[off], CultureInfo.InvariantCulture) : 0;
            return cost <= 0 || field.LifePoints >= cost;
        }));

        _backend.SetTableField(tbl, "shuffle_deck", WrapSync(_ =>
        {
            duel.ShuffleDeck(player);
            return null;
        }));

        return tbl;
    }

    private object BuildV2CardViewTable(EgoCard card)
    {
        // 通过 ConditionalWeakTable 绑定不可伪造的宿主对象身份，同时附带现代可读属性与传统 Card 方法兼容
        object tbl = _backend.CreateTable();
        _proxyToObject.AddOrUpdate(tbl, card);

        object mt = _backend.CreateTable();
        _backend.SetTableField(mt, "__index", WrapSync(args =>
        {
            string? key = args.Length > 1 ? args[1]?.ToString() : null;
            return key switch
            {
                "key" => card.CardKey.Value,
                "code" => (double)card.Code,
                "name" => card.DisplayName ?? card.CardKey.Value,
                "atk" => (double)card.GetAttack(),
                "def" => (double)card.GetDefense(),
                "level" => (double)card.GetLevel(),
                "controller" => (double)card.Controller,
                "owner" => (double)card.Owner,
                "is_monster" => card.IsMonster,
                "is_spell" => card.IsSpell,
                "is_trap" => card.IsTrap,
                "is_faceup" => card.IsFaceUp,
                "add_counter" => WrapSync(callArgs =>
                {
                    int off = callArgs.Length > 0 && ReferenceEquals(callArgs[0], tbl) ? 1 : 0;
                    ushort ct = callArgs.Length > off && IsNumeric(callArgs[off]) ? Convert.ToUInt16(callArgs[off], CultureInfo.InvariantCulture) : (ushort)0;
                    ushort cnt = callArgs.Length > off + 1 && IsNumeric(callArgs[off + 1]) ? Convert.ToUInt16(callArgs[off + 1], CultureInfo.InvariantCulture) : (ushort)1;
                    card.AddCounter(ct, cnt);
                    return null;
                }),
                "get_counter" => WrapSync(callArgs =>
                {
                    int off = callArgs.Length > 0 && ReferenceEquals(callArgs[0], tbl) ? 1 : 0;
                    ushort ct = callArgs.Length > off && IsNumeric(callArgs[off]) ? Convert.ToUInt16(callArgs[off], CultureInfo.InvariantCulture) : (ushort)0;
                    return (double)card.GetCounter(ct);
                }),
                _ => null
            };
        }));
        _backend.SetMetatable(tbl, mt);
        return tbl;
    }

    private object BuildCardViewArray(IReadOnlyList<EgoCard> cards)
    {
        object arr = _backend.CreateTable();
        for (int i = 0; i < cards.Count; i++)
            _backend.SetTableField(arr, (double)(i + 1), BuildV2CardViewTable(cards[i]));
        return arr;
    }

    private void InstallAsyncDuelCompatPrimitives()
    {
        if (_duel is null)
            return;

        object? duelObj = _backend.GetGlobal("Duel");
        if (duelObj is null || !IsBackendTable(duelObj))
            return;

        // 为传统 YGOPro / EDOPro Lua 脚本也提供协程挂起式交互原语
        _backend.SetTableField(duelObj, "SelectYesNo", (Func<object?[], CancellationToken, ValueTask<object?>>)(async (args, ct) =>
        {
            int player = args.Length > 0 && IsNumeric(args[0]) ? Convert.ToInt32(args[0], CultureInfo.InvariantCulture) : 0;
            uint desc = args.Length > 1 && IsNumeric(args[1]) ? Convert.ToUInt32(args[1], CultureInfo.InvariantCulture) : 0U;
            return await _duel.SelectYesNoAsync(player, $"desc:{desc}", desc, ct);
        }));

        _backend.SetTableField(duelObj, "SelectOption", (Func<object?[], CancellationToken, ValueTask<object?>>)(async (args, ct) =>
        {
            int player = args.Length > 0 && IsNumeric(args[0]) ? Convert.ToInt32(args[0], CultureInfo.InvariantCulture) : 0;
            List<string> opts = [];
            for (int i = 1; i < args.Length; i++)
                opts.Add(args[i]?.ToString() ?? $"opt{i}");
            return (double)await _duel.SelectOptionAsync(player, opts, null, ct);
        }));

        _backend.SetTableField(duelObj, "SelectMatchingCard", (Func<object?[], CancellationToken, ValueTask<object?>>)(async (args, ct) =>
        {
            // Duel.SelectMatchingCard(sel_player, f, player, s, o, min, max, ex)
            int selPlayer = args.Length > 0 && IsNumeric(args[0]) ? Convert.ToInt32(args[0], CultureInfo.InvariantCulture) : 0;
            int player = args.Length > 2 && IsNumeric(args[2]) ? Convert.ToInt32(args[2], CultureInfo.InvariantCulture) : selPlayer;
            CardLocation selfLoc = args.Length > 3 && IsNumeric(args[3]) ? (CardLocation)Convert.ToInt32(args[3], CultureInfo.InvariantCulture) : 0;
            CardLocation oppLoc = args.Length > 4 && IsNumeric(args[4]) ? (CardLocation)Convert.ToInt32(args[4], CultureInfo.InvariantCulture) : 0;
            int min = args.Length > 5 && IsNumeric(args[5]) ? Convert.ToInt32(args[5], CultureInfo.InvariantCulture) : 1;
            int max = args.Length > 6 && IsNumeric(args[6]) ? Convert.ToInt32(args[6], CultureInfo.InvariantCulture) : min;

            EgoGroup group = _duel.GetMatchingGroup(player, selfLoc, oppLoc);
            IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(selPlayer, group.ToList(), min, max, cancelable: false, null, ct);
            EgoGroup result = new();
            foreach (EgoCard c in chosen)
                result.AddCard(c);
            return WrapValue(result);
        }));
    }

    private void EnsureEraIntrinsicsBootstrapped()
    {
        if (_bootstrapped)
            return;
        _bootstrapped = true;
        _backend.ExecuteLuaAsync(EraRuntimeBootstrap.PureLuaIntrinsicsChunk, "<era_bootstrap>.lua").AsTask().GetAwaiter().GetResult();
    }

    private async ValueTask<object?[]> InvokeLegacyEffectCallbackAsync(object callable, EgoEffectContext ctx, int? chk, CancellationToken ct)
    {
        object? effectProxy = WrapValue(ctx.Effect);
        object?[] args = chk.HasValue
            ? [effectProxy, (double)ctx.TriggerPlayer, null, 0.0, 0.0, null, 0.0, (double)ctx.TriggerPlayer, (double)chk.Value]
            : [effectProxy, (double)ctx.TriggerPlayer, null, 0.0, 0.0, null, 0.0, (double)ctx.TriggerPlayer];

        try
        {
            return await _backend.CallAsync(callable, args, ct);
        }
        catch (Exception ex)
        {
            string? luaErr = _backend.TryExtractRuntimeError(ex);
            _duel?.Log($"Effect callback error (c{ctx.Handler.OriginalCode}): {luaErr ?? ex.Message}", EgoLogType.Error);
            return [false];
        }
    }

    private static HostTypeCatalog BuildEgoCatalog(EgoLuaApiTarget target)
    {
        HostTypeCatalog catalog = HostTypeCatalog.CreateStandalone()
            .RegisterConfigKind(EgoErcLoader.RegisteredConfigKinds);

        // 加载新一代 EgoScript v2 API 声明并注册自定义 @Hook 特性
        LuaAnnotationLoader.LoadFromSource(catalog, EgoV2ApiDeclarations.GenerateV2LuaLsDeclarations(), "ego/ego-v2.d.lua");
        foreach (string hookName in EgoV2ApiDeclarations.RegisteredHookNames)
            catalog.RegisterHookAttribute(hookName, defaultContextTypeName: "EffectContext", isKojoHook: false);

        // 同时加载传统兼容 API 声明（ego-ocg.d.lua / ygopro-ocg.d.lua / edopro-ocg.d.lua）
        string metaLua = EgoLuaApiGenerator.GenerateLuaLsDeclarations(target);
        LuaAnnotationLoader.LoadFromSource(catalog, metaLua, "ego-ocg.d.lua");
        return catalog;
    }

    private void InstallGeneratedConstants()
    {
        foreach (EgoLuaConstantSpec spec in EgoLuaConstantCatalog.All)
            _backend.SetGlobal(spec.LuaName, (double)spec.Value);
    }

    private void InstallGeneratedLibraries()
    {
        foreach ((string libraryName, FrozenDictionary<string, EgoLuaMethodSpec> methods) in LibraryMethodIndex)
        {
            object libTable = _backend.CreateTable();
            foreach (EgoLuaMethodSpec spec in methods.Values)
            {
                string lib = spec.Library;
                string method = spec.LuaName;
                Func<object?[], CancellationToken, ValueTask<object?>> handler = (rawArgs, _) =>
                    ValueTask.FromResult(DispatchBridgeCall(lib, method, rawArgs));
                _backend.SetTableField(libTable, method, handler);
            }
            _backend.SetGlobal(libraryName, libTable);
        }
    }

    private void InstallAuxiliaryHelpers()
    {
        if (_backend is LuaCSharpBackend luaCSharp)
        {
            luaCSharp.State.Environment["GetID"] = new Lua.LuaFunction((ctx, _) =>
            {
                (object tbl, uint code) = _activeGetIdContext ?? (_backend.CreateTable(), 0U);
                return new(ctx.Return((Lua.LuaTable)tbl, (double)code));
            });
        }
        else
        {
            _backend.RegisterFunction("GetID", (_, _) =>
            {
                (object tbl, _) = _activeGetIdContext ?? (_backend.CreateTable(), 0U);
                return ValueTask.FromResult<object?>(tbl);
            });
        }

        object aux = _backend.CreateTable();
        Func<object?[], CancellationToken, ValueTask<object?>> alwaysTrue = static (_, _) => ValueTask.FromResult<object?>(true);
        _backend.SetTableField(aux, "TRUE", alwaysTrue);
        _backend.SetGlobal("aux", aux);
        _backend.SetGlobal("Auxiliary", aux);
    }

    private object? DispatchBridgeCall(string library, string method, object?[] rawArgs, object? boundSelf = null)
    {
        if (_bridge is null)
            return null;

        object?[] clrArgs;
        if (boundSelf is not null)
        {
            bool hasExplicitSelf = rawArgs.Length > 0 && ReferenceEquals(UnwrapValue(rawArgs[0]), boundSelf);
            int start = hasExplicitSelf ? 1 : 0;
            clrArgs = new object?[1 + (rawArgs.Length - start)];
            clrArgs[0] = boundSelf;
            for (int i = start; i < rawArgs.Length; i++)
                clrArgs[1 + (i - start)] = UnwrapValue(rawArgs[i]);
        }
        else
        {
            clrArgs = new object?[rawArgs.Length];
            for (int i = 0; i < rawArgs.Length; i++)
                clrArgs[i] = UnwrapValue(rawArgs[i]);
        }

        if (library == "Duel" && method is "GetMatchingGroup" or "GetFieldGroupCount" && clrArgs.Length >= 4 && !IsNumeric(clrArgs[0]))
            clrArgs = [clrArgs[1], clrArgs[2], clrArgs[3]];

        return _bridge.TryInvoke(library, method, clrArgs, out object? result)
            ? WrapValue(result)
            : null;
    }

    private object? WrapValue(object? value) => value switch
    {
        null => null,
        EgoCard card => GetOrCreateProxy(card, "Card"),
        EgoEffect effect => GetOrCreateProxy(effect, "Effect"),
        EgoGroup group => GetOrCreateProxy(group, "Group"),
        bool b => b,
        string s => s,
        int i => (double)i,
        uint u => (double)u,
        long l => (double)l,
        ulong ul => (double)ul,
        float f => (double)f,
        double d => d,
        Enum e => Convert.ToDouble(e, CultureInfo.InvariantCulture),
        _ => value
    };

    private object? UnwrapValue(object? value)
    {
        if (value is null)
            return null;

        // O(1) 引用身份反解：零表字段查找、零 try/catch，彻底免疫脚本构造假表伪造句柄
        if (_proxyToObject.TryGetValue(value, out object? hostObject))
            return hostObject;

        return value;
    }

    private EgoCard? TryUnwrapCard(object? value) => UnwrapValue(value) as EgoCard;

    private List<EgoCard> ExtractCardList(object? value)
    {
        List<EgoCard> result = [];
        if (value is null)
            return result;

        object? unwrapped = UnwrapValue(value);
        if (unwrapped is EgoCard single)
        {
            result.Add(single);
            return result;
        }
        if (unwrapped is EgoGroup grp)
        {
            result.AddRange(grp.ToList());
            return result;
        }
        if (IsBackendTable(value))
        {
            foreach (object? item in _backend.ReadArray(value))
            {
                if (TryUnwrapCard(item) is { } card)
                    result.Add(card);
            }
        }
        return result;
    }

    private CancellationTokenSource? CreateSyncExecutionTimeoutSource()
    {
        TimeSpan timeout = _duel?.Options.ScriptExecutionTimeout ?? TimeSpan.Zero;
        return timeout > TimeSpan.Zero ? new CancellationTokenSource(timeout) : null;
    }

    private object GetOrCreateProxy(object target, string libraryName)
    {
        if (_objectToProxy.TryGetValue(target, out object? cached))
            return cached;

        object proxy = _backend.CreateTable();

        if (LibraryMethodIndex.TryGetValue(libraryName, out FrozenDictionary<string, EgoLuaMethodSpec>? methods))
        {
            object metatable = _backend.CreateTable();
            Func<object?[], CancellationToken, ValueTask<object?>> indexFn = (args, _) =>
            {
                string? key = args.Length > 1 ? args[1]?.ToString() : null;
                if (key is null || !methods.ContainsKey(key))
                    return ValueTask.FromResult<object?>(null);

                Func<object?[], CancellationToken, ValueTask<object?>> bound = (callArgs, _) =>
                    ValueTask.FromResult(DispatchBridgeCall(libraryName, key, callArgs, boundSelf: target));
                return ValueTask.FromResult<object?>(bound);
            };
            _backend.SetTableField(metatable, "__index", indexFn);
            _backend.SetMetatable(proxy, metatable);
        }

        _proxyToObject.AddOrUpdate(proxy, target);
        _objectToProxy[target] = proxy;
        return proxy;
    }

    private bool TryGetV2Hooks(EgoCard card, out List<V2HookRegistration>? hooks) =>
        _cardV2Hooks.TryGetValue(card.CardKey, out hooks) ||
        _cardV2Hooks.TryGetValue(EgoCardKey.FromLegacyCode(card.OriginalCode), out hooks);

    private bool TryGetV2Setup(EgoCard card, out object? setupFn) =>
        _cardV2SetupFunctions.TryGetValue(card.CardKey, out setupFn) ||
        _cardV2SetupFunctions.TryGetValue(EgoCardKey.FromLegacyCode(card.OriginalCode), out setupFn);

    private object? TryReadFunctionField(object? tableCandidate, string fieldName)
    {
        if (tableCandidate is null || !IsBackendTable(tableCandidate))
            return null;
        return _backend.GetTableField(tableCandidate, fieldName);
    }

    private static EgoEffectCode ParseEventCode(string eventName) => eventName.Trim().ToLowerInvariant() switch
    {
        "summon" or "summon_success" => EgoEffectCode.EventSummonSuccess,
        "spsummon" or "special_summon" or "spsummon_success" => EgoEffectCode.EventSpSummonSuccess,
        "flip" or "flip_summon" => EgoEffectCode.EventFlipSummonSuccess,
        "attack" or "attack_announce" => EgoEffectCode.EventAttackAnnounce,
        "to_grave" or "grave" => EgoEffectCode.EventToGrave,
        "destroyed" or "destroy" => EgoEffectCode.EventDestroyed,
        _ => EgoEffectCode.FreeChain
    };

    private static CardLocation ParseLocationRange(string range) => range.Trim().ToLowerInvariant() switch
    {
        "hand" => CardLocation.Hand,
        "monster" or "mzone" => CardLocation.MonsterZone,
        "spell" or "szone" => CardLocation.SpellZone,
        "grave" or "gy" => CardLocation.Grave,
        "banished" or "removed" => CardLocation.Removed,
        "field" or "onfield" => CardLocation.Onfield,
        _ => CardLocation.Onfield
    };

    private static bool ReadBoolOption(IReadOnlyDictionary<string, object?> opts, string key) =>
        opts.TryGetValue(key, out object? v) && v is bool b && b;

    private static Func<object?[], CancellationToken, ValueTask<object?>> WrapSync(Func<object?[], object?> fn) =>
        (args, _) => ValueTask.FromResult(fn(args));

    private static bool IsBackendTable(object value)
    {
        if (value is Lua.LuaTable)
            return true;
        if (value is string or bool or Delegate or EgoCard or EgoEffect or EgoGroup || IsNumeric(value))
            return false;
        return value.GetType().Name.Contains("Table", StringComparison.Ordinal);
    }

    private static bool IsNumeric(object? value) =>
        value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

    private static bool IsLuaTruthy(object? value) => value is not null && value is not false;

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
}
#endif
