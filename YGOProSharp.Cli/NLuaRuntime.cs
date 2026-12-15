using System.Globalization;
using System.Text;
using NLua;
using WindBot.Game.AI.Lua;
using YGOProSharp.Abstractions.Scripting;

namespace YGOProSharp.Cli;

/// <summary>
/// 基于 NLua（Lua 5.4）实现的 <see cref="ILuaRuntime"/> 适配器，供 <c>YGOProSharp.Cli</c> 组合根装配给 WindBot。
/// 每个脚本执行上下文持有独立的 <see cref="NLua.Lua"/> 实例，生命周期结束时随执行器一起释放。
/// </summary>
public sealed partial class NLuaRuntime : ILuaRuntime, IEraDeckCompiler
{
    public static NLuaRuntime Instance { get; } = new();

    private readonly int _maxInstructionBatches;
    private readonly int _maxCallDurationMs;

    public NLuaRuntime(int maxInstructionBatches = 250, int maxCallDurationMs = 2000)
    {
        _maxInstructionBatches = Math.Max(5, maxInstructionBatches);
        _maxCallDurationMs = Math.Max(50, maxCallDurationMs);
    }

    public ILuaScriptContext CreateContext(string? name = null)
    {
        return new NLuaScriptContext(_maxInstructionBatches, _maxCallDurationMs);
    }

    private sealed class NLuaScriptContext : ILuaScriptContext
    {
        private const int MaxConvertedListItems = 1024;

        private const string SandboxBootstrapLua = """
            local wrap_clr_value
            do
                local d_getmt = debug and debug.getmetatable
                local d_getreg = debug and debug.getregistry
                local raw_getmt = getmetatable
                local raw_setmt = setmetatable
                local raw_pcall_mt = pcall
                local unpack_fn = table.unpack
                local allow_mt_depth = 0
                local wrapped_mts = setmetatable({}, { __mode = "k" })
                local wrapped_fns = setmetatable({}, { __mode = "k" })

                getmetatable = function(t)
                    if allow_mt_depth == 0 and type(t) == "userdata" then
                        return "sandboxed_userdata"
                    end
                    return raw_getmt(t)
                end

                setmetatable = function(t, mt)
                    if type(t) == "userdata" then
                        error("Sandbox violation: modifying userdata metatable is forbidden.", 2)
                    end
                    return raw_setmt(t, mt)
                end

                local blocked = {
                    GetType = true,
                    MemberwiseClone = true,
                    Finalize = true,
                    GetLifetimeService = true,
                    InitializeLifetimeService = true,
                    CreateObjRef = true,
                    Assembly = true,
                    Module = true,
                    DeclaringType = true,
                    ReflectedType = true,
                    TypeHandle = true,
                    MethodHandle = true,
                    FieldHandle = true,
                    Invoke = true,
                    DynamicInvoke = true,
                    GetMethod = true,
                    GetMethods = true,
                    GetField = true,
                    GetFields = true,
                    GetProperty = true,
                    GetProperties = true,
                    GetMember = true,
                    GetMembers = true,
                    GetConstructors = true,
                    CreateInstance = true,
                    Connection = true,
                    Connect = true,
                    ConnectAsync = true
                }

                local function wrap_results(...)
                    local n = select("#", ...)
                    if n == 0 then return end
                    if n == 1 then return wrap_clr_value((...)) end
                    local t = { ... }
                    for i = 1, n do
                        t[i] = wrap_clr_value(t[i])
                    end
                    return unpack_fn(t, 1, n)
                end

                local function guard_metatable(mt)
                    if type(mt) ~= "table" or wrapped_mts[mt] then
                        return
                    end
                    wrapped_mts[mt] = true
                    local orig_index = mt.__index
                    if orig_index ~= nil then
                        mt.__index = function(ud, k)
                            if blocked[k] then
                                error("Sandbox violation: CLR reflection member '" .. tostring(k) .. "' is forbidden.", 2)
                            end
                            local res
                            if type(orig_index) == "function" then
                                allow_mt_depth = allow_mt_depth + 1
                                local ok, val = raw_pcall_mt(orig_index, ud, k)
                                allow_mt_depth = allow_mt_depth - 1
                                if not ok then
                                    error(val, 2)
                                end
                                res = val
                            elseif type(orig_index) == "table" then
                                res = orig_index[k]
                            end
                            return wrap_clr_value(res)
                        end
                    end
                end

                wrap_clr_value = function(v)
                    local tv = type(v)
                    if tv == "userdata" and d_getmt then
                        guard_metatable(d_getmt(v))
                        return v
                    elseif tv == "function" then
                        local cached = wrapped_fns[v]
                        if cached then return cached end
                        local fn = function(...)
                            return wrap_results(v(...))
                        end
                        wrapped_fns[v] = fn
                        return fn
                    end
                    return v
                end

                if d_getreg then
                    local reg = d_getreg()
                    if type(reg) == "table" and reg["luaNet_metatable"] then
                        guard_metatable(reg["luaNet_metatable"])
                    end
                end
            end
            if string and string.rep then
                local raw_rep = string.rep
                string.rep = function(s, n, sep)
                    local slen = type(s) == "string" and #s or 0
                    local seplen = type(sep) == "string" and #sep or 0
                    local count = tonumber(n) or 0
                    if count > 0 and (slen * count + seplen * math.max(0, count - 1)) > 65536 then
                        error("Sandbox violation: string.rep output exceeds 64 KB limit.", 2)
                    end
                    return raw_rep(s, n, sep)
                end
            end
            do
                local raw_pcall = pcall
                local raw_xpcall = xpcall
                local is_exceeded = __ygp_is_budget_exceeded
                local unpack_fn = table.unpack
                pcall = function(f, ...)
                    local res = { raw_pcall(f, ...) }
                    if is_exceeded() then
                        error(res[2] or "Lua execution budget exceeded.", 0)
                    end
                    return unpack_fn(res, 1, #res)
                end
                xpcall = function(f, msgh, ...)
                    local res = { raw_xpcall(f, function(err)
                        if is_exceeded() then return err end
                        return msgh and msgh(err) or err
                    end, ...) }
                    if is_exceeded() then
                        error(res[2] or "Lua execution budget exceeded.", 0)
                    end
                    return unpack_fn(res, 1, #res)
                end
            end
            if debug and debug.sethook then
                local guard = __ygp_step_guard
                debug.sethook(function() guard() end, "", 2000)
            end
            os = nil
            io = nil
            package = nil
            debug = nil
            dofile = nil
            loadfile = nil
            load = nil
            require = nil
            luanet = nil
            import = nil
            collectgarbage = nil
            __ygp_step_guard = nil
            __ygp_is_budget_exceeded = nil
            return wrap_clr_value
            """;

