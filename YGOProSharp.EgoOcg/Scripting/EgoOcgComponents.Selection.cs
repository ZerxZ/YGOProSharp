using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using static YGOProSharp.EgoOcg.Scripting.EgoComponentArgs;

namespace YGOProSharp.EgoOcg.Scripting;

internal static partial class EgoOcgComponents
{
    private static string LocationName(CardLocation location) => EgoLuaConstantCatalog.FormatLocation(location);

    private static string? Filter(EgoComponentArgs a, string? ability = null,
        EgoTargetPlayer player = EgoTargetPlayer.Self, CardLocation zone = 0)
    {
        List<string> checks = [];
        if (player != EgoTargetPlayer.Self)
        {
            if (zone is not (CardLocation.MonsterZone or CardLocation.SpellZone or CardLocation.Onfield
                or CardLocation.FieldZone or CardLocation.PendulumZone or CardLocation.Grave or CardLocation.Removed))
                throw new InvalidDataException("通用组件不能筛选对方非公开区域的卡。");
            // 里侧卡可按区域或表示形式选择，但不能从候选列表或发动条件推断卡面信息。
            if (zone != CardLocation.Grave && (a.Has("code") || a.Has("setcode") || a.Has("type") ||
                a.Has("race") || a.Has("attribute") || a.Has("level") || a.Has("min_atk") || a.Has("max_atk")))
                checks.Add(player == EgoTargetPlayer.Both ? "(c:IsControler(tp) or c:IsFaceup())" : "c:IsFaceup()");
        }
        if (ability != null)
            checks.Add(ability);
        if (a.Has("code"))
            checks.Add($"c:IsCode({Integer(a.Take("code"), "code", 1, uint.MaxValue)})");
        if (a.Has("setcode"))
            checks.Add($"c:IsSetCard({Integer(a.Take("setcode"), "setcode", 1, ushort.MaxValue)})");
        if (a.Has("type"))
            checks.Add($"c:IsType({a.Symbol("type", "TYPE_")})");
        if (a.Has("race"))
            checks.Add($"c:IsRace({a.Symbol("race", "RACE_")})");
        if (a.Has("attribute"))
            checks.Add($"c:IsAttribute({a.Symbol("attribute", "ATTRIBUTE_")})");
        if (a.Has("level"))
            checks.Add($"c:IsLevel({Integer(a.Take("level"), "level", 1, 255)})");
        if (a.Has("faceup"))
            checks.Add(a.Flag("faceup") ? "c:IsFaceup()" : "c:IsFacedown()");
        if (a.Has("min_atk"))
            checks.Add($"c:GetAttack()>={Integer(a.Take("min_atk"), "min_atk", 0)}");
        if (a.Has("max_atk"))
            checks.Add($"c:GetAttack()<={Integer(a.Take("max_atk"), "max_atk", 0)}");
        return checks.Count == 0 ? null : string.Join(" and ", checks);
    }

    private static EgoLuaComponent HasCards(EgoComponentArgs a, bool negate)
    {
        EgoTargetPlayer player = a.Player();
        CardLocation zone = a.Location(CardLocation.MonsterZone);
        var (self, other) = EgoActionHelpers.FormatPlayerLocations(player, zone);
        int count = a.Amount(1);
        string exclude = a.Flag("exclude_self") ? "e:GetHandler()" : "nil";
        string? filter = Filter(a, null, player, zone);
        string check = $"Duel.IsExistingMatchingCard({(filter == null ? "nil" : "$filter")},tp,{self},{other},{count},{exclude},e,tp)";
        return new(Condition: negate ? "not " + check : check, Filter: filter);
    }

    private static EgoLuaComponent SelectCost(EgoComponentArgs a, string resource, CardLocation zone, string ability, string operation)
    {
        if (resource == "send_grave_cost" && (zone & ~(CardLocation.Hand | CardLocation.Onfield)) != 0)
            throw new InvalidDataException("送墓代价仅支持手牌或场上。");
        int count = a.Amount(1, max: 255);
        string loc = LocationName(zone);
        string exclude = a.Flag("exclude_self", true) ? "e:GetHandler()" : "nil";
        string hint = SelectionHint(resource);
        return new(CostCheck: $"Duel.IsExistingMatchingCard($filter,tp,{loc},0,{count},{exclude},e,tp)",
            Cost: $"do\n\t{hint}\n\tlocal g=Duel.SelectMatchingCard(tp,$filter,tp,{loc},0,{count},{count},{exclude},e,tp)\n\t{operation}\nend",
            CostKey: resource, Filter: Filter(a, ability));
    }

