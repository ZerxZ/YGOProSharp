using System.Text;
using NLua;

namespace YGOProSharp.Engines.Managed.Scripting;

/// <summary>
/// NLua 5.4 脚本沙箱加固策略（Layer 3: Scripting）。
/// 严格剥离文件系统、进程执行、网络、CLR 反射（luanet / import / clr）与字节码加载入口，
/// 并支持在剥离 debug 之前注入纯 Lua 指令步数 + 墙钟超时熔断钩子。
/// </summary>
public static class ManagedLuaSandboxPolicy
{
    public const int MaxScriptBytes = 0x100000;
    public const int DefaultMaxInstructionsPerCall = 200_000;
    public const int DefaultTimeoutMilliseconds = 500;

    private static ReadOnlySpan<byte> LuaBytecodeSignature => [0x1B, (byte)'L', (byte)'u', (byte)'a'];

    public static IReadOnlyList<string> ForbiddenGlobals { get; } =
    [
        "os",
        "io",
        "package",
        "require",
        "debug",
        "dofile",
        "loadfile",
        "load",
        "loadstring",
        "luanet",
        "import",
        "clr",
        "collectgarbage",
        "coroutine",
    ];

    public static bool IsSafeScriptPayload(ReadOnlySpan<byte> scriptBytes)
    {
        if (scriptBytes.IsEmpty || scriptBytes.Length > MaxScriptBytes)
        {
            return false;
        }

        if (scriptBytes.Length >= 3 && scriptBytes[0] == 0xEF && scriptBytes[1] == 0xBB && scriptBytes[2] == 0xBF)
        {
            scriptBytes = scriptBytes[3..];
        }

        if (scriptBytes.IsEmpty || scriptBytes[0] == 0x1B || scriptBytes.StartsWith(LuaBytecodeSignature))
        {
            return false;
        }

        return scriptBytes.IndexOf((byte)0) < 0;
    }

    public static Lua CreateHardenedState() =>
        CreateHardenedState(registerBridgeBeforeBootstrap: null, bootstrapLuaBeforeLockdown: null, isTimedOutCallback: null);

    /// <summary>
    /// 仅对 Lua 5.4 源码做纯静态文本编译语法检查（模式 "t"，绝不执行编译得到的 chunk）。
    /// 供 M6 DIY Working Copy 预检管道验证脚本语法与字节码安全。
    /// </summary>
    public static bool TryValidateLuaSyntax(ReadOnlySpan<byte> scriptBytes, string chunkName, out string? syntaxError)
    {
        if (!IsSafeScriptPayload(scriptBytes))
        {
            syntaxError = "脚本为空、超大、含空字节或包含 0x1B 预编译 Lua 字节码。";
            return false;
        }

        if (scriptBytes.Length >= 3 && scriptBytes[0] == 0xEF && scriptBytes[1] == 0xBB && scriptBytes[2] == 0xBF)
        {
            scriptBytes = scriptBytes[3..];
        }

        string source = Encoding.UTF8.GetString(scriptBytes);
        using var lua = new Lua();
        lua.State.Encoding = Encoding.UTF8;
        var fn = (LuaFunction)lua.DoString("return function(src, name) local f, err = load(src, name, 't'); return f ~= nil, err or '' end")[0];
        object[] res = fn.Call(source, chunkName);
        bool ok = res.Length > 0 && res[0] is true;
        syntaxError = ok ? null : (res.Length > 1 ? Convert.ToString(res[1], System.Globalization.CultureInfo.InvariantCulture) : "Lua syntax error");
        return ok;
    }

