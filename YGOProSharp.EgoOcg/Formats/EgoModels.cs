using System.Text.Json.Serialization;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Formats;

[JsonConverter(typeof(JsonStringEnumConverter<EgoCardKind>))]
public enum EgoCardKind
{
    Monster,
    Spell,
    Trap
}

[JsonConverter(typeof(JsonStringEnumConverter<EgoCardSubtype>))]
public enum EgoCardSubtype
{
    Normal,
    Effect,
    Fusion,
    Ritual,
    Synchro,
    Xyz,
    Pendulum,
    Link,
    QuickPlay,
    Continuous,
    Equip,
    Field,
    Counter,
    Flip,
    Tuner,
    Token,
    Spirit,
    Union,
    Gemini,
    TrapMonster
}

public sealed record EgoMonsterStats
{
    public int Attack { get; init; }
    public int Defense { get; init; }
    public uint Level { get; init; }
    public uint Rank { get; init; }
    public uint Link { get; init; }
    public string Attribute { get; init; } = "light";
    public IReadOnlyList<string> Races { get; init; } = ["warrior"];
    public uint PendulumLeft { get; init; }
    public uint PendulumRight { get; init; }
    public IReadOnlyList<string> LinkMarkers { get; init; } = [];
}

public sealed record EgoCardDefinition
{
    public required EgoCardKey Key { get; init; }
    public uint? LegacyCode { get; init; }
    public required string Name { get; init; }
    public EgoCardKind Kind { get; init; } = EgoCardKind.Monster;
    public IReadOnlyList<EgoCardSubtype> Subtypes { get; init; } = [];
    public IReadOnlyList<string> Archetypes { get; init; } = [];
    public EgoMonsterStats? Monster { get; init; }
    public string? Script { get; init; }
    public string? Description { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = [];
    public IReadOnlyDictionary<string, string>? LocalizedNames { get; init; }

    public uint EffectiveWireCode => LegacyCode ?? Key.ComputeSyntheticWireCode();
}

public sealed record EgoArchetypeDefinition
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public ushort? LegacySetCode { get; init; }
    public string? Description { get; init; }
}

public sealed record EgoDeckManifest
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public string Format { get; init; } = "mr5";
    public string? Author { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = [];
    public IReadOnlyList<EgoCardKey> Main { get; init; } = [];
    public IReadOnlyList<EgoCardKey> Extra { get; init; } = [];
    public IReadOnlyList<EgoCardKey> Side { get; init; } = [];
}

public sealed record EgoRulesetManifest
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public string BasePreset { get; init; } = "mr5";
    public int StartLp { get; init; } = 8000;
    public int StartHand { get; init; } = 5;
    public int DrawCount { get; init; } = 1;
    public bool? ThreeColumns { get; init; }
    public bool? UnlimitedNormalSummons { get; init; }
    public bool? DrawUntil5 { get; init; }
    public int? HandLimit { get; init; } = 6;
    public bool NoHandLimit { get; init; }

    public EgoDuelFlags ToDuelFlags()
    {
        EgoDuelFlags flags = BasePreset.Trim().ToLowerInvariant() switch
        {
            "mr1" => EgoDuelFlags.ModeMr1,
            "mr2" => EgoDuelFlags.ModeMr2,
            "mr3" => EgoDuelFlags.ModeMr3,
            "mr4" => EgoDuelFlags.ModeMr4,
            "goat" => EgoDuelFlags.ModeGoat,
            "speed" => EgoDuelFlags.ModeSpeed,
            "rush" => EgoDuelFlags.ModeRush,
            _ => EgoDuelFlags.ModeMr5
        };

        if (ThreeColumns == true) flags |= EgoDuelFlags.ThreeColumnsField;
        else if (ThreeColumns == false) flags &= ~EgoDuelFlags.ThreeColumnsField;

        if (UnlimitedNormalSummons == true) flags |= EgoDuelFlags.UnlimitedSummons;
        else if (UnlimitedNormalSummons == false) flags &= ~EgoDuelFlags.UnlimitedSummons;

        if (DrawUntil5 == true) flags |= EgoDuelFlags.DrawUntil5;
        else if (DrawUntil5 == false) flags &= ~EgoDuelFlags.DrawUntil5;

        if (NoHandLimit || HandLimit is null) flags |= EgoDuelFlags.NoHandLimit;
        else flags &= ~EgoDuelFlags.NoHandLimit;

        return flags;
    }

    public EgoDuelRuleset ToRuleset()
    {
        EgoDuelFlags flags = ToDuelFlags();
        int masterRule = BasePreset.Trim().ToLowerInvariant() switch
        {
            "mr1" or "goat" => 1,
            "mr2" => 2,
            "mr3" => 3,
            "mr4" => 4,
            _ => 5
        };
        EgoDuelRuleset baseRules = EgoDuelRuleset.From(flags, masterRule);
        return baseRules with { EndPhaseHandLimit = NoHandLimit ? null : HandLimit };
    }
}

