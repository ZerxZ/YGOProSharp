using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace YGOProSharp.EgoOcg.Formats;

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(EgoContentBundle))]
[JsonSerializable(typeof(EgoCardDefinition))]
[JsonSerializable(typeof(EgoDeckManifest))]
[JsonSerializable(typeof(EgoRulesetManifest))]
[JsonSerializable(typeof(EgoBanlistManifest))]
[JsonSerializable(typeof(EgoArchetypeDefinition))]
public sealed partial class EgoFormatJsonContext : JsonSerializerContext;

/// <summary>
/// 新一代数据格式零反射 JSON 编解码与规范 <c>.erc</c> 文本导出器（独立于外部 EraScript 仓库，CI 下同样可用）。
/// </summary>
public static class EgoFormatCodec
{
    public static string SerializeJson(EgoContentBundle bundle)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        return JsonSerializer.Serialize(bundle, EgoFormatJsonContext.Default.EgoContentBundle);
    }

    public static EgoContentBundle DeserializeJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize(json, EgoFormatJsonContext.Default.EgoContentBundle)
            ?? throw new InvalidDataException("Failed to deserialize EgoContentBundle JSON.");
    }

    /// <summary>
    /// 将任意 <see cref="EgoContentBundle"/> 无损导出为规范可读的 EraScript <c>.erc</c> 声明式文本。
    /// </summary>
    public static string SerializeErc(EgoContentBundle bundle)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        StringBuilder sb = new(4096);
        sb.AppendLine("// Auto-generated EgoOcg v2 content manifest (.erc)");
        sb.AppendLine();

        void Begin(string kind, string key, string name)
        {
            sb.Append(kind).Append('(').Append(Quote(key)).AppendLine(")");
            Text("name", name);
        }

        void Set(string field, string expression) =>
            sb.Append("    set_").Append(field).Append('(').Append(expression).AppendLine(")");

        void Text(string field, string? value)
        {
            if (value is not null) Set(field, Quote(value));
        }

        void Number(string field, long value) => Set(field, value.ToString(CultureInfo.InvariantCulture));

        void Flag(string field, bool? value)
        {
            if (value.HasValue) Set(field, value.Value ? "true" : "false");
        }

        void Strings(string field, IEnumerable<string> values) =>
            Set(field, "[" + string.Join(", ", values.Select(Quote)) + "]");

        void Map<T>(string field, IReadOnlyDictionary<string, T> map, Func<T, string> format)
        {
            var entries = map.OrderBy(static kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => $"{Quote(kv.Key)}: {format(kv.Value)}");
            Set(field, "{ " + string.Join(", ", entries) + " }");
        }

        foreach (EgoArchetypeDefinition a in bundle.Archetypes)
        {
            Begin("archetype", a.Key, a.Name);
            if (a.LegacySetCode.HasValue) Set("legacy_setcode", $"0x{a.LegacySetCode.Value:X4}");
            Text("desc", a.Description);
            sb.AppendLine();
        }

        foreach (EgoCardDefinition c in bundle.Cards)
        {
            Begin("card", c.Key.Value, c.Name);
            if (c.LegacyCode.HasValue) Number("legacy_code", c.LegacyCode.Value);
            Text("kind", c.Kind.ToString().ToLowerInvariant());
            if (c.Subtypes.Count > 0) Strings("subtypes", c.Subtypes.Select(ToSnakeLower));
            if (c.Archetypes.Count > 0) Strings("archetypes", c.Archetypes);
            if (c.Monster is { } m)
            {
                Number("atk", m.Attack);
                Number("def", m.Defense);
                if (m.Level > 0) Number("level", m.Level);
                if (m.Rank > 0) Number("rank", m.Rank);
                if (m.Link > 0) Number("link", m.Link);
                Text("attribute", m.Attribute);
                if (m.Races.Count > 0) Strings("races", m.Races);
                if (m.PendulumLeft > 0) Number("pendulum_left", m.PendulumLeft);
                if (m.PendulumRight > 0) Number("pendulum_right", m.PendulumRight);
                if (m.LinkMarkers.Count > 0) Strings("link_markers", m.LinkMarkers);
            }
            Text("script", c.Script);
            Text("desc", c.Description);
            if (c.Tags.Count > 0) Strings("tags", c.Tags);
            if (c.LocalizedNames is { Count: > 0 }) Map("localized_names", c.LocalizedNames, Quote);
            sb.AppendLine();
        }

        foreach (EgoDeckManifest d in bundle.Decks)
        {
            Begin("deck", d.Key, d.Name);
            Text("format", d.Format);
            Text("author", d.Author);
            if (d.Tags.Count > 0) Strings("tags", d.Tags);
            Strings("main", d.Main.Select(static k => k.Value));
            if (d.Extra.Count > 0) Strings("extra", d.Extra.Select(static k => k.Value));
            if (d.Side.Count > 0) Strings("side", d.Side.Select(static k => k.Value));
            sb.AppendLine();
        }

        foreach (EgoRulesetManifest r in bundle.Rulesets)
        {
            Begin("ruleset", r.Key, r.Name);
            Text("base", r.BasePreset);
            Number("start_lp", r.StartLp);
            Number("start_hand", r.StartHand);
            Number("draw_count", r.DrawCount);
            Flag("three_columns", r.ThreeColumns);
            Flag("unlimited_normal_summons", r.UnlimitedNormalSummons);
            Flag("draw_until_5", r.DrawUntil5);
            if (r.NoHandLimit || !r.HandLimit.HasValue) Flag("no_hand_limit", true);
            else Number("hand_limit", r.HandLimit.Value);
            sb.AppendLine();
        }

        foreach (EgoBanlistManifest b in bundle.Banlists)
        {
            Begin("banlist", b.Key, b.Name);
            Text("effective_date", b.EffectiveDate);
            Number("default_max_copies", b.DefaultMaxCopies);
            if (b.Limits.Count > 0) Map("limits", b.Limits, static v => v.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine();
        }

        foreach (EgoSkillManifest skill in bundle.Skills)
        {
            Begin("skill", skill.Key, skill.Name);
            Text("speed", skill.Speed.ToString().ToLowerInvariant());
            Text("character", skill.Character);
            Number("max_uses_per_turn", skill.MaxUsesPerTurn);
            Number("max_uses_per_duel", skill.MaxUsesPerDuel);
            Text("script", skill.Script);
            Text("desc", skill.Description);
            sb.AppendLine();
        }

        foreach (EgoRelicManifest relic in bundle.Relics)
        {
            Begin("relic", relic.Key, relic.Name);
            Text("rarity", relic.Rarity);
            Text("trigger", relic.Trigger);
            Number("every_n", relic.EveryN);
            Text("script", relic.Script);
            Text("desc", relic.Description);
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static string ToSnakeLower(EgoCardSubtype subtype) => subtype switch
    {
        EgoCardSubtype.QuickPlay => "quick_play",
        EgoCardSubtype.TrapMonster => "trap_monster",
        _ => subtype.ToString().ToLowerInvariant()
    };

    private static string Quote(string value) =>
        "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal) + "\"";
}
