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

        foreach (EgoArchetypeDefinition a in bundle.Archetypes)
        {
            sb.Append("archetype ").Append(Quote(a.Key)).AppendLine(" {");
            sb.Append("    name: ").Append(Quote(a.Name)).AppendLine(",");
            if (a.LegacySetCode.HasValue)
                sb.Append("    legacy_setcode: 0x").Append(a.LegacySetCode.Value.ToString("X4", CultureInfo.InvariantCulture)).AppendLine(",");
            if (!string.IsNullOrWhiteSpace(a.Description))
                sb.Append("    desc: ").Append(Quote(a.Description)).AppendLine(",");
            sb.AppendLine("}");
            sb.AppendLine();
        }

        foreach (EgoCardDefinition c in bundle.Cards)
        {
            sb.Append("card ").Append(Quote(c.Key.Value)).AppendLine(" {");
            if (c.LegacyCode.HasValue)
                sb.Append("    legacy_code: ").Append(c.LegacyCode.Value).AppendLine(",");
            sb.Append("    name: ").Append(Quote(c.Name)).AppendLine(",");
            sb.Append("    kind: ").Append(Quote(c.Kind.ToString().ToLowerInvariant())).AppendLine(",");
            if (c.Subtypes.Count > 0)
                sb.Append("    subtypes: ").Append(FormatStringArray(c.Subtypes.Select(ToSnakeLower))).AppendLine(",");
            if (c.Archetypes.Count > 0)
                sb.Append("    archetypes: ").Append(FormatStringArray(c.Archetypes)).AppendLine(",");
            if (c.Monster is { } m)
            {
                sb.Append("    atk: ").Append(m.Attack).AppendLine(",");
                sb.Append("    def: ").Append(m.Defense).AppendLine(",");
                if (m.Level > 0) sb.Append("    level: ").Append(m.Level).AppendLine(",");
                if (m.Rank > 0) sb.Append("    rank: ").Append(m.Rank).AppendLine(",");
                if (m.Link > 0) sb.Append("    link: ").Append(m.Link).AppendLine(",");
                sb.Append("    attribute: ").Append(Quote(m.Attribute)).AppendLine(",");
                if (m.Races.Count > 0)
                    sb.Append("    races: ").Append(FormatStringArray(m.Races)).AppendLine(",");
            }
            if (!string.IsNullOrWhiteSpace(c.Script))
                sb.Append("    script: ").Append(Quote(c.Script)).AppendLine(",");
            if (!string.IsNullOrWhiteSpace(c.Description))
                sb.Append("    desc: ").Append(Quote(c.Description)).AppendLine(",");
            if (c.Tags.Count > 0)
                sb.Append("    tags: ").Append(FormatStringArray(c.Tags)).AppendLine(",");
            sb.AppendLine("}");
            sb.AppendLine();
        }

        foreach (EgoDeckManifest d in bundle.Decks)
        {
            sb.Append("deck ").Append(Quote(d.Key)).AppendLine(" {");
            sb.Append("    name: ").Append(Quote(d.Name)).AppendLine(",");
            sb.Append("    format: ").Append(Quote(d.Format)).AppendLine(",");
            if (!string.IsNullOrWhiteSpace(d.Author))
                sb.Append("    author: ").Append(Quote(d.Author)).AppendLine(",");
            if (d.Tags.Count > 0)
                sb.Append("    tags: ").Append(FormatStringArray(d.Tags)).AppendLine(",");
            sb.Append("    main: ").Append(FormatStringArray(d.Main.Select(static k => k.Value))).AppendLine(",");
            if (d.Extra.Count > 0)
                sb.Append("    extra: ").Append(FormatStringArray(d.Extra.Select(static k => k.Value))).AppendLine(",");
            if (d.Side.Count > 0)
                sb.Append("    side: ").Append(FormatStringArray(d.Side.Select(static k => k.Value))).AppendLine(",");
            sb.AppendLine("}");
            sb.AppendLine();
        }

        foreach (EgoRulesetManifest r in bundle.Rulesets)
        {
            sb.Append("ruleset ").Append(Quote(r.Key)).AppendLine(" {");
            sb.Append("    name: ").Append(Quote(r.Name)).AppendLine(",");
            sb.Append("    base: ").Append(Quote(r.BasePreset)).AppendLine(",");
            sb.Append("    start_lp: ").Append(r.StartLp).AppendLine(",");
            sb.Append("    start_hand: ").Append(r.StartHand).AppendLine(",");
            sb.Append("    draw_count: ").Append(r.DrawCount).AppendLine(",");
            if (r.ThreeColumns.HasValue)
                sb.Append("    three_columns: ").Append(r.ThreeColumns.Value ? "true" : "false").AppendLine(",");
            if (r.UnlimitedNormalSummons.HasValue)
                sb.Append("    unlimited_normal_summons: ").Append(r.UnlimitedNormalSummons.Value ? "true" : "false").AppendLine(",");
            if (r.DrawUntil5.HasValue)
                sb.Append("    draw_until_5: ").Append(r.DrawUntil5.Value ? "true" : "false").AppendLine(",");
            if (r.NoHandLimit || !r.HandLimit.HasValue)
                sb.AppendLine("    no_hand_limit: true,");
            else
                sb.Append("    hand_limit: ").Append(r.HandLimit.Value).AppendLine(",");
            sb.AppendLine("}");
            sb.AppendLine();
        }

        foreach (EgoBanlistManifest b in bundle.Banlists)
        {
            sb.Append("banlist ").Append(Quote(b.Key)).AppendLine(" {");
            sb.Append("    name: ").Append(Quote(b.Name)).AppendLine(",");
            if (!string.IsNullOrWhiteSpace(b.EffectiveDate))
                sb.Append("    effective_date: ").Append(Quote(b.EffectiveDate)).AppendLine(",");
            sb.Append("    default_max_copies: ").Append(b.DefaultMaxCopies).AppendLine(",");
            if (b.Limits.Count > 0)
            {
                sb.AppendLine("    limits: {");
                foreach ((string k, int v) in b.Limits.OrderBy(static kv => kv.Key, StringComparer.Ordinal))
                    sb.Append("        ").Append(Quote(k)).Append(": ").Append(v).AppendLine(",");
                sb.AppendLine("    },");
            }
            sb.AppendLine("}");
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static string FormatStringArray(IEnumerable<string> values) =>
        "[" + string.Join(", ", values.Select(Quote)) + "]";

    private static string ToSnakeLower(EgoCardSubtype subtype) => subtype switch
    {
        EgoCardSubtype.QuickPlay => "quick_play",
        EgoCardSubtype.TrapMonster => "trap_monster",
        _ => subtype.ToString().ToLowerInvariant()
    };

    private static string Quote(string value) =>
        "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
}
