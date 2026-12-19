using YGOProSharp.Contracts.Cards;

namespace YGOProSharp.Data.Catalog;

/// <summary>
/// 面向只读公开卡库检索的展示摘要模型（严格对齐 docs/specs/api-contract.md 的 CardInfo 结构）。
/// </summary>
public sealed record CardSummaryDto(
    uint Code,
    string Name,
    string Type,
    int? Level,
    int? Atk,
    int? Def,
    string Text);

public static class CardDisplayFormatter
{
    private const uint TypeMonster = 0x1u;
    private const uint TypeSpell = 0x2u;
    private const uint TypeTrap = 0x4u;
    private const uint TypeFusion = 0x40u;
    private const uint TypeRitual = 0x80u;
    private const uint TypeSynchro = 0x2000u;
    private const uint TypeXyz = 0x800000u;
    private const uint TypePendulum = 0x1000000u;
    private const uint TypeLink = 0x4000000u;
    private const uint TypeQuickPlay = 0x10000u;
    private const uint TypeContinuous = 0x20000u;
    private const uint TypeEquip = 0x40000u;
    private const uint TypeField = 0x80000u;
    private const uint TypeCounter = 0x100000u;

    public static CardSummaryDto ToSummary(CardDefinition card)
    {
        ArgumentNullException.ThrowIfNull(card);
        bool isMonster = (card.Type & TypeMonster) != 0;
        bool isLink = (card.Type & TypeLink) != 0;

        return new CardSummaryDto(
            Code: card.Code,
            Name: string.IsNullOrWhiteSpace(card.Name) ? $"#{card.Code}" : card.Name,
            Type: FormatTypeLabel(card),
            Level: isMonster ? card.Level : null,
            Atk: isMonster ? card.Attack : null,
            Def: isMonster && !isLink ? card.Defense : null,
            Text: card.Description);
    }

    public static string FormatTypeLabel(CardDefinition card)
    {
        ArgumentNullException.ThrowIfNull(card);
        if ((card.Type & TypeMonster) != 0)
        {
            string attr = FormatAttribute(card.Attribute);
            string race = FormatRace(card.Race);
            string frame = (card.Type & TypeLink) != 0 ? "连接"
                : (card.Type & TypeXyz) != 0 ? "超量"
                : (card.Type & TypeSynchro) != 0 ? "同调"
                : (card.Type & TypeFusion) != 0 ? "融合"
                : (card.Type & TypeRitual) != 0 ? "仪式"
                : (card.Type & TypePendulum) != 0 ? "灵摆"
                : string.Empty;

            return string.IsNullOrEmpty(frame)
                ? $"{attr} · {race}"
                : $"{attr} · {race} · {frame}";
        }

        if ((card.Type & TypeSpell) != 0)
        {
            return (card.Type & TypeQuickPlay) != 0 ? "速攻魔法"
                : (card.Type & TypeContinuous) != 0 ? "永续魔法"
                : (card.Type & TypeEquip) != 0 ? "装备魔法"
                : (card.Type & TypeField) != 0 ? "场地魔法"
                : (card.Type & TypeRitual) != 0 ? "仪式魔法"
                : "通常魔法";
        }

        if ((card.Type & TypeTrap) != 0)
        {
            return (card.Type & TypeCounter) != 0 ? "反击陷阱"
                : (card.Type & TypeContinuous) != 0 ? "永续陷阱"
                : "通常陷阱";
        }

        return "未知类型";
    }

    private static string FormatAttribute(uint attr) => attr switch
    {
        0x01 => "地",
        0x02 => "水",
        0x04 => "炎",
        0x08 => "风",
        0x10 => "光",
        0x20 => "暗",
        0x40 => "神",
        _ => "无属性",
    };

    private static string FormatRace(ulong race) => race switch
    {
        0x1UL => "战士族",
        0x2UL => "魔法师族",
        0x4UL => "天使族",
        0x8UL => "恶魔族",
        0x10UL => "不死族",
        0x20UL => "机械族",
        0x40UL => "水族",
        0x80UL => "炎族",
        0x100UL => "岩石族",
        0x200UL => "鸟兽族",
        0x400UL => "植物族",
        0x800UL => "昆虫族",
        0x1000UL => "雷族",
        0x2000UL => "龙族",
        0x4000UL => "兽族",
        0x8000UL => "兽战士族",
        0x10000UL => "恐龙族",
        0x20000UL => "鱼族",
        0x40000UL => "海龙族",
        0x80000UL => "爬虫类族",
        0x100000UL => "念动力族",
        0x200000UL => "幻神兽族",
        0x400000UL => "创造神族",
        0x800000UL => "幻龙族",
        0x1000000UL => "电子界族",
        0x2000000UL => "幻想魔族",
        _ => "扩展种族",
    };
}
