using System.Text.Json.Serialization;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Formats;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// Ego 专属技能发动速度模型：
/// - <see cref="Rule"/>：规则级四速（类似 Duel Links / Speed Duel 技能，不入连锁、不可被康、不可被对方连锁响应）；
/// - <see cref="Chain"/>：入连锁技能（作为一速/二速效果进入标准连锁栈）。
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<EgoSkillSpeed>))]
public enum EgoSkillSpeed
{
    Rule = 0,
    Chain = 1
}

/// <summary>
/// 组合式技能蓝图定义（专属于 EgoOcg 扩展层，不污染传统卡片区，但 100% 复用 <see cref="IEgoCardCondition"/> 与 <see cref="IEgoCardAction"/> 积木）。
/// </summary>
public sealed class EgoSkillDefinition
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public string? Character { get; init; }
    public string? Description { get; init; }
    public EgoSkillSpeed Speed { get; init; } = EgoSkillSpeed.Rule;
    public int MaxUsesPerTurn { get; init; } = 1;
    public int MaxUsesPerDuel { get; init; } = 1;

    /// <summary>开局抽完起始手牌后、第 1 回合开始前自动执行的规则开场动作（如铺场地、印卡入额外、设初始 LP）。</summary>
    public List<IEgoCardAction> OpeningActions { get; init; } = [];

    /// <summary>主要阶段主动发动该技能所需满足的条件积木列表。</summary>
    public List<IEgoCardCondition> Conditions { get; init; } = [];

    /// <summary>发动该技能时预先支付的代价积木列表。</summary>
    public List<IEgoCardAction> CostActions { get; init; } = [];

    /// <summary>技能结算执行的动作积木流水线。</summary>
    public List<IEgoCardAction> Actions { get; init; } = [];

    public uint WireHintCode => new EgoCardKey(Key.Contains(':', StringComparison.Ordinal) ? Key : $"skill:{Key}").ComputeSyntheticWireCode();
}

/// <summary>
/// 玩家在单局决斗中装备的技能运行时实例。
/// </summary>
public sealed class EgoSkillInstance(int player, EgoSkillDefinition definition, EgoCard carrierCard, EgoEffect carrierEffect)
{
    public int Player { get; } = player;
    public EgoSkillDefinition Definition { get; } = definition;
    public EgoCard CarrierCard { get; } = carrierCard;
    public EgoEffect CarrierEffect { get; } = carrierEffect;
    public int UsesThisTurn { get; internal set; }
    public int UsesThisDuel { get; internal set; }
    public bool IsOpeningApplied { get; internal set; }

    public bool HasActiveMainPhaseAction => Definition.Actions.Count > 0 || Definition.CostActions.Count > 0;

    public bool CanActivateInMainPhase(EgoDuel duel)
    {
        if (!HasActiveMainPhaseAction)
            return false;
        if (Definition.MaxUsesPerTurn > 0 && UsesThisTurn >= Definition.MaxUsesPerTurn)
            return false;
        if (Definition.MaxUsesPerDuel > 0 && UsesUsesExceededDuelLimit())
            return false;

        EgoEffectContext ctx = CreateContext(duel);
        for (int i = 0; i < Definition.Conditions.Count; i++)
        {
            if (!Definition.Conditions[i].Evaluate(ctx))
                return false;
        }
        return true;
    }

    private bool UsesUsesExceededDuelLimit() => UsesThisDuel >= Definition.MaxUsesPerDuel;

    internal EgoEffectContext CreateContext(EgoDuel duel) => new()
    {
        Duel = duel,
        Effect = CarrierEffect,
        Handler = CarrierCard,
        TriggerPlayer = Player
    };
}

/// <summary>
/// 肉鸽（Roguelike）单卡永久/局内改造印记（Stamp）：
/// 只作用于被盖印的那一张具体 <see cref="EgoCard"/> 实例（独立克隆 <see cref="EgoCardData"/>），
/// 绝不污染卡组内其它同名卡副本！
/// </summary>
public sealed class EgoCardStamp
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public string? Badge { get; init; }
    public string? Description { get; init; }
    public int AttackDelta { get; init; }
    public int DefenseDelta { get; init; }
    public int LevelDelta { get; init; }
    public CardType AddedTypes { get; init; }
    public CardAttribute? OverrideAttribute { get; init; }
    public EgoRace AddedRaces { get; init; }
    public List<ushort> AddedSetCodes { get; init; } = [];
    public List<EgoEffectCode> GrantedKeywords { get; init; } = [];
    public List<EgoEffectBlueprint> AddedEffects { get; init; } = [];
}

/// <summary>
/// 肉鸽（Roguelike）局外/局内圣遗物（Relic / Blessing）定义：
/// 不占用怪兽区与魔陷区，监听规则事件总线 <see cref="EgoEffectCode"/> 自动触发组合动作，并支持跨回合持久计数器。
/// </summary>
public sealed class EgoRelicDefinition
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public string Rarity { get; init; } = "rare";
    public string? Description { get; init; }
    public EgoEffectCode TriggerEvent { get; init; } = EgoEffectCode.EventTurnEnd;
    public bool OnlyOwnerEvent { get; init; } = true;
    public int EveryNTriggers { get; init; } = 1;
    public int MaxTriggersPerTurn { get; init; }
    public List<IEgoCardCondition> Conditions { get; init; } = [];
    public List<IEgoCardAction> Actions { get; init; } = [];

    public uint WireHintCode => new EgoCardKey(Key.Contains(':', StringComparison.Ordinal) ? Key : $"relic:{Key}").ComputeSyntheticWireCode();
}

/// <summary>
/// 玩家持有的肉鸽圣遗物运行时实例（含持久计数器状态）。
/// </summary>
public sealed class EgoRelicInstance(int player, EgoRelicDefinition definition, EgoCard carrierCard, EgoEffect carrierEffect)
{
    public int Player { get; } = player;
    public EgoRelicDefinition Definition { get; } = definition;
    public EgoCard CarrierCard { get; } = carrierCard;
    public EgoEffect CarrierEffect { get; } = carrierEffect;
    public int ProgressCounter { get; internal set; }
    public int TriggersThisTurn { get; internal set; }
    public int TotalTriggers { get; internal set; }
    public Dictionary<string, int> Counters { get; } = new(StringComparer.OrdinalIgnoreCase);

    internal EgoEffectContext CreateContext(EgoDuel duel, EgoCard? subjectCard = null, EgoReason reason = EgoReason.None) => new()
    {
        Duel = duel,
        Effect = CarrierEffect,
        Handler = CarrierCard,
        TriggerPlayer = Player,
        EventGroup = subjectCard is not null ? new EgoGroup([subjectCard]) : null,
        EventPlayer = Player,
        Reason = reason,
        ReasonPlayer = Player
    };
}
