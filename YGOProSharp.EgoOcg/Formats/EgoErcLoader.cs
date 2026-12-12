using System.Globalization;
using YGOProSharp.EgoOcg.Core;

#if EGOCG_HAS_ERASCRIPT
using EraScript;
using EraScript.CodeGen;
using EraScript.Diagnostics;
using EraScript.Lexing;
using EraScript.Runtime.Abstractions;
using EraScript.Runtime.NLua;
using EraScript.Semantics;
#endif

namespace YGOProSharp.EgoOcg.Formats;

public sealed record EgoErcLoadResult(
    bool Success,
    EgoContentBundle Bundle,
    IReadOnlyList<string> Diagnostics);

/// <summary>
/// 基于真实 <c>EraScript</c>（<c>HostTypeCatalog.RegisterConfigKind</c>）的 <c>.erc</c> 声明式数据加载器。
/// 支持卡片、系列、卡组、规则、禁限表、技能与圣遗物配置，
/// 继承 <c>defaults(...)</c> / <c>extends(...)</c> / <c>#assert</c> 静态校验与多语言提取。
/// </summary>
public static class EgoErcLoader
{
    public static readonly string[] RegisteredConfigKinds = ["card", "archetype", "deck", "ruleset", "banlist", "skill", "relic"];

    public static bool IsAvailable =>
#if EGOCG_HAS_ERASCRIPT
        true;
#else
        false;
#endif

    public static EgoErcLoadResult LoadFromSource(string ercSource, string filePath = "content.erc")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ercSource);
#if EGOCG_HAS_ERASCRIPT
        HostTypeCatalog catalog = HostTypeCatalog.CreateStandalone()
            .RegisterConfigKind(RegisteredConfigKinds);

        using NLuaBackend backend = new(LuaTarget.Lua54);
        using EraEngine engine = new EraEngine(backend, catalog).UseCoreStd();
        engine.Compiler.DiagnosticOptions.EnableLuaCompatHints = false;

        (EraCompileResult compiled, _) = engine.LoadConfigAsync(UpgradeLegacyBlocks(ercSource, filePath), filePath, throwOnCompileErrors: false)
            .AsTask().GetAwaiter().GetResult();

        string[] diagnostics = compiled.Diagnostics
            .Select(static d => $"[{d.Severity}:{d.Code}] L{d.Span.Line}: {d.Message}")
            .ToArray();

        if (!compiled.Success)
            return new EgoErcLoadResult(false, new EgoContentBundle(), diagnostics);

        List<EgoArchetypeDefinition> archetypes = [];
        List<EgoCardDefinition> cards = [];
        List<EgoDeckManifest> decks = [];
        List<EgoRulesetManifest> rulesets = [];
        List<EgoBanlistManifest> banlists = [];
        List<EgoSkillManifest> skills = [];
        List<EgoRelicManifest> relics = [];

        foreach (EraEngineConfigRecord rec in engine.Configs)
        {
            if (string.IsNullOrWhiteSpace(rec.Key))
                continue;
            IReadOnlyDictionary<object, object?> raw = backend.ReadDictionary(rec.Data);
            Dictionary<string, object?> fields = NormalizeFields(raw);

            switch (rec.Kind.ToLowerInvariant())
            {
                case "archetype":
                    archetypes.Add(ReadArchetype(rec.Key, fields));
                    break;
                case "card":
                    cards.Add(ReadCard(rec.Key, fields, backend));
                    break;
                case "deck":
                    decks.Add(ReadDeck(rec.Key, fields, backend));
                    break;
                case "ruleset":
                    rulesets.Add(ReadRuleset(rec.Key, fields));
                    break;
                case "banlist":
                    banlists.Add(ReadBanlist(rec.Key, fields, backend));
                    break;
                case "skill":
                    skills.Add(ReadSkill(rec.Key, fields));
                    break;
                case "relic":
                    relics.Add(ReadRelic(rec.Key, fields));
                    break;
            }
        }

        EgoContentBundle bundle = new()
        {
            Archetypes = archetypes,
            Cards = cards,
            Decks = decks,
            Rulesets = rulesets,
            Banlists = banlists,
            Skills = skills,
            Relics = relics
        };
        return new EgoErcLoadResult(true, bundle, diagnostics);
#else
        return new EgoErcLoadResult(false, new EgoContentBundle(), ["EraScript .erc 加载器未启用（未检测到本地 EraScript 仓库）。"]);
