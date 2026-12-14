using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Formats;

namespace YGOProSharp.EgoOcg.Scripting;

[JsonConverter(typeof(JsonStringEnumConverter<EgoComposerEntityKind>))]
public enum EgoComposerEntityKind
{
    Card = 0,
    Skill = 1
}

/// <summary>
/// 单条条件积木的 JSON 友好描述规格（与前端可视化积木面板 1:1 同构）。
/// </summary>
public sealed record EgoComposerConditionSpec
{
    public required string Kind { get; init; }
    public int Amount { get; init; }
    public EgoTargetPlayer Player { get; init; } = EgoTargetPlayer.Self;
    public string? Zone { get; init; }
    public string? CardKind { get; init; }
    public ushort? SetCode { get; init; }
}

/// <summary>
/// 单条代价/动作积木的 JSON 友好描述规格（与前端可视化积木面板 1:1 同构）。
/// </summary>
public sealed record EgoComposerActionSpec
{
    public required string Kind { get; init; }
    public int Amount { get; init; } = 1;
    public EgoTargetPlayer Player { get; init; } = EgoTargetPlayer.Self;
    public string? Zone { get; init; }
    public string? CardKind { get; init; }
    public ushort? SetCode { get; init; }
    public uint? CardCode { get; init; }
    public string? CardName { get; init; }
    public string? Keyword { get; init; }
    public bool Flag { get; init; }
}

/// <summary>
/// 单个效果槽位（触发器 + 次数限制 + 条件组 + 代价组 + 动作流水线）。
/// </summary>
public sealed record EgoComposerSlotSpec
{
    public string Trigger { get; init; } = "on_activate";
    public bool HardOncePerTurn { get; init; } = true;
    public bool OncePerDuel { get; init; }
    public IReadOnlyList<EgoComposerConditionSpec> Conditions { get; init; } = [];
    public IReadOnlyList<EgoComposerActionSpec> Costs { get; init; } = [];
    public IReadOnlyList<EgoComposerActionSpec> Actions { get; init; } = [];
}

