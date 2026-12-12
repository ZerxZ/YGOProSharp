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
/// 组合式技能蓝图，复用 <see cref="IEgoCardCondition"/> 与 <see cref="IEgoCardAction"/>。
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
        if (Definition.MaxUsesPerDuel > 0 && UsesThisDuel >= Definition.MaxUsesPerDuel)
            return false;

        EgoEffectContext ctx = CreateContext(duel);
        for (int i = 0; i < Definition.Conditions.Count; i++)
        {
            if (!Definition.Conditions[i].Evaluate(ctx))
                return false;
        }
        return true;
    }

    internal EgoEffectContext CreateContext(EgoDuel duel) => new()
    {
        Duel = duel,
        Effect = CarrierEffect,
        Handler = CarrierCard,
        TriggerPlayer = Player
    };
}