        private readonly NLua.Lua _lua;
        private readonly LuaFunction? _wrapClrObjectFn;
        private readonly int _maxInstructionBatches;
        private readonly int _maxCallDurationMs;
        private int _callDepth;
        private int _currentBatches;
        private long _deadlineTickCount;
        private bool _budgetExceeded;
        private bool _disposed;

        public NLuaScriptContext(int maxInstructionBatches, int maxCallDurationMs)
        {
            _maxInstructionBatches = maxInstructionBatches;
            _maxCallDurationMs = maxCallDurationMs;
            _lua = new NLua.Lua();
            _lua.State.Encoding = Encoding.UTF8;
            _lua["__ygp_step_guard"] = (Action)CheckExecutionBudget;
            _lua["__ygp_is_budget_exceeded"] = (Func<bool>)(() => _budgetExceeded);
            object[]? initRes = _lua.DoString(SandboxBootstrapLua, "ygp_sandbox_init");
            _wrapClrObjectFn = initRes is { Length: > 0 } ? initRes[0] as LuaFunction : null;
        }

        internal bool BudgetExceeded => _budgetExceeded;

        internal void EnterExecutionScope()
        {
            ThrowIfDisposed();
            if (_callDepth == 0)
            {
                _currentBatches = 0;
                _budgetExceeded = false;
                _deadlineTickCount = Environment.TickCount64 + _maxCallDurationMs;
            }
            _callDepth++;
        }

        internal void ExitExecutionScope()
        {
            if (_callDepth > 0)
                _callDepth--;
        }

        private void CheckExecutionBudget()
        {
            if (_callDepth <= 0)
                return;

            _currentBatches++;
            if (_currentBatches > _maxInstructionBatches || Environment.TickCount64 > _deadlineTickCount)
            {
                _budgetExceeded = true;
                throw new TimeoutException("Lua 脚本单次执行指令数或耗时超出安全沙箱上限（疑似死循环）。");
            }
        }

        public void SetGlobal(string name, object? value)
        {
            ThrowIfDisposed();

            // 将只读常量枚举字典映射为原生 Lua 表，使脚本支持零反射的 EnumName.Member 语法与 pairs 遍历。
            if (value is IReadOnlyDictionary<string, int> constants)
            {
                _lua.NewTable(name);
                using LuaTable table = _lua.GetTable(name);
                foreach (KeyValuePair<string, int> entry in constants)
                    table[entry.Key] = entry.Value;
                return;
            }

            _lua[name] = value;
            if (value is not null and not string and not ValueType)
                _wrapClrObjectFn?.Call(_lua[name]);
        }

        public bool TryGetGlobal(string name, out object? value)
        {
            ThrowIfDisposed();
            value = _lua[name];
            return value is not null;
        }