    internal static Lua CreateHardenedState(
        Action<Lua>? registerBridgeBeforeBootstrap,
        string? bootstrapLuaBeforeLockdown,
        Func<bool>? isTimedOutCallback)
    {
        var lua = new Lua();
        lua.State.Encoding = Encoding.UTF8;

        if (isTimedOutCallback is not null)
        {
            lua.RegisterFunction("__ego_is_timed_out", isTimedOutCallback.Target, isTimedOutCallback.Method);
        }
        else
        {
            lua.DoString("function __ego_is_timed_out() return false end");
        }

        registerBridgeBeforeBootstrap?.Invoke(lua);

        if (!string.IsNullOrEmpty(bootstrapLuaBeforeLockdown))
        {
            lua.DoString(bootstrapLuaBeforeLockdown, "ego_bootstrap.lua");
        }

        // 在剥离 debug 前由沙箱脚本锁定 string.dump / string.rep 并清空全部危险全局符号
        lua.DoString("""
            do
                local _G = _G
                local _rawget = rawget
                local _rawset = rawset
                local _type = type
                local _tostring = tostring
                local _tonumber = tonumber
                local _error = error

                local _string = _rawget(_G, "string")
                if _type(_string) == "table" then
                    _rawset(_string, "dump", nil)
                    _rawset(_string, "pack", nil)
                    _rawset(_string, "unpack", nil)
                    _rawset(_string, "packsize", nil)

                    local _rep = _rawget(_string, "rep")
                    if _type(_rep) == "function" then
                        _rawset(_string, "rep", function(s, n, sep)
                            local str = _tostring(s)
                            local cnt = _tonumber(n) or 0
                            if cnt > 0 then
                                local sepLen = sep ~= nil and #_tostring(sep) or 0
                                if (#str * cnt + sepLen * (cnt - 1)) > 65536 then
                                    _error("string.rep exceeds 64 KiB sandbox limit", 2)
                                end
                            end
                            return _rep(s, n, sep)
                        end)
                    end

                    local _raw_find = _rawget(_string, "find")
                    local _raw_match = _rawget(_string, "match")
                    local _raw_gmatch = _rawget(_string, "gmatch")
                    local _raw_gsub = _rawget(_string, "gsub")
                    local _raw_format = _rawget(_string, "format")

                    local function _check_pattern_bounds(str, pat, plain)
                        if #str > 4096 then _error("string input exceeds 4 KiB pattern sandbox limit", 3) end
                        if #pat > 256 then _error("string pattern exceeds 256-byte sandbox limit", 3) end
                        if not plain then
                            local _, quantCount = _raw_gsub(pat, "[%*%+%-%?]", "")
                            if quantCount > 10 then
                                _error("string pattern quantifier complexity exceeds sandbox limit", 3)
                            end
                        end
                    end

                    if _type(_raw_find) == "function" then
                        _rawset(_string, "find", function(s, pat, init, plain)
                            _check_pattern_bounds(_tostring(s), _tostring(pat), plain == true)
                            return _raw_find(s, pat, init, plain)
                        end)
                    end

                    if _type(_raw_match) == "function" then
                        _rawset(_string, "match", function(s, pat, init)
                            _check_pattern_bounds(_tostring(s), _tostring(pat), false)
                            return _raw_match(s, pat, init)
                        end)
                    end

                    if _type(_raw_gmatch) == "function" then
                        _rawset(_string, "gmatch", function(s, pat, init)
                            _check_pattern_bounds(_tostring(s), _tostring(pat), false)
                            return _raw_gmatch(s, pat, init)
                        end)
                    end

                    if _type(_raw_gsub) == "function" then
                        _rawset(_string, "gsub", function(s, pat, repl, n)
                            local str = _tostring(s)
                            local p = _tostring(pat)
                            _check_pattern_bounds(str, p, false)
                            local rType = _type(repl)
                            if rType == "string" or rType == "number" then
                                local r = _tostring(repl)
                                if #r > 4096 then _error("string.gsub replacement exceeds 4 KiB sandbox limit", 2) end
                                local maxReps = n ~= nil and _tonumber(n) or (#str + 1)
                                if maxReps < 0 then maxReps = 0 end
                                if maxReps > (#str + 1) then maxReps = #str + 1 end
                                if (#str + maxReps * #r) > 65536 then
                                    _error("string.gsub potential output exceeds 64 KiB sandbox limit", 2)
                                end
                                return _raw_gsub(str, p, repl, n)
                            elseif rType == "function" or rType == "table" then
                                local outBytes = #str
                                local safeRepl = function(...)
                                    local out = rType == "function" and repl(...) or repl[select(1, ...)]
                                    if out ~= nil and out ~= false then
                                        local outStr = _tostring(out)
                                        outBytes = outBytes + #outStr
                                        if outBytes > 65536 then
                                            _error("string.gsub dynamic replacement exceeds 64 KiB sandbox limit", 2)
                                        end
                                        return outStr
                                    end
                                    return out
                                end
                                return _raw_gsub(str, p, safeRepl, n)
                            else
                                _error("string.gsub unsupported replacement type", 2)
                            end
                        end)
                    end

                    if _type(_raw_format) == "function" then
                        _rawset(_string, "format", function(fmt, ...)
                            local f = _tostring(fmt)
                            if #f > 1024 then _error("string.format template exceeds 1 KiB sandbox limit", 2) end
                            if _raw_find(f, "%%[^%%]*%*") then
                                _error("string.format dynamic '*' width/precision is disabled in sandbox", 2)
                            end
                            local stripped = _raw_gsub(f, "%%%%", "")
                            for width, prec in _raw_gmatch(stripped, "%%[%-%+%s#0]*(%d*)%.?(%d*)") do
                                if width ~= "" and (_tonumber(width) or 0) > 4096 then
                                    _error("string.format width exceeds sandbox limit", 2)
                                end
                                if prec ~= "" and (_tonumber(prec) or 0) > 256 then
                                    _error("string.format precision exceeds sandbox limit", 2)
                                end
                            end
                            local argBytes = #f
                            local argCount = select("#", ...)
                            for i = 1, argCount do
                                local v = select(i, ...)
                                if _type(v) == "string" then
                                    argBytes = argBytes + #v
                                    if argBytes > 65536 then
                                        _error("string.format arguments exceed 64 KiB sandbox limit", 2)
                                    end
                                end
                            end
                            local res = _raw_format(f, ...)
                            if #res > 65536 then _error("string.format output exceeds 64 KiB sandbox limit", 2) end
                            return res
                        end)
                    end
                end

                local _table = _rawget(_G, "table")
                if _type(_table) == "table" then
                    local _raw_concat = _rawget(_table, "concat")
                    if _type(_raw_concat) == "function" then
                        _rawset(_table, "concat", function(list, sep, i, j)
                            local s = sep ~= nil and _tostring(sep) or ""
                            local startIdx = _tonumber(i) or 1
                            local endIdx = _tonumber(j) or #list
                            local total = 0
                            for k = startIdx, endIdx do
                                local item = list[k]
                                if item ~= nil then
                                    total = total + #_tostring(item) + #s
                                    if total > 65536 then
                                        _error("table.concat exceeds 64 KiB sandbox limit", 2)
                                    end
                                end
                            end
                            return _raw_concat(list, sep, i, j)
                        end)
                    end
                end

                _rawset(_G, "print", function() end)
                _rawset(_G, "warn", function() end)
                _rawset(_G, "__ego_is_timed_out", nil)
            end
            """, "ego_harden.lua");

        foreach (string globalName in ForbiddenGlobals)
        {
            lua[globalName] = null;
        }

        return lua;
    }
}
