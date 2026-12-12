using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Formats;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.EgoOcg.Engine;

public sealed partial class EgoDuel
{
    // ==================== Ego 专属：技能（Skill）系统 ====================

    /// <summary>
    /// 为指定玩家装备一个组合式技能（支持 <see cref="EgoSkillSpeed.Rule"/> 规则级四速不入连锁技能与 <see cref="EgoSkillSpeed.Chain"/> 入连锁技能）。
    /// </summary>
    public EgoSkillInstance RegisterSkill(int player, EgoSkillDefinition definition)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(definition);
        EgoPlayerField field = GetPlayerField(player);

        EgoCard carrier = CreateOffBoardCarrier(player, definition.WireHintCode, definition.Name);
        EgoEffect eff = CreateEffect(carrier);
        eff.Type = EgoEffectType.Ignition;
        eff.Range = carrier.Location;
        eff.Description = definition.WireHintCode;
        if (definition.Conditions.Count > 0)
            eff.Condition = ctx => definition.Conditions.All(c => c.Evaluate(ctx));
        if (definition.CostActions.Count > 0)
            eff.Cost = ctx => definition.CostActions.All(a => a.Execute(ctx));
        if (definition.Actions.Count > 0)
        {
            eff.Operation = ctx =>
            {
                for (int i = 0; i < definition.Actions.Count && !IsEnded; i++)
                    definition.Actions[i].Execute(ctx);
            };
        }

