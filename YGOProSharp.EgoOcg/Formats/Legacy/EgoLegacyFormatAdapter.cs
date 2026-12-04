using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Formats.Legacy;

/// <summary>
/// 边缘兼容适配器：无损桥接旧生态 <c>cards.cdb</c>（<see cref="OcgCardData"/>）与 <c>.ydk</c> 卡组文本，
/// 将所有历史位掩码与注释语法隔离在边界之外，不污染新一代 <see cref="EgoCardDefinition"/> / <see cref="EgoDeckManifest"/> 模型。
/// </summary>
public static class EgoLegacyFormatAdapter
{
    private static readonly FrozenDictionary<EgoCardSubtype, CardType> SubtypeToCardType = new Dictionary<EgoCardSubtype, CardType>
    {
        [EgoCardSubtype.Normal] = CardType.Normal,
        [EgoCardSubtype.Effect] = CardType.Effect,
        [EgoCardSubtype.Fusion] = CardType.Fusion,
        [EgoCardSubtype.Ritual] = CardType.Ritual,
        [EgoCardSubtype.Synchro] = CardType.Synchro,
        [EgoCardSubtype.Xyz] = CardType.Xyz,
        [EgoCardSubtype.Pendulum] = CardType.Pendulum,
        [EgoCardSubtype.Link] = CardType.Link,
        [EgoCardSubtype.QuickPlay] = CardType.QuickPlay,
        [EgoCardSubtype.Continuous] = CardType.Continuous,
        [EgoCardSubtype.Equip] = CardType.Equip,
        [EgoCardSubtype.Field] = CardType.Field,
        [EgoCardSubtype.Counter] = CardType.Counter,
        [EgoCardSubtype.Flip] = CardType.Flip,
        [EgoCardSubtype.Tuner] = CardType.Tuner,
        [EgoCardSubtype.Token] = CardType.Token,
        [EgoCardSubtype.Spirit] = CardType.Spirit,
        [EgoCardSubtype.Union] = CardType.Union,
        [EgoCardSubtype.Gemini] = CardType.Dual,
        [EgoCardSubtype.TrapMonster] = CardType.TrapMonster
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<string, CardAttribute> NameToAttribute =
        Enum.GetValues<CardAttribute>()
            .ToFrozenDictionary(static a => a.ToString(), static a => a, StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenDictionary<string, EgoRace> NameToRace =
        Enum.GetValues<EgoRace>()
            .Where(static r => r != EgoRace.None)
            .ToFrozenDictionary(static r => r.ToString(), static r => r, StringComparer.OrdinalIgnoreCase);

    public static EgoCardData ToEgoCardData(EgoCardDefinition def, EgoContentCatalog? catalog = null)
    {
        ArgumentNullException.ThrowIfNull(def);

        uint type = def.Kind switch
        {
            EgoCardKind.Spell => (uint)CardType.Spell,
            EgoCardKind.Trap => (uint)CardType.Trap,
            _ => (uint)CardType.Monster
        };

        foreach (EgoCardSubtype st in def.Subtypes)
        {
            if (SubtypeToCardType.TryGetValue(st, out CardType ct))
                type |= (uint)ct;
        }

        List<ushort> setCodes = [];
        if (catalog is not null)
        {
            foreach (string archKey in def.Archetypes)
            {
                if (catalog.Archetypes.TryGetValue(archKey, out EgoArchetypeDefinition? arch) && arch.LegacySetCode is ushort sc)
                    setCodes.Add(sc);
            }
        }

        EgoMonsterStats? m = def.Monster;
        uint attribute = m is not null && NameToAttribute.TryGetValue(m.Attribute, out CardAttribute attr)
            ? (uint)attr
            : 0U;

        EgoRace race = EgoRace.None;
        if (m is not null)
        {
            foreach (string raceName in m.Races)
            {
                string compact = raceName.Replace("_", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
                if (NameToRace.TryGetValue(compact, out EgoRace parsed))
                    race |= parsed;
            }
        }

        uint levelOrRankOrLink = m is null
            ? 0U
            : (m.Link > 0 ? m.Link : (m.Rank > 0 ? m.Rank : m.Level));

        return new EgoCardData
        {
            Code = def.EffectiveWireCode,
            Type = type,
            Level = levelOrRankOrLink,
            Attribute = attribute,
            Race = race,
            Attack = m?.Attack ?? 0,
            Defense = m?.Defense ?? 0,
            LScale = m?.PendulumLeft ?? 0U,
            RScale = m?.PendulumRight ?? 0U,
            SetCodes = [.. setCodes]
        };
    }

    public static EgoCardDefinition FromOcgCardData(in OcgCardData nativeData, string? name = null) =>
        FromEgoCardData(EgoCardData.FromOcgCardData(in nativeData), name);

    public static EgoCardDefinition FromEgoCardData(EgoCardData data, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(data);

        EgoCardKind kind = (data.Type & (uint)CardType.Spell) != 0
            ? EgoCardKind.Spell
            : ((data.Type & (uint)CardType.Trap) != 0 ? EgoCardKind.Trap : EgoCardKind.Monster);

        List<EgoCardSubtype> subtypes = [];
        foreach ((EgoCardSubtype sub, CardType ct) in SubtypeToCardType)
        {
            if ((data.Type & (uint)ct) != 0)
                subtypes.Add(sub);
        }

        EgoMonsterStats? monster = null;
        if (kind == EgoCardKind.Monster)
        {
            string attrName = Enum.IsDefined((CardAttribute)data.Attribute)
                ? ((CardAttribute)data.Attribute).ToString().ToLowerInvariant()
                : "light";

            List<string> races = [];
            foreach ((string raceName, EgoRace flag) in NameToRace)
            {
                if ((data.Race & flag) != 0)
                    races.Add(raceName.ToLowerInvariant());
            }

            bool isXyz = subtypes.Contains(EgoCardSubtype.Xyz);
            bool isLink = subtypes.Contains(EgoCardSubtype.Link);
            uint rawLv = data.Level & 0xFFU;

            monster = new EgoMonsterStats
            {
                Attack = data.Attack,
                Defense = data.Defense,
                Level = (!isXyz && !isLink) ? rawLv : 0U,
                Rank = isXyz ? rawLv : 0U,
                Link = isLink ? rawLv : 0U,
                Attribute = attrName,
                Races = races.Count > 0 ? races : ["warrior"],
                PendulumLeft = data.LScale,
                PendulumRight = data.RScale
            };
        }

        List<string> archetypes = [];
        foreach (ushort sc in data.SetCodes)
            archetypes.Add($"legacy_set:0x{sc:X4}");

        return new EgoCardDefinition
        {
            Key = EgoCardKey.FromLegacyCode(data.Code),
            LegacyCode = data.Code,
            Name = string.IsNullOrWhiteSpace(name) ? $"Card {data.Code}" : name,
            Kind = kind,
            Subtypes = subtypes,
            Archetypes = archetypes,
            Monster = monster
        };
    }

    public static EgoDeckManifest ParseYdk(
        string ydkText,
        EgoContentCatalog? catalog = null,
        string key = "imported_ydk",
        string name = "Imported YDK Deck",
        string format = "mr5")
    {
        ArgumentNullException.ThrowIfNull(ydkText);

        List<EgoCardKey> main = [];
        List<EgoCardKey> extra = [];
        List<EgoCardKey> side = [];
        int section = 0; // 0=main, 1=extra, 2=side

        using StringReader reader = new(ydkText);
        while (reader.ReadLine() is { } rawLine)
        {
            string line = rawLine.Trim();
            if (line.Length == 0) continue;
            if (line.Equals("#main", StringComparison.OrdinalIgnoreCase)) { section = 0; continue; }
            if (line.Equals("#extra", StringComparison.OrdinalIgnoreCase)) { section = 1; continue; }
            if (line.Equals("!side", StringComparison.OrdinalIgnoreCase) || line.Equals("#side", StringComparison.OrdinalIgnoreCase)) { section = 2; continue; }
            if (line[0] is '#' or '!') continue;

            if (!uint.TryParse(line, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint code) || code == 0)
                continue;

            EgoCardKey resolvedKey = catalog is not null && catalog.TryGetCardByWireCode(code, out EgoCardDefinition? def) && def is not null
                ? def.Key
                : EgoCardKey.FromLegacyCode(code);

            switch (section)
            {
                case 0: main.Add(resolvedKey); break;
                case 1: extra.Add(resolvedKey); break;
                default: side.Add(resolvedKey); break;
            }
        }

        return new EgoDeckManifest
        {
            Key = key,
            Name = name,
            Format = format,
            Main = main,
            Extra = extra,
            Side = side
        };
    }

    public static string ToYdk(EgoDeckManifest deck, EgoContentCatalog? catalog = null)
    {
        ArgumentNullException.ThrowIfNull(deck);
        StringBuilder sb = new(512);
        sb.Append("#created by YGOProSharp.EgoOcg (deck: ").Append(deck.Key).AppendLine(")");
        sb.AppendLine("#main");
        foreach (EgoCardKey key in deck.Main)
            sb.AppendLine(ResolveWireCode(key, catalog).ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("#extra");
        foreach (EgoCardKey key in deck.Extra)
            sb.AppendLine(ResolveWireCode(key, catalog).ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("!side");
        foreach (EgoCardKey key in deck.Side)
            sb.AppendLine(ResolveWireCode(key, catalog).ToString(CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    private static uint ResolveWireCode(EgoCardKey key, EgoContentCatalog? catalog)
    {
        if (catalog is not null && catalog.TryGetCard(key, out EgoCardDefinition? def) && def is not null)
            return def.EffectiveWireCode;
        return key.ComputeSyntheticWireCode();
    }
}
