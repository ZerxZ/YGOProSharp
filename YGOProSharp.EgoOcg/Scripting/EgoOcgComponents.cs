using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using static YGOProSharp.EgoOcg.Scripting.EgoComponentArgs;

namespace YGOProSharp.EgoOcg.Scripting;

/// <summary>通用 OCG 组件目录。每个模板只读取自己支持的配置，未消费的字段视为拼写或用法错误。</summary>
internal static partial class EgoOcgComponents
{
    private static readonly Dictionary<string, Func<EgoComponentArgs, EgoLuaComponent>> Factories =
        new(StringComparer.Ordinal)
        {
            ["min_lp"] = a => new(Condition: $"Duel.GetLP({a.PlayerExpr()})>={a.Amount()}"),
            ["max_lp"] = a => new(Condition: $"Duel.GetLP({a.PlayerExpr()})<={a.Amount(min: 0)}"),
            ["lp_deficit"] = a => new(Condition: $"Duel.GetLP(tp)<={Integer(a.Take("starting_lp") ?? 8000, "starting_lp")}-{a.Amount()}"),
            ["min_turn"] = a => new(Condition: $"Duel.GetTurnCount()>={a.Amount()}"),
            ["turn_player"] = a => new(Condition: $"Duel.GetTurnPlayer()=={a.PlayerExpr()}"),
            ["phase"] = a => new(Condition: $"Duel.GetCurrentPhase()=={a.Symbol("phase", "PHASE_")}"),
            ["opp_monsters"] = a => new(Condition: $"Duel.GetFieldGroupCount(tp,0,LOCATION_MZONE)>={a.Amount(1)}"),
            ["empty_field"] = a => new(Condition: $"Duel.GetFieldGroupCount({a.PlayerExpr()},{LocationName(a.Location(CardLocation.MonsterZone))},0)==0"),
            ["free_zone"] = a => new(Condition: $"Duel.GetLocationCount({a.PlayerExpr()},{LocationName(a.Location(CardLocation.MonsterZone))})>={a.Amount(1)}"),
            ["opp_chaining"] = _ => new(Condition: "re~=nil and rp~=tp and Duel.IsChainNegatable(ev)"),
            ["has_card"] = a => HasCards(a, negate: false),
            ["no_card"] = a => HasCards(a, negate: true),
            ["previous_location"] = a => new(Condition: $"e:GetHandler():IsPreviousLocation({LocationName(Zone(a.Take("zone")))})"),
            ["reason"] = a => new(Condition: $"e:GetHandler():IsReason({a.Symbol("reason", "REASON_")})"),
            ["summon_type"] = a => new(Condition: $"e:GetHandler():IsSummonType({a.Symbol("summon_type", "SUMMON_TYPE_")})"),
            ["has_counter"] = a => new(Condition: $"e:GetHandler():GetCounter({a.Counter()})>={a.Amount(1, max: ushort.MaxValue)}"),
            ["has_flag"] = a => new(Condition: $"e:GetHandler():GetFlagEffect({FlagCode(a)})>0"),
            ["no_flag"] = a => new(Condition: $"e:GetHandler():GetFlagEffect({FlagCode(a)})==0"),
            ["pay_lp"] = a => PayLp(a.Amount()),
            ["send_grave_cost"] = a => SelectCost(a, "send_grave_cost", a.Location(CardLocation.Hand | CardLocation.Onfield),
                "c:IsAbleToGraveAsCost()", "Duel.SendtoGrave(g,REASON_COST)"),
            ["discard_hand"] = a => SelectCost(a, "discard_hand", CardLocation.Hand, "c:IsDiscardable()", "Duel.SendtoGrave(g,REASON_COST+REASON_DISCARD)"),
            ["banish_grave_cost"] = a => SelectCost(a, "banish_grave_cost", CardLocation.Grave, "c:IsAbleToRemoveAsCost()", "Duel.Remove(g,POS_FACEUP,REASON_COST)"),
            ["release_cost"] = a => SelectCost(a, "release_cost", CardLocation.MonsterZone, "c:IsReleasable()", "Duel.Release(g,REASON_COST)"),
            ["send_self_grave_cost"] = _ => new(CostCheck: "e:GetHandler():IsAbleToGraveAsCost()", Cost: "Duel.SendtoGrave(e:GetHandler(),REASON_COST)", CostKey: "handler"),
            ["banish_self_cost"] = _ => new(CostCheck: "e:GetHandler():IsAbleToRemoveAsCost()", Cost: "Duel.Remove(e:GetHandler(),POS_FACEUP,REASON_COST)", CostKey: "handler"),
            ["release_self"] = _ => new(CostCheck: "e:GetHandler():IsReleasable()", Cost: "Duel.Release(e:GetHandler(),REASON_COST)", CostKey: "handler"),
            ["remove_counter"] = a => RemoveCounter(a.Counter(), a.Amount(1, max: ushort.MaxValue)),
            ["detach"] = a => Detach(a.Amount(1)),
            ["mill_cost"] = a => MillCost(a.Amount(1)),
            ["draw"] = a => PlayerAction(a, "Draw", EgoEffectCategory.Draw),
            ["damage"] = a => PlayerAction(a, "Damage", EgoEffectCategory.Damage, EgoTargetPlayer.Opponent),
            ["recover"] = a => PlayerAction(a, "Recover", EgoEffectCategory.Recover),
            ["mill"] = a => PlayerAction(a, "DiscardDeck", EgoEffectCategory.DeckDes),
            ["discard"] = a => Discard(a.PlayerExpr(), a.Amount(1)),
            ["shuffle_deck"] = a => new(Operation: $"Duel.ShuffleDeck({a.PlayerExpr()})"),
            ["shuffle_hand"] = a => new(Operation: $"Duel.ShuffleHand({a.PlayerExpr()})"),
            ["destroy_monsters"] = a => SelectAction(a, "destroy", allByDefault: true),
            ["banish_monsters"] = a => SelectAction(a, "banish", allByDefault: true),
            ["bounce_cards"] = a => SelectAction(a, "to_hand"),
            ["search_deck"] = a => SelectAction(a, "search"),
            ["search_zone"] = a => SelectAction(a, "search_zone"),
            ["spsummon_zone"] = a => SelectAction(a, "summon"),
            ["destroy"] = a => SelectAction(a, "destroy"),
            ["banish"] = a => SelectAction(a, "banish"),
            ["to_grave"] = a => SelectAction(a, "to_grave"),
            ["to_hand"] = a => SelectAction(a, "to_hand"),
            ["to_deck"] = a => SelectAction(a, "to_deck"),
            ["release"] = a => SelectAction(a, "release"),
            ["take_control"] = a => SelectAction(a, "control"),
            ["change_position"] = a => SelectAction(a, "position"),
            ["disable"] = a => SelectAction(a, "disable"),
            ["register_flag"] = a => new(Operation: $"e:GetHandler():RegisterFlagEffect({FlagCode(a)},RESET_EVENT+RESETS_STANDARD{(a.Flag("until_end") ? "+RESET_PHASE+PHASE_END" : "")},0,1,{Integer(a.Take("label") ?? 0, "label", 0)})"),
            ["send_self_grave"] = _ => EgoLuaComponent.Action(new SendSelfToGraveAction(), EgoEffectCategory.ToGrave),
            ["banish_self"] = _ => new(Operation: "Duel.Remove(e:GetHandler(),POS_FACEUP,REASON_EFFECT)", Category: EgoEffectCategory.Remove),
            ["destroy_self"] = _ => new(Operation: "Duel.Destroy(e:GetHandler(),REASON_EFFECT)", Category: EgoEffectCategory.Destroy),
            ["summon_self"] = _ => SummonSelf(),
            ["boost_atk"] = a => Boost(a, false),
            ["boost_def"] = a => Boost(a, true),
            ["add_counter"] = a => EgoLuaComponent.Action(new AddCounterSelfAction(a.Counter(), (ushort)a.Amount(1, max: ushort.MaxValue)), EgoEffectCategory.Counter),
            ["grant_keyword"] = a => EgoLuaComponent.Action(new GrantKeywordSelfAction(Keyword(a.Text("keyword")), a.Flag("permanent"))),
            ["negate_chain"] = a => Negate(a.Flag("destroy"), activation: true),
            ["negate_effect"] = a => Negate(a.Flag("destroy"), activation: false),
            ["negate_attack"] = _ => new(Operation: "Duel.NegateAttack()"),
            ["break_effect"] = _ => new(Operation: "Duel.BreakEffect()")
        };