        EgoSkillInstance instance = new(player, definition, carrier, eff);
        field.Skills.Add(instance);
        return instance;
    }

    public List<EgoSkillInstance> CollectActivatableSkills(int player)
    {
        List<EgoSkillInstance> result = [];
        EgoPlayerField field = GetPlayerField(player);
        for (int i = 0; i < field.Skills.Count; i++)
        {
            EgoSkillInstance skill = field.Skills[i];
            if (!skill.CanActivateInMainPhase(this))
                continue;
            if (!AreCostActionsFeasible(skill.CreateContext(this), skill.Definition.CostActions))
                continue;
            result.Add(skill);
        }
        return result;
    }

    /// <summary>
    /// 主动发动指定技能：
    /// - 若为 <see cref="EgoSkillSpeed.Rule"/>，立即在连锁栈外结算（不可被康、不可连锁响应）；
    /// - 若为 <see cref="EgoSkillSpeed.Chain"/>，进入标准连锁栈等待双方响应。
    /// </summary>
    public bool ActivateSkill(int player, EgoSkillInstance skill, EgoPendingPrompt? fallbackPrompt = null)
    {
        ArgumentNullException.ThrowIfNull(skill);
        if (skill.Player != player || !skill.CanActivateInMainPhase(this))
        {
            if (fallbackPrompt is not null)
                RejectAndRetry(fallbackPrompt);
            return false;
        }

        EgoEffectContext ctx = skill.CreateContext(this);
        if (!AreCostActionsFeasible(ctx, skill.Definition.CostActions))
        {
            if (fallbackPrompt is not null)
                RejectAndRetry(fallbackPrompt);
            return false;
        }

        skill.UsesThisTurn++;
        skill.UsesThisDuel++;

        if (skill.Definition.Speed == EgoSkillSpeed.Chain)
        {
            void BeginSkill()
            {
                EmitEvent(new EgoSkillActivatedEvent(player, skill.Definition.Key, skill.Definition.Name, EgoSkillSpeed.Chain, skill.Definition.WireHintCode));
                Chains.BeginActivateEffect(skill.CarrierEffect, player, EgoChainContinuation.IdleMainPhase, fallbackPrompt);
            }
            if (fallbackPrompt is not null)
            {
                BeginSkill();
                return true;
            }
            if (RunOrReserveAction(BeginSkill))
                return true;
            skill.UsesThisTurn--;
            skill.UsesThisDuel--;
            return false;
        }

        // Rule 级四速技能：先支付代价，发射技能事件，再直接结算动作流水线（不进入连锁栈）
        for (int i = 0; i < skill.Definition.CostActions.Count && !IsEnded; i++)
        {
            if (!skill.Definition.CostActions[i].Execute(ctx))
                return false;
        }

        EmitEvent(new EgoSkillActivatedEvent(player, skill.Definition.Key, skill.Definition.Name, EgoSkillSpeed.Rule, skill.Definition.WireHintCode));
        for (int i = 0; i < skill.Definition.Actions.Count && !IsEnded; i++)
            skill.Definition.Actions[i].Execute(ctx);

        return true;
    }

    private void ExecuteOpeningSkills()
    {
        for (int p = 0; p < 2 && !IsEnded; p++)
        {
            EgoPlayerField field = Players[p];
            for (int i = 0; i < field.Skills.Count && !IsEnded; i++)
            {
                EgoSkillInstance skill = field.Skills[i];
                if (skill.IsOpeningApplied || skill.Definition.OpeningActions.Count == 0)
                    continue;

                skill.IsOpeningApplied = true;
                EmitEvent(new EgoSkillActivatedEvent(p, skill.Definition.Key, skill.Definition.Name, EgoSkillSpeed.Rule, skill.Definition.WireHintCode));
                EgoEffectContext ctx = skill.CreateContext(this);
                for (int a = 0; a < skill.Definition.OpeningActions.Count && !IsEnded; a++)
                    skill.Definition.OpeningActions[a].Execute(ctx);
            }
        }
    }

    /// <summary>
    /// 从决斗外印制一张指定卡片并置入目标区域。
    /// </summary>
    public EgoCard? ConjureCard(int player, uint code, CardLocation destination = CardLocation.Hand)
    {
        ThrowIfDisposed();
        if ((uint)player > 1U || IsEnded)
            return null;

        EgoPlayerField field = Players[player];
        CardLocation actualDest = destination;
        int seq = 0;
        CardPosition pos = CardPosition.FaceDown;

        switch (destination)
        {
            case CardLocation.MonsterZone:
            {
                int slot = Zones.FindFirstFreeMonsterZone(player);
                if (slot < 0)
                {
                    actualDest = CardLocation.Hand;
                    seq = field.Hand.Count;
                }
                else
                {
                    seq = slot;
                    pos = CardPosition.FaceUpAttack;
                }
                break;
            }
            case CardLocation.SpellZone:
            case CardLocation.FieldZone:
            {
                bool isField = destination == CardLocation.FieldZone;
                int slot = Zones.FindFirstFreeSpellZone(player, isField);
                if (slot < 0)
                {
                    actualDest = CardLocation.Hand;
                    seq = field.Hand.Count;
                }
                else
                {
                    actualDest = CardLocation.SpellZone;
                    seq = slot;
                    pos = CardPosition.FaceUp;
                }
                break;
            }
            case CardLocation.Deck:
                seq = field.MainDeck.Count;
                pos = CardPosition.FaceDownDefence;
                break;
            case CardLocation.Extra:
                seq = field.Extra.Count;
                pos = CardPosition.FaceDownDefence;
                break;
            case CardLocation.Grave:
                seq = field.Grave.Count;
                pos = CardPosition.FaceUp;
                break;
            case CardLocation.Removed:
                seq = field.Removed.Count;
                pos = CardPosition.FaceUp;
                break;
            default:
                actualDest = CardLocation.Hand;
                seq = field.Hand.Count;
                pos = CardPosition.FaceDown;
                break;
        }

        EgoCard card = AddCard(code, player, player, actualDest, seq, pos);

        EmitEvent(new EgoCardMovedEvent(card, 0U, card.GetInfoLocation(), EgoReason.Effect | EgoReason.Rule));
        return card;
    }

    private EgoCard CreateOffBoardCarrier(int player, uint syntheticCode, string displayName)
    {
        EgoCardData data = EgoCardData.CreateFallback(syntheticCode);
        return new EgoCard(_nextCardId++, data, player, EgoCardKey.FromLegacyCode(syntheticCode), displayName, this)
        {
            Controller = player,
            Location = 0,
            Position = CardPosition.FaceUp
        };
    }

    private static bool AreCostActionsFeasible(EgoEffectContext ctx, IReadOnlyList<IEgoCardAction> costActions)
    {
        for (int i = 0; i < costActions.Count; i++)
        {
            if (!costActions[i].CanExecuteAsCost(ctx))
                return false;
        }
        return true;
    }
}
