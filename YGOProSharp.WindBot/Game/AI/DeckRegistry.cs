using WindBot.Game.AI.Lua;
using YGOProSharp.Abstractions.Scripting;
using DeckCatalogItem = WindBot.Game.AI.DecksManager.DeckCatalogItem;

namespace WindBot.Game.AI;

/// <summary>每个运行时独立登记脚本。一次实例化只使用同一时刻的目录和运行时配置。</summary>
internal sealed class DeckRegistry
{
    private readonly Lock _gate = new();
    private DeckCatalog _catalog = DeckCatalog.BuiltIns;
    private DeckExecutorFactory _factory = DeckExecutorFactory.ManagedOnly;

    public bool HasLuaRuntime
    {
        get { lock (_gate) return _factory.HasRuntime; }
    }

    public void ConfigureLua(ILuaRuntime runtime, ILuaScriptSourceProvider scriptProvider = null,
        bool preferLuaDecks = false, bool throwOnScriptError = false)
    {
        var factory = new DeckExecutorFactory(runtime, scriptProvider ?? new FileSystemLuaDeckScriptProvider(),
            preferLuaDecks, throwOnScriptError);
        lock (_gate)
            _factory = factory;
    }

    public void RegisterLuaDeck(LuaDeckDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        RegisterLuaDecks([descriptor]);
    }

    public void RegisterLuaDecks(IEnumerable<LuaDeckDescriptor> descriptors)
    {
        // 调用方的迭代器可能抛异常或再次访问目录，完整取出后才发布新快照。
        var batch = descriptors?.Where(d => d != null).ToArray();
        if (batch is not { Length: > 0 })
            return;

        lock (_gate)
            _catalog = new DeckCatalog(_catalog.Scripts.Concat(batch));
    }

    public bool UnregisterLuaDeck(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        string key = name.Trim();
        lock (_gate)
        {
            var remaining = _catalog.Scripts
                .Where(d => !string.Equals(d.Name, key, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (remaining.Length == _catalog.Scripts.Count)
                return false;
            _catalog = remaining.Length == 0 ? DeckCatalog.BuiltIns : new DeckCatalog(remaining);
            return true;
        }
    }

    public void ClearLuaDecks()
    {
        lock (_gate)
            _catalog = DeckCatalog.BuiltIns;
    }

    public void ResetLua()
    {
        lock (_gate)
        {
            _catalog = DeckCatalog.BuiltIns;
            _factory = DeckExecutorFactory.ManagedOnly;
        }
    }

    public IReadOnlyList<DeckCatalogItem> GetRegisteredDecks()
    {
        lock (_gate)
            return _catalog.Items;
    }

    public IReadOnlyList<string> GetRegisteredDeckNames()
    {
        lock (_gate)
            return _catalog.Names;
    }

    public Executor Instantiate(GameAI ai, Duel duel)
    {
        DeckCatalog catalog;
        DeckExecutorFactory factory;
        lock (_gate)
            (catalog, factory) = (_catalog, _factory);

        // 读脚本、编译和执行用户钩子都在锁外进行。
        return factory.Create(catalog, ai, duel);
    }
}
