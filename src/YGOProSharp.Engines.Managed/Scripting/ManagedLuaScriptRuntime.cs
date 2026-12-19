using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using NLua;
using NLua.Exceptions;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Contracts.Logging;
using YGOProSharp.Engines.Managed.Rules;
using YGOProSharp.Engines.Managed.State;

namespace YGOProSharp.Engines.Managed.Scripting;

/// <summary>
/// 托管微内核唯一 NLua 5.4 沙箱与协程运行器（Layer 3: Scripting）。
/// 支持标准 c&lt;code&gt; 与 GetID() 三返回值卡脚、指令步数与墙钟超时熔断、以及无线程挂起的纯 Lua 协程暂停与恢复。
/// </summary>
internal sealed class ManagedLuaScriptRuntime : IManagedScriptRuntime
{
    private static readonly ILogger Logger = AppLog.CreateLogger<ManagedLuaScriptRuntime>();

    private readonly ManagedDuelRulesEngine _rules;
    private readonly IDuelScriptProvider _scriptProvider;
    private readonly ManagedLuaApiBridge _bridge;
    private readonly Lua _lua;
    private readonly Stopwatch _callStopwatch = new();
    private readonly int _timeoutMs;
    private readonly HashSet<uint> _loadedCardScripts = [];

    private readonly LuaFunction _execTextFn;
    private readonly LuaFunction _evalBoolFn;
    private readonly LuaFunction _startCoroFn;
    private readonly LuaFunction _resumeCoroFn;
    private readonly LuaFunction _abortCoroFn;
    private bool _disposed;

    public ManagedLuaScriptRuntime(
        ManagedDuelRulesEngine rules,
        IDuelScriptProvider scriptProvider,
        int timeoutMilliseconds = ManagedLuaSandboxPolicy.DefaultTimeoutMilliseconds)
    {
        _rules = rules;
        _scriptProvider = scriptProvider;
        _timeoutMs = Math.Max(50, timeoutMilliseconds);
        _bridge = new ManagedLuaApiBridge(rules);

        _lua = ManagedLuaSandboxPolicy.CreateHardenedState(
            registerBridgeBeforeBootstrap: _bridge.RegisterFunctions,
            bootstrapLuaBeforeLockdown: ManagedLuaBootstrapScript.Source,
            isTimedOutCallback: () => _callStopwatch.IsRunning && _callStopwatch.ElapsedMilliseconds >= _timeoutMs);

        var rt = (LuaTable)_lua["__ego_rt"];
        _execTextFn = (LuaFunction)rt["exec_text"];
        _evalBoolFn = (LuaFunction)rt["eval_bool"];
        _startCoroFn = (LuaFunction)rt["start_coro"];
        _resumeCoroFn = (LuaFunction)rt["resume_coro"];
        _abortCoroFn = (LuaFunction)rt["abort_coro"];
        _lua["__ego_rt"] = null; // 隐藏内部运行时表，防止卡脚覆盖

        PreloadStandardLibraries();
    }

    public void SetActiveChainLink(ManagedChainLink? link) => _bridge.SetActiveChainLink(link);

    public void InitializeCardScript(ManagedCardInstance card)
    {
        ThrowIfDisposed();
        string fileName = $"c{card.PrintedCode}.lua";
        ReadOnlyMemory<byte>? payload = _scriptProvider.TryGetScript(fileName)
            ?? _scriptProvider.TryGetScript($"script/{fileName}");
        if (payload is not { IsEmpty: false } mem)
        {
            return;
        }

        if (!ManagedLuaSandboxPolicy.IsSafeScriptPayload(mem.Span))
        {
            Logger.LogWarning("Rejected unsafe or precompiled Lua script '{ScriptName}' in managed sandbox.", fileName);
            return;
        }

        string source = DecodeUtf8StripBom(mem.Span);
        _callStopwatch.Restart();
        try
        {
            object[] ret = _execTextFn.Call(source, fileName, (long)card.PrintedCode, card.InstanceId);
            bool ok = ret.Length > 0 && ret[0] is true;
            if (!ok)
            {
                string err = ret.Length > 1 ? Convert.ToString(ret[1], CultureInfo.InvariantCulture) ?? "unknown error" : "unknown error";
                if (err.Contains("budget exceeded", StringComparison.OrdinalIgnoreCase))
                {
                    _rules.MarkFault(err);
                }

                Logger.LogWarning("Managed Lua card script '{ScriptName}' initialization failed: {Error}", fileName, err);
            }
            else
            {
                _loadedCardScripts.Add(card.PrintedCode);
            }
        }
        catch (LuaException ex)
        {
            Logger.LogWarning("Managed Lua card script '{ScriptName}' raised exception: {Error}", fileName, ex.Message);
        }
        finally
        {
            _callStopwatch.Stop();
        }
    }

    public bool EvaluateCondition(ManagedEffectInstance effect, ManagedCallbackContext context) =>
        EvaluateCheckCallback(effect.ConditionCallbackId, context);