    internal static IEnumerable<string> Names => Factories.Keys;
    internal static bool IsBuiltIn(string key) => Factories.ContainsKey(key);

    internal static EgoLuaComponent Create(string key, string command, object?[] raw)
    {
        if (command == "add_cost" && key == "send_self_grave")
            key = "send_self_grave_cost";
        if (!Factories.TryGetValue(key, out var factory))
            throw new InvalidDataException($"未知 OCG 组件 '{key}'。");
        EgoComponentArgs args = new(raw);
        if (command == "add_target")
            args.RequireTarget();
        EgoLuaComponent part = factory(args);
        if (args.Has("ask"))
        {
            if (part.Operation == null || part.CheckCard != null)
                throw new InvalidDataException("ask 仅用于结算时的非取对象操作。");
            long index = Integer(args.Take("ask"), "ask", 0, 15);
            string guard = part.TargetCheck == null ? "" : $"({part.TargetCheck}) and ";
            // 可选操作不应阻止前面的必选操作发动，也不能预告为必然发生。
            part = part with
            {
                TargetCheck = null, OnTarget = null,
                Operation = $"if {guard}Duel.SelectYesNo(tp,aux.Stringid(id,{index})) then\n\t{part.Operation.ReplaceLineEndings("\n\t")}\nend"
            };
        }
        args.Finish(key);
        if ((command == "add_condition" && part.Condition is null) ||
            (command == "add_cost" && part.Cost is null) ||
            (command == "add_target" && part.CheckCard is null))
            throw new InvalidDataException($"不能用 {command} 注册组件 '{key}'。");
        return part;
    }

