using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

[JsonConverter(typeof(JsonStringEnumConverter<EgoComposerEntityKind>))]
public enum EgoComposerEntityKind
{
    Card = 0,
    Skill = 1,
    Relic = 2,
    Stamp = 3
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
    public EgoComposerStampSpec? Stamp { get; init; }
}

/// <summary>
/// 肉鸽改造印记的 JSON 友好规格。
/// </summary>
public sealed record EgoComposerStampSpec
{
    public string Key { get; init; } = "ego:stamp_upgrade";
    public string Name { get; init; } = "灵魂刻印";
    public string? Badge { get; init; }
    public int AttackDelta { get; init; }
    public int DefenseDelta { get; init; }
    public int LevelDelta { get; init; }
    public IReadOnlyList<ushort> AddedSetCodes { get; init; } = [];
    public IReadOnlyList<string> Keywords { get; init; } = [];
    public IReadOnlyList<EgoComposerSlotSpec> AddedEffects { get; init; } = [];
}

/// <summary>
/// 单个效果槽位（触发器 + 次数限制 + 条件组 + 代价组 + 动作流水线）。
/// </summary>
public sealed record EgoComposerSlotSpec
{
    public string Trigger { get; init; } = "on_activate";
    public bool HardOncePerTurn { get; init; } = true;
    public bool OncePerDuel { get; init; }
    public int EveryNTriggers { get; init; } = 1;
    public IReadOnlyList<EgoComposerConditionSpec> Conditions { get; init; } = [];
    public IReadOnlyList<EgoComposerActionSpec> Costs { get; init; } = [];
    public IReadOnlyList<EgoComposerActionSpec> Actions { get; init; } = [];
}

