using YGOProSharp.Abstractions.Scripting;

namespace WindBot.Game.AI.Lua;

/// <summary>由宿主提供可选的卡组编译器，WindBot 本身只执行编译后的 Lua。</summary>
public interface IEraDeckCompiler
{
    bool IsEraScriptAvailable { get; }
    string CompileDeck(string source, string chunkName, ILuaScriptContext context);
}

internal static class DeckScriptSource
{
    internal static string ToLua(ILuaRuntime runtime, ILuaScriptContext context, string source, string name)
    {
        if (!name.EndsWith(".ers", StringComparison.OrdinalIgnoreCase))
            return source;
        if (runtime is not IEraDeckCompiler { IsEraScriptAvailable: true } compiler)
            throw new NotSupportedException($"无法加载 {name}，当前宿主未启用 EraScript 编译器。");
        return compiler.CompileDeck(source, name, context);
    }
}