        public object? DoString(string code, string? chunkName = null)
        {
            EnterExecutionScope();
            try
            {
                object[]? results = _lua.DoString(code, chunkName ?? "LuaDeck.lua");
                if (_budgetExceeded)
                    throw new TimeoutException("Lua 脚本单次执行指令数或耗时超出安全沙箱上限（疑似死循环）。");
                if (results is null || results.Length == 0)
                    return null;

                return results[0] is LuaTable table
                    ? new NLuaTableAdapter(table, this)
                    : results[0];
            }
            finally
            {
                ExitExecutionScope();
            }
        }

        public bool TryGetFunction(string name, out ILuaFunction? function)
        {
            ThrowIfDisposed();
            if (_lua[name] is LuaFunction luaFunction)
            {
                function = new NLuaFunctionAdapter(luaFunction, this);
                return true;
            }

            function = null;
            return false;
        }

        public bool TryWrapFunction(object rawFunction, out ILuaFunction? function)
        {
            if (rawFunction is LuaFunction luaFunction)
            {
                function = new NLuaFunctionAdapter(luaFunction, this);
                return true;
            }

            function = null;
            return false;
        }

        public bool TryConvertList<T>(object? value, out IList<T>? list)
        {
            if (value is not LuaTable table)
            {
                list = null;
                return false;
            }

            EnterExecutionScope();
            try
            {
                List<T> items = new();

                // 优先按 Lua 1-based 顺序数组键读取，保证顺序稳定且受单表转换上限保护。
                for (long index = 1; index <= MaxConvertedListItems; index++)
                {
                    object? element = table[index];
                    if (element is null)
                        break;

                    if (TryConvertElement(element, out T? converted))
                        items.Add(converted!);
                }

                // 若非纯顺序数组表，回退遍历 Values。
                if (items.Count == 0)
                {
                    foreach (object? element in table.Values)
                    {
                        if (items.Count >= MaxConvertedListItems)
                            break;
                        if (TryConvertElement(element, out T? converted))
                            items.Add(converted!);
                    }
                }

                list = items;
                return true;
            }
            finally
            {
                ExitExecutionScope();
                table.Dispose();
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _wrapClrObjectFn?.Dispose();
            // NLua 1.7.9 的 Dispose 会清空翻译器，可能与 LuaBase 终结器的入队操作竞争。
            // Close 同步关闭虚拟机并移出全局池，翻译器留给 NLua.Lua 自身的终结器串行释放。
            _lua.Close();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(NLuaScriptContext));
        }

        private static bool TryConvertElement<T>(object? element, out T? result)
        {
            if (element is null)
            {
                result = default;
                return false;
            }

            if (element is T direct)
            {
                result = direct;
                return true;
            }

            if (typeof(T) == typeof(int))
            {
                switch (element)
                {
                    case long l when l is >= int.MinValue and <= int.MaxValue:
                        result = (T)(object)(int)l;
                        return true;
                    case double d when !double.IsNaN(d) && !double.IsInfinity(d) && d is >= int.MinValue and <= int.MaxValue:
                        result = (T)(object)(int)d;
                        return true;
                    case string s when int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed):
                        result = (T)(object)parsed;
                        return true;
                }
            }

            result = default;
            return false;
        }
    }

    private sealed class NLuaTableAdapter : ILuaTable
    {
        private readonly LuaTable _table;
        private readonly NLuaScriptContext _owner;
        private bool _disposed;

        public NLuaTableAdapter(LuaTable table, NLuaScriptContext owner)
        {
            _table = table;
            _owner = owner;
        }

        public bool TryGet(string key, out object? value)
        {
            if (_disposed)
            {
                value = null;
                return false;
            }

            value = _table[key];
            return value is not null;
        }

        public bool TryGetFunction(string key, out ILuaFunction? function)
        {
            if (!_disposed && _table[key] is LuaFunction luaFunction)
            {
                function = new NLuaFunctionAdapter(luaFunction, _owner);
                return true;
            }

            function = null;
            return false;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _table.Dispose();
        }
    }

    private sealed class NLuaFunctionAdapter : ILuaFunction
    {
        private readonly LuaFunction _function;
        private readonly NLuaScriptContext _owner;
        private bool _disposed;

        public NLuaFunctionAdapter(LuaFunction function, NLuaScriptContext owner)
        {
            _function = function;
            _owner = owner;
        }

        public object? Call(params object?[] args)
        {
            if (_disposed)
                return null;

            _owner.EnterExecutionScope();
            try
            {
                object[]? results = _function.Call(args);
                if (_owner.BudgetExceeded)
                    throw new TimeoutException("Lua 脚本单次执行指令数或耗时超出安全沙箱上限（疑似死循环）。");
                return results is { Length: > 0 } ? results[0] : null;
            }
            finally
            {
                _owner.ExitExecutionScope();
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _function.Dispose();
        }
    }
}