    private static string FlagCode(EgoComponentArgs a) =>
        a.Has("code") ? Integer(a.Take("code"), "code", 1, 0x0FFFFFFF).ToString() : "id";

    private static EgoLuaComponent PayLp(int n) =>
        new(CostCheck: $"Duel.CheckLPCost(tp,{n})", Cost: $"Duel.PayLPCost(tp,{n})", CostKey: "pay_lp");

    private static EgoLuaComponent SummonSelf()
    {
        static string HasRoom(string card) =>
            $"({card}:IsLocation(LOCATION_EXTRA) and Duel.GetLocationCountFromEx(tp,tp,nil,{card}) or Duel.GetLocationCount(tp,LOCATION_MZONE))>0";
        return new(TargetCheck: $"{HasRoom("e:GetHandler()")} and e:GetHandler():IsCanBeSpecialSummoned(e,0,tp,false,false)",
            OnTarget: "Duel.SetOperationInfo(0,CATEGORY_SPECIAL_SUMMON,e:GetHandler(),1,0,0)",
            Operation: $"local c=e:GetHandler()\nif c:IsRelateToEffect(e) and {HasRoom("c")} then Duel.SpecialSummon(c,0,tp,tp,false,false,POS_FACEUP) end",
            Category: EgoEffectCategory.SpecialSummon);
    }

    private static EgoLuaComponent RemoveCounter(ushort type, int n) =>
        new(CostCheck: $"e:GetHandler():IsCanRemoveCounter(tp,{type},{n},REASON_COST)",
            Cost: $"e:GetHandler():RemoveCounter(tp,{type},{n},REASON_COST)", CostKey: $"counter_{type}");

    private static EgoLuaComponent Detach(int n) =>
        new(CostCheck: $"e:GetHandler():CheckRemoveOverlayCard(tp,{n},REASON_COST)",
            Cost: $"e:GetHandler():RemoveOverlayCard(tp,{n},{n},REASON_COST)", CostKey: "detach");