public sealed record EgoBanlistManifest
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public string? EffectiveDate { get; init; }
    public int DefaultMaxCopies { get; init; } = 3;
    public IReadOnlyDictionary<string, int> Limits { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> ValidateDeck(EgoDeckManifest deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        List<string> violations = [];
        Dictionary<EgoCardKey, int> counts = [];

        foreach (EgoCardKey key in deck.Main.Concat(deck.Extra).Concat(deck.Side))
        {
            counts.TryGetValue(key, out int cur);
            counts[key] = cur + 1;
        }

        foreach ((EgoCardKey key, int count) in counts)
        {
            int limit = Limits.TryGetValue(key.Value, out int configured) ? configured : DefaultMaxCopies;
            if (count > limit)
                violations.Add($"Card '{key}' count {count} exceeds banlist '{Key}' limit {limit}.");
        }

        return violations;
    }
}

public sealed record EgoSkillManifest
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public EgoSkillSpeed Speed { get; init; } = EgoSkillSpeed.Rule;
    public string? Character { get; init; }
    public string? Script { get; init; }
    public string? Description { get; init; }
    public int MaxUsesPerTurn { get; init; } = 1;
    public int MaxUsesPerDuel { get; init; } = 1;
}

public sealed record EgoRelicManifest
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public string Rarity { get; init; } = "rare";
    public string Trigger { get; init; } = "turn_end";
    public int EveryN { get; init; } = 1;
    public string? Script { get; init; }
    public string? Description { get; init; }
}

/// <summary>
/// 序列化内容包（用于 `.erc` 与等构 JSON 之间无损导入导出，含卡片、字段、卡组、规则集、禁限表、技能与肉鸽圣遗物）。
/// </summary>
public sealed record EgoContentBundle
{
    public IReadOnlyList<EgoArchetypeDefinition> Archetypes { get; init; } = [];
    public IReadOnlyList<EgoCardDefinition> Cards { get; init; } = [];
    public IReadOnlyList<EgoDeckManifest> Decks { get; init; } = [];
    public IReadOnlyList<EgoRulesetManifest> Rulesets { get; init; } = [];
    public IReadOnlyList<EgoBanlistManifest> Banlists { get; init; } = [];
    public IReadOnlyList<EgoSkillManifest> Skills { get; init; } = [];
    public IReadOnlyList<EgoRelicManifest> Relics { get; init; } = [];
}

/// <summary>
/// 新一代内容目录：以 <see cref="EgoCardKey"/> 为一等主键，同时维护 <c>WireCode</c> O(1) 反向索引以兼容旧协议。
/// </summary>
public sealed class EgoContentCatalog
{
    private readonly Dictionary<EgoCardKey, EgoCardDefinition> _cardsByKey = [];
    private readonly Dictionary<uint, EgoCardDefinition> _cardsByWireCode = [];
    private readonly Dictionary<string, EgoArchetypeDefinition> _archetypes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, EgoDeckManifest> _decks = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, EgoRulesetManifest> _rulesets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, EgoBanlistManifest> _banlists = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, EgoSkillManifest> _skills = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, EgoRelicManifest> _relics = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<EgoCardKey, EgoCardDefinition> Cards => _cardsByKey;
    public IReadOnlyDictionary<string, EgoArchetypeDefinition> Archetypes => _archetypes;
    public IReadOnlyDictionary<string, EgoDeckManifest> Decks => _decks;
    public IReadOnlyDictionary<string, EgoRulesetManifest> Rulesets => _rulesets;
    public IReadOnlyDictionary<string, EgoBanlistManifest> Banlists => _banlists;
    public IReadOnlyDictionary<string, EgoSkillManifest> Skills => _skills;
    public IReadOnlyDictionary<string, EgoRelicManifest> Relics => _relics;