/// <summary>
/// 可视化组合式制卡 / 技能 / 肉鸽圣遗物 / 单卡印记统一文档模型（JSON 可序列化 AST）：
/// 单一组合图同时可编译为：
/// 1) 纯 C# 运行时蓝图（<see cref="EgoCardBlueprint"/> / <see cref="EgoSkillDefinition"/> / <see cref="EgoRelicDefinition"/> / <see cref="EgoCardStamp"/>）；
/// 2) 标准中文效果文本（OCG PSCT ①②③ / 技能描述 / 圣遗物描述）；
/// 3) 隔离 <c>ego/</c> 目录下的 <c>.erc</c> 声明配置与 <c>.ers</c> 强类型脚本；
/// 4) 兼容旧引擎的 EDOPro Lua 与 YGOPro Lua。
/// </summary>
public sealed record EgoComposerDocument
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public EgoComposerEntityKind EntityKind { get; init; } = EgoComposerEntityKind.Card;
    public string Key { get; init; } = "ego:custom_entity";
    public uint CardCode { get; init; } = 99000001;
    public string Name { get; init; } = "未命名造物";
    public string? Character { get; init; }
    public EgoSkillSpeed SkillSpeed { get; init; } = EgoSkillSpeed.Rule;
    public string RelicRarity { get; init; } = "epic";
    public IReadOnlyList<EgoComposerSlotSpec> Slots { get; init; } = [];
    public IReadOnlyList<EgoComposerStampSpec> Stamps { get; init; } = [];

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static EgoComposerDocument FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize<EgoComposerDocument>(json, JsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize EgoComposerDocument.");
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

    public EgoRelicDefinition CompileRelicDefinition()
    {
        EgoComposerSlotSpec? slot = Slots.Count > 0 ? Slots[0] : null;
        EgoEffectCode triggerEv = slot is not null ? MapTriggerToEventCode(slot.Trigger) : EgoEffectCode.EventTurnEnd;
        List<IEgoCardCondition> conds = slot is not null ? [.. slot.Conditions.Select(CompileCondition)] : [];
        List<IEgoCardAction> acts = slot is not null ? [.. slot.Actions.Select(CompileAction)] : [];

        return new EgoRelicDefinition
        {
            Key = Key,
            Name = Name,
            Rarity = RelicRarity,
            TriggerEvent = triggerEv,
            EveryNTriggers = slot is not null ? Math.Max(1, slot.EveryNTriggers) : 1,
            MaxTriggersPerTurn = slot is { HardOncePerTurn: true } ? 1 : 0,
            Conditions = conds,
            Actions = acts,
            Description = SynthesizeChineseText()
        };
    }

    public IReadOnlyList<EgoCardStamp> CompileStamps() =>
        [.. Stamps.Select(CompileStampSpec)];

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

            case EgoComposerEntityKind.Relic:
            {
                StringBuilder sb = new();
                sb.Append("【肉鸽圣遗物｜").Append(RelicRarity.ToUpperInvariant()).AppendLine("】");
                if (Slots.Count > 0)
                {
                    EgoComposerSlotSpec s = Slots[0];
                    string evLabel = DescribeRelicTrigger(s.Trigger);
                    string freq = s.EveryNTriggers > 1 ? $"每累计{s.EveryNTriggers}次" : "每次";
                    string hopt = s.HardOncePerTurn ? "（1回合最多1次）" : string.Empty;
                    string ops = string.Join("，", s.Actions.Select(static a => CompileAction(a).DescribeChinese()).Where(static x => x.Length > 0));
                    sb.Append(freq).Append(evLabel).Append("时").Append(hopt).Append("自动触发：").Append(ops).Append('。');
                }
                return sb.ToString().Trim();
            }

            default:
            {
                string baseText = CompileCardBlueprint().SynthesizeChineseText();
                if (Stamps.Count == 0)
                    return baseText;
                StringBuilder sb = new(baseText);
                foreach (EgoComposerStampSpec st in Stamps)
                {
                    if (sb.Length > 0) sb.AppendLine();
                    sb.Append("【刻印：").Append(st.Name).Append("】");
                    List<string> mods = [];
                    if (st.AttackDelta != 0) mods.Add($"ATK{(st.AttackDelta > 0 ? "+" : "")}{st.AttackDelta}");
                    if (st.DefenseDelta != 0) mods.Add($"DEF{(st.DefenseDelta > 0 ? "+" : "")}{st.DefenseDelta}");
                    if (st.LevelDelta != 0) mods.Add($"等级{(st.LevelDelta > 0 ? "+" : "")}{st.LevelDelta}");
                    if (st.Keywords.Count > 0) mods.Add(string.Join("·", st.Keywords));
                    if (mods.Count > 0) sb.Append(string.Join(" / ", mods));
                }
                return sb.ToString().Trim();
            }
        }
    }

    public string EmitErcConfig()
    {
        StringBuilder sb = new();
        string desc = SynthesizeChineseText().Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\r\n", "\\n", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal);
        string safeKey = Key.Replace("\"", string.Empty, StringComparison.Ordinal);
        string safeName = Name.Replace("\"", "\\\"", StringComparison.Ordinal);

        switch (EntityKind)
        {
            case EgoComposerEntityKind.Skill:
                sb.Append("skill \"").Append(safeKey).AppendLine("\" {");
                sb.Append("    name: \"").Append(safeName).AppendLine("\",");
                sb.Append("    speed: \"").Append(SkillSpeed == EgoSkillSpeed.Rule ? "rule" : "chain").AppendLine("\",");
                if (!string.IsNullOrWhiteSpace(Character))
                    sb.Append("    character: \"").Append(Character.Replace("\"", "\\\"", StringComparison.Ordinal)).AppendLine("\",");
                sb.Append("    desc: \"").Append(desc).AppendLine("\"");
                sb.AppendLine("}");
                break;

            case EgoComposerEntityKind.Relic:
                sb.Append("relic \"").Append(safeKey).AppendLine("\" {");
                sb.Append("    name: \"").Append(safeName).AppendLine("\",");
                sb.Append("    rarity: \"").Append(RelicRarity).AppendLine("\",");
                if (Slots.Count > 0)
                {
                    sb.Append("    trigger: \"").Append(Slots[0].Trigger).AppendLine("\",");
                    sb.Append("    every_n: ").Append(Math.Max(1, Slots[0].EveryNTriggers)).AppendLine(",");
                }
                sb.Append("    desc: \"").Append(desc).AppendLine("\"");
                sb.AppendLine("}");
                break;

            default:
                sb.Append("card \"").Append(safeKey).AppendLine("\" {");
                sb.Append("    legacy_code: ").Append(CardCode).AppendLine(",");
                sb.Append("    name: \"").Append(safeName).AppendLine("\",");
                sb.Append("    script: \"cards/c").Append(CardCode).AppendLine(".ers\",");
                sb.Append("    desc: \"").Append(desc).AppendLine("\"");
                sb.AppendLine("}");
                break;
        }

        return sb.ToString();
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

    private static EgoCardStamp CompileStampSpec(EgoComposerStampSpec spec) => new()
    {
        Key = spec.Key,
        Name = spec.Name,
        Badge = spec.Badge,
        AttackDelta = spec.AttackDelta,
        DefenseDelta = spec.DefenseDelta,
        LevelDelta = spec.LevelDelta,
        AddedSetCodes = [.. spec.AddedSetCodes],
        GrantedKeywords = [.. spec.Keywords.Select(ParseKeywordCode).Where(static k => k != EgoEffectCode.None)],
        AddedEffects = [.. spec.AddedEffects.Select((s, idx) =>
        {
            (EgoEffectType effType, EgoEffectCode effCode, CardLocation range, EgoEffectFlag prop) = ResolveSlotHeader(s.Trigger);
            EgoEffectBlueprint eb = new()
            {
                Name = $"stamp_eff_{idx + 1}",
                Type = effType,
                Code = effCode,
                Property = prop,
                Range = range,
                CountLimit = s.HardOncePerTurn ? 1 : 0
            };
            foreach (EgoComposerConditionSpec c in s.Conditions) eb.Require(CompileCondition(c));
            foreach (EgoComposerActionSpec cost in s.Costs) eb.Cost(CompileAction(cost));
            foreach (EgoComposerActionSpec act in s.Actions) eb.Do(CompileAction(act));
            return eb;
        })]
    };

    private static (EgoEffectType Type, EgoEffectCode Code, CardLocation Range, EgoEffectFlag Prop) ResolveSlotHeader(string trigger) =>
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
            _ => (EgoEffectType.Activate, EgoEffectCode.FreeChain, 0, EgoEffectFlag.None)
        };

    private static EgoEffectCode MapTriggerToEventCode(string trigger) => trigger.Trim().ToLowerInvariant() switch
    {
        "turn_start" or "pre_draw" => EgoEffectCode.EventPreDraw,
        "turn_end" => EgoEffectCode.EventTurnEnd,
        "on_summon" => EgoEffectCode.EventSummonSuccess,
        "on_spsummon" => EgoEffectCode.EventSpSummonSuccess,
        "on_draw" => EgoEffectCode.EventDraw,
        "on_damage" => EgoEffectCode.EventDamage,
        "on_battle_destroy" => EgoEffectCode.EventBattleDestroying,
        "on_to_grave" => EgoEffectCode.EventToGrave,
        _ => EgoEffectCode.EventTurnEnd
    };

    private static string DescribeRelicTrigger(string trigger) => trigger.Trim().ToLowerInvariant() switch
    {
        "turn_start" or "pre_draw" => "自己回合抽卡前",
        "turn_end" => "自己回合结束阶段",
        "on_summon" => "自己通常召唤成功",
        "on_spsummon" => "自己特殊召唤成功",
        "on_draw" => "自己因效果抽卡",
        "on_damage" => "自己受到伤害",
        "on_battle_destroy" => "自己怪兽战斗破坏对方怪兽",
        "on_to_grave" => "自己的卡被送去墓地",
        _ => "回合结束阶段"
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
            _ => new MinLifePointsCondition(0)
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
                a.Stamp is not null ? CompileStampSpec(a.Stamp) : null,
                a.CardName),
            "apply_stamp" => new ApplyStampAction(
                a.Stamp is not null ? CompileStampSpec(a.Stamp) : new EgoCardStamp { Key = "ego:auto_stamp", Name = "强化刻印", AttackDelta = a.Amount },
                ParseLocation(a.Zone, CardLocation.Hand),
                Math.Max(1, a.Amount)),
            _ => new DrawAction(EgoTargetPlayer.Self, 1)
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
