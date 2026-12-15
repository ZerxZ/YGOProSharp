using WindBot.Game.AI.Lua;
using YGOProSharp.Abstractions.Scripting;
using Entry = WindBot.Game.AI.DeckCatalog.Entry;

namespace WindBot.Game.AI;

/// <summary>按注册策略选择执行器。只缓存配置，每次创建独立的执行器与脚本上下文。</summary>
internal sealed class DeckExecutorFactory(ILuaRuntime runtime, ILuaScriptSourceProvider provider,
    bool preferScripts, bool throwOnScriptError)
{
    internal static DeckExecutorFactory ManagedOnly { get; } = new(null, null, false, false);

    internal bool HasRuntime => runtime != null;

    internal Executor Create(DeckCatalog catalog, GameAI ai, Duel duel)
    {
        string deck = ai.Game.Deck?.Trim();
        if (!string.IsNullOrEmpty(deck))
        {
            var entry = catalog.Find(deck, preferScripts);
            if (entry?.Info.ScriptName != null)
                return CreateRegistered(entry, ai, duel);

            // 未注册的脚本按请求名查找。仅在显式启用脚本优先时才尝试替换内置执行器。
            if (entry == null || preferScripts)
            {
                bool explicitFile = DeckScriptNames.HasExtension(deck);
                string name = DeckScriptNames.LogicalName(deck);
                if (TryLoadScript(ai, duel, deck, explicitFile ? deck : name, entry?.Info.File ?? name,
                        required: explicitFile) is { } script)
                    return script;
            }

            if (entry != null)
                return CreateRegistered(entry, ai, duel);
        }

        if (ai.Game.IsLocalDuel && !string.Equals(deck, "random", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"未注册的单机卡组执行器 {deck}。", nameof(deck));

        return CreateRegistered(PickRandom(catalog, ai.Game.Runtime.Random), ai, duel);
    }

    private Executor CreateRegistered(Entry entry, GameAI ai, Duel duel)
    {
        var info = entry.Info;
        if (info.ScriptName != null)
            return TryLoadScript(ai, duel, info.ScriptName, info.Name, info.File, required: true);

        var executor = entry.Factory(ai, duel);
        executor.Deck = info.File;
        return executor;
    }

    private LuaDeckExecutor TryLoadScript(GameAI ai, Duel duel, string scriptName, string target,
        string defaultFile, bool required)
    {
        if (runtime == null)
        {
            if (required)
                throw new InvalidOperationException($"卡组 {target} 需要配置 Lua 运行时。");
            return null;
        }
        if (!provider.TryGetScriptSource(scriptName, out string source, out string chunk))
        {
            if (required)
                throw new FileNotFoundException($"找不到卡组 {target} 的脚本 {scriptName}。", scriptName);
            return null;
        }

        // 自定义提供者可能不返回块名，或只提供不带后缀的调试标签。
        if (string.IsNullOrWhiteSpace(chunk) || DeckScriptNames.HasExtension(scriptName)
            && !chunk.EndsWith(Path.GetExtension(scriptName), StringComparison.OrdinalIgnoreCase))
            chunk = scriptName;

        return new LuaDeckExecutor(ai, duel, runtime, source, chunk, throwOnScriptError, target, defaultFile);
    }

    private Entry PickRandom(DeckCatalog catalog, Random random)
    {
        // 与显式选择共用覆盖规则，每个注册名至多占一个位置。优先从 Normal 难度中抽取。
        List<Entry> pool = [];
        bool hasNormal = false;
        foreach (var name in catalog.Names)
        {
            var entry = catalog.Find(name, preferScripts, HasRuntime);
            if (entry?.Info.ScriptName?.EndsWith(".ers", StringComparison.OrdinalIgnoreCase) == true
                && runtime is not IEraDeckCompiler { IsEraScriptAvailable: true })
                entry = catalog.Find(name, preferScripts, includeScripts: false);
            if (entry == null || !string.Equals(name, entry.Info.Name, StringComparison.OrdinalIgnoreCase))
                continue;

            bool normal = string.Equals(entry.Info.Level, "Normal", StringComparison.OrdinalIgnoreCase);
            if (normal && !hasNormal)
            {
                pool.Clear();
                hasNormal = true;
            }
            if (normal || !hasNormal)
                pool.Add(entry);
        }
        if (pool.Count == 0)
            throw new InvalidOperationException("没有可用的 WindBot 卡组执行器。");
        return pool[random.Next(pool.Count)];
    }
}