#endif
    }

    public static EgoErcLoadResult LoadIntoCatalog(EgoContentCatalog catalog, string ercSource, string filePath = "content.erc")
    {
        ArgumentNullException.ThrowIfNull(catalog);
        EgoErcLoadResult res = LoadFromSource(ercSource, filePath);
        if (res.Success)
            catalog.MergeBundle(res.Bundle);
        return res;
    }

#if EGOCG_HAS_ERASCRIPT
    // 仅在内存中迁移旧版工坊导出的 kind "key" { field: value }。
    // 使用 EraScript 自身的词法边界，保留注释、行号及嵌套表，不改写字符串里的标点。
    private static string UpgradeLegacyBlocks(string source, string filePath)
    {
        if (!source.Contains('{'))
            return source;

        var (tokens, diagnostics) = EraLexer.Tokenize(source, filePath);
        if (diagnostics.Any(static d => d.Severity == DiagnosticSeverity.Error))
            return source;

        List<int> lines = [0];
        for (int i = 0; i < source.Length; i++)
            if (source[i] == '\n') lines.Add(i + 1);
        System.Text.StringBuilder result = new();
        int cursor = 0;
        void Replace(EraToken token, string replacement)
        {
            int start = lines[token.Span.Line - 1] + token.Span.Column - 1;
            result.Append(source, cursor, start - cursor).Append(replacement);
            cursor = start + token.Span.Length;
        }

        for (int i = 0; i + 2 < tokens.Count; i++)
        {
            if (tokens[i].Kind != EraTokenKind.Identifier || !RegisteredConfigKinds.Contains(tokens[i].Text) ||
                tokens[i + 1].Kind != EraTokenKind.StringLiteral || tokens[i + 2].Kind != EraTokenKind.LBrace)
                continue;

            Replace(tokens[i], tokens[i].Text + "(");
            Replace(tokens[i + 2], ") ");
            i += 3;
            while (i < tokens.Count && tokens[i].Kind != EraTokenKind.RBrace)
            {
                if (i + 2 >= tokens.Count || tokens[i].Kind != EraTokenKind.Identifier || tokens[i + 1].Kind != EraTokenKind.Colon)
                    return source;
                Replace(tokens[i], "set_" + tokens[i].Text);
                Replace(tokens[i + 1], "(");
                i += 2;
                int depth = 0;
                for (; i < tokens.Count; i++)
                {
                    EraTokenKind kind = tokens[i].Kind;
                    if (depth == 0 && kind is EraTokenKind.Comma or EraTokenKind.RBrace)
                        break;
                    if (kind is EraTokenKind.LBrace or EraTokenKind.LBracket or EraTokenKind.LParen) depth++;
                    if (kind is EraTokenKind.RBrace or EraTokenKind.RBracket or EraTokenKind.RParen) depth--;
                }
                if (i == tokens.Count)
                    return source;
                if (tokens[i].Kind == EraTokenKind.RBrace)
                    break;
                Replace(tokens[i++], ") ");
            }
            if (i == tokens.Count)
                return source;
            Replace(tokens[i], tokens[i - 1].Kind is EraTokenKind.Comma or EraTokenKind.LBrace ? " " : ") ");
        }
        return cursor == 0 ? source : result.Append(source, cursor, source.Length - cursor).ToString();
    }

    private static Dictionary<string, object?> NormalizeFields(IReadOnlyDictionary<object, object?> raw)
    {
        Dictionary<string, object?> map = new(StringComparer.OrdinalIgnoreCase);
        foreach ((object k, object? v) in raw)
        {
            if (k is string s)
                map[s] = v;
        }
        return map;
    }

    private static EgoArchetypeDefinition ReadArchetype(string key, Dictionary<string, object?> f) => new()
    {
        Key = key,
        Name = GetString(f, "name") ?? key,
        LegacySetCode = GetNullableUShort(f, "legacy_setcode"),
        Description = GetString(f, "desc") ?? GetString(f, "description")
    };

    private static EgoCardDefinition ReadCard(string key, Dictionary<string, object?> f, IEraLuaBackend backend)
    {
        EgoCardKind kind = ParseCardKind(GetString(f, "kind"));
        List<EgoCardSubtype> subtypes = [.. GetStringList(f, "subtypes", backend).Select(ParseSubtype).OfType<EgoCardSubtype>()];

        EgoMonsterStats? monster = null;
        if (kind == EgoCardKind.Monster)
        {
            List<string> races = GetStringList(f, "races", backend);
            if (races.Count == 0 && GetString(f, "race") is { } singleRace)
                races.Add(singleRace);

            monster = new EgoMonsterStats
            {
                Attack = GetInt(f, "atk", 0),
                Defense = GetInt(f, "def", 0),
                Level = (uint)Math.Max(0, GetInt(f, "level", 0)),
                Rank = (uint)Math.Max(0, GetInt(f, "rank", 0)),
                Link = (uint)Math.Max(0, GetInt(f, "link", 0)),
                Attribute = GetString(f, "attribute") ?? "light",
                Races = races.Count > 0 ? races : ["warrior"],
                PendulumLeft = (uint)Math.Max(0, GetInt(f, "pendulum_left", 0)),
                PendulumRight = (uint)Math.Max(0, GetInt(f, "pendulum_right", 0)),
                LinkMarkers = GetStringList(f, "link_markers", backend)
            };
        }

        Dictionary<string, string>? localizedNames = null;
        if (f.TryGetValue("localized_names", out object? names) && names is not null)
        {
            localizedNames = new(StringComparer.OrdinalIgnoreCase);
            foreach ((object lang, object? text) in backend.ReadDictionary(names))
                if (lang is string locale && text is string name) localizedNames[locale] = name;
        }

        return new EgoCardDefinition
        {
            Key = new EgoCardKey(key),
            LegacyCode = GetNullableUInt(f, "legacy_code"),
            Name = GetString(f, "name") ?? key,
            Kind = kind,
            Subtypes = subtypes,
            Archetypes = GetStringList(f, "archetypes", backend),
            Monster = monster,
            Script = GetString(f, "script"),
            Description = GetString(f, "desc") ?? GetString(f, "description"),
            Tags = GetStringList(f, "tags", backend),
            LocalizedNames = localizedNames
        };
    }

    private static EgoDeckManifest ReadDeck(string key, Dictionary<string, object?> f, IEraLuaBackend backend) => new()
    {
        Key = key,
        Name = GetString(f, "name") ?? key,
        Format = GetString(f, "format") ?? "mr5",
        Author = GetString(f, "author"),
        Tags = GetStringList(f, "tags", backend),
        Main = [.. GetStringList(f, "main", backend).Select(static s => new EgoCardKey(s))],
        Extra = [.. GetStringList(f, "extra", backend).Select(static s => new EgoCardKey(s))],
        Side = [.. GetStringList(f, "side", backend).Select(static s => new EgoCardKey(s))]
    };

    private static EgoRulesetManifest ReadRuleset(string key, Dictionary<string, object?> f)
    {
        bool noHandLimit = GetBool(f, "no_hand_limit") ?? false;
        int? handLimit = f.TryGetValue("hand_limit", out object? hl)
            ? (hl is null ? null : Convert.ToInt32(hl, CultureInfo.InvariantCulture))
            : (noHandLimit ? null : 6);

        return new EgoRulesetManifest
        {
            Key = key,
            Name = GetString(f, "name") ?? key,
            BasePreset = GetString(f, "base") ?? GetString(f, "base_preset") ?? "mr5",
            StartLp = GetInt(f, "start_lp", 8000),
            StartHand = GetInt(f, "start_hand", 5),
            DrawCount = GetInt(f, "draw_count", 1),
            ThreeColumns = GetBool(f, "three_columns"),
            UnlimitedNormalSummons = GetBool(f, "unlimited_normal_summons"),
            DrawUntil5 = GetBool(f, "draw_until_5"),
            HandLimit = handLimit,
            NoHandLimit = noHandLimit || handLimit is null
        };
    }

    private static EgoBanlistManifest ReadBanlist(string key, Dictionary<string, object?> f, IEraLuaBackend backend)
    {
        Dictionary<string, int> limits = new(StringComparer.OrdinalIgnoreCase);
        if (f.TryGetValue("limits", out object? limObj) && limObj is not null)
        {
            foreach ((object lk, object? lv) in backend.ReadDictionary(limObj))
            {
                if (lk is string s && lv is not null)
                    limits[new EgoCardKey(s).Value] = Convert.ToInt32(lv, CultureInfo.InvariantCulture);
            }
        }

        return new EgoBanlistManifest
        {
            Key = key,
            Name = GetString(f, "name") ?? key,
            EffectiveDate = GetString(f, "effective_date"),
            DefaultMaxCopies = GetInt(f, "default_max_copies", 3),
            Limits = limits
        };
    }

    private static EgoSkillManifest ReadSkill(string key, Dictionary<string, object?> f) => new()
    {
        Key = key,
        Name = GetString(f, "name") ?? key,
        Speed = string.Equals(GetString(f, "speed"), "chain", StringComparison.OrdinalIgnoreCase) ? EgoSkillSpeed.Chain : EgoSkillSpeed.Rule,
        Character = GetString(f, "character"),
        Script = GetString(f, "script"),
        Description = GetString(f, "desc") ?? GetString(f, "description"),
        MaxUsesPerTurn = GetInt(f, "max_uses_per_turn", 1),
        MaxUsesPerDuel = GetInt(f, "max_uses_per_duel", 1)
    };

    private static EgoRelicManifest ReadRelic(string key, Dictionary<string, object?> f) => new()
    {
        Key = key,
        Name = GetString(f, "name") ?? key,
        Rarity = GetString(f, "rarity") ?? "rare",
        Trigger = GetString(f, "trigger") ?? "turn_end",
        EveryN = Math.Max(1, GetInt(f, "every_n", 1)),
        Script = GetString(f, "script"),
        Description = GetString(f, "desc") ?? GetString(f, "description")
    };

    private static EgoCardKind ParseCardKind(string? raw) => raw?.Trim().ToLowerInvariant() switch
    {
        "spell" => EgoCardKind.Spell,
        "trap" => EgoCardKind.Trap,
        _ => EgoCardKind.Monster
    };

    private static EgoCardSubtype? ParseSubtype(string raw) => raw.Trim().ToLowerInvariant().Replace("-", "_", StringComparison.Ordinal) switch
    {
        "normal" => EgoCardSubtype.Normal,
        "effect" => EgoCardSubtype.Effect,
        "fusion" => EgoCardSubtype.Fusion,
        "ritual" => EgoCardSubtype.Ritual,
        "synchro" => EgoCardSubtype.Synchro,
        "xyz" => EgoCardSubtype.Xyz,
        "pendulum" => EgoCardSubtype.Pendulum,
        "link" => EgoCardSubtype.Link,
        "quick_play" or "quickplay" => EgoCardSubtype.QuickPlay,
        "continuous" => EgoCardSubtype.Continuous,
        "equip" => EgoCardSubtype.Equip,
        "field" => EgoCardSubtype.Field,
        "counter" => EgoCardSubtype.Counter,
        "flip" => EgoCardSubtype.Flip,
        "tuner" => EgoCardSubtype.Tuner,
        "token" => EgoCardSubtype.Token,
        "spirit" => EgoCardSubtype.Spirit,
        "union" => EgoCardSubtype.Union,
        "gemini" or "dual" => EgoCardSubtype.Gemini,
        "trap_monster" => EgoCardSubtype.TrapMonster,
        _ => null
    };

    private static string? GetString(Dictionary<string, object?> f, string key) =>
        f.TryGetValue(key, out object? v) && v is not null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null;

    private static int GetInt(Dictionary<string, object?> f, string key, int fallback) =>
        f.TryGetValue(key, out object? v) && v is not null ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : fallback;

    private static uint? GetNullableUInt(Dictionary<string, object?> f, string key) =>
        f.TryGetValue(key, out object? v) && v is not null ? Convert.ToUInt32(v, CultureInfo.InvariantCulture) : null;

    private static ushort? GetNullableUShort(Dictionary<string, object?> f, string key) =>
        f.TryGetValue(key, out object? v) && v is not null ? Convert.ToUInt16(v, CultureInfo.InvariantCulture) : null;

    private static bool? GetBool(Dictionary<string, object?> f, string key) =>
        f.TryGetValue(key, out object? v) && v is bool b ? b : null;

    private static List<string> GetStringList(Dictionary<string, object?> f, string key, IEraLuaBackend backend)
    {
        if (!f.TryGetValue(key, out object? v) || v is null)
            return [];
        if (v is string single)
            return [single];
        List<string> items = [];
        foreach (object? item in backend.ReadArray(v))
        {
            if (item is not null)
                items.Add(Convert.ToString(item, CultureInfo.InvariantCulture) ?? string.Empty);
        }
        return items;
    }
#endif
}
