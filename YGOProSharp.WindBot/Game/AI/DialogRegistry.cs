using System.Collections.Immutable;
using WindBot.Game.AI.Lua;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot.Game.AI;

/// <summary>一次加载（包括所有回退层）共用同一份配置和注册表。</summary>
internal sealed record DialogSources
{
    internal ILuaRuntime Runtime { get; init; }
    internal ILuaScriptSourceProvider Provider { get; init; }
    internal bool PreferLua { get; init; }
    internal bool ThrowOnError { get; init; }
    internal ImmutableDictionary<string, LuaDialogDescriptor> Entries { get; init; } =
        ImmutableDictionary.Create<string, LuaDialogDescriptor>(StringComparer.OrdinalIgnoreCase);
}

internal sealed class DialogRegistry
{
    private readonly Lock _gate = new();
    private DialogSources _sources = new();

    internal DialogSources Snapshot
    {
        get { lock (_gate) return _sources; }
    }

    public bool HasLuaRuntime => Snapshot.Runtime != null;

    public void ConfigureLua(ILuaRuntime runtime, ILuaScriptSourceProvider scriptProvider = null,
        bool preferLuaDialogs = false, bool throwOnScriptError = false)
    {
        var provider = scriptProvider ?? new FileSystemLuaDialogScriptProvider();
        lock (_gate)
            _sources = _sources with
            {
                Runtime = runtime,
                Provider = provider,
                PreferLua = preferLuaDialogs,
                ThrowOnError = throwOnScriptError
            };
    }

    public void RegisterLuaDialog(LuaDialogDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        RegisterLuaDialogs([descriptor]);
    }

    public void RegisterLuaDialogs(IEnumerable<LuaDialogDescriptor> descriptors)
    {
        // 不在锁内运行宿主的迭代器。整批成功后才发布，同名项以后登记的为准。
        var batch = descriptors?.Where(d => d != null).ToArray();
        if (batch is not { Length: > 0 })
            return;

        lock (_gate)
        {
            var entries = _sources.Entries.ToBuilder();
            foreach (var descriptor in batch)
                entries[descriptor.Name] = descriptor;
            _sources = _sources with { Entries = entries.ToImmutable() };
        }
    }

    public bool UnregisterLuaDialog(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        lock (_gate)
        {
            var remaining = _sources.Entries.Remove(name.Trim());
            if (remaining.Count == _sources.Entries.Count)
                return false;
            _sources = _sources with { Entries = remaining };
            return true;
        }
    }

    public void ClearLuaDialogs()
    {
        lock (_gate)
            _sources = _sources with { Entries = _sources.Entries.Clear() };
    }

    public void ResetLua()
    {
        lock (_gate)
            _sources = new();
    }

    public IReadOnlyList<LuaDialogDescriptor> GetRegisteredLuaDialogs() =>
        Snapshot.Entries.Values.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToArray();
}
