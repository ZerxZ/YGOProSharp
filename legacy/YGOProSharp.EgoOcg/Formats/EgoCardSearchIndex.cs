using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Formats;

public enum EgoCardSortField
{
    Relevance,
    Key,
    Name,
    Attack,
    Defense,
    Level
}

public enum EgoTargetCompatibilityLevel
{
    Full,
    DegradedWithShim,
    EgoOnly
}

public sealed record EgoCompatibilityIssue(
    string Code,
    EgoTargetCompatibilityLevel Impact,
    string Message);

public sealed record EgoCompatibilityReport(
    EgoCardKey CardKey,
    EgoLuaApiTarget Target,
    EgoTargetCompatibilityLevel Level,
    IReadOnlyList<EgoCompatibilityIssue> Issues)
{
    public bool IsSupportedByTarget => Level != EgoTargetCompatibilityLevel.EgoOnly;
}

/// <summary>
/// 现代流畅卡片搜索查询条件：彻底摆脱旧 SQLite 魔数位运算过滤，支持命名空间、多字段、无限标签、多语种全文、数值区间与自定义谓词。
/// </summary>
public sealed record EgoCardQuery
{
    public string? Text { get; init; }
    public string? KeyPrefix { get; init; }
    public EgoCardKind? Kind { get; init; }
    public IReadOnlyList<EgoCardSubtype> RequiredSubtypes { get; init; } = [];
    public IReadOnlyList<string> AnyArchetypes { get; init; } = [];
    public IReadOnlyList<string> RequiredTags { get; init; } = [];
    public IReadOnlyList<string> AnyRaces { get; init; } = [];
    public string? Attribute { get; init; }
    public int? MinAttack { get; init; }
    public int? MaxAttack { get; init; }
    public int? MinDefense { get; init; }
    public int? MaxDefense { get; init; }
    public uint? MinLevel { get; init; }
    public uint? MaxLevel { get; init; }
    public bool? HasLegacyCode { get; init; }
    public Func<EgoCardDefinition, bool>? CustomPredicate { get; init; }
    public EgoCardSortField SortBy { get; init; } = EgoCardSortField.Relevance;
    public bool Descending { get; init; }
    public int Offset { get; init; }
    public int? Limit { get; init; }

    public static EgoCardQuery Create() => new();
}

public sealed record EgoCardSearchResult(
    int TotalMatched,
    IReadOnlyList<EgoCardDefinition> Items);

/// <summary>
/// EgoOcg 现代卡片多维搜索引擎与跨内核能力兼容性分析器：
/// 1) 无数字卡密上限、无 4 槽 setcode 上限、无 32 位种族上限；
/// 2) 维护类型/字段/标签/属性/种族倒排索引 + 多语种全文评分排序；
/// 3) 明确体现“Ego 支持 YGO/EDO，但 YGO/EDO 不一定支持 Ego 专属特性”的非对称兼容分析。
/// </summary>
public sealed class EgoCardSearchIndex
{
    private readonly List<EgoCardDefinition> _all = [];
    private readonly Dictionary<EgoCardKind, List<EgoCardDefinition>> _byKind = [];
    private readonly Dictionary<string, List<EgoCardDefinition>> _byArchetype = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<EgoCardDefinition>> _byTag = new(StringComparer.OrdinalIgnoreCase);

    public int Count => _all.Count;

    public static EgoCardSearchIndex BuildFrom(EgoContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        EgoCardSearchIndex index = new();
        foreach (EgoCardDefinition card in catalog.Cards.Values)
            index.Add(card);
        return index;
    }

    public void Add(EgoCardDefinition card)
    {
        ArgumentNullException.ThrowIfNull(card);
        _all.Add(card);

        if (!_byKind.TryGetValue(card.Kind, out List<EgoCardDefinition>? kindList))
        {
            kindList = [];
            _byKind[card.Kind] = kindList;
        }
        kindList.Add(card);

        foreach (string arch in card.Archetypes)
        {
            if (!_byArchetype.TryGetValue(arch, out List<EgoCardDefinition>? archList))
            {
                archList = [];
                _byArchetype[arch] = archList;
            }
            archList.Add(card);
        }

        foreach (string tag in card.Tags)
        {
            if (!_byTag.TryGetValue(tag, out List<EgoCardDefinition>? tagList))
            {
                tagList = [];
                _byTag[tag] = tagList;
            }
            tagList.Add(card);
        }
    }

