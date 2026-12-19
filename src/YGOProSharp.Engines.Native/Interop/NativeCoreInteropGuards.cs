using System.Text;
using Microsoft.Win32.SafeHandles;
using YGOProSharp.Contracts.Engines;

namespace YGOProSharp.Engines.Native.Interop;

/// <summary>
/// 原生内核脚本载荷与路径安检门，同时提供每局一次的零热路径 Lua 沙箱硬化引导脚本。
/// </summary>
public static class LuaBytecodeGuard
{
    public const int MaxScriptBytes = 0x100000;
    internal const string InternalHardeningScriptName = "__ygoprosharp_internal_hardening__.lua";

    private static ReadOnlySpan<byte> LuaBytecodeSignature => [0x1B, (byte)'L', (byte)'u', (byte)'a'];

    public static ReadOnlyMemory<byte> ClassicHardeningBootstrapUtf8 { get; } =
        Encoding.UTF8.GetBytes(BuildHardeningLua(modernCore: false));

    public static ReadOnlyMemory<byte> ModernHardeningBootstrapUtf8 { get; } =
        Encoding.UTF8.GetBytes(BuildHardeningLua(modernCore: true));

    public static bool ContainsBytecodeHeader(ReadOnlySpan<byte> scriptBytes)
    {
        if (scriptBytes.IsEmpty)
        {
            return false;
        }

        if (scriptBytes.Length >= 3 && scriptBytes[0] == 0xEF && scriptBytes[1] == 0xBB && scriptBytes[2] == 0xBF)
        {
            scriptBytes = scriptBytes[3..];
        }

        return !scriptBytes.IsEmpty && (scriptBytes[0] == 0x1B || scriptBytes.StartsWith(LuaBytecodeSignature));
    }

    public static bool IsSafeScriptPayload(ReadOnlySpan<byte> scriptBytes)
    {
        if (scriptBytes.IsEmpty || scriptBytes.Length > MaxScriptBytes)
        {
            return false;
        }

        if (ContainsBytecodeHeader(scriptBytes))
        {
            return false;
        }

        return scriptBytes.IndexOf((byte)0) < 0;
    }

    public static bool IsSafeScriptName(string? scriptName, bool requireLuaExtension = false)
    {
        if (string.IsNullOrWhiteSpace(scriptName))
        {
            return false;
        }

        ReadOnlySpan<char> span = scriptName.AsSpan().Trim();
        if (span.IsEmpty || span.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        for (int i = 0; i < span.Length; i++)
        {
            char ch = span[i];
            if (ch < 0x20 || ch == ':' || ch == 0x7F)
            {
                return false;
            }
        }

        return !requireLuaExtension || span.EndsWith(".lua", StringComparison.OrdinalIgnoreCase);
    }

    public static void EnsureTextScriptOnly(ReadOnlySpan<byte> scriptBytes, string scriptName)
    {
        if (!IsSafeScriptPayload(scriptBytes))
        {
            throw new InvalidDataException($"Rejected unsafe or precompiled Lua payload for script '{scriptName}'.");
        }
    }

    private static string BuildHardeningLua(bool modernCore)
    {
        var sb = new StringBuilder(1536);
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

                _rawset(_G, "os", nil)
                _rawset(_G, "io", nil)
                _rawset(_G, "package", nil)
                _rawset(_G, "require", nil)
                _rawset(_G, "debug", nil)
                _rawset(_G, "load", nil)
                _rawset(_G, "loadstring", nil)
                _rawset(_G, "dofile", nil)
                _rawset(_G, "loadfile", nil)
                _rawset(_G, "collectgarbage", nil)
                _rawset(_G, "print", function() end)
                _rawset(_G, "warn", function() end)

                local _string = _rawget(_G, "string")
                if _type(_string) == "table" then
                    _rawset(_string, "dump", nil)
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
                end

                local _Debug = _rawget(_G, "Debug")
                if _type(_Debug) == "table" then
                    local _blocked = {
                        "ReloadFieldBegin", "ReloadFieldEnd", "AddCard", "PreAddCard",
                        "SetPlayerInfo", "PreSummon", "PreEquip", "PreSetTarget",
                        "PreAddCounter", "SetAIName", "ShowHint"
                    }
                    for i = 1, #_blocked do _rawset(_Debug, _blocked[i], nil) end
                end
            """);

        if (modernCore)
        {
            sb.Append("""

                local _Group = _rawget(_G, "Group")
                if _type(_Group) == "table" then
                    _rawset(_Group, "__gc", nil)
                    _rawset(_Group, "FromLuaRef", nil)
                end
                local _Card = _rawget(_G, "Card")
                if _type(_Card) == "table" then _rawset(_Card, "FromLuaRef", nil) end
                local _Effect = _rawget(_G, "Effect")
                if _type(_Effect) == "table" then _rawset(_Effect, "FromLuaRef", nil) end
                local _Duel = _rawget(_G, "Duel")
                if _type(_Duel) == "table" then _rawset(_Duel, "GetCardFromCardID", nil) end
            """);
        }

        sb.Append("""

            end
            """);
        return sb.ToString();
    }
}

public abstract class NativeDuelSafeHandle() : SafeHandleZeroOrMinusOneIsInvalid(ownsHandle: true)
{
    public abstract DuelCoreKind CoreKind { get; }
}