    private static string SelectionHint(string action)
    {
        string message = action switch
        {
            "discard_hand" => "DISCARD", "release_cost" or "release" => "RELEASE",
            "banish_grave_cost" or "banish" => "REMOVE", "send_grave_cost" or "to_grave" => "TOGRAVE",
            "search" or "search_zone" => "ATOHAND", "to_hand" => "RTOHAND", "to_deck" => "TODECK",
            "destroy" => "DESTROY", "summon" => "SPSUMMON", "control" => "CONTROL",
            "position" => "POSCHANGE", "disable" => "DISABLE", _ => "SELECT"
        };
        return $"Duel.Hint(HINT_SELECTMSG,tp,HINTMSG_{message})";
    }

    private sealed record Move(string Ability, string Operation, EgoEffectCategory Category);

    private static Move Movement(string action, EgoComponentArgs args) => action switch
    {
        "destroy" => new("c:IsDestructable()", "Duel.Destroy(g,REASON_EFFECT)", EgoEffectCategory.Destroy),
        "banish" => new("c:IsAbleToRemove()", "Duel.Remove(g,POS_FACEUP,REASON_EFFECT)", EgoEffectCategory.Remove),
        "to_grave" => new("c:IsAbleToGrave()", "Duel.SendtoGrave(g,REASON_EFFECT)", EgoEffectCategory.ToGrave),
        "to_hand" => new("c:IsAbleToHand()", "Duel.SendtoHand(g,nil,REASON_EFFECT)", EgoEffectCategory.ToHand),
        "to_deck" => new("c:IsAbleToDeck()", "Duel.SendtoDeck(g,nil,2,REASON_EFFECT)", EgoEffectCategory.ToDeck),
        "release" => new("c:IsReleasableByEffect()", "Duel.Release(g,REASON_EFFECT)", EgoEffectCategory.Release),
        "search" or "search_zone" => new("c:IsAbleToHand()", "if Duel.SendtoHand(g,nil,REASON_EFFECT)>0 then Duel.ConfirmCards(1-tp,g) end",
            EgoEffectCategory.ToHand | EgoEffectCategory.Search),
        "disable" => new("c:IsFaceup() and not c:IsDisabled()", DisableCards(args.Flag("permanent")), EgoEffectCategory.Disable),
        "summon" => new("c:IsType(TYPE_MONSTER) and c:IsCanBeSpecialSummoned(e,0,tp,false,false)",
            "Duel.SpecialSummon(g,0,tp,tp,false,false,POS_FACEUP)", EgoEffectCategory.SpecialSummon),
        "control" => new("c:IsControlerCanBeChanged()", "Duel.GetControl(g,tp,PHASE_END,1)", EgoEffectCategory.Control),
        "position" => args.Text("position", "defense") switch
        {
            "attack" => new("c:IsCanChangePosition() and not c:IsPosition(POS_FACEUP_ATTACK)", "Duel.ChangePosition(g,POS_FACEUP_ATTACK)", EgoEffectCategory.Position),
            "defense" => new("c:IsCanChangePosition() and not c:IsPosition(POS_FACEUP_DEFENSE)", "Duel.ChangePosition(g,POS_FACEUP_DEFENSE)", EgoEffectCategory.Position),
            "set" => new("c:IsCanTurnSet()", "Duel.ChangePosition(g,POS_FACEDOWN_DEFENSE)", EgoEffectCategory.Position),
            _ => throw new InvalidDataException("position 需要 attack、defense 或 set。")
        },
        _ => throw new InvalidDataException($"未知移动操作 {action}。")
    };

    private static string DisableCards(bool permanent)
    {
        string reset = permanent ? "RESET_EVENT+RESETS_STANDARD" : "RESET_EVENT+RESETS_STANDARD+RESET_PHASE+PHASE_END";
        return $$"""
            local tc=g:GetFirst()
            while tc do
                if tc:IsFaceup() and tc:IsLocation(LOCATION_ONFIELD) then
                    local dis=Effect.CreateEffect(e:GetHandler())
                    dis:SetType(EFFECT_TYPE_SINGLE)
                    dis:SetCode(EFFECT_DISABLE)
                    dis:SetReset({{reset}})
                    tc:RegisterEffect(dis)
                    local eff=dis:Clone()
                    eff:SetCode(EFFECT_DISABLE_EFFECT)
                    tc:RegisterEffect(eff)
                end
                tc=g:GetNext()
            end
            """;
    }

