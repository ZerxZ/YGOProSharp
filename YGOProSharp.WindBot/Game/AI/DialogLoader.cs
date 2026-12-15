using System.Runtime.Serialization.Json;
using WindBot.Game.AI.Lua;

namespace WindBot.Game.AI;

/// <summary>一次对话加载共用注册表快照。只有最外层脚本保留动态钩子。</summary>
internal sealed class DialogLoader(GameClient game, Duel duel, Dialogs owner)
{
    private readonly DialogSources _sources = game.Runtime.Dialogs.Snapshot;
    private readonly HashSet<string> _visited = new(StringComparer.OrdinalIgnoreCase);
    private const int MaxLayers = 32;

    internal string ResolveLocale(string name)
    {
        string locale = string.IsNullOrWhiteSpace(game.Locale) ? game.Runtime.Locale : game.Locale;
        if (string.IsNullOrWhiteSpace(locale) && !DialogNames.IsJson(name))
            locale = Find(name, null)?.Locale;
        return WindBotLocalization.NormalizeLocale(locale) ?? DialogNames.FileLocale(name) ?? string.Empty;
    }

    internal LuaDialogScript Load(string name, DialogLines lines, out string resolvedName)
    {
        resolvedName = name;
        if (!_visited.Add(DialogNames.WithoutLua(name)))
            return null;
        if (_visited.Count > MaxLayers)
            throw new InvalidDataException($"台词回退超过 {MaxLayers} 层，当前资源为 {name}。");

        string locale = owner.Locale;
        bool explicitJson = DialogNames.IsJson(name);
        bool explicitLua = DialogNames.IsLua(name);
        var descriptor = explicitJson ? null : Find(name, locale);
        bool luaFirst = explicitLua || _sources.PreferLua || descriptor?.AllowOverride == true;

        // 未选中的 JSON 不应影响优先加载的脚本。显式 .json 始终只读取 JSON。
        if ((explicitJson || !luaFirst) && TryApplyJson(name, locale, lines, out resolvedName))
            return null;
        if (explicitJson)
            return null;

        var script = TryOpenScript(name, descriptor, locale);
        if (script == null)
        {
            if (luaFirst && !explicitLua)
                TryApplyJson(name, locale, lines, out resolvedName);
            return null;
        }

        try
        {
            resolvedName = script.ScriptChunkName;
            string fallback = script.FallbackDialog ?? descriptor?.FallbackDialog;
            if (string.Equals(fallback, "auto", StringComparison.OrdinalIgnoreCase))
            {
                // 即使主脚本名为 default，也能继承通用 JSON，不再递归选择自己。
                TryApplyJson("default", locale, lines, out _);
            }
            else if (!string.IsNullOrWhiteSpace(fallback))
            {
                using var inherited = Load(fallback.Trim(), lines, out _);
            }

            lines.Apply(script);
            return script;
        }
        catch
        {
            script.Dispose();
            throw;
        }
    }

    private LuaDialogDescriptor Find(string name, string locale)
    {
        if (_sources.Entries.IsEmpty)
            return null;
        foreach (var candidate in DialogNames.Candidates(name, locale))
            if (_sources.Entries.TryGetValue(candidate, out var descriptor))
                return descriptor;
        return null;
    }

    private LuaDialogScript TryOpenScript(string name, LuaDialogDescriptor descriptor, string locale)
    {
        if (_sources.Runtime == null)
        {
            if (descriptor != null)
                throw new InvalidOperationException($"已注册的台词 {name} 需要配置 Lua 运行时。");
            return null;
        }

        string scriptName = descriptor?.ScriptName ?? name;
        foreach (string candidate in DialogNames.Candidates(scriptName, locale))
        {
            string key = DialogNames.IsLua(scriptName) ? candidate + ".lua" : candidate;
            if (!_sources.Provider.TryGetScriptSource(key, out string source, out string chunk))
                continue;

            return new LuaDialogScript(owner, game, duel, _sources.Runtime, source,
                descriptor?.Name ?? name, locale, string.IsNullOrWhiteSpace(chunk) ? key : chunk,
                _sources.ThrowOnError, _sources.Provider);
        }

        if (descriptor != null)
            throw new FileNotFoundException($"找不到台词 {name} 的脚本 {scriptName}。", scriptName);
        return null;
    }

    private static bool TryApplyJson(string name, string locale, DialogLines lines, out string resolvedName)
    {
        resolvedName = name;
        // 允许 Lua 提供者解析相对子目录，JSON 仍只接受资源名或显式绝对路径。
        if (!Path.IsPathRooted(name) && name.IndexOfAny(['/', '\\']) >= 0)
            return false;

        bool exact = DialogNames.IsJson(name);
        foreach (string candidate in DialogNames.Candidates(name, exact ? null : locale))
        {
            if (ReadJson(candidate) is not { } data)
                continue;

            resolvedName = candidate;
            string selected = exact ? Path.GetFileNameWithoutExtension(name) : candidate;
            if (!selected.Equals("default", StringComparison.OrdinalIgnoreCase) &&
                !name.Equals("default", StringComparison.OrdinalIgnoreCase))
                ApplyGeneric(locale, selected, lines);
            lines.Apply(data);
            return true;
        }
        return false;
    }

    private static void ApplyGeneric(string locale, string selected, DialogLines lines)
    {
        foreach (string generic in DialogNames.Candidates("default", locale))
        {
            if (generic.Equals(selected, StringComparison.OrdinalIgnoreCase))
                return;
            if (ReadJson(generic) is { } data)
            {
                lines.Apply(data);
                return;
            }
        }
    }

    private static DialogsData ReadJson(string name)
    {
        try
        {
            using var stream = WindBotRuntime.ReadFile("Dialogs", name, "json");
            return (DialogsData)new DataContractJsonSerializer(typeof(DialogsData)).ReadObject(stream);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }
}