    private static EgoLuaComponent MillCost(int n) =>
        new(CostCheck: $"Duel.IsPlayerCanDiscardDeckAsCost(tp,{n})",
            Cost: $"Duel.DiscardDeck(tp,{n},REASON_COST)", CostKey: "mill_cost");

    private static EgoLuaComponent Discard(string player, int n) =>
        new(TargetCheck: $"Duel.GetFieldGroupCount({player},LOCATION_HAND,0)>={n}",
            Operation: $"Duel.DiscardHand({player},nil,{n},{n},REASON_EFFECT+REASON_DISCARD)", Category: EgoEffectCategory.HandDes);

    private static EgoLuaComponent PlayerAction(EgoComponentArgs a, string method, EgoEffectCategory category,
        EgoTargetPlayer fallback = EgoTargetPlayer.Self)
    {
        int amount = a.Amount();
        List<string> operations = [];
        List<string> checks = [];
        EgoTargetPlayer who = a.Player(fallback);
        EgoActionHelpers.ForEachPlayerExpr(who, player =>
        {
            operations.Add($"Duel.{method}({player},{amount},REASON_EFFECT)");
            if (method is "Draw" or "DiscardDeck")
                checks.Add($"Duel.IsPlayerCan{method}({player},{amount})");
        });
        string participant = who switch { EgoTargetPlayer.Self => "tp", EgoTargetPlayer.Opponent => "1-tp", _ => "PLAYER_ALL" };
        string info = method == "DiscardDeck" ? $"{amount},{participant},0" : $"0,{participant},{amount}";
        return new(TargetCheck: checks.Count == 0 ? null : string.Join(" and ", checks),
            OnTarget: $"Duel.SetOperationInfo(0,{CategoryName(category)},nil,{info})",
            Operation: string.Join("\n", operations), Category: category);
    }

    private static string CategoryName(EgoEffectCategory category) =>
        EgoLuaConstantCatalog.FormatValue("Category", (ulong)category, ((ulong)category).ToString());

    private static EgoLuaComponent Boost(EgoComponentArgs a, bool defense)
    {
        int delta = a.Amount(min: -int.MaxValue);
        if (delta == 0)
            throw new InvalidDataException("攻守变化量不能为零。");
        return EgoLuaComponent.Action(new StatBoostSelfAction(delta, defense, a.Flag("permanent")),
            defense ? EgoEffectCategory.DefChange : EgoEffectCategory.AtkChange);
    }

    private static EgoEffectCode Keyword(string key) => key switch
    {
        "pierce" => EgoEffectCode.Pierce,
        "direct_attack" => EgoEffectCode.DirectAttack,
        "indes_battle" => EgoEffectCode.IndestructibleBattle,
        "indes_effect" => EgoEffectCode.IndestructibleEffect,
        "extra_attack" => EgoEffectCode.ExtraAttack,
        "cannot_attack" => EgoEffectCode.CannotAttack,
        "cannot_be_battle_target" => EgoEffectCode.CannotBeBattleTarget,
        "cannot_be_effect_target" => EgoEffectCode.CannotBeEffectTarget,
        "avoid_battle_damage" => EgoEffectCode.AvoidBattleDamage,
        _ => throw new InvalidDataException($"未知能力 '{key}'。")
    };

    private static EgoLuaComponent Negate(bool destroy, bool activation)
    {
        string check = activation ? "Duel.IsChainNegatable(ev)" : "Duel.IsChainDisablable(ev)";
        string op = activation ? "Duel.NegateActivation(ev)" : "Duel.NegateEffect(ev)";
        if (destroy)
            op = $"if {op} and re and re:GetHandler():IsRelateToEffect(re) then Duel.Destroy(re:GetHandler(),REASON_EFFECT) end";
        string category = activation ? "CATEGORY_NEGATE" : "CATEGORY_DISABLE";
        return new(TargetCheck: $"re~=nil and ev>0 and {check}", Operation: op,
            OnTarget: $"Duel.SetOperationInfo(0,{category},eg,1,0,0)",
            Category: (activation ? EgoEffectCategory.Negate : EgoEffectCategory.Disable) | (destroy ? EgoEffectCategory.Destroy : 0));
    }
}
