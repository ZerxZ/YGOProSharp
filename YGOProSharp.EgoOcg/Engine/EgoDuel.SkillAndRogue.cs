using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Formats;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.EgoOcg.Engine;

public sealed partial class EgoDuel
{
    private bool _resolvingRelics;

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
            EmitEvent(new EgoSkillActivatedEvent(player, skill.Definition.Key, skill.Definition.Name, EgoSkillSpeed.Chain, skill.Definition.WireHintCode));
            Chains.BeginActivateEffect(skill.CarrierEffect, player, EgoChainContinuation.IdleMainPhase, fallbackPrompt);
            return true;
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

    // ==================== Ego 专属：肉鸽（Roguelike）圣遗物与单卡改造印记 ====================

    /// <summary>
    /// 为指定玩家挂载一枚肉鸽圣遗物（Relic），自动监听规则事件并在满足条件与累计次数时触发动作。
    /// </summary>
    public EgoRelicInstance RegisterRelic(int player, EgoRelicDefinition definition)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(definition);
        EgoPlayerField field = GetPlayerField(player);

        EgoCard carrier = CreateOffBoardCarrier(player, definition.WireHintCode, definition.Name);
        EgoEffect eff = CreateEffect(carrier);
        eff.Type = EgoEffectType.Field | EgoEffectType.Continuous;
        eff.Code = definition.TriggerEvent;
        eff.Description = definition.WireHintCode;

        EgoRelicInstance instance = new(player, definition, carrier, eff);
        field.Relics.Add(instance);
        return instance;
    }

    internal void NotifyRelicEvent(EgoEffectCode code, int eventPlayer, EgoCard? subjectCard, EgoReason reason)
    {
        if (IsEnded || _resolvingRelics)
            return;
        if (Players[0].Relics.Count == 0 && Players[1].Relics.Count == 0)
            return;

        _resolvingRelics = true;
        try
        {
            int first = (uint)TurnPlayer <= 1U ? TurnPlayer : 0;
            ReadOnlySpan<int> order = [first, 1 - first];
            foreach (int p in order)
            {
                List<EgoRelicInstance> relics = Players[p].Relics;
                for (int i = 0; i < relics.Count && !IsEnded; i++)
                {
                    EgoRelicInstance relic = relics[i];
                    EgoRelicDefinition def = relic.Definition;
                    if (def.TriggerEvent != code)
                        continue;
                    if (def.OnlyOwnerEvent && eventPlayer != p)
                        continue;
                    if (def.MaxTriggersPerTurn > 0 && relic.TriggersThisTurn >= def.MaxTriggersPerTurn)
                        continue;

                    EgoEffectContext ctx = relic.CreateContext(this, subjectCard, reason);
                    bool condOk = true;
                    for (int c = 0; c < def.Conditions.Count; c++)
                    {
                        if (!def.Conditions[c].Evaluate(ctx))
                        {
                            condOk = false;
                            break;
                        }
                    }
                    if (!condOk)
                        continue;

                    relic.ProgressCounter++;
                    int threshold = Math.Max(1, def.EveryNTriggers);
                    if (relic.ProgressCounter < threshold)
                        continue;

                    relic.ProgressCounter = 0;
                    relic.TriggersThisTurn++;
                    relic.TotalTriggers++;
                    EmitEvent(new EgoRelicTriggeredEvent(p, def.Key, def.Name, def.WireHintCode));
                    for (int a = 0; a < def.Actions.Count && !IsEnded; a++)
                        def.Actions[a].Execute(ctx);
                }
            }
        }
        finally
        {
            _resolvingRelics = false;
        }
    }

    /// <summary>
    /// 向单张具体卡片实例加盖肉鸽改造印记（修改其独立克隆的面板数值、追加字段/种族/词条与组合效果，绝不污染其它同名卡副本）。
    /// </summary>
    public void ApplyStamp(EgoCard card, EgoCardStamp stamp)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(stamp);

        if (stamp.AttackDelta != 0 && card.Data.Attack >= 0)
            card.Data.Attack = Math.Max(0, card.Data.Attack + stamp.AttackDelta);
        if (stamp.DefenseDelta != 0 && card.Data.Defense >= 0)
            card.Data.Defense = Math.Max(0, card.Data.Defense + stamp.DefenseDelta);
        if (stamp.LevelDelta != 0 && card.Data.Level > 0)
            card.Data.Level = (uint)Math.Clamp((int)card.Data.Level + stamp.LevelDelta, 1, 13);
        if (stamp.AddedTypes != 0)
            card.Data.Type |= (uint)stamp.AddedTypes;
        if (stamp.OverrideAttribute is { } attr)
            card.Data.Attribute = (uint)attr;
        if (stamp.AddedRaces != 0)
            card.Data.Race |= stamp.AddedRaces;

        if (stamp.AddedSetCodes.Count > 0)
        {
            List<ushort> merged = [.. card.Data.SetCodes];
            foreach (ushort sc in stamp.AddedSetCodes)
            {
                if (sc != 0 && !merged.Contains(sc))
                    merged.Add(sc);
            }
            card.Data.SetCodes = [.. merged];
        }

        foreach (EgoEffectCode kw in stamp.GrantedKeywords)
        {
            EgoEffect kwEff = CreateEffect(card);
            kwEff.Type = EgoEffectType.Single;
            kwEff.Code = kw;
            kwEff.Range = CardLocation.MonsterZone;
            kwEff.Property = EgoEffectFlag.SingleRange | EgoEffectFlag.Uncopyable;
            kwEff.IntValue = 1;
            card.RegisterEffect(kwEff);
        }

        foreach (EgoEffectBlueprint eb in stamp.AddedEffects)
            EgoCardBlueprint.RegisterEffectBlueprint(this, card, eb, card.Code);

        card.AppliedStamps.Add(stamp);
        EmitEvent(new EgoCardStampedEvent(card, stamp));
    }

    /// <summary>
    /// 凭空印制一张卡片置入指定区域（供技能与肉鸽效果使用，如“印制 1 张特定王牌加入手卡/额外卡组/场上”，并可选附带初始印记）。
    /// </summary>
    public EgoCard? ConjureCard(int player, uint code, CardLocation destination = CardLocation.Hand, EgoCardStamp? initialStamp = null)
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
        if (initialStamp is not null)
            ApplyStamp(card, initialStamp);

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
