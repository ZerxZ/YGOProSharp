using System.Text;

namespace YGOProSharp.Abstractions.Ocg;

/// <summary>
/// 面向 YGOPro / EDOPro / EgoOcg 的轻量零热路径开销 Lua 脚本安全守卫：
/// 1) O(1) / SIMD 加载期字节码（<c>\x1bLua</c>）、NUL 截断与超大载荷拦截；
/// 2) 每局初始化时仅执行一次的静态预编码 Lua 硬化引导脚本（运行时热路径近零开销），
///    从沙箱根部封堵 <c>load</c> 字节码逃逸、全局表篡改 C++ 类型混淆、<c>Duel.TossDice</c> 堆越界读、
///    <c>Effect.UseCountLimit</c> 42 亿次 C++ 死循环、<c>Group.__gc</c> UAF/Double-Free、<c>Debug</c> 破坏性写操作与 <c>string.rep</c> 内存炸弹。
/// </summary>
public static class OcgScriptSecurity
{
    /// <summary>
    /// 单个 Lua 脚本允许的最大字节数（1 MiB，对齐原生 <c>ocgcore</c> 静态脚本缓冲区上限）。
    /// </summary>
    public const int MaxScriptBytes = 0x100000;

    /// <summary>
    /// YGOPro <c>NativeDuelFactory</c> 内部自动预加载的虚拟硬化脚本标识名（不会触盘，也不会暴露给外部文件系统）。
    /// </summary>
    public const string InternalYgoHardeningScriptName = "__ygoprosharp_internal_hardening__.lua";

    /// <summary>
    /// EDOPro <c>EdoDuelSession</c> 内部自动预加载的虚拟硬化脚本标识名。
    /// </summary>
    public const string InternalEdoHardeningScriptName = "__ygoprosharp_internal_edo_hardening__.lua";

    private const byte LuaBytecodeSignature = 0x1B; // ESC ('\x1b' in "\x1bLua")

    /// <summary>
    /// 供 YGOPro <c>ocgcore</c> 每局开局预加载一次的静态 UTF-8 硬化引导脚本（零逐局编码分配）。
    /// </summary>
    public static ReadOnlyMemory<byte> YgoHardeningBootstrapLuaUtf8 { get; } =
        Encoding.UTF8.GetBytes(BuildBootstrapLua(isEdo: false));

    /// <summary>
    /// 供 EDOPro <c>ocgcore_edo</c> 每局开局预加载一次的静态 UTF-8 硬化引导脚本（零逐局编码分配）。
    /// </summary>
    public static ReadOnlyMemory<byte> EdoHardeningBootstrapLuaUtf8 { get; } =
        Encoding.UTF8.GetBytes(BuildBootstrapLua(isEdo: true));

    /// <summary>
    /// O(1)/SIMD 载荷预检：拦截空载荷、超 1 MiB 载荷、Lua 二进制字节码（<c>\x1b</c>）以及内嵌 NUL 字节。
    /// </summary>
    public static bool IsSafeLuaScriptPayload(ReadOnlySpan<byte> payload, out string? rejectionReason)
    {
        if (payload.IsEmpty)
        {
            rejectionReason = "Lua script payload is empty.";
            return false;
        }

        if (payload.Length > MaxScriptBytes)
        {
            rejectionReason = $"Lua script payload exceeds maximum size ({MaxScriptBytes} bytes).";
            return false;
        }

        ReadOnlySpan<byte> body = payload;
        if (body.Length >= 3 && body[0] == 0xEF && body[1] == 0xBB && body[2] == 0xBF)
            body = body[3..];

        if (body.IsEmpty)
        {
            rejectionReason = null;
            return true;
        }

        // 拦截 Lua 5.1/5.2/5.3/5.4 预编译二进制字节码（LUA_SIGNATURE = "\x1bLua"）
        if (body[0] == LuaBytecodeSignature)
        {
            rejectionReason = "Precompiled Lua binary bytecode (0x1B signature) is forbidden.";
            return false;
        }

        // SIMD 加速扫描内嵌 NUL 字节，阻止二进制载荷与 C-string 截断
        if (body.IndexOf((byte)0) >= 0)
        {
            rejectionReason = "Lua script payload contains embedded NUL (0x00) binary bytes.";
            return false;
        }

        rejectionReason = null;
        return true;
    }