/// <summary>
/// 可视化组合式制卡 / 技能统一文档模型（JSON 可序列化 AST）：
/// 单一组合图同时可编译为：
/// 1) 纯 C# 运行时蓝图（<see cref="EgoCardBlueprint"/> / <see cref="EgoSkillDefinition"/>）；
/// 2) 标准中文效果文本（OCG PSCT ①②③ / 技能描述）；
/// 3) 隔离 <c>ego/</c> 目录下的 <c>.erc</c> 声明配置与 <c>.ers</c> 强类型脚本；
/// 4) 兼容旧引擎的 EDOPro Lua 与 YGOPro Lua。
/// </summary>
public sealed record EgoComposerDocument
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter<EgoTargetPlayer>(JsonNamingPolicy.CamelCase) },
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public EgoComposerEntityKind EntityKind { get; init; } = EgoComposerEntityKind.Card;
    public string Key { get; init; } = "ego:custom_entity";
    public uint CardCode { get; init; } = 99000001;
    public string Name { get; init; } = "未命名造物";
    public string? Character { get; init; }
    public EgoSkillSpeed SkillSpeed { get; init; } = EgoSkillSpeed.Rule;
    public IReadOnlyList<EgoComposerSlotSpec> Slots { get; init; } = [];

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static EgoComposerDocument FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var document = JsonSerializer.Deserialize<EgoComposerDocument>(json, JsonOptions)
            ?? throw new JsonException("无法读取制卡文档。");
        if (!Enum.IsDefined(document.EntityKind))
            throw new JsonException("不支持的制卡类型。");
        return document;
    }

    public EgoCardBlueprint CompileCardBlueprint()
    {
        EgoCardBlueprint bp = EgoCardBlueprint.Create(CardCode, Name);
        for (int i = 0; i < Slots.Count; i++)
            bp.AddEffect(CompileEffectSlot(Slots[i], i));
        return bp;
    }

    public EgoSkillDefinition CompileSkillDefinition()
    {
        List<IEgoCardAction> opening = [];
        List<IEgoCardCondition> conds = [];
        List<IEgoCardAction> costs = [];
        List<IEgoCardAction> actions = [];
        int maxTurn = 1;
        int maxDuel = 0;

        foreach (EgoComposerSlotSpec slot in Slots)
        {
            if (string.Equals(slot.Trigger, "skill_opening", StringComparison.OrdinalIgnoreCase))
            {
                foreach (EgoComposerActionSpec a in slot.Actions)
                    opening.Add(CompileAction(a));
            }
            else
            {
                if (slot.OncePerDuel) maxDuel = 1;
                if (!slot.HardOncePerTurn && !slot.OncePerDuel) maxTurn = 0;
                foreach (EgoComposerConditionSpec c in slot.Conditions)
                    conds.Add(CompileCondition(c));
                foreach (EgoComposerActionSpec cost in slot.Costs)
                    costs.Add(CompileAction(cost));
                foreach (EgoComposerActionSpec act in slot.Actions)
                    actions.Add(CompileAction(act));
            }
        }

        return new EgoSkillDefinition
        {
            Key = Key,
            Name = Name,
            Character = Character,
            Speed = SkillSpeed,
            MaxUsesPerTurn = maxTurn,
            MaxUsesPerDuel = maxDuel,
            OpeningActions = opening,
            Conditions = conds,
            CostActions = costs,
            Actions = actions,
            Description = SynthesizeChineseText()
        };
    }

    public string SynthesizeChineseText()
    {
        switch (EntityKind)
        {
            case EgoComposerEntityKind.Skill:
            {
                StringBuilder sb = new();
                string speedTag = SkillSpeed == EgoSkillSpeed.Rule ? "【技能｜规则四速·不入连锁】" : "【技能｜入连锁】";
                sb.AppendLine(speedTag);
                for (int i = 0; i < Slots.Count; i++)
                {
                    EgoComposerSlotSpec s = Slots[i];
                    if (string.Equals(s.Trigger, "skill_opening", StringComparison.OrdinalIgnoreCase))
                    {
                        string ops = string.Join("；", s.Actions.Select(static a => CompileAction(a).DescribeChinese()));
                        sb.Append("●决斗开始时：").Append(ops).AppendLine("。");
                    }
                    else
                    {
                        string limit = s.OncePerDuel ? "决斗中1次，" : (s.HardOncePerTurn ? "1回合1次，" : string.Empty);
                        string conds = string.Join("且", s.Conditions.Select(static c => CompileCondition(c).DescribeChinese()).Where(static x => x.Length > 0));
                        string costs = string.Join("，", s.Costs.Select(static c => CompileAction(c).DescribeChinese(true)).Where(static x => x.Length > 0));
                        string ops = string.Join("。那之后，", s.Actions.Select(static a => CompileAction(a).DescribeChinese()).Where(static x => x.Length > 0));
                        sb.Append("●").Append(limit);
                        if (conds.Length > 0) sb.Append(conds).Append("的场合，");
                        if (costs.Length > 0) sb.Append(costs).Append('，');
                        sb.Append("自己的主要阶段才能发动：").Append(ops).AppendLine("。");
                    }
                }
                return sb.ToString().Trim();
            }

            case EgoComposerEntityKind.Card:
                return CompileCardBlueprint().SynthesizeChineseText();
            default:
                throw new InvalidOperationException($"不支持的制卡类型 {EntityKind}。");
        }
    }

    public string EmitErcConfig()
    {
        string description = SynthesizeChineseText();
        EgoContentBundle bundle = EntityKind switch
        {
            EgoComposerEntityKind.Skill => new()
            {
                Skills = [new EgoSkillManifest
                {
                    Key = Key, Name = Name, Speed = SkillSpeed,
                    Character = Character, Description = description
                }]
            },
            _ => new()
            {
                Cards = [new EgoCardDefinition
                {
                    Key = Key, Name = Name, LegacyCode = CardCode,
                    Script = $"cards/c{CardCode}.ers", Description = description
                }]
            }
        };
        return EgoFormatCodec.SerializeErc(bundle);
    }

    private EgoEffectBlueprint CompileEffectSlot(EgoComposerSlotSpec slot, int index)
    {
        (EgoEffectType effType, EgoEffectCode effCode, CardLocation range, EgoEffectFlag prop) = ResolveSlotHeader(slot.Trigger);
        EgoEffectCountFlag countFlag = slot.OncePerDuel ? EgoEffectCountFlag.Duel : EgoEffectCountFlag.None;
        int countLimit = (slot.HardOncePerTurn || slot.OncePerDuel) ? 1 : 0;

        EgoEffectBlueprint eb = new()
        {
            Name = $"slot_{index + 1}",
            Description = CardCode * 16U + (uint)index,
            Type = effType,
            Code = effCode,
            Property = prop,
            Range = range,
            CountLimit = countLimit,
            CountLimitCode = countLimit > 0 ? CardCode + (uint)(index * 100) : 0U,
            CountLimitFlag = countFlag
        };

        foreach (EgoComposerConditionSpec c in slot.Conditions)
            eb.Require(CompileCondition(c));
        foreach (EgoComposerActionSpec cost in slot.Costs)
            eb.Cost(CompileAction(cost));
        foreach (EgoComposerActionSpec act in slot.Actions)
            eb.Do(CompileAction(act));

        return eb;
    }

    internal static (EgoEffectType Type, EgoEffectCode Code, CardLocation Range, EgoEffectFlag Prop) ResolveSlotHeader(string trigger, bool strict = false) =>
        trigger.Trim().ToLowerInvariant() switch
        {
            "on_summon" => (EgoEffectType.Single | EgoEffectType.TriggerOptional, EgoEffectCode.EventSummonSuccess, 0, EgoEffectFlag.Delay),
            "on_spsummon" => (EgoEffectType.Single | EgoEffectType.TriggerOptional, EgoEffectCode.EventSpSummonSuccess, 0, EgoEffectFlag.Delay),
            "on_flip" => (EgoEffectType.Single | EgoEffectType.Flip | EgoEffectType.TriggerOptional, EgoEffectCode.EventFlip, 0, EgoEffectFlag.Delay),
            "on_to_grave" => (EgoEffectType.Single | EgoEffectType.TriggerOptional, EgoEffectCode.EventToGrave, 0, EgoEffectFlag.Delay),
            "on_destroyed" => (EgoEffectType.Single | EgoEffectType.TriggerOptional, EgoEffectCode.EventDestroyed, 0, EgoEffectFlag.Delay),
            "on_battle_destroy" => (EgoEffectType.Single | EgoEffectType.TriggerOptional, EgoEffectCode.EventBattleDestroying, 0, EgoEffectFlag.Delay),
            "ignition_mzone" => (EgoEffectType.Ignition, EgoEffectCode.None, CardLocation.MonsterZone, EgoEffectFlag.None),
            "ignition_szone" => (EgoEffectType.Ignition, EgoEffectCode.None, CardLocation.SpellZone | CardLocation.FieldZone, EgoEffectFlag.None),
            "ignition_hand" => (EgoEffectType.Ignition, EgoEffectCode.None, CardLocation.Hand, EgoEffectFlag.None),
            "ignition_grave" => (EgoEffectType.Ignition, EgoEffectCode.None, CardLocation.Grave, EgoEffectFlag.None),
            "quick_free_chain" => (EgoEffectType.QuickOptional, EgoEffectCode.FreeChain, CardLocation.MonsterZone, EgoEffectFlag.None),
            "when_chaining" => (EgoEffectType.QuickOptional, EgoEffectCode.EventChainActivated, CardLocation.MonsterZone, EgoEffectFlag.None),
            "counter_activate" => (EgoEffectType.Activate, EgoEffectCode.EventChainActivated, 0, EgoEffectFlag.None),
            "activate" => (EgoEffectType.Activate, EgoEffectCode.FreeChain, 0, EgoEffectFlag.None),
            "ignition" => (EgoEffectType.Ignition, EgoEffectCode.FreeChain, CardLocation.MonsterZone, 0),
            "quick" => (EgoEffectType.QuickOptional, EgoEffectCode.FreeChain, CardLocation.MonsterZone, 0),
            "trigger" => (EgoEffectType.Single | EgoEffectType.TriggerOptional, EgoEffectCode.None, 0, 0),
            "field_trigger" => (EgoEffectType.Field | EgoEffectType.TriggerOptional, EgoEffectCode.None, CardLocation.MonsterZone, 0),
            "continuous" => (EgoEffectType.Continuous | EgoEffectType.Field, EgoEffectCode.None, CardLocation.MonsterZone, 0),
            "single_continuous" => (EgoEffectType.Continuous | EgoEffectType.Single, EgoEffectCode.None, 0, 0),
            _ when strict => throw new InvalidDataException($"未知效果种类 '{trigger}'。"),
            _ => (EgoEffectType.Activate, EgoEffectCode.FreeChain, 0, EgoEffectFlag.None)
        };

    private static IEgoCardCondition CompileCondition(EgoComposerConditionSpec c) =>
        c.Kind.Trim().ToLowerInvariant() switch
        {
            "min_lp" => new MinLifePointsCondition(c.Amount),
            "max_lp" => new MaxLifePointsCondition(c.Amount),
            "lp_deficit" => new LpDeficitCondition(c.Amount),
            "min_turn" => new MinTurnCountCondition(Math.Max(1, c.Amount)),
            "opp_monsters" => new MinOpponentMonstersCondition(Math.Max(1, c.Amount)),
            "empty_field" => new EmptyMonsterFieldCondition(),
            "opp_chaining" => new OpponentChainingCondition(),
            "has_card" => new HasCardInZoneCondition(c.Player, ParseLocation(c.Zone, CardLocation.MonsterZone), Math.Max(1, c.Amount), ParseCardType(c.CardKind), c.SetCode),
            _ => throw new InvalidOperationException($"不支持的制卡条件 {c.Kind}。")
        };

    private static IEgoCardAction CompileAction(EgoComposerActionSpec a) =>
        a.Kind.Trim().ToLowerInvariant() switch
        {
            "pay_lp" => new PayLpCostAction(a.Amount),
            "discard_hand" => new DiscardHandCostAction(Math.Max(1, a.Amount)),
            "banish_grave_cost" => new BanishFromGraveCostAction(Math.Max(1, a.Amount)),
            "send_self_grave" => new SendSelfToGraveAction(AsCost: a.Flag),
            "draw" => new DrawAction(a.Player, Math.Max(1, a.Amount)),
            "damage" => new DamageAction(a.Player, Math.Max(0, a.Amount)),
            "recover" => new RecoverAction(a.Player, Math.Max(0, a.Amount)),
            "destroy_monsters" => new DestroyMonstersAction(IncludeSelfField: a.Flag, MaxCount: Math.Max(0, a.Amount)),
            "banish_monsters" => new BanishOpponentMonstersAction(MaxCount: Math.Max(0, a.Amount)),
            "bounce_cards" => new BounceOpponentCardsAction(ParseLocation(a.Zone, CardLocation.MonsterZone), Math.Max(1, a.Amount)),
            "search_deck" => new SearchDeckToHandAction(ParseCardType(a.CardKind), a.SetCode, a.CardCode, Math.Max(1, a.Amount)),
            "spsummon_zone" => new SpecialSummonFromZoneAction(ParseLocation(a.Zone, CardLocation.Grave), ParseCardType(a.CardKind) ?? CardType.Monster, a.SetCode, a.CardCode),
            "boost_atk" => new StatBoostSelfAction(a.Amount, IsDefense: false, Permanent: a.Flag),
            "boost_def" => new StatBoostSelfAction(a.Amount, IsDefense: true, Permanent: a.Flag),
            "add_counter" => new AddCounterSelfAction(a.SetCode ?? 0x1, (ushort)Math.Max(1, a.Amount)),
            "grant_keyword" => new GrantKeywordSelfAction(ParseKeywordCode(a.Keyword), Permanent: a.Flag),
            "negate_chain" => new NegatePreviousChainAction(DestroyNegated: a.Flag),
            "conjure_card" => new ConjureCardAction(
                a.CardCode ?? 89631139U,
                ParseLocation(a.Zone, CardLocation.Hand),
                a.CardName),
            _ => throw new InvalidOperationException($"不支持的制卡动作 {a.Kind}。")
        };

    private static CardLocation ParseLocation(string? raw, CardLocation fallback) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "deck" => CardLocation.Deck,
            "hand" => CardLocation.Hand,
            "mzone" or "monster" => CardLocation.MonsterZone,
            "szone" or "spell" => CardLocation.SpellZone,
            "fzone" or "field" => CardLocation.FieldZone,
            "grave" => CardLocation.Grave,
            "removed" or "banished" => CardLocation.Removed,
            "extra" => CardLocation.Extra,
            "onfield" => CardLocation.MonsterZone | CardLocation.SpellZone,
            _ => fallback
        };

    private static CardType? ParseCardType(string? raw) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "monster" => CardType.Monster,
            "spell" => CardType.Spell,
            "trap" => CardType.Trap,
            _ => null
        };

    private static EgoEffectCode ParseKeywordCode(string? raw) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "pierce" => EgoEffectCode.Pierce,
            "direct_attack" => EgoEffectCode.DirectAttack,
            "indes_battle" => EgoEffectCode.IndestructibleBattle,
            "indes_effect" => EgoEffectCode.IndestructibleEffect,
            "extra_attack" => EgoEffectCode.ExtraAttack,
            _ => EgoEffectCode.Pierce
        };
}
