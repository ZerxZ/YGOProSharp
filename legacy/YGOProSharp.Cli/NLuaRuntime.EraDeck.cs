using YGOProSharp.Abstractions.Scripting;
#if CLI_HAS_ERASCRIPT
using EraScript;
using EraScript.CodeGen;
using EraScript.LuaInterop;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;
#endif

namespace YGOProSharp.Cli;

public sealed partial class NLuaRuntime
{
#if CLI_HAS_ERASCRIPT
    public bool IsEraScriptAvailable => true;

    public string CompileDeck(string source, string chunkName, ILuaScriptContext context)
    {
        using StreamReader declarations = new(typeof(NLuaRuntime).Assembly.GetManifestResourceStream("windbot-deck.lua")!);
        HostTypeCatalog catalog = HostTypeCatalog.CreateStandalone();
        LuaAnnotationLoader.LoadFromSource(catalog, declarations.ReadToEnd(), "windbot-deck.d.lua");
        EraCompiler compiler = new(catalog);
        compiler.DiagnosticOptions.EnableLuaCompatHints = false;
        EraCompileResult compiled = compiler.Compile(source, chunkName, emitOptions: EraEmitOptions.ForTarget(LuaTarget.Lua54));
        if (!compiled.Success)
        {
            string details = string.Join(Environment.NewLine, compiled.Diagnostics.Select(
                d => $"{chunkName}:{d.Span.Line} [{d.Code}] {d.Message}"));
            throw new InvalidDataException(details);
        }
        context.DoString(EraRuntimeBootstrap.PureLuaIntrinsicsChunk, "windbot-intrinsics.lua");
        context.DoString("""
            __era_panic = error
            __era_str = tostring
            __era_str_contains = function(s, sub) return string.find(s, sub, 1, true) ~= nil end
            __era_len = function(x) return x ~= nil and #x or 0 end
            """, "windbot-builtins.lua");
        return compiled.LuaCode;
    }
#else
    public bool IsEraScriptAvailable => false;

    public string CompileDeck(string source, string chunkName, ILuaScriptContext context) =>
        throw new NotSupportedException($"无法编译 {chunkName}，请启用本地 EraScript 编译器。");
#endif
}
