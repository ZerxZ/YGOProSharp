using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Formats;

namespace YGOProSharp.EgoOcg.Scripting;

/// <summary>
/// C# 强类型卡片脚本接口（零原生依赖，可直接以代码注册到 <see cref="EgoScriptRegistry"/>）。
/// </summary>
public interface IEgoCardScript
{
    void InitializeCard(EgoDuel duel, EgoCard card);
}

/// <summary>
/// 可插拔脚本运行时抽象：同时支持新一代隔离目录的 EraScript（<c>ego/**/*.ers</c>）与传统兼容 Lua（<c>script/*.lua</c>）。
/// </summary>
public interface IEgoLuaRuntime : IDisposable
{
    void Attach(EgoDuel duel, EgoLuaBridge bridge);
    bool ExecuteScript(string scriptName, ReadOnlySpan<byte> scriptBytes);
    bool ExecuteCardEraScript(EgoCardKey cardKey, string scriptName, ReadOnlySpan<byte> scriptBytes);
    bool InvokeCardInitialEffect(EgoCard card);
}

/// <summary>
/// 卡片与脚本注册表（严格隔离 EraScript <c>ego/</c> 空间与传统 YGO/EDO <c>script/*.lua</c> 空间，避免互污染）。
/// </summary>
public sealed class EgoScriptRegistry
{
    private readonly Dictionary<EgoCardKey, IEgoCardScript> _cardScripts = [];
    private readonly Dictionary<uint, EgoCardBlueprint> _blueprints = [];

    // 独立 EraScript (.ers) 槽位（归属 ego/ 目录体系）
    private readonly Dictionary<EgoCardKey, (string Source, string FileName)> _cardEraSources = [];
    private readonly Dictionary<string, string> _namedEraSources = new(StringComparer.OrdinalIgnoreCase);

    // 传统兼容 Lua (.lua) 槽位（归属 script/ 目录体系）
    private readonly Dictionary<uint, (string Source, string FileName)> _cardLegacyLuaSources = [];
    private readonly Dictionary<string, string> _namedLegacyLuaSources = new(StringComparer.OrdinalIgnoreCase);

    public EgoScriptRegistry RegisterScript(uint cardCode, IEgoCardScript script) =>
        RegisterScript(EgoCardKey.FromLegacyCode(cardCode), script);

    public EgoScriptRegistry RegisterScript(EgoCardKey cardKey, IEgoCardScript script)
    {
        ArgumentNullException.ThrowIfNull(script);
        _cardScripts[cardKey] = script;
        return this;
    }

    public EgoScriptRegistry RegisterScript(uint cardCode, Action<EgoDuel, EgoCard> initializer) =>
        RegisterScript(EgoCardKey.FromLegacyCode(cardCode), initializer);

    public EgoScriptRegistry RegisterScript(EgoCardKey cardKey, Action<EgoDuel, EgoCard> initializer)
    {
        ArgumentNullException.ThrowIfNull(initializer);
        _cardScripts[cardKey] = new DelegateCardScript(initializer);
        return this;
    }

    public EgoScriptRegistry RegisterBlueprint(EgoCardBlueprint blueprint)
    {
        ArgumentNullException.ThrowIfNull(blueprint);
        _blueprints[blueprint.CardCode] = blueprint;
        _cardScripts[EgoCardKey.FromLegacyCode(blueprint.CardCode)] = blueprint.ToCardScript();
        return this;
    }