    /// <summary>
    /// 校验脚本路径/名称是否合法：禁止路径穿越、驱动器冒号、控制字符，并强制 <c>.lua</c> 扩展名。
    /// </summary>
    public static bool IsSafeLuaScriptName(string? scriptName, bool requireLuaExtension = true)
    {
        if (string.IsNullOrWhiteSpace(scriptName))
            return false;

        ReadOnlySpan<char> span = scriptName.AsSpan().Trim();
        if (span.IsEmpty || span.Contains("..", StringComparison.Ordinal))
            return false;

        for (int i = 0; i < span.Length; i++)
        {
            char c = span[i];
            if (c < 0x20 || c == ':' || c == 0x7F)
                return false;
        }

        if (requireLuaExtension && !span.EndsWith(".lua", StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }

    /// <summary>
    /// 判断文件是否为受保护的底层核心引擎脚本（禁止 DIY 包静默覆盖污染全服对局）。
    /// </summary>
    public static bool IsProtectedCoreScriptFileName(string? scriptPath)
    {
        if (string.IsNullOrWhiteSpace(scriptPath))
            return false;

        string normalized = scriptPath.Trim().Replace('\\', '/');
        int slash = normalized.LastIndexOf('/');
        string fileName = slash >= 0 ? normalized[(slash + 1)..] : normalized;

        return fileName.Equals("constant.lua", StringComparison.OrdinalIgnoreCase)
            || fileName.Equals("utility.lua", StringComparison.OrdinalIgnoreCase)
            || fileName.Equals("procedure.lua", StringComparison.OrdinalIgnoreCase)
            || fileName.Equals(InternalYgoHardeningScriptName, StringComparison.OrdinalIgnoreCase)
            || fileName.Equals(InternalEdoHardeningScriptName, StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildBootstrapLua(bool isEdo)
    {
        StringBuilder sb = new(2048);
        sb.Append("""
            do
                local _G = _G
                local _type = type
                local _tonumber = tonumber
                local _tostring = tostring
                local _error = error
                local _rawget = rawget
                local _rawset = rawset
                local _getmt = getmetatable
                local _setmt = setmetatable

                -- 1. 彻底移除动态字节码/文件加载与 GC 操纵入口，避免绕过文本模式加载器注入恶意字节码
                _rawset(_G, "load", nil)
                _rawset(_G, "loadstring", nil)
                _rawset(_G, "dofile", nil)
                _rawset(_G, "loadfile", nil)
                _rawset(_G, "collectgarbage", nil)
                _rawset(_G, "print", function() end)
                _rawset(_G, "warn", function() end)

                -- 2. 移除 string.dump 并为 string.rep 增加 O(1) 64 KiB 内存上限
                local _string = _rawget(_G, "string")
                if _type(_string) == "table" then
                    _rawset(_string, "dump", nil)
                    local _orig_rep = _rawget(_string, "rep")
                    if _type(_orig_rep) == "function" then
                        _rawset(_string, "rep", function(s, n, sep)
                            local str = _tostring(s)
                            local cnt = _tonumber(n) or 0
                            if cnt > 0 then
                                local sepLen = sep ~= nil and #_tostring(sep) or 0
                                if (#str * cnt + sepLen * (cnt - 1)) > 65536 then
                                    _error("string.rep output exceeds 64 KiB sandbox limit", 2)
                                end
                            end
                            return _orig_rep(s, n, sep)
                        end)
                    end
                end

                -- 3. 剥离会破坏对局/引发原生 UAF 或空指针崩溃的 Debug 写接口（保留 Debug.Message 与 EDO CardToStringWrapper）
                local _Debug = _rawget(_G, "Debug")
                if _type(_Debug) == "table" then
                    local _blockedDebug = {
                        "ReloadFieldBegin", "ReloadFieldEnd", "AddCard", "PreAddCard",
                        "SetPlayerInfo", "PreSummon", "PreEquip", "PreSetTarget",
                        "PreAddCounter", "SetAIName", "ShowHint"
                    }
                    for i = 1, #_blockedDebug do
                        _rawset(_Debug, _blockedDebug[i], nil)
                    end
                end

                -- 4. 修复 YGOPro Duel.TossDice 续体堆越界读（O(1) 裁剪 count1/count2 至 [0,5]）
                local _Duel = _rawget(_G, "Duel")
                if _type(_Duel) == "table" then
                    local _orig_dice = _rawget(_Duel, "TossDice")
                    if _type(_orig_dice) == "function" then
                        _rawset(_Duel, "TossDice", function(p, c1, c2)
                            c1 = _tonumber(c1) or 0
                            if c1 < 0 then c1 = 0 elseif c1 > 5 then c1 = 5 end
                            if c2 ~= nil then
                                c2 = _tonumber(c2) or 0
                                if c2 < 0 then c2 = 0 elseif c2 > (5 - c1) then c2 = 5 - c1 end
                                return _orig_dice(p, c1, c2)
                            end
                            return _orig_dice(p, c1)
                        end)
                    end
                end

                -- 5. 修复 Effect.UseCountLimit / RestoreCountLimit 42 亿次 C++ 死循环 DoS
                local _Effect = _rawget(_G, "Effect")
                if _type(_Effect) == "table" then
                    local _orig_ucl = _rawget(_Effect, "UseCountLimit")
                    if _type(_orig_ucl) == "function" then
                        _rawset(_Effect, "UseCountLimit", function(e, p, cnt, ...)
                            if cnt ~= nil then
                                local n = _tonumber(cnt)
                                if n == nil or n < 0 or n > 255 then
                                    _error("Effect.UseCountLimit count out of safe range [0, 255]", 2)
                                end
                                return _orig_ucl(e, p, n, ...)
                            end
                            return _orig_ucl(e, p)
                        end)
                    end
                    local _orig_rcl = _rawget(_Effect, "RestoreCountLimit")
                    if _type(_orig_rcl) == "function" then
                        _rawset(_Effect, "RestoreCountLimit", function(e, p, cnt, ...)
                            if cnt ~= nil then
                                local n = _tonumber(cnt)
                                if n == nil or n < 0 or n > 255 then
                                    _error("Effect.RestoreCountLimit count out of safe range [0, 255]", 2)
                                end
                                return _orig_rcl(e, p, n, ...)
                            end
                            return _orig_rcl(e, p)
                        end)
                    end
                end

            """);

        if (isEdo)
        {
            sb.Append("""
                -- 6. EDOPro 专项：禁用可直接触发 UAF/Double-Free 的 Group.__gc（duel::~duel 析构时统一释放全部 group*），
                --    并移除可直接遍历本局全部暗牌注册表引用的 FromLuaRef / GetCardFromCardID
                local _Group = _rawget(_G, "Group")
                if _type(_Group) == "table" then
                    _rawset(_Group, "__gc", nil)
                    _rawset(_Group, "FromLuaRef", nil)
                end
                local _Card = _rawget(_G, "Card")
                if _type(_Card) == "table" then
                    _rawset(_Card, "FromLuaRef", nil)
                end
                if _type(_Effect) == "table" then
                    _rawset(_Effect, "FromLuaRef", nil)
                end
                if _type(_Duel) == "table" then
                    _rawset(_Duel, "GetCardFromCardID", nil)
                end

            """);
        }

        sb.Append("""
                -- 7. 锁定核心原生类型全局表与元表，阻断 YGOPro check_data_type C++ 类型混淆与字符串元表污染
                local _protected = {}
                local _protectedTables = {}
                local _coreNames = { "Card", "Group", "Effect", "Duel", "Debug" }
                local _lockedMt = { __metatable = false }
                for i = 1, #_coreNames do
                    local name = _coreNames[i]
                    local tbl = _rawget(_G, name)
                    if _type(tbl) == "table" then
                        _protected[name] = tbl
                        _protectedTables[tbl] = true
                        if _getmt(tbl) == nil then
                            _setmt(tbl, _lockedMt)
                        end
                        _rawset(_G, name, nil)
                    end
                end

                _rawset(_G, "rawset", function(t, k, v)
                    if t == _G and _protected[k] ~= nil then
                        _error("cannot overwrite protected global: " .. _tostring(k), 2)
                    end
                    return _rawset(t, k, v)
                end)

                _rawset(_G, "rawget", function(t, k)
                    if t == _G and _protected[k] ~= nil then
                        return _protected[k]
                    end
                    return _rawget(t, k)
                end)

                _rawset(_G, "getmetatable", function(obj)
                    if obj == _G or _type(obj) == "string" or _protectedTables[obj] then
                        return nil
                    end
                    return _getmt(obj)
                end)

                _rawset(_G, "setmetatable", function(t, mt)
                    if t == _G or _protectedTables[t] or _type(t) ~= "table" then
                        _error("cannot modify metatable of protected object", 2)
                    end
                    return _setmt(t, mt)
                end)

                -- 将受保护核心表放入 _G 元表 __index（Lua 5.4 C 层直接哈希查找，零 Lua 函数调用开销）
                _setmt(_G, {
                    __index = _protected,
                    __newindex = function(t, k, v)
                        if _protected[k] ~= nil then
                            _error("cannot overwrite protected global: " .. _tostring(k), 2)
                        end
                        _rawset(t, k, v)
                    end,
                    __metatable = false
                })
            end
            """);

        return sb.ToString();
    }
}
