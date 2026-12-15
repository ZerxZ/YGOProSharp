using WindBot.Game.AI.Lua;
using DeckCatalogItem = WindBot.Game.AI.DecksManager.DeckCatalogItem;

namespace WindBot.Game.AI;

/// <summary>不可变的执行器目录。名称和默认卡组文件名是两种独立的查询入口。</summary>
internal sealed class DeckCatalog
{
    internal sealed record Entry(DeckCatalogItem Info, Func<GameAI, Duel, Executor> Factory = null);

    private static readonly StringComparer Keys = StringComparer.OrdinalIgnoreCase;
    private static readonly Dictionary<string, Entry> ManagedNames = new(Keys);
    private static readonly Dictionary<string, Entry> ManagedFiles = new(Keys);
    internal static DeckCatalog BuiltIns { get; }

    private readonly Dictionary<string, Entry> _names = new(Keys);
    private readonly Dictionary<string, Entry> _files = new(Keys);

    internal IReadOnlyList<LuaDeckDescriptor> Scripts { get; }
    internal IReadOnlyList<DeckCatalogItem> Items { get; }
    internal IReadOnlyList<string> Names { get; }

    static DeckCatalog()
    {
        foreach (var deck in DecksManager.BuiltIns)
        {
            var entry = new Entry(new(deck.Name, deck.Deck, deck.Level, "csharp", null, false), deck.Factory);
            ManagedNames.TryAdd(deck.Name, entry);
            // 部分测试卡组共用一个文件，保留生成目录中的第一项。
            if (!string.IsNullOrWhiteSpace(deck.Deck))
                ManagedFiles.TryAdd(deck.Deck, entry);
        }
        BuiltIns = new DeckCatalog([]);
    }

    internal DeckCatalog(IEnumerable<LuaDeckDescriptor> scripts)
    {
        // 同名仅保留最后一次登记。按登记顺序重建文件索引，注销后可恢复同文件的前一项。
        var active = scripts.Reverse().DistinctBy(d => d.Name, Keys).Reverse().ToArray();
        Scripts = Array.AsReadOnly(active);
        foreach (var script in active)
        {
            var entry = new Entry(new(script.Name, script.File, script.Level, "lua", script.ScriptName, script.AllowOverride));
            _names.Add(script.Name, entry);
            _files[script.File] = entry;
        }

        var items = ManagedNames.Values.Concat(_names.Values).Select(e => e.Info).OrderBy(i => i.Name, Keys).ToArray();
        Items = Array.AsReadOnly(items);
        Names = Array.AsReadOnly(items.Select(i => i.Name).Distinct(Keys).ToArray());
    }

    internal Entry Find(string key, bool preferScripts, bool includeScripts = true)
    {
        var managed = ManagedNames.GetValueOrDefault(key) ?? ManagedFiles.GetValueOrDefault(key);
        if (!includeScripts)
            return managed;

        var script = _names.GetValueOrDefault(key) ?? _files.GetValueOrDefault(key);
        // 用内置卡组的文件别名启动时，仍遵循其注册名的覆盖策略。
        if (script == null && managed != null)
            script = _names.GetValueOrDefault(managed.Info.Name);
        if (script != null && (managed == null || script.Info.AllowOverride || preferScripts))
            return script;
        return managed;
    }
}