    /// <summary>注册独立目录（<c>ego/</c>）下的新一代 EraScript（<c>.ers</c>）卡片脚本。</summary>
    public EgoScriptRegistry RegisterCardEraSource(EgoCardKey cardKey, string eraSource, string? relativeEraPath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eraSource);
        string fileName = string.IsNullOrWhiteSpace(relativeEraPath)
            ? $"cards/{cardKey.Value.Replace(':', '_')}.ers"
            : relativeEraPath.Trim().Replace('\\', '/');
        EnsureIsolatedEraPath(fileName);
        _cardEraSources[cardKey] = (eraSource, fileName);
        return this;
    }

    /// <summary>注册独立目录（<c>ego/</c>）下的共享/命名 EraScript（<c>.ers</c>）脚本。</summary>
    public EgoScriptRegistry RegisterEraNamedSource(string relativeEraPath, string eraSource)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeEraPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(eraSource);
        string normalized = relativeEraPath.Trim().Replace('\\', '/').TrimStart('/');
        EnsureIsolatedEraPath(normalized);
        _namedEraSources[normalized] = eraSource;
        return this;
    }

    /// <summary>注册传统 YGOPro / EDOPro Lua 卡脚（严格归属旧兼容槽位）。</summary>
    public EgoScriptRegistry RegisterLegacyLuaCardSource(uint cardCode, string luaSource, string? fileName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(luaSource);
        string resolved = string.IsNullOrWhiteSpace(fileName) ? $"c{cardCode}.lua" : fileName.Trim();
        _cardLegacyLuaSources[cardCode] = (luaSource, resolved);
        return this;
    }

    public EgoScriptRegistry RegisterLegacyLuaNamedSource(string scriptName, string luaSource)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scriptName);
        ArgumentException.ThrowIfNullOrWhiteSpace(luaSource);
        _namedLegacyLuaSources[scriptName.Trim()] = luaSource;
        return this;
    }

    /// <summary>兼容辅助入口：根据扩展名自动路由到独立 EraScript 槽位或旧 Lua 槽位。</summary>
    public EgoScriptRegistry RegisterCardSource(uint cardCode, string source, string? fileName = null)
    {
        string resolved = string.IsNullOrWhiteSpace(fileName) ? $"cards/c{cardCode}.ers" : fileName.Trim();
        return resolved.EndsWith(".lua", StringComparison.OrdinalIgnoreCase)
            ? RegisterLegacyLuaCardSource(cardCode, source, resolved)
            : RegisterCardEraSource(EgoCardKey.FromLegacyCode(cardCode), source, resolved);
    }

    /// <summary>兼容辅助入口：根据扩展名自动路由命名脚本到独立 EraScript 槽位或旧 Lua 槽位。</summary>
    public EgoScriptRegistry RegisterNamedSource(string scriptName, string source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scriptName);
        return scriptName.Trim().EndsWith(".lua", StringComparison.OrdinalIgnoreCase)
            ? RegisterLegacyLuaNamedSource(scriptName, source)
            : RegisterEraNamedSource(scriptName, source);
    }

    public bool TryGetCardScript(EgoCardKey cardKey, uint fallbackCode, out IEgoCardScript? script)
    {
        if (_cardScripts.TryGetValue(cardKey, out script))
            return true;
        return fallbackCode != 0 && _cardScripts.TryGetValue(EgoCardKey.FromLegacyCode(fallbackCode), out script);
    }

    public bool TryGetCardScript(uint cardCode, out IEgoCardScript? script) =>
        _cardScripts.TryGetValue(EgoCardKey.FromLegacyCode(cardCode), out script);

    public bool TryGetBlueprint(uint cardCode, out EgoCardBlueprint? blueprint) =>
        _blueprints.TryGetValue(cardCode, out blueprint);

    public bool TryGetCardEraSource(EgoCardKey cardKey, uint fallbackCode, out string? source, out string? fileName)
    {
        if (_cardEraSources.TryGetValue(cardKey, out (string Source, string FileName) entry) ||
            (fallbackCode != 0 && _cardEraSources.TryGetValue(EgoCardKey.FromLegacyCode(fallbackCode), out entry)))
        {
            source = entry.Source;
            fileName = entry.FileName;
            return true;
        }
        source = null;
        fileName = null;
        return false;
    }

    public bool TryGetEraNamedSource(string relativeEraPath, out string? source) =>
        _namedEraSources.TryGetValue(relativeEraPath.Trim().Replace('\\', '/').TrimStart('/'), out source);

    public bool TryGetLegacyLuaCardSource(uint cardCode, out string? source, out string? fileName)
    {
        if (_cardLegacyLuaSources.TryGetValue(cardCode, out (string Source, string FileName) entry))
        {
            source = entry.Source;
            fileName = entry.FileName;
            return true;
        }
        source = null;
        fileName = null;
        return false;
    }

    public bool TryGetLegacyLuaNamedSource(string scriptName, out string? source) =>
        _namedLegacyLuaSources.TryGetValue(scriptName.Trim(), out source);

    private static void EnsureIsolatedEraPath(string path)
    {
        if (!EgoContentLayout.Default.IsIsolatedEraPath(path))
            throw new ArgumentException($"EraScript 路径 '{path}' 必须隔离在独立 ego/ 目录，禁止放入传统 script/ 目录或包含 '..'。", nameof(path));
    }

    private sealed class DelegateCardScript(Action<EgoDuel, EgoCard> initializer) : IEgoCardScript
    {
        public void InitializeCard(EgoDuel duel, EgoCard card) => initializer(duel, card);
    }
}