    private static EgoLuaComponent SelectAction(EgoComponentArgs a, string action, bool allByDefault = false)
    {
        Move move = Movement(action, a);
        bool target = a.Flag("target");
        bool all = a.Flag("all", allByDefault && !a.Has("count") && !a.Has("amount") && !target);
        int count = all ? 0 : a.Amount(1, min: allByDefault && !target ? 0 : 1, max: 255);
        all = count == 0;
        int min = all ? 1 : (int)Integer(a.Take("min") ?? count, "min", 1, count);
        if (action is "summon" or "control" && count != 1)
            throw new InvalidDataException("特召和控制权转移组件一次选择一张卡。");
        if (target && all)
            throw new InvalidDataException("取对象时请指定数量，不能与 all=true 并用。");

        EgoTargetPlayer player = action switch
        {
            "search" or "search_zone" => EgoTargetPlayer.Self,
            "summon" => a.Player(),
            "control" => EgoTargetPlayer.Opponent,
            _ => a.Player(EgoTargetPlayer.Opponent)
        };
        CardLocation zone = action switch
        {
            "search" => CardLocation.Deck,
            "search_zone" => a.Location(CardLocation.Grave),
            "summon" => a.Location(CardLocation.Grave),
            "control" or "position" => CardLocation.MonsterZone,
            _ when allByDefault => CardLocation.MonsterZone,
            _ => a.Location(CardLocation.MonsterZone)
        };
        if (target && zone is CardLocation.Deck or CardLocation.Hand or CardLocation.Extra)
            throw new InvalidDataException("隐藏区域请在结算时选卡。");
        if (action == "disable" && (zone & ~CardLocation.Onfield) != 0)
            throw new InvalidDataException("无效组件只能选取场上的卡。");
        string ability = move.Ability;
        if (action == "summon" && zone == CardLocation.Extra)
            ability += " and Duel.GetLocationCountFromEx(tp,tp,nil,c)>0";
        if (action == "summon" && zone == CardLocation.Removed)
            ability = "c:IsFaceup() and " + ability;
        string exclude = a.Flag("exclude_self") ? "e:GetHandler()" : "nil";
        var (self, other) = EgoActionHelpers.FormatPlayerLocations(player, zone);
        string args = $"$filter,tp,{self},{other}";
        string exists = $"Duel.{(target ? "IsExistingTarget" : "IsExistingMatchingCard")}({args},{min},{exclude},e,tp)";
        string room = action == "summon" && zone != CardLocation.Extra ? "Duel.GetLocationCount(tp,LOCATION_MZONE)>0 and " : "";
        string check = room + exists;
        string? checkCard = null, select = null;
        string group;
        if (target)
        {
            string controller = player == EgoTargetPlayer.Both ? "" : $"chkc:IsControler({(player == EgoTargetPlayer.Self ? "tp" : "1-tp")}) and ";
            string except = exclude == "nil" ? "" : $"chkc~={exclude} and ";
            checkCard = $"{controller}chkc:IsLocation({LocationName(zone)}) and {except}$filter(chkc,e,tp)";
            select = $"{SelectionHint(action)}\nlocal g=Duel.SelectTarget(tp,{args},{min},{count},{exclude},e,tp)\nDuel.SetOperationInfo(0,{CategoryName(move.Category & ~EgoEffectCategory.Search)},g,#g,0,0)";
            // 连锁中对象已离开原位置时不能以新对象替代。
            group = "local g=Duel.GetChainInfo(0,CHAININFO_TARGET_CARDS)\nif g then g=g:Filter(Card.IsRelateToEffect,nil,e) end";
        }
        else if (all)
            group = $"local g=Duel.GetMatchingGroup({args},{exclude},e,tp)";
        else
        {
            if (action is "search" or "search_zone" or "summon")
                select = $"Duel.SetOperationInfo(0,{CategoryName(move.Category & ~EgoEffectCategory.Search)},nil,{min},tp,{LocationName(zone)})";
            group = $"local g\nif {check} then\n\t{SelectionHint(action)}\n\tg=Duel.SelectMatchingCard(tp,{args},{min},{count},{exclude},e,tp)\nend";
        }

        string shuffle = zone == CardLocation.Deck ? "\n\tDuel.ShuffleDeck(tp)" : "";
        string operation = $"{group}\nif {room}g and #g>0 then\n\t{move.Operation.ReplaceLineEndings("\n\t")}{shuffle}\nend";
        return new(TargetCheck: check, CheckCard: checkCard, OnTarget: select, Operation: operation,
            Category: move.Category, Filter: Filter(a, ability, player, zone));
    }
}