    public EgoCardSearchResult Search(EgoCardQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        // 优先走最小候选倒排索引裁剪扫描集
        IEnumerable<EgoCardDefinition> candidates = SelectInitialBucket(query);
        string[] tokens = SplitTokens(query.Text);

        List<(EgoCardDefinition Card, int Score)> scored = [];
        foreach (EgoCardDefinition card in candidates)
        {
            if (!MatchesStructuredFilters(card, query))
                continue;

            int score = ScoreTextMatch(card, tokens);
            if (tokens.Length > 0 && score <= 0)
                continue;

            scored.Add((card, score));
        }

        IEnumerable<(EgoCardDefinition Card, int Score)> ordered = query.SortBy switch
        {
            EgoCardSortField.Key => query.Descending
                ? scored.OrderByDescending(static x => x.Card.Key)
                : scored.OrderBy(static x => x.Card.Key),
            EgoCardSortField.Name => query.Descending
                ? scored.OrderByDescending(static x => x.Card.Name, StringComparer.OrdinalIgnoreCase)
                : scored.OrderBy(static x => x.Card.Name, StringComparer.OrdinalIgnoreCase),
            EgoCardSortField.Attack => query.Descending
                ? scored.OrderByDescending(static x => x.Card.Monster?.Attack ?? -1).ThenBy(static x => x.Card.Key)
                : scored.OrderBy(static x => x.Card.Monster?.Attack ?? int.MaxValue).ThenBy(static x => x.Card.Key),
            EgoCardSortField.Defense => query.Descending
                ? scored.OrderByDescending(static x => x.Card.Monster?.Defense ?? -1).ThenBy(static x => x.Card.Key)
                : scored.OrderBy(static x => x.Card.Monster?.Defense ?? int.MaxValue).ThenBy(static x => x.Card.Key),
            EgoCardSortField.Level => query.Descending
                ? scored.OrderByDescending(static x => x.Card.Monster?.Level ?? 0U).ThenBy(static x => x.Card.Key)
                : scored.OrderBy(static x => x.Card.Monster?.Level ?? uint.MaxValue).ThenBy(static x => x.Card.Key),
            _ => scored.OrderByDescending(static x => x.Score).ThenBy(static x => x.Card.Key)
        };

        int total = scored.Count;
        IEnumerable<EgoCardDefinition> sliced = ordered.Select(static x => x.Card);
        if (query.Offset > 0)
            sliced = sliced.Skip(query.Offset);
        if (query.Limit is int limit and >= 0)
            sliced = sliced.Take(limit);

        return new EgoCardSearchResult(total, [.. sliced]);
    }

    /// <summary>
    /// 评估一张 EgoOcg 卡片定义迁移/运行到 YGOPro 或 EDOPro 时的兼容性：
    /// EgoOcg 完整兼容 YGO/EDO，但使用 Ego 专属无上限设计（纯字符串卡密、超过 4 字段、自定义种族等）时，YGO/EDO 可能需要降级或不支持。
    /// </summary>
    public static EgoCompatibilityReport AnalyzeCompatibility(EgoCardDefinition card, EgoLuaApiTarget target, EgoContentCatalog? catalog = null)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (target == EgoLuaApiTarget.EgoUnified)
            return new EgoCompatibilityReport(card.Key, target, EgoTargetCompatibilityLevel.Full, []);

        List<EgoCompatibilityIssue> issues = [];

        if (!card.LegacyCode.HasValue)
        {
            issues.Add(new EgoCompatibilityIssue(
                "EGO_COMPAT_NO_NUMERIC_ID",
                EgoTargetCompatibilityLevel.DegradedWithShim,
                $"卡片 '{card.Key}' 使用无数字限制的 EgoCardKey，导出至 {target} 时将分配合成 DIY 卡号 {card.EffectiveWireCode}。"));
        }

        if (card.Archetypes.Count > 4)
        {
            issues.Add(new EgoCompatibilityIssue(
                "EGO_COMPAT_SETCODE_OVERFLOW",
                EgoTargetCompatibilityLevel.DegradedWithShim,
                $"卡片 '{card.Key}' 拥有 {card.Archetypes.Count} 个字段，超出 YGOPro 传统 4 槽 16 位 setcode 上限。"));
        }

        if (card.Monster is { Races.Count: > 0 } m)
        {
            foreach (string race in m.Races)
            {
                string compact = race.Replace("_", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
                if (!Enum.TryParse<EgoRace>(compact, ignoreCase: true, out EgoRace parsed) || parsed == EgoRace.None)
                {
                    issues.Add(new EgoCompatibilityIssue(
                        "EGO_COMPAT_CUSTOM_RACE",
                        EgoTargetCompatibilityLevel.EgoOnly,
                        $"卡片 '{card.Key}' 包含自定义扩展种族 '{race}'，{target} 原生内核无法识别。"));
                }
                else if (target == EgoLuaApiTarget.YgoCompat && ((ulong)parsed > 0x03FFFFFFUL))
                {
                    issues.Add(new EgoCompatibilityIssue(
                        "EGO_COMPAT_64BIT_RACE",
                        EgoTargetCompatibilityLevel.EgoOnly,
                        $"卡片 '{card.Key}' 包含 64 位扩展种族 '{race}'，YGOPro 32 位种族掩码不支持。"));
                }
            }
        }

        if (catalog is not null)
        {
            foreach (string arch in card.Archetypes)
            {
                if (catalog.Archetypes.TryGetValue(arch, out EgoArchetypeDefinition? ad) && !ad.LegacySetCode.HasValue)
                {
                    issues.Add(new EgoCompatibilityIssue(
                        "EGO_COMPAT_STRING_ARCHETYPE",
                        EgoTargetCompatibilityLevel.DegradedWithShim,
                        $"字段 '{arch}' 为纯字符串字段（无 legacy_setcode），无法写入传统 cards.cdb setcode。"));
                }
            }
        }

        EgoTargetCompatibilityLevel worst = EgoTargetCompatibilityLevel.Full;
        foreach (EgoCompatibilityIssue issue in issues)
        {
            if (issue.Impact > worst)
                worst = issue.Impact;
        }

        return new EgoCompatibilityReport(card.Key, target, worst, issues);
    }

