using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

[Flags]
[EgoLuaConstantGroup("Scope", "SCOPE_", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego)]
public enum EgoCardScope : uint
{
    Ocg = 0x1,
    Tcg = 0x2,
    Anime = 0x4,
    Illegal = 0x8,
    VideoGame = 0x10,
    Custom = 0x20,
    Speed = 0x40,
    Prerelease = 0x100,
    Rush = 0x200,
    Legend = 0x400,
    Hidden = 0x1000,
    Zcg = 0x2000,
    OcgTcg = Ocg | Tcg,
    Official = OcgTcg | Prerelease
}

/// <summary>KCG 的卡片数据项编号，区别于对局查询包的 QUERY_* 位掩码。</summary>
[EgoLuaConstantGroup("CardData", "CARDDATA_", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego)]
public enum EgoCardDataField
{
    Piccode = 1,
    Alias = 2,
    Setcode = 3,
    Type = 4,
    Level = 5,
    Attribute = 6,
    Race = 7,
    Attack = 8,
    Defense = 9,
    Lscale = 10,
    Rscale = 11,
    LinkMarker = 12
}

public sealed partial class EgoLuaBridge
{
    // EDO 和 KCG 以卡密查询的是卡库原始数据，场上单卡的改写不能污染这些值。
    internal EgoCardData? ResolveCardData(object? source)
    {
        if (source is EgoCard card)
            return card.Data;
        if (source is not (uint or int or long or ulong or double or float))
            return null;
        uint code = ToUInt32Unchecked(source);
        return code != 0 && _duel.TryReadCardData(code) is { Code: not 0 } data ? data : null;
    }

    internal static long ReadCardField(EgoCardData data, EgoCardDataField field) => field switch
    {
        EgoCardDataField.Piccode => data.PicCode,
        EgoCardDataField.Alias => data.Alias,
        EgoCardDataField.Setcode => data.SetCodes.Length == 0 ? 0 : data.SetCodes[0],
        EgoCardDataField.Type => data.Type,
        EgoCardDataField.Level => data.SignedLevel,
        EgoCardDataField.Attribute => data.Attribute,
        EgoCardDataField.Race => unchecked((long)data.Race),
        EgoCardDataField.Attack => data.Attack,
        EgoCardDataField.Defense => data.Defense,
        EgoCardDataField.Lscale => data.LScale,
        EgoCardDataField.Rscale => data.RScale,
        EgoCardDataField.LinkMarker => data.LinkMarker,
        _ => 0
    };

    [EgoLuaMethod("Duel", "ReadCard", Summary = "按卡密或卡片实例读取 CARDDATA_* 数据，Lua 支持多个字段", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego)]
    public long DuelReadCard(object source, EgoCardDataField field) =>
        ResolveCardData(source) is { } data ? ReadCardField(data, field) : 0;