    public EgoContentCatalog AddCard(EgoCardDefinition card)
    {
        ArgumentNullException.ThrowIfNull(card);
        _cardsByKey[card.Key] = card;
        _cardsByWireCode[card.EffectiveWireCode] = card;
        return this;
    }

    public EgoContentCatalog AddArchetype(EgoArchetypeDefinition archetype)
    {
        ArgumentNullException.ThrowIfNull(archetype);
        _archetypes[archetype.Key] = archetype;
        return this;
    }

    public EgoContentCatalog AddDeck(EgoDeckManifest deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        _decks[deck.Key] = deck;
        return this;
    }

    public EgoContentCatalog AddRuleset(EgoRulesetManifest ruleset)
    {
        ArgumentNullException.ThrowIfNull(ruleset);
        _rulesets[ruleset.Key] = ruleset;
        return this;
    }

    public EgoContentCatalog AddBanlist(EgoBanlistManifest banlist)
    {
        ArgumentNullException.ThrowIfNull(banlist);
        _banlists[banlist.Key] = banlist;
        return this;
    }

    public EgoContentCatalog AddSkill(EgoSkillManifest skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        _skills[skill.Key] = skill;
        return this;
    }

    public EgoContentCatalog AddRelic(EgoRelicManifest relic)
    {
        ArgumentNullException.ThrowIfNull(relic);
        _relics[relic.Key] = relic;
        return this;
    }

    public EgoContentCatalog MergeBundle(EgoContentBundle bundle)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        foreach (EgoArchetypeDefinition a in bundle.Archetypes) AddArchetype(a);
        foreach (EgoCardDefinition c in bundle.Cards) AddCard(c);
        foreach (EgoDeckManifest d in bundle.Decks) AddDeck(d);
        foreach (EgoRulesetManifest r in bundle.Rulesets) AddRuleset(r);
        foreach (EgoBanlistManifest b in bundle.Banlists) AddBanlist(b);
        foreach (EgoSkillManifest s in bundle.Skills) AddSkill(s);
        foreach (EgoRelicManifest rl in bundle.Relics) AddRelic(rl);
        return this;
    }

    public EgoContentBundle ExportBundle() => new()
    {
        Archetypes = [.. _archetypes.Values.OrderBy(static x => x.Key, StringComparer.Ordinal)],
        Cards = [.. _cardsByKey.Values.OrderBy(static x => x.Key)],
        Decks = [.. _decks.Values.OrderBy(static x => x.Key, StringComparer.Ordinal)],
        Rulesets = [.. _rulesets.Values.OrderBy(static x => x.Key, StringComparer.Ordinal)],
        Banlists = [.. _banlists.Values.OrderBy(static x => x.Key, StringComparer.Ordinal)],
        Skills = [.. _skills.Values.OrderBy(static x => x.Key, StringComparer.Ordinal)],
        Relics = [.. _relics.Values.OrderBy(static x => x.Key, StringComparer.Ordinal)]
    };

    public bool TryGetCard(EgoCardKey key, out EgoCardDefinition? card) => _cardsByKey.TryGetValue(key, out card);
    public bool TryGetCardByWireCode(uint wireCode, out EgoCardDefinition? card) => _cardsByWireCode.TryGetValue(wireCode, out card);
    public bool TryGetDeck(string key, out EgoDeckManifest? deck) => _decks.TryGetValue(key, out deck);
    public bool TryGetRuleset(string key, out EgoRulesetManifest? ruleset) => _rulesets.TryGetValue(key, out ruleset);
    public bool TryGetBanlist(string key, out EgoBanlistManifest? banlist) => _banlists.TryGetValue(key, out banlist);
    public bool TryGetSkill(string key, out EgoSkillManifest? skill) => _skills.TryGetValue(key, out skill);
    public bool TryGetRelic(string key, out EgoRelicManifest? relic) => _relics.TryGetValue(key, out relic);

    public EgoCardSearchIndex BuildSearchIndex() => EgoCardSearchIndex.BuildFrom(this);
    public EgoCardSearchResult Search(EgoCardQuery query) => BuildSearchIndex().Search(query);
}