    private IEnumerable<EgoCardDefinition> SelectInitialBucket(EgoCardQuery query)
    {
        if (query.RequiredTags.Count == 1 && _byTag.TryGetValue(query.RequiredTags[0], out List<EgoCardDefinition>? byTag))
            return byTag;
        if (query.AnyArchetypes.Count == 1 && _byArchetype.TryGetValue(query.AnyArchetypes[0], out List<EgoCardDefinition>? byArch))
            return byArch;
        if (query.Kind is EgoCardKind kind && _byKind.TryGetValue(kind, out List<EgoCardDefinition>? byKind))
            return byKind;
        return _all;
    }

    private static bool MatchesStructuredFilters(EgoCardDefinition card, EgoCardQuery query)
    {
        if (query.Kind is EgoCardKind k && card.Kind != k)
            return false;
        if (!string.IsNullOrWhiteSpace(query.KeyPrefix) &&
            !card.Key.Value.StartsWith(query.KeyPrefix.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;
        if (query.HasLegacyCode is bool needLegacy && card.LegacyCode.HasValue != needLegacy)
            return false;

        foreach (EgoCardSubtype reqSub in query.RequiredSubtypes)
        {
            if (!card.Subtypes.Contains(reqSub))
                return false;
        }

        if (query.AnyArchetypes.Count > 0 &&
            !query.AnyArchetypes.Any(a => card.Archetypes.Contains(a, StringComparer.OrdinalIgnoreCase)))
            return false;

        foreach (string tag in query.RequiredTags)
        {
            if (!card.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                return false;
        }

        if (query.Attribute is not null)
        {
            if (card.Monster is null || !card.Monster.Attribute.Equals(query.Attribute, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        if (query.AnyRaces.Count > 0)
        {
            if (card.Monster is null || !query.AnyRaces.Any(r => card.Monster.Races.Contains(r, StringComparer.OrdinalIgnoreCase)))
                return false;
        }

        if (query.MinAttack.HasValue && (card.Monster is null || card.Monster.Attack < query.MinAttack.Value))
            return false;
        if (query.MaxAttack.HasValue && (card.Monster is null || card.Monster.Attack > query.MaxAttack.Value))
            return false;
        if (query.MinDefense.HasValue && (card.Monster is null || card.Monster.Defense < query.MinDefense.Value))
            return false;
        if (query.MaxDefense.HasValue && (card.Monster is null || card.Monster.Defense > query.MaxDefense.Value))
            return false;
        if (query.MinLevel.HasValue && (card.Monster is null || card.Monster.Level < query.MinLevel.Value))
            return false;
        if (query.MaxLevel.HasValue && (card.Monster is null || card.Monster.Level > query.MaxLevel.Value))
            return false;

        return query.CustomPredicate is null || query.CustomPredicate(card);
    }

    private static string[] SplitTokens(string? raw) =>
        string.IsNullOrWhiteSpace(raw)
            ? []
            : raw.Split([' ', '\t', ',', '，', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static int ScoreTextMatch(EgoCardDefinition card, string[] tokens)
    {
        if (tokens.Length == 0)
            return 1;

        int total = 0;
        foreach (string token in tokens)
        {
            int tokenScore = 0;
            if (card.Key.Value.Equals(token, StringComparison.OrdinalIgnoreCase)) tokenScore += 100;
            else if (card.Key.Value.Contains(token, StringComparison.OrdinalIgnoreCase)) tokenScore += 40;

            if (card.Name.Equals(token, StringComparison.OrdinalIgnoreCase)) tokenScore += 90;
            else if (card.Name.Contains(token, StringComparison.OrdinalIgnoreCase)) tokenScore += 50;

            if (card.LocalizedNames is not null)
            {
                foreach (string locName in card.LocalizedNames.Values)
                {
                    if (locName.Contains(token, StringComparison.OrdinalIgnoreCase))
                        tokenScore += 45;
                }
            }

            if (card.Archetypes.Any(a => a.Contains(token, StringComparison.OrdinalIgnoreCase)))
                tokenScore += 30;
            if (card.Tags.Any(t => t.Contains(token, StringComparison.OrdinalIgnoreCase)))
                tokenScore += 25;
            if (card.Monster is { Races: { } races } && races.Any(r => r.Contains(token, StringComparison.OrdinalIgnoreCase)))
                tokenScore += 20;
            if (!string.IsNullOrWhiteSpace(card.Description) && card.Description.Contains(token, StringComparison.OrdinalIgnoreCase))
                tokenScore += 15;

            if (tokenScore == 0)
                return 0;
            total += tokenScore;
        }

        return total;
    }
}