    [EgoLuaMethod("Duel", "GetCardAliasFromCode", Summary = "从卡库读取别名", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public uint DuelGetCardAliasFromCode(uint code) => ResolveCardData(code)?.Alias ?? 0;

    [EgoLuaMethod("Duel", "GetCardTypeFromCode", Summary = "从卡库读取类型", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public uint DuelGetCardTypeFromCode(uint code) => ResolveCardData(code)?.Type ?? 0;

    [EgoLuaMethod("Duel", "GetCardLevelFromCode", Summary = "从卡库读取等级、阶级或连接数", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public int DuelGetCardLevelFromCode(uint code) => ResolveCardData(code)?.SignedLevel ?? 0;

    [EgoLuaMethod("Duel", "GetCardAttributeFromCode", Summary = "从卡库读取属性", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public uint DuelGetCardAttributeFromCode(uint code) => ResolveCardData(code)?.Attribute ?? 0;

    [EgoLuaMethod("Duel", "GetCardRaceFromCode", Summary = "从卡库读取 64 位种族位掩码", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public ulong DuelGetCardRaceFromCode(uint code) => (ulong)(ResolveCardData(code)?.Race ?? 0);

    [EgoLuaMethod("Duel", "GetCardAttackFromCode", Summary = "从卡库读取攻击力", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public int DuelGetCardAttackFromCode(uint code) => ResolveCardData(code)?.Attack ?? 0;

    [EgoLuaMethod("Duel", "GetCardDefenseFromCode", Summary = "从卡库读取守备力", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public int DuelGetCardDefenseFromCode(uint code) => ResolveCardData(code)?.Defense ?? 0;

    [EgoLuaMethod("Duel", "GetCardLscaleFromCode", Summary = "从卡库读取左刻度", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public uint DuelGetCardLscaleFromCode(uint code) => ResolveCardData(code)?.LScale ?? 0;

    [EgoLuaMethod("Duel", "GetCardRscaleFromCode", Summary = "从卡库读取右刻度", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public uint DuelGetCardRscaleFromCode(uint code) => ResolveCardData(code)?.RScale ?? 0;

    [EgoLuaMethod("Duel", "GetCardLinkMarkerFromCode", Summary = "从卡库读取连接箭头", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public uint DuelGetCardLinkMarkerFromCode(uint code) => ResolveCardData(code)?.LinkMarker ?? 0;

    [EgoLuaMethod("Duel", "GetMasterRule", Summary = "获取当前对局的大师规则版本", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego)]
    public int DuelGetMasterRule() => _duel.MasterRule;

    [EgoLuaMethod("Duel", "GetCardsInZone", Summary = "按相对玩家的 32 位格位掩码获取双方场上的卡片", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego)]
    public EgoGroup? DuelGetCardsInZone(int player, uint zone)
    {
        if ((uint)player > 1)
            return null;
        EgoGroup group = new();
        for (int bit = 0; bit < 32; bit++)
        {
            if ((zone & (1U << bit)) == 0)
                continue;
            int controller = bit < 16 ? player : 1 - player;
            CardLocation location = (bit & 8) == 0 ? CardLocation.MonsterZone : CardLocation.SpellZone;
            if (_duel.GetFieldCard(controller, location, bit & 7) is { } card)
                group.AddCard(card);
        }
        return group;
    }

    [EgoLuaMethod("Duel", "GetRandomGroup", Summary = "按类型、属性、种族、卡池和字段筛选卡库，Lua 返回随机卡密序列", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego)]
    public uint[] DuelGetRandomGroup(int player, int count, uint type = 0, uint attribute = 0, ulong race = 0,
        uint ot = 0, object? setcode = null, bool includeExtra = true, bool ignoreToken = true)
    {
        if ((uint)player > 1 || count <= 0)
            return [];
        count = Math.Min(50, count);
        uint[] sets = setcode switch
        {
            uint[] ids => ids,
            null => [],
            _ => [ToUInt32Unchecked(setcode)]
        };
        List<uint> candidates = [];
        foreach (uint code in _duel.EnumerateCardCodes())
        {
            if (ResolveCardData(code) is not { } data ||
                (type != 0 && (data.Type & type) == 0) ||
                (attribute != 0 && (data.Attribute & attribute) == 0) ||
                (race != 0 && ((ulong)data.Race & race) == 0) ||
                (ot != 0 && (data.Ot & ot) == 0) ||
                (ignoreToken && (data.Type & (uint)CardType.Token) != 0) ||
                (!includeExtra && (data.Type & (uint)(CardType.Xyz | CardType.Synchro | CardType.Fusion | CardType.Link)) != 0) ||
                (sets.Length != 0 && !sets.Any(id => id == 0 || data.IsSetCode(id))))
                continue;
            candidates.Add(code);
        }

        // 同名卡达到上限后移出候选池，保证小卡池和无匹配时也能终止。
        List<uint> result = new(count);
        Dictionary<uint, int> copies = [];
        while (result.Count < count && candidates.Count > 0)
        {
            int index = _duel.Rng.NextRange(0, candidates.Count - 1);
            uint code = candidates[index];
            result.Add(code);
            copies[code] = copies.GetValueOrDefault(code) + 1;
            if (copies[code] >= 3)
                candidates.RemoveAt(index);
        }
        return [.. result];
    }
}