    public bool EvaluateCheckCallback(int callbackId, ManagedCallbackContext context)
    {
        ThrowIfDisposed();
        if (callbackId == 0)
        {
            return true;
        }

        _callStopwatch.Restart();
        try
        {
            object[] ret = _evalBoolFn.Call(
                callbackId,
                context.Effect.EffectId,
                (int)context.TriggeringPlayer,
                FormatCardCsv(context.EventCards),
                (int)context.EventPlayer,
                context.EventValue,
                context.ReasonEffect?.EffectId ?? 0,
                (long)context.Reason,
                (int)context.ReasonPlayer,
                context.CheckFlag);

            if (ret.Length > 1 && Convert.ToString(ret[1], CultureInfo.InvariantCulture) is string err &&
                err.Contains("budget exceeded", StringComparison.OrdinalIgnoreCase))
            {
                _rules.MarkFault(err);
                return false;
            }

            return ret.Length > 0 && ret[0] is true;
        }
        catch (LuaException ex)
        {
            Logger.LogWarning("Managed Lua check callback {CallbackId} aborted: {Error}", callbackId, ex.Message);
            return false;
        }
        finally
        {
            _callStopwatch.Stop();
        }
    }

    public bool EvaluateFilter(int filterCallbackId, ManagedCardInstance candidate, ManagedCallbackContext context) =>
        EvaluateCheckCallback(filterCallbackId, context);

    public ManagedCoroutineStepResult StartCallbackCoroutine(int callbackId, ManagedCallbackContext context)
    {
        ThrowIfDisposed();
        if (callbackId == 0)
        {
            return ManagedCoroutineStepResult.Completed();
        }

        _callStopwatch.Restart();
        try
        {
            object[] ret = _startCoroFn.Call(
                callbackId,
                context.Effect.EffectId,
                (int)context.TriggeringPlayer,
                FormatCardCsv(context.EventCards),
                (int)context.EventPlayer,
                context.EventValue,
                context.ReasonEffect?.EffectId ?? 0,
                (long)context.Reason,
                (int)context.ReasonPlayer,
                context.CheckFlag);

            return ParseCoroutineStep(ret);
        }
        catch (LuaException ex)
        {
            return ManagedCoroutineStepResult.Faulted($"Managed Lua coroutine fault: {ex.Message}");
        }
        finally
        {
            _callStopwatch.Stop();
        }
    }

    public ManagedCoroutineStepResult ResumeActiveCoroutine(object? answerPayload)
    {
        ThrowIfDisposed();
        _callStopwatch.Restart();
        try
        {
            object[] ret = _resumeCoroFn.Call(answerPayload);
            return ParseCoroutineStep(ret);
        }
        catch (LuaException ex)
        {
            return ManagedCoroutineStepResult.Faulted($"Managed Lua coroutine resume fault: {ex.Message}");
        }
        finally
        {
            _callStopwatch.Stop();
        }
    }

    public void AbortActiveCoroutine()
    {
        if (_disposed) return;
        _abortCoroFn.Call();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _execTextFn.Dispose();
        _evalBoolFn.Dispose();
        _startCoroFn.Dispose();
        _resumeCoroFn.Dispose();
        _abortCoroFn.Dispose();
        _lua.Dispose();
    }

    private void PreloadStandardLibraries()
    {
        string[] libs = ["constant.lua", "utility.lua", "procedure.lua"];
        foreach (string lib in libs)
        {
            ReadOnlyMemory<byte>? payload = _scriptProvider.TryGetScript(lib);
            if (payload is not { IsEmpty: false } mem || !ManagedLuaSandboxPolicy.IsSafeScriptPayload(mem.Span))
            {
                continue;
            }

            string source = DecodeUtf8StripBom(mem.Span);
            _callStopwatch.Restart();
            try
            {
                object[] ret = _execTextFn.Call(source, lib, 0L, 0);
                if (ret.Length > 1 && ret[0] is false &&
                    Convert.ToString(ret[1], CultureInfo.InvariantCulture) is string err &&
                    err.Contains("budget exceeded", StringComparison.OrdinalIgnoreCase))
                {
                    _rules.MarkFault(err);
                    return;
                }
            }
            catch (LuaException ex)
            {
                Logger.LogWarning("Managed Lua standard library '{Lib}' load warning: {Error}", lib, ex.Message);
            }
            finally
            {
                _callStopwatch.Stop();
            }
        }
    }

    private static ManagedCoroutineStepResult ParseCoroutineStep(object[] ret)
    {
        int code = ret.Length > 0 ? Convert.ToInt32(ret[0], CultureInfo.InvariantCulture) : 0;
        int reqId = ret.Length > 1 ? Convert.ToInt32(ret[1], CultureInfo.InvariantCulture) : 0;
        string err = ret.Length > 2 ? Convert.ToString(ret[2], CultureInfo.InvariantCulture) ?? string.Empty : string.Empty;

        return code switch
        {
            0 => ManagedCoroutineStepResult.Completed(),
            1 => ManagedCoroutineStepResult.Yielded(reqId),
            _ => ManagedCoroutineStepResult.Faulted(string.IsNullOrWhiteSpace(err) ? "Managed Lua script error." : err),
        };
    }

    private static string FormatCardCsv(IReadOnlyList<ManagedCardInstance> cards) =>
        cards.Count == 0
            ? string.Empty
            : string.Join(',', cards.Select(c => c.InstanceId.ToString(CultureInfo.InvariantCulture)));

    private static string DecodeUtf8StripBom(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            bytes = bytes[3..];
        }

        return Encoding.UTF8.GetString(bytes);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
