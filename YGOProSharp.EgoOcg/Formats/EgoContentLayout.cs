using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.EgoOcg.Formats;

/// <summary>
/// 强隔离的 EgoOcg 内容目录布局：
/// 将新一代 EraScript 资产（<c>.erc</c> / <c>.ers</c>）严格隔离在独立 <c>ego/</c> 目录树中，
/// 彻底避免与传统 YGOPro / EDOPro 的 <c>script/*.lua</c> 与 <c>cards.cdb</c> 混放污染。
/// </summary>
public sealed record EgoContentLayout
{
    public static EgoContentLayout Default { get; } = new();

    public string EraRoot { get; init; } = "ego";
    public string EraDataSubdir { get; init; } = "data";
    public string EraCardsSubdir { get; init; } = "cards";
    public string EraDecksSubdir { get; init; } = "decks";
    public string EraSkillsSubdir { get; init; } = "skills";
    public string EraRelicsSubdir { get; init; } = "relics";
    public string EraSharedSubdir { get; init; } = "shared";
    public string LegacyLuaRoot { get; init; } = "script";

    public string GetEraDataPath(string baseDir) => Path.Combine(baseDir, EraRoot, EraDataSubdir);
    public string GetEraCardsPath(string baseDir) => Path.Combine(baseDir, EraRoot, EraCardsSubdir);
    public string GetEraDecksPath(string baseDir) => Path.Combine(baseDir, EraRoot, EraDecksSubdir);
    public string GetEraSkillsPath(string baseDir) => Path.Combine(baseDir, EraRoot, EraSkillsSubdir);
    public string GetEraRelicsPath(string baseDir) => Path.Combine(baseDir, EraRoot, EraRelicsSubdir);
    public string GetEraSharedPath(string baseDir) => Path.Combine(baseDir, EraRoot, EraSharedSubdir);
    public string GetLegacyLuaPath(string baseDir) => Path.Combine(baseDir, LegacyLuaRoot);

    /// <summary>
    /// 判断给定相对脚本路径是否属于隔离的 EraScript 目录（拒绝把 <c>.ers</c> 放到 <c>script/</c> 或路径穿越）。
    /// </summary>
    public bool IsIsolatedEraPath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return false;

        string normalized = relativePath.Trim().Replace('\\', '/').TrimStart('/');
        if (normalized.Contains("..", StringComparison.Ordinal))
            return false;

        string legacyPrefix = LegacyLuaRoot.Trim('/').ToLowerInvariant() + "/";
        if (normalized.StartsWith(legacyPrefix, StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }
}

/// <summary>
/// 严格作用域受限的独立 <c>ego/</c> 目录加载器：
/// 仅从指定 <see cref="EgoContentLayout.EraRoot"/> 子树读取 <c>.erc</c>/<c>.json</c> 与 <c>.ers</c>，绝不扫描或污染 <c>script/</c>。
/// </summary>
public sealed class EgoDirectoryContentSource
{
    private readonly string _eraRootFullPath;
    private readonly EgoContentLayout _layout;

    public string EraRootFullPath => _eraRootFullPath;
    public EgoContentLayout Layout => _layout;

    public EgoDirectoryContentSource(string workspaceBaseDirectory, EgoContentLayout? layout = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceBaseDirectory);
        _layout = layout ?? EgoContentLayout.Default;
        _eraRootFullPath = Path.GetFullPath(Path.Combine(workspaceBaseDirectory, _layout.EraRoot));
    }

    /// <summary>
    /// 扫描独立 <c>ego/</c> 目录下的全部 <c>.erc</c> 与 <c>.json</c> 数据文件并装入 <see cref="EgoContentCatalog"/>，
    /// 同时将 <c>ego/cards/*.ers</c> 与 <c>ego/shared/*.ers</c> 注册到 <see cref="EgoScriptRegistry"/>。
    /// </summary>
    public IReadOnlyList<string> LoadAll(EgoContentCatalog catalog, EgoScriptRegistry scriptRegistry)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(scriptRegistry);

        List<string> diagnostics = [];
        if (!Directory.Exists(_eraRootFullPath))
            return diagnostics;

        // 1. 加载所有 .erc（data/、decks/ 等子目录）
        foreach (string ercFile in Directory.EnumerateFiles(_eraRootFullPath, "*.erc", SearchOption.AllDirectories)
                     .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
        {
            if (!IsInsideEraRoot(ercFile))
                continue;
            if (!EgoErcLoader.IsAvailable)
            {
                diagnostics.Add($"Skipped '{Path.GetRelativePath(_eraRootFullPath, ercFile)}': EraScript .erc loader unavailable.");
                continue;
            }
            string source = File.ReadAllText(ercFile);
            EgoErcLoadResult res = EgoErcLoader.LoadIntoCatalog(catalog, source, ercFile);
            string relativePath = Path.GetRelativePath(_eraRootFullPath, ercFile);
            foreach (string diagnostic in res.Diagnostics)
                diagnostics.Add($"{relativePath}: {diagnostic}");
        }

        // 2. 加载等构 .json 内容包（跳过非内容包的配置文件）
        foreach (string jsonFile in Directory.EnumerateFiles(_eraRootFullPath, "*.ego.json", SearchOption.AllDirectories)
                     .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
        {
            if (!IsInsideEraRoot(jsonFile))
                continue;
            EgoContentBundle bundle = EgoFormatCodec.DeserializeJson(File.ReadAllText(jsonFile));
            catalog.MergeBundle(bundle);
        }

        // 3. 注册全部独立 .ers 脚本（按相对 ego/ 路径注册，绝不混入 script/）
        foreach (string ersFile in Directory.EnumerateFiles(_eraRootFullPath, "*.ers", SearchOption.AllDirectories)
                     .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
        {
            if (!IsInsideEraRoot(ersFile))
                continue;
            string rel = Path.GetRelativePath(_eraRootFullPath, ersFile).Replace('\\', '/');
            string source = File.ReadAllText(ersFile);
            scriptRegistry.RegisterEraNamedSource(rel, source);
        }

        // 4. 自动把卡片定义中声明的 script 路径绑定到对应的 EgoCardKey
        foreach (EgoCardDefinition card in catalog.Cards.Values)
        {
            if (string.IsNullOrWhiteSpace(card.Script))
                continue;
            string relScript = card.Script.Trim().Replace('\\', '/').TrimStart('/');
            if (scriptRegistry.TryGetEraNamedSource(relScript, out string? src) && src is not null)
                scriptRegistry.RegisterCardEraSource(card.Key, src, relScript);
        }

        return diagnostics;
    }

    public byte[]? TryReadEraScript(string relativeEraPath)
    {
        if (string.IsNullOrWhiteSpace(relativeEraPath) || !_layout.IsIsolatedEraPath(relativeEraPath))
            return null;

        string normalized = relativeEraPath.Trim().Replace('\\', '/').TrimStart('/');
        string eraPrefix = _layout.EraRoot.Trim('/') + "/";
        if (normalized.StartsWith(eraPrefix, StringComparison.OrdinalIgnoreCase))
            normalized = normalized[eraPrefix.Length..];

        string fullPath = Path.GetFullPath(Path.Combine(_eraRootFullPath, normalized));
        if (!IsInsideEraRoot(fullPath) || !File.Exists(fullPath))
            return null;

        return File.ReadAllBytes(fullPath);
    }

    private bool IsInsideEraRoot(string candidateFullPath)
    {
        string normalizedRoot = _eraRootFullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return candidateFullPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase);
    }
}
