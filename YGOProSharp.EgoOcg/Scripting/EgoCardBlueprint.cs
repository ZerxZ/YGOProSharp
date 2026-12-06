using System.Text;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Scripting;

public enum EgoTargetPlayer
{
    Self = 0,
    Opponent = 1,
    Both = 2
}

/// <summary>
/// 多态可扩展卡片/技能/肉鸽发动条件契约：单一事实源同时封装 C# 运行时求值、PSCT 中文描述与 Lua / EraScript 代码发射。
/// </summary>
public interface IEgoCardCondition
{
    bool Evaluate(EgoEffectContext ctx);
    void EmitLuaGuard(StringBuilder sb);
    void EmitEraScriptGuard(StringBuilder sb);
    string DescribeChinese() => string.Empty;
}

/// <summary>
/// 多态可扩展卡片/技能/肉鸽动作契约：单一事实源同时封装运行时执行、代价可行性预检、PSCT 中文描述与 Lua / EraScript 代码发射。
/// </summary>
public interface IEgoCardAction
{
    bool CanExecuteAsCost(EgoEffectContext ctx) => true;
    bool Execute(EgoEffectContext ctx);
    void EmitLuaCostCheck(StringBuilder sb) { }
    void EmitLua(StringBuilder sb);
    void EmitEraScriptCostCheck(StringBuilder sb) { }
    void EmitEraScript(StringBuilder sb);
    string DescribeChinese(bool asCost = false) => string.Empty;
}

// ==================== 组合式条件积木（Conditions） ====================

public sealed record MinLifePointsCondition(int MinLp) : IEgoCardCondition
{
    public bool Evaluate(EgoEffectContext ctx) => ctx.Duel.GetPlayerField(ctx.TriggerPlayer).LifePoints >= MinLp;
    public void EmitLuaGuard(StringBuilder sb) => sb.Append("\tif Duel.GetLP(tp)<").Append(MinLp).AppendLine(" then return false end");
    public void EmitEraScriptGuard(StringBuilder sb) => sb.Append("    if (Duel.GetLP(tp) < ").Append(MinLp).AppendLine(") return false");
    public string DescribeChinese() => $"自己基本分是{MinLp}以上";
}

public sealed record MaxLifePointsCondition(int MaxLp) : IEgoCardCondition
{
    public bool Evaluate(EgoEffectContext ctx) => ctx.Duel.GetPlayerField(ctx.TriggerPlayer).LifePoints <= MaxLp;
    public void EmitLuaGuard(StringBuilder sb) => sb.Append("\tif Duel.GetLP(tp)>").Append(MaxLp).AppendLine(" then return false end");
    public void EmitEraScriptGuard(StringBuilder sb) => sb.Append("    if (Duel.GetLP(tp) > ").Append(MaxLp).AppendLine(") return false");
    public string DescribeChinese() => $"自己基本分是{MaxLp}以下";
}

public sealed record LpDeficitCondition(int Deficit) : IEgoCardCondition
{
    public bool Evaluate(EgoEffectContext ctx)
    {
        EgoPlayerField pf = ctx.Duel.GetPlayerField(ctx.TriggerPlayer);
        return pf.StartingLifePoints - pf.LifePoints >= Deficit;
    }

    public void EmitLuaGuard(StringBuilder sb) => sb.Append("\tif Duel.GetLP(tp)>8000-").Append(Deficit).AppendLine(" then return false end");
    public void EmitEraScriptGuard(StringBuilder sb) => sb.Append("    if (Duel.GetLP(tp) > 8000 - ").Append(Deficit).AppendLine(") return false");
    public string DescribeChinese() => $"自己基本分比初始减少{Deficit}以上";
}

public sealed record MinTurnCountCondition(int MinTurn) : IEgoCardCondition
{
    public bool Evaluate(EgoEffectContext ctx) => ctx.Duel.TurnCount >= MinTurn;
    public void EmitLuaGuard(StringBuilder sb) => sb.Append("\tif Duel.GetTurnCount()<").Append(MinTurn).AppendLine(" then return false end");
    public void EmitEraScriptGuard(StringBuilder sb) => sb.Append("    if (Duel.GetTurnCount() < ").Append(MinTurn).AppendLine(") return false");
    public string DescribeChinese() => $"第{MinTurn}回合以后";
}

public sealed record MinOpponentMonstersCondition(int MinCount) : IEgoCardCondition
{
    public bool Evaluate(EgoEffectContext ctx) => ctx.Duel.GetPlayerField(1 - ctx.TriggerPlayer).GetMainMonsterCount() >= MinCount;
    public void EmitLuaGuard(StringBuilder sb) => sb.Append("\tif Duel.GetFieldGroupCount(tp,0,LOCATION_MZONE)<").Append(MinCount).AppendLine(" then return false end");
    public void EmitEraScriptGuard(StringBuilder sb) => sb.Append("    if (Duel.GetFieldGroupCount(tp, 0, LOCATION_MZONE) < ").Append(MinCount).AppendLine(") return false");
    public string DescribeChinese() => MinCount <= 1 ? "对方场上有怪兽存在" : $"对方场上有{MinCount}只以上怪兽存在";
}

public sealed record EmptyMonsterFieldCondition : IEgoCardCondition
{
    public bool Evaluate(EgoEffectContext ctx) => ctx.Duel.GetPlayerField(ctx.TriggerPlayer).GetMainMonsterCount() == 0;
    public void EmitLuaGuard(StringBuilder sb) => sb.AppendLine("\tif Duel.GetFieldGroupCount(tp,LOCATION_MZONE,0)>0 then return false end");
    public void EmitEraScriptGuard(StringBuilder sb) => sb.AppendLine("    if (Duel.GetFieldGroupCount(tp, LOCATION_MZONE, 0) > 0) return false");
    public string DescribeChinese() => "自己场上没有怪兽存在";
}

public sealed record OpponentChainingCondition : IEgoCardCondition
{
    public bool Evaluate(EgoEffectContext ctx) =>
        ctx.Duel.CurrentChain.Count > 0 && ctx.Duel.CurrentChain[^1].TriggerPlayer != ctx.TriggerPlayer;

    public void EmitLuaGuard(StringBuilder sb) => sb.AppendLine("\tif rp==tp or not Duel.IsChainNegatable(ev) then return false end");
    public void EmitEraScriptGuard(StringBuilder sb) => sb.AppendLine("    if (rp == tp || !Duel.IsChainNegatable(ev)) return false");
    public string DescribeChinese() => "对方把魔法·陷阱·怪兽的效果发动时";
}

public sealed record HasCardInZoneCondition(
    EgoTargetPlayer Controller,
    CardLocation Zone,
    int MinCount = 1,
    CardType? FilterType = null,
    ushort? FilterSetCode = null) : IEgoCardCondition
{
    public bool Evaluate(EgoEffectContext ctx)
    {
        CardLocation selfLoc = Controller is EgoTargetPlayer.Self or EgoTargetPlayer.Both ? Zone : 0;
        CardLocation oppLoc = Controller is EgoTargetPlayer.Opponent or EgoTargetPlayer.Both ? Zone : 0;
        EgoGroup matched = ctx.Duel.GetMatchingGroup(ctx.TriggerPlayer, selfLoc, oppLoc, c => EgoActionHelpers.MatchesFilter(c, FilterType, FilterSetCode, null));
        return matched.Count >= MinCount;
    }

    public void EmitLuaGuard(StringBuilder sb)
    {
        (string sLoc, string oLoc) = EgoActionHelpers.FormatPlayerLocations(Controller, Zone);
        sb.Append("\tif Duel.GetFieldGroupCount(tp,").Append(sLoc).Append(',').Append(oLoc).Append(")<").Append(MinCount).AppendLine(" then return false end");
    }

    public void EmitEraScriptGuard(StringBuilder sb)
    {
        (string sLoc, string oLoc) = EgoActionHelpers.FormatPlayerLocations(Controller, Zone);
        sb.Append("    if (Duel.GetFieldGroupCount(tp, ").Append(sLoc).Append(", ").Append(oLoc).Append(") < ").Append(MinCount).AppendLine(") return false");
    }

    public string DescribeChinese() =>
        $"{EgoActionHelpers.DescribePlayer(Controller)}{EgoActionHelpers.DescribeLocation(Zone)}有{MinCount}张以上{EgoActionHelpers.DescribeCardFilter(FilterType, FilterSetCode, null)}存在";
}

// ==================== 组合式代价与动作积木（Costs & Actions） ====================

public sealed record DrawAction(EgoTargetPlayer Target, int Count) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        EgoActionHelpers.ForEachPlayer(Target, ctx.TriggerPlayer, p => ctx.Duel.Draw(p, Count, EgoReason.Effect));
        return true;
    }

    public void EmitLua(StringBuilder sb) =>
        EgoActionHelpers.ForEachPlayerExpr(Target, expr => sb.Append("\tDuel.Draw(").Append(expr).Append(',').Append(Count).AppendLine(",REASON_EFFECT)"));

    public void EmitEraScript(StringBuilder sb) =>
        EgoActionHelpers.ForEachPlayerExpr(Target, expr => sb.Append("    Duel.Draw(").Append(expr).Append(", ").Append(Count).AppendLine(", REASON_EFFECT)"));

    public string DescribeChinese(bool asCost = false) =>
        Target == EgoTargetPlayer.Self ? $"自己从卡组抽{Count}张" :
        Target == EgoTargetPlayer.Opponent ? $"对方从卡组抽{Count}张" :
        $"双方各自从卡组抽{Count}张";
}

public sealed record DamageAction(EgoTargetPlayer Target, int Amount) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        EgoActionHelpers.ForEachPlayer(Target, ctx.TriggerPlayer, p => ctx.Duel.Damage(p, Amount, EgoReason.Effect));
        return true;
    }

    public void EmitLua(StringBuilder sb) =>
        EgoActionHelpers.ForEachPlayerExpr(Target, expr => sb.Append("\tDuel.Damage(").Append(expr).Append(',').Append(Amount).AppendLine(",REASON_EFFECT)"));

    public void EmitEraScript(StringBuilder sb) =>
        EgoActionHelpers.ForEachPlayerExpr(Target, expr => sb.Append("    Duel.Damage(").Append(expr).Append(", ").Append(Amount).AppendLine(", REASON_EFFECT)"));

    public string DescribeChinese(bool asCost = false) =>
        $"给与{EgoActionHelpers.DescribePlayer(Target)}基本分{Amount}伤害";
}

public sealed record RecoverAction(EgoTargetPlayer Target, int Amount) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        EgoActionHelpers.ForEachPlayer(Target, ctx.TriggerPlayer, p => ctx.Duel.Recover(p, Amount, EgoReason.Effect));
        return true;
    }

    public void EmitLua(StringBuilder sb) =>
        EgoActionHelpers.ForEachPlayerExpr(Target, expr => sb.Append("\tDuel.Recover(").Append(expr).Append(',').Append(Amount).AppendLine(",REASON_EFFECT)"));

    public void EmitEraScript(StringBuilder sb) =>
        EgoActionHelpers.ForEachPlayerExpr(Target, expr => sb.Append("    Duel.Recover(").Append(expr).Append(", ").Append(Amount).AppendLine(", REASON_EFFECT)"));

    public string DescribeChinese(bool asCost = false) =>
        $"{EgoActionHelpers.DescribePlayer(Target)}回复{Amount}基本分";
}

public sealed record PayLpCostAction(int Cost) : IEgoCardAction
{
    public bool CanExecuteAsCost(EgoEffectContext ctx) => ctx.Duel.GetPlayerField(ctx.TriggerPlayer).LifePoints >= Cost;
    public bool Execute(EgoEffectContext ctx) => ctx.Duel.PayLpCost(ctx.TriggerPlayer, Cost);
    public void EmitLuaCostCheck(StringBuilder sb) => sb.Append("\t\tif not Duel.CheckLPCost(tp,").Append(Cost).AppendLine(") then return false end");
    public void EmitLua(StringBuilder sb) => sb.Append("\tDuel.PayLPCost(tp,").Append(Cost).AppendLine(")");
    public void EmitEraScriptCostCheck(StringBuilder sb) => sb.Append("        if (!Duel.CheckLPCost(tp, ").Append(Cost).AppendLine(")) return false");
    public void EmitEraScript(StringBuilder sb) => sb.Append("    Duel.PayLPCost(tp, ").Append(Cost).AppendLine(")");
    public string DescribeChinese(bool asCost = false) => $"支付{Cost}基本分";
}

public sealed record DiscardHandCostAction(int Count = 1) : IEgoCardAction
{
    public bool CanExecuteAsCost(EgoEffectContext ctx)
    {
        int available = ctx.Duel.GetPlayerField(ctx.TriggerPlayer).Hand.Count(c => !ReferenceEquals(c, ctx.Handler));
        return available >= Count;
    }

    public bool Execute(EgoEffectContext ctx)
    {
        List<EgoCard> hand = [.. ctx.Duel.GetPlayerField(ctx.TriggerPlayer).Hand.Where(c => !ReferenceEquals(c, ctx.Handler))];
        if (hand.Count < Count)
            return false;
        for (int i = 0; i < Count; i++)
            ctx.Duel.SendToGrave(hand[i], EgoReason.Cost | EgoReason.Discard);
        return true;
    }

    public void EmitLuaCostCheck(StringBuilder sb) =>
        sb.Append("\t\tif Duel.GetFieldGroupCount(tp,LOCATION_HAND,0)<").Append(Count).AppendLine(" then return false end");

    public void EmitLua(StringBuilder sb) =>
        sb.Append("\tDuel.DiscardHand(tp,nil,").Append(Count).Append(',').Append(Count).AppendLine(",REASON_COST+REASON_DISCARD)");

    public void EmitEraScriptCostCheck(StringBuilder sb) =>
        sb.Append("        if (Duel.GetFieldGroupCount(tp, LOCATION_HAND, 0) < ").Append(Count).AppendLine(") return false");

    public void EmitEraScript(StringBuilder sb) =>
        sb.Append("    Duel.DiscardHand(tp, null, ").Append(Count).Append(", ").Append(Count).AppendLine(", REASON_COST | REASON_DISCARD)");

    public string DescribeChinese(bool asCost = false) => $"丢弃{Count}张手卡";
}

public sealed record BanishFromGraveCostAction(int Count = 1, bool ExcludeSelf = true) : IEgoCardAction
{
    public bool CanExecuteAsCost(EgoEffectContext ctx)
    {
        int available = ctx.Duel.GetPlayerField(ctx.TriggerPlayer).Grave.Count(c => !ExcludeSelf || !ReferenceEquals(c, ctx.Handler));
        return available >= Count;
    }

    public bool Execute(EgoEffectContext ctx)
    {
        List<EgoCard> grave = [.. ctx.Duel.GetPlayerField(ctx.TriggerPlayer).Grave.Where(c => !ExcludeSelf || !ReferenceEquals(c, ctx.Handler))];
        if (grave.Count < Count)
            return false;
        for (int i = 0; i < Count; i++)
            ctx.Duel.Remove(grave[i], CardPosition.FaceUp, EgoReason.Cost);
        return true;
    }

    public void EmitLuaCostCheck(StringBuilder sb) =>
        sb.Append("\t\tif Duel.GetFieldGroupCount(tp,LOCATION_GRAVE,0)<").Append(Count).AppendLine(" then return false end");

    public void EmitLua(StringBuilder sb)
    {
        sb.Append("\tlocal g=Duel.SelectMatchingCard(tp,Card.IsAbleToRemoveAsCost,tp,LOCATION_GRAVE,0,").Append(Count).Append(',').Append(Count).AppendLine(",e:GetHandler())");
        sb.AppendLine("\tDuel.Remove(g,POS_FACEUP,REASON_COST)");
    }

    public void EmitEraScriptCostCheck(StringBuilder sb) =>
        sb.Append("        if (Duel.GetFieldGroupCount(tp, LOCATION_GRAVE, 0) < ").Append(Count).AppendLine(") return false");

    public void EmitEraScript(StringBuilder sb)
    {
        sb.Append("    const g = Duel.SelectMatchingCard(tp, null, tp, LOCATION_GRAVE, 0, ").Append(Count).Append(", ").Append(Count).AppendLine(", e.GetHandler())");
        sb.AppendLine("    Duel.Remove(g, POS_FACEUP, REASON_COST)");
    }

    public string DescribeChinese(bool asCost = false) => $"从自己墓地把{Count}张卡除外";
}

public sealed record DestroyMonstersAction(bool IncludeSelfField = false, int MaxCount = 0) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        IEnumerable<EgoCard> pool = IncludeSelfField
            ? ctx.Duel.GetPlayerField(0).EnumerateMonsters().Concat(ctx.Duel.GetPlayerField(1).EnumerateMonsters())
            : ctx.Duel.GetPlayerField(1 - ctx.TriggerPlayer).EnumerateMonsters();

        List<EgoCard> targets = [.. pool];
        int limit = MaxCount > 0 ? Math.Min(MaxCount, targets.Count) : targets.Count;
        for (int i = 0; i < limit; i++)
            ctx.Duel.Destroy(targets[i], EgoReason.Effect);
        return true;
    }

    public void EmitLua(StringBuilder sb)
    {
        string selfLoc = IncludeSelfField ? "LOCATION_MZONE" : "0";
        if (MaxCount > 0)
        {
            sb.Append("\tlocal g=Duel.SelectMatchingCard(tp,nil,tp,").Append(selfLoc).Append(",LOCATION_MZONE,1,").Append(MaxCount).AppendLine(",nil)");
            sb.AppendLine("\tif #g>0 then Duel.Destroy(g,REASON_EFFECT) end");
        }
        else
        {
            sb.Append("\tlocal g=Duel.GetMatchingGroup(nil,tp,").Append(selfLoc).AppendLine(",LOCATION_MZONE,nil)");
            sb.AppendLine("\tDuel.Destroy(g,REASON_EFFECT)");
        }
    }

    public void EmitEraScript(StringBuilder sb)
    {
        string selfLoc = IncludeSelfField ? "LOCATION_MZONE" : "0";
        if (MaxCount > 0)
        {
            sb.Append("    const g = Duel.SelectMatchingCard(tp, null, tp, ").Append(selfLoc).Append(", LOCATION_MZONE, 1, ").Append(MaxCount).AppendLine(", null)");
            sb.AppendLine("    Duel.Destroy(g, REASON_EFFECT)");
        }
        else
        {
            sb.Append("    const g = Duel.GetMatchingGroup(tp, ").Append(selfLoc).AppendLine(", LOCATION_MZONE)");
            sb.AppendLine("    Duel.Destroy(g, REASON_EFFECT)");
        }
    }

    public string DescribeChinese(bool asCost = false)
    {
        string scope = IncludeSelfField ? "场上" : "对方场上";
        return MaxCount > 0 ? $"选{scope}最多{MaxCount}只怪兽破坏" : $"{scope}的怪兽全部破坏";
    }
}

public sealed record BanishOpponentMonstersAction(int MaxCount = 0) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        List<EgoCard> targets = [.. ctx.Duel.GetPlayerField(1 - ctx.TriggerPlayer).EnumerateMonsters()];
        int limit = MaxCount > 0 ? Math.Min(MaxCount, targets.Count) : targets.Count;
        for (int i = 0; i < limit; i++)
            ctx.Duel.Remove(targets[i], CardPosition.FaceUpAttack, EgoReason.Effect);
        return true;
    }

    public void EmitLua(StringBuilder sb)
    {
        if (MaxCount > 0)
        {
            sb.Append("\tlocal g=Duel.SelectMatchingCard(tp,nil,tp,0,LOCATION_MZONE,1,").Append(MaxCount).AppendLine(",nil)");
            sb.AppendLine("\tif #g>0 then Duel.Remove(g,POS_FACEUP,REASON_EFFECT) end");
        }
        else
        {
            sb.AppendLine("\tlocal g=Duel.GetMatchingGroup(nil,tp,0,LOCATION_MZONE,nil)");
            sb.AppendLine("\tDuel.Remove(g,POS_FACEUP,REASON_EFFECT)");
        }
    }

    public void EmitEraScript(StringBuilder sb)
    {
        if (MaxCount > 0)
        {
            sb.Append("    const g = Duel.SelectMatchingCard(tp, null, tp, 0, LOCATION_MZONE, 1, ").Append(MaxCount).AppendLine(", null)");
            sb.AppendLine("    Duel.Remove(g, POS_FACEUP, REASON_EFFECT)");
        }
        else
        {
            sb.AppendLine("    const g = Duel.GetMatchingGroup(tp, 0, LOCATION_MZONE)");
            sb.AppendLine("    Duel.Remove(g, POS_FACEUP, REASON_EFFECT)");
        }
    }

    public string DescribeChinese(bool asCost = false) =>
        MaxCount > 0 ? $"选对方场上最多{MaxCount}只怪兽除外" : "对方场上的怪兽全部除外";
}

public sealed record BounceOpponentCardsAction(CardLocation Zone = CardLocation.MonsterZone, int MaxCount = 1) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        EgoGroup candidates = ctx.Duel.GetMatchingGroup(ctx.TriggerPlayer, 0, Zone);
        int limit = MaxCount > 0 ? Math.Min(MaxCount, candidates.Count) : candidates.Count;
        List<EgoCard> list = [.. candidates.Take(limit)];
        for (int i = 0; i < list.Count; i++)
            ctx.Duel.SendToHand(list[i], EgoReason.Effect);
        return true;
    }

    public void EmitLua(StringBuilder sb)
    {
        string loc = EgoLuaConstantCatalog.FormatLocation(Zone);
        sb.Append("\tlocal g=Duel.SelectMatchingCard(tp,Card.IsAbleToHand,tp,0,").Append(loc).Append(",1,").Append(Math.Max(1, MaxCount)).AppendLine(",nil)");
        sb.AppendLine("\tif #g>0 then Duel.SendtoHand(g,nil,REASON_EFFECT) end");
    }

    public void EmitEraScript(StringBuilder sb)
    {
        string loc = EgoLuaConstantCatalog.FormatLocation(Zone);
        sb.Append("    const g = Duel.SelectMatchingCard(tp, null, tp, 0, ").Append(loc).Append(", 1, ").Append(Math.Max(1, MaxCount)).AppendLine(", null)");
        sb.AppendLine("    Duel.SendtoHand(g, null, REASON_EFFECT)");
    }

    public string DescribeChinese(bool asCost = false) =>
        $"选对方{EgoActionHelpers.DescribeLocation(Zone)}最多{Math.Max(1, MaxCount)}张卡回到手卡";
}

public sealed record SearchDeckToHandAction(
    CardType? FilterType = null,
    ushort? FilterSetCode = null,
    uint? SpecificCode = null,
    int MaxCount = 1) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        EgoPlayerField pf = ctx.Duel.GetPlayerField(ctx.TriggerPlayer);
        List<EgoCard> matches = [.. pf.MainDeck.Where(c => EgoActionHelpers.MatchesFilter(c, FilterType, FilterSetCode, SpecificCode))];
        if (matches.Count == 0)
            return false;

        int take = Math.Clamp(MaxCount, 1, matches.Count);
        for (int i = 0; i < take; i++)
            ctx.Duel.SendToHand(matches[i], EgoReason.Effect);
        ctx.Duel.ShuffleDeck(ctx.TriggerPlayer);
        return true;
    }

    public void EmitLua(StringBuilder sb)
    {
        sb.Append('\t').Append(EgoActionHelpers.FormatLuaFilterPredicate(FilterType, FilterSetCode, SpecificCode)).AppendLine();
        sb.Append("\tlocal g=Duel.SelectMatchingCard(tp,_f,tp,LOCATION_DECK,0,1,").Append(Math.Max(1, MaxCount)).AppendLine(",nil)");
        sb.AppendLine("\tif #g>0 then Duel.SendtoHand(g,nil,REASON_EFFECT) Duel.ConfirmCards(1-tp,g) end");
    }

    public void EmitEraScript(StringBuilder sb)
    {
        sb.Append("    const g = Duel.SelectMatchingCard(tp, null, tp, LOCATION_DECK, 0, 1, ").Append(Math.Max(1, MaxCount)).AppendLine(", null)");
        sb.AppendLine("    Duel.SendtoHand(g, null, REASON_EFFECT)");
    }

    public string DescribeChinese(bool asCost = false) =>
        $"从卡组把{Math.Max(1, MaxCount)}张{EgoActionHelpers.DescribeCardFilter(FilterType, FilterSetCode, SpecificCode)}加入手卡";
}

public sealed record SpecialSummonFromZoneAction(
    CardLocation SourceZone = CardLocation.Grave,
    CardType? FilterType = CardType.Monster,
    ushort? FilterSetCode = null,
    uint? SpecificCode = null) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        if (ctx.Duel.GetLocationCount(ctx.TriggerPlayer, CardLocation.MonsterZone) <= 0)
            return false;

        EgoGroup pool = ctx.Duel.GetMatchingGroup(
            ctx.TriggerPlayer,
            SourceZone,
            0,
            c => c.IsMonster && EgoActionHelpers.MatchesFilter(c, FilterType, FilterSetCode, SpecificCode));

        if (pool.Count == 0)
            return false;

        return ctx.Duel.SpecialSummon(Enumerable.First(pool), ctx.TriggerPlayer, CardPosition.FaceUpAttack);
    }

    public void EmitLua(StringBuilder sb)
    {
        string loc = EgoLuaConstantCatalog.FormatLocation(SourceZone);
        sb.AppendLine("\tif Duel.GetLocationCount(tp,LOCATION_MZONE)<=0 then return end");
        sb.Append("\tlocal g=Duel.SelectMatchingCard(tp,Card.IsMonster,tp,").Append(loc).AppendLine(",0,1,1,nil)");
        sb.AppendLine("\tif #g>0 then Duel.SpecialSummon(g,0,tp,tp,false,false,POS_FACEUP) end");
    }

    public void EmitEraScript(StringBuilder sb)
    {
        string loc = EgoLuaConstantCatalog.FormatLocation(SourceZone);
        sb.AppendLine("    if (Duel.GetLocationCount(tp, LOCATION_MZONE) <= 0) return");
        sb.Append("    const g = Duel.SelectMatchingCard(tp, null, tp, ").Append(loc).AppendLine(", 0, 1, 1, null)");
        sb.AppendLine("    Duel.SpecialSummon(g, 0, tp, tp, false, false, POS_FACEUP)");
    }

    public string DescribeChinese(bool asCost = false) =>
        $"从自己{EgoActionHelpers.DescribeLocation(SourceZone)}把1只{EgoActionHelpers.DescribeCardFilter(FilterType, FilterSetCode, SpecificCode)}特殊召唤";
}

public sealed record SendSelfToGraveAction(bool AsCost = false) : IEgoCardAction
{
    public bool CanExecuteAsCost(EgoEffectContext ctx) => ctx.Handler.Location != CardLocation.Grave && ctx.Handler.Location != 0;

    public bool Execute(EgoEffectContext ctx)
    {
        if (ctx.Handler.Location != CardLocation.Grave)
            ctx.Duel.SendToGrave(ctx.Handler, AsCost ? EgoReason.Cost : EgoReason.Effect);
        return true;
    }

    public void EmitLua(StringBuilder sb) =>
        sb.Append("\tDuel.SendtoGrave(e:GetHandler(),").Append(AsCost ? "REASON_COST" : "REASON_EFFECT").AppendLine(")");

    public void EmitEraScript(StringBuilder sb) =>
        sb.Append("    Duel.SendtoGrave(e.GetHandler(), ").Append(AsCost ? "REASON_COST" : "REASON_EFFECT").AppendLine(")");

    public string DescribeChinese(bool asCost = false) => "把这张卡送去墓地";
}

public sealed record StatBoostSelfAction(int Delta, bool IsDefense = false, bool Permanent = false) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        EgoResetFlags reset = Permanent ? EgoResetFlags.Event | EgoResetFlags.Standard : EgoResetFlags.PhaseEnd;
        if (IsDefense)
            ctx.Duel.AddDefenseModifier(ctx.Handler, Delta, reset);
        else
            ctx.Duel.AddAttackModifier(ctx.Handler, Delta, reset);
        return true;
    }

    public void EmitLua(StringBuilder sb)
    {
        string codeName = IsDefense ? "EFFECT_UPDATE_DEFENSE" : "EFFECT_UPDATE_ATTACK";
        string resetExpr = Permanent ? "RESET_EVENT+RESETS_STANDARD" : "RESET_EVENT+RESETS_STANDARD+RESET_PHASE+PHASE_END";
        sb.AppendLine("\tlocal c=e:GetHandler()");
        sb.AppendLine("\tlocal e1=Effect.CreateEffect(c)");
        sb.AppendLine("\te1:SetType(EFFECT_TYPE_SINGLE)");
        sb.Append("\te1:SetCode(").Append(codeName).AppendLine(")");
        sb.Append("\te1:SetValue(").Append(Delta).AppendLine(")");
        sb.Append("\te1:SetReset(").Append(resetExpr).AppendLine(")");
        sb.AppendLine("\tc:RegisterEffect(e1)");
    }

    public void EmitEraScript(StringBuilder sb)
    {
        string codeName = IsDefense ? "EFFECT_UPDATE_DEFENSE" : "EFFECT_UPDATE_ATTACK";
        string resetExpr = Permanent ? "RESET_EVENT | RESETS_STANDARD" : "RESET_EVENT | RESETS_STANDARD | RESET_PHASE_END";
        sb.AppendLine("    const h = e.GetHandler()");
        sb.AppendLine("    const boost = Effect.CreateEffect(h)");
        sb.AppendLine("    boost.SetType(EFFECT_TYPE_SINGLE)");
        sb.Append("    boost.SetCode(").Append(codeName).AppendLine(")");
        sb.Append("    boost.SetValue(").Append(Delta).AppendLine(")");
        sb.Append("    boost.SetReset(").Append(resetExpr).AppendLine(")");
        sb.AppendLine("    h.RegisterEffect(boost)");
    }

    public string DescribeChinese(bool asCost = false)
    {
        string stat = IsDefense ? "守备力" : "攻击力";
        string dur = Permanent ? "" : "直到回合结束时";
        string verb = Delta >= 0 ? $"上升{Delta}" : $"下降{Math.Abs(Delta)}";
        return $"这张卡的{stat}{dur}{verb}";
    }
}

public sealed record AddCounterSelfAction(ushort CounterType, ushort Count = 1) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        ctx.Handler.AddCounter(CounterType, Count);
        return true;
    }

    public void EmitLua(StringBuilder sb) =>
        sb.Append("\te:GetHandler():AddCounter(0x").Append(CounterType.ToString("x")).Append(',').Append(Count).AppendLine(")");

    public void EmitEraScript(StringBuilder sb) =>
        sb.Append("    e.GetHandler().AddCounter(0x").Append(CounterType.ToString("x")).Append(", ").Append(Count).AppendLine(")");

    public string DescribeChinese(bool asCost = false) => $"给这张卡放置{Count}个指示物(0x{CounterType:x})";
}

public sealed record GrantKeywordSelfAction(EgoEffectCode Keyword, bool Permanent = false) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        EgoEffect eff = ctx.Duel.CreateEffect(ctx.Handler);
        eff.Type = EgoEffectType.Single;
        eff.Code = Keyword;
        eff.Range = CardLocation.MonsterZone;
        eff.Property = EgoEffectFlag.SingleRange;
        eff.IntValue = 1;
        eff.Reset = Permanent ? EgoResetFlags.Event | EgoResetFlags.Standard : EgoResetFlags.PhaseEnd;
        ctx.Handler.RegisterEffect(eff);
        return true;
    }

    public void EmitLua(StringBuilder sb)
    {
        string codeStr = EgoLuaConstantCatalog.FormatEffectCode(Keyword);
        string resetExpr = Permanent ? "RESET_EVENT+RESETS_STANDARD" : "RESET_EVENT+RESETS_STANDARD+RESET_PHASE+PHASE_END";
        sb.AppendLine("\tlocal c=e:GetHandler()");
        sb.AppendLine("\tlocal ek=Effect.CreateEffect(c)");
        sb.AppendLine("\tek:SetType(EFFECT_TYPE_SINGLE)");
        sb.Append("\tek:SetCode(").Append(codeStr).AppendLine(")");
        sb.AppendLine("\tek:SetValue(1)");
        sb.Append("\tek:SetReset(").Append(resetExpr).AppendLine(")");
        sb.AppendLine("\tc:RegisterEffect(ek)");
    }

    public void EmitEraScript(StringBuilder sb)
    {
        string codeStr = EgoLuaConstantCatalog.FormatEffectCode(Keyword);
        string resetExpr = Permanent ? "RESET_EVENT | RESETS_STANDARD" : "RESET_EVENT | RESETS_STANDARD | RESET_PHASE_END";
        sb.AppendLine("    const h = e.GetHandler()");
        sb.AppendLine("    const ek = Effect.CreateEffect(h)");
        sb.AppendLine("    ek.SetType(EFFECT_TYPE_SINGLE)");
        sb.Append("    ek.SetCode(").Append(codeStr).AppendLine(")");
        sb.AppendLine("    ek.SetValue(1)");
        sb.Append("    ek.SetReset(").Append(resetExpr).AppendLine(")");
        sb.AppendLine("    h.RegisterEffect(ek)");
    }

    public string DescribeChinese(bool asCost = false) => Keyword switch
    {
        EgoEffectCode.Pierce => "这张卡向守备表示怪兽攻击的场合，给与攻击力超过那个守备力的数值的战斗伤害",
        EgoEffectCode.DirectAttack => "这张卡可以直接攻击",
        EgoEffectCode.IndestructibleBattle => "这张卡不会被战斗破坏",
        EgoEffectCode.IndestructibleEffect => "这张卡不会被效果破坏",
        EgoEffectCode.ExtraAttack => "这张卡在同1次的战斗阶段中可以作2次攻击",
        _ => $"这张卡获得能力（{Keyword}）"
    };
}

public sealed record NegatePreviousChainAction(bool DestroyNegated = false) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        if (ctx.ChainLinkNumber > 1)
        {
            bool ok = ctx.Duel.NegateActivation(ctx.ChainLinkNumber - 1);
            if (ok && DestroyNegated && ctx.Duel.CurrentChain.Count >= ctx.ChainLinkNumber - 1)
            {
                EgoCard prevHandler = ctx.Duel.CurrentChain[ctx.ChainLinkNumber - 2].Handler;
                if (prevHandler.IsOnField)
                    ctx.Duel.Destroy(prevHandler, EgoReason.Effect);
            }
        }
        return true;
    }

    public void EmitLua(StringBuilder sb)
    {
        sb.AppendLine("\tlocal ch=Duel.GetCurrentChain()");
        if (DestroyNegated)
            sb.AppendLine("\tif ch>1 and Duel.NegateActivation(ch-1) and re and re:GetHandler():IsRelateToEffect(re) then Duel.Destroy(eg,REASON_EFFECT) end");
        else
            sb.AppendLine("\tif ch>1 then Duel.NegateActivation(ch-1) end");
    }

    public void EmitEraScript(StringBuilder sb)
    {
        sb.AppendLine("    const ch = Duel.GetCurrentChain()");
        if (DestroyNegated)
            sb.AppendLine("    if (ch > 1 && Duel.NegateActivation(ch - 1)) { Duel.Destroy(eg, REASON_EFFECT) }");
        else
            sb.AppendLine("    if (ch > 1) { Duel.NegateActivation(ch - 1) }");
    }

    public string DescribeChinese(bool asCost = false) =>
        DestroyNegated ? "那个发动无效并破坏" : "那个发动无效";
}

/// <summary>
/// Ego 专属技能/肉鸽积木：凭空印制（Conjure）一张指定卡密的卡置入手卡/卡组/额外/场上，可选附带肉鸽改造印记。
/// </summary>
public sealed record ConjureCardAction(
    uint CardCode,
    CardLocation Destination = CardLocation.Hand,
    EgoCardStamp? InitialStamp = null,
    string? CardDisplayName = null) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx) =>
        ctx.Duel.ConjureCard(ctx.TriggerPlayer, CardCode, Destination, InitialStamp) is not null;

    public void EmitLua(StringBuilder sb)
    {
        string loc = EgoLuaConstantCatalog.FormatLocation(Destination);
        sb.AppendLine("\t-- [Ego Exclusive: ConjureCard fallback via Duel.CreateToken]");
        sb.Append("\tlocal tc=Duel.CreateToken(tp,").Append(CardCode).AppendLine(")");
        if (Destination == CardLocation.MonsterZone)
            sb.AppendLine("\tDuel.SpecialSummon(tc,0,tp,tp,false,false,POS_FACEUP)");
        else if (Destination == CardLocation.Deck)
            sb.AppendLine("\tDuel.SendtoDeck(tc,tp,SEQ_DECKSHUFFLE,REASON_RULE)");
        else
            sb.Append("\tDuel.SendtoHand(tc,tp,REASON_RULE) -- target: ").AppendLine(loc);
    }

    public void EmitEraScript(StringBuilder sb)
    {
        string loc = EgoLuaConstantCatalog.FormatLocation(Destination);
        sb.Append("    // Ego ConjureCard -> ").AppendLine(loc);
        sb.Append("    const tc = Duel.CreateToken(tp, ").Append(CardCode).AppendLine(")");
        if (Destination == CardLocation.MonsterZone)
            sb.AppendLine("    Duel.SpecialSummon(tc, 0, tp, tp, false, false, POS_FACEUP)");
        else
            sb.AppendLine("    Duel.SendtoHand(tc, tp, REASON_RULE)");
    }

    public string DescribeChinese(bool asCost = false)
    {
        string cardLabel = !string.IsNullOrWhiteSpace(CardDisplayName) ? $"「{CardDisplayName}」" : $"卡密 #{CardCode} 的卡";
        string stampSuffix = InitialStamp is not null ? $"（附带印记【{InitialStamp.Name}】）" : string.Empty;
        return $"从决斗外印制1张{cardLabel}{stampSuffix}置入自己{EgoActionHelpers.DescribeLocation(Destination)}";
    }
}

/// <summary>
/// Ego 专属肉鸽积木：在决斗中为指定区域的卡片实例永久加盖肉鸽改造印记（仅影响该实例，不污染同名卡）。
/// </summary>
public sealed record ApplyStampAction(
    EgoCardStamp Stamp,
    CardLocation TargetZone = CardLocation.Hand,
    int MaxCount = 1) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        EgoGroup pool = ctx.Duel.GetMatchingGroup(ctx.TriggerPlayer, TargetZone, 0);
        int count = Math.Min(Math.Max(1, MaxCount), pool.Count);
        int idx = 0;
        foreach (EgoCard card in pool)
        {
            if (idx++ >= count)
                break;
            ctx.Duel.ApplyStamp(card, Stamp);
        }
        return count > 0;
    }

    public void EmitLua(StringBuilder sb) =>
        sb.Append("\t-- [Ego Roguelike Stamp: ").Append(Stamp.Name).AppendLine(" (instance-level mutation, EgoOcg native)]");

    public void EmitEraScript(StringBuilder sb) =>
        sb.Append("    // [Ego Roguelike Stamp: ").Append(Stamp.Name).AppendLine("]");

    public string DescribeChinese(bool asCost = false) =>
        $"给自己{EgoActionHelpers.DescribeLocation(TargetZone)}最多{Math.Max(1, MaxCount)}张卡加盖印记【{Stamp.Name}】";
}

internal static class EgoActionHelpers
{
    public static void ForEachPlayer(EgoTargetPlayer target, int selfPlayer, Action<int> action)
    {
        int oppPlayer = 1 - selfPlayer;
        switch (target)
        {
            case EgoTargetPlayer.Self:
                action(selfPlayer);
                break;
            case EgoTargetPlayer.Opponent:
                action(oppPlayer);
                break;
            case EgoTargetPlayer.Both:
                action(selfPlayer);
                action(oppPlayer);
                break;
        }
    }

    public static void ForEachPlayerExpr(EgoTargetPlayer target, Action<string> emit)
    {
        switch (target)
        {
            case EgoTargetPlayer.Self:
                emit("tp");
                break;
            case EgoTargetPlayer.Opponent:
                emit("1-tp");
                break;
            case EgoTargetPlayer.Both:
                emit("tp");
                emit("1-tp");
                break;
        }
    }

    public static (string SelfLoc, string OppLoc) FormatPlayerLocations(EgoTargetPlayer target, CardLocation zone)
    {
        string loc = EgoLuaConstantCatalog.FormatLocation(zone);
        return target switch
        {
            EgoTargetPlayer.Self => (loc, "0"),
            EgoTargetPlayer.Opponent => ("0", loc),
            _ => (loc, loc)
        };
    }

    public static bool MatchesFilter(EgoCard card, CardType? filterType, ushort? filterSetCode, uint? specificCode)
    {
        if (specificCode is { } code && code != 0 && !card.IsCode(code))
            return false;
        if (filterType is { } ft && ft != 0 && !card.IsType(ft))
            return false;
        if (filterSetCode is { } sc && sc != 0 && !card.IsSetCard(sc))
            return false;
        return true;
    }

    public static string FormatLuaFilterPredicate(CardType? filterType, ushort? filterSetCode, uint? specificCode)
    {
        List<string> checks = [];
        if (specificCode is { } code && code != 0)
            checks.Add($"c:IsCode({code})");
        if (filterType is { } ft && ft != 0)
            checks.Add($"c:IsType({(uint)ft})");
        if (filterSetCode is { } sc && sc != 0)
            checks.Add($"c:IsSetCard(0x{sc:x})");
        string expr = checks.Count > 0 ? string.Join(" and ", checks) : "true";
        return $"local _f=function(c) return {expr} end";
    }

    public static string DescribePlayer(EgoTargetPlayer player) => player switch
    {
        EgoTargetPlayer.Self => "自己",
        EgoTargetPlayer.Opponent => "对方",
        _ => "双方"
    };

    public static string DescribeLocation(CardLocation loc) => loc switch
    {
        CardLocation.Deck => "卡组",
        CardLocation.Hand => "手卡",
        CardLocation.MonsterZone => "怪兽区域",
        CardLocation.SpellZone => "魔法与陷阱区域",
        CardLocation.FieldZone => "场地区域",
        CardLocation.Grave => "墓地",
        CardLocation.Removed => "除外状态",
        CardLocation.Extra => "额外卡组",
        CardLocation.MonsterZone | CardLocation.SpellZone => "场上",
        _ => "指定区域"
    };

    public static string DescribeCardFilter(CardType? filterType, ushort? filterSetCode, uint? specificCode)
    {
        if (specificCode is { } code && code != 0)
            return $"卡密 #{code} 的卡";
        string prefix = filterSetCode is { } sc && sc != 0 ? $"字段(0x{sc:x})" : string.Empty;
        string kind = filterType switch
        {
            CardType.Monster => "怪兽",
            CardType.Spell => "魔法卡",
            CardType.Trap => "陷阱卡",
            null => "卡",
            _ => "卡"
        };
        return prefix + kind;
    }
}

public sealed class EgoEffectBlueprint
{
    public string Name { get; init; } = "effect";
    public uint Description { get; init; }
    public EgoEffectType Type { get; init; } = EgoEffectType.Activate;
    public EgoEffectCode Code { get; init; } = EgoEffectCode.FreeChain;
    public EgoEffectFlag Property { get; init; }
    public CardLocation Range { get; init; }
    public int CountLimit { get; init; }
    public uint CountLimitCode { get; init; }
    public EgoEffectCountFlag CountLimitFlag { get; init; }
    public List<IEgoCardCondition> Conditions { get; } = [];
    public List<IEgoCardAction> CostActions { get; } = [];
    public List<IEgoCardAction> OperationActions { get; } = [];

    public EgoEffectBlueprint Require(IEgoCardCondition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        Conditions.Add(condition);
        return this;
    }

    public EgoEffectBlueprint Cost(IEgoCardAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        CostActions.Add(action);
        return this;
    }

    public EgoEffectBlueprint Do(IEgoCardAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        OperationActions.Add(action);
        return this;
    }
}

/// <summary>
/// 声明式组合卡片蓝图：采用开放封闭的 <see cref="IEgoCardCondition"/> 与 <see cref="IEgoCardAction"/> 组合，
/// 一份蓝图同时支持直接纯 C# 执行、自动合成标准 OCG 中文效果文本、导出 YGOPro/EDOPro Lua 脚本及导出真正 EraScript（<c>.ers</c>）源码。
/// </summary>
public sealed class EgoCardBlueprint
{
    private static readonly string[] CircledNumbers = ["①", "②", "③", "④", "⑤", "⑥", "⑦", "⑧", "⑨"];

    public uint CardCode { get; init; }
    public string? CardName { get; init; }
    public List<string> IncludedScripts { get; } = [];
    public List<EgoEffectBlueprint> Effects { get; } = [];

    public static EgoCardBlueprint Create(uint cardCode, string? cardName = null) =>
        new() { CardCode = cardCode, CardName = cardName };

    public EgoCardBlueprint IncludeScript(string scriptName)
    {
        if (!string.IsNullOrWhiteSpace(scriptName) && !IncludedScripts.Contains(scriptName, StringComparer.OrdinalIgnoreCase))
            IncludedScripts.Add(scriptName.Trim());
        return this;
    }

    public EgoCardBlueprint AddEffect(EgoEffectBlueprint effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        Effects.Add(effect);
        return this;
    }

    public IEgoCardScript ToCardScript() => new BlueprintCardScript(this);

    /// <summary>
    /// 根据组合积木自动合成标准 OCG 第十二期格式（①②③）中文效果文本。
    /// </summary>
    public string SynthesizeChineseText()
    {
        if (Effects.Count == 0)
            return string.Empty;

        StringBuilder sb = new(256);
        List<string> hoptIndices = [];
        List<string> duelIndices = [];

        for (int i = 0; i < Effects.Count; i++)
        {
            EgoEffectBlueprint eff = Effects[i];
            if (eff.CountLimit == 1 && (eff.CountLimitCode != 0 || CardCode != 0))
            {
                string num = i < CircledNumbers.Length ? CircledNumbers[i] : $"({i + 1})";
                if ((eff.CountLimitFlag & EgoEffectCountFlag.Duel) != 0)
                    duelIndices.Add(num);
                else
                    hoptIndices.Add(num);
            }
        }

        if (hoptIndices.Count > 0)
        {
            string joined = string.Concat(hoptIndices);
            sb.Append("这个卡名的").Append(joined).Append("的效果1回合").Append(hoptIndices.Count > 1 ? "各能" : "只能").AppendLine("使用1次。");
        }
        if (duelIndices.Count > 0)
        {
            string joined = string.Concat(duelIndices);
            sb.Append("这个卡名的").Append(joined).AppendLine("的效果在决斗中只能使用1次。");
        }

        for (int i = 0; i < Effects.Count; i++)
        {
            EgoEffectBlueprint eff = Effects[i];
            string num = i < CircledNumbers.Length ? CircledNumbers[i] : $"({i + 1})";
            sb.Append(num).Append('：');

            List<string> clauses = [];
            string timing = DescribeEffectTiming(eff);
            if (!string.IsNullOrEmpty(timing))
                clauses.Add(timing);

            foreach (IEgoCardCondition cond in eff.Conditions)
            {
                string cd = cond.DescribeChinese();
                if (!string.IsNullOrEmpty(cd))
                    clauses.Add(cd);
            }

            List<string> costs = [.. eff.CostActions.Select(static a => a.DescribeChinese(asCost: true)).Where(static s => !string.IsNullOrEmpty(s))];
            string condLead = clauses.Count > 0 ? string.Join("，", clauses) : string.Empty;
            string costLead = costs.Count > 0 ? string.Join("，", costs) : string.Empty;

            if (!string.IsNullOrEmpty(condLead) && !string.IsNullOrEmpty(costLead))
                sb.Append(condLead).Append("的场合，").Append(costLead).Append("才能发动。");
            else if (!string.IsNullOrEmpty(condLead))
                sb.Append(condLead).Append(condLead.EndsWith("时", StringComparison.Ordinal) ? "才能发动。" : "的场合才能发动。");
            else if (!string.IsNullOrEmpty(costLead))
                sb.Append(costLead).Append("才能发动。");

            List<string> ops = [.. eff.OperationActions.Select(static a => a.DescribeChinese(asCost: false)).Where(static s => !string.IsNullOrEmpty(s))];
            if (ops.Count > 0)
                sb.Append(string.Join("。那之后，", ops)).Append('。');

            if (i < Effects.Count - 1)
                sb.AppendLine();
        }

        return sb.ToString().Trim();
    }

    private static string DescribeEffectTiming(EgoEffectBlueprint eff)
    {
        if ((eff.Type & EgoEffectType.Ignition) != 0)
            return "自己的主要阶段";
        if ((eff.Type & EgoEffectType.QuickOptional) != 0 && eff.Code == EgoEffectCode.FreeChain)
            return "自己·对方回合";
        return eff.Code switch
        {
            EgoEffectCode.EventSummonSuccess => "这张卡召唤成功",
            EgoEffectCode.EventSpSummonSuccess => "这张卡特殊召唤成功",
            EgoEffectCode.EventFlip or EgoEffectCode.EventFlipSummonSuccess => "这张卡反转",
            EgoEffectCode.EventToGrave => "这张卡被送去墓地",
            EgoEffectCode.EventDestroyed => "这张卡被破坏",
            EgoEffectCode.EventBattleDestroying => "这张卡战斗破坏对方怪兽",
            EgoEffectCode.EventRemove => "这张卡被除外",
            _ => string.Empty
        };
    }

    public static EgoEffect RegisterEffectBlueprint(EgoDuel duel, EgoCard card, EgoEffectBlueprint eb, uint defaultCardCode = 0)
    {
        ArgumentNullException.ThrowIfNull(duel);
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(eb);

        EgoEffect effect = duel.CreateEffect(card);
        effect.Description = eb.Description;
        effect.SetOfficialType(eb.Type);
        effect.Code = eb.Code;
        effect.Property |= eb.Property;
        if (eb.Range != 0)
            effect.Range = eb.Range;

        if (eb.CountLimit > 0)
        {
            uint rawLimitCode = eb.CountLimitCode != 0 ? eb.CountLimitCode : defaultCardCode;
            effect.SetCountLimit(eb.CountLimit, rawLimitCode, (uint)eb.CountLimitFlag);
        }

        if (eb.Conditions.Count > 0)
            effect.Condition = ctx => eb.Conditions.All(c => c.Evaluate(ctx));

        if (eb.CostActions.Count > 0)
        {
            effect.Cost = ctx =>
                eb.CostActions.All(a => a.CanExecuteAsCost(ctx)) &&
                eb.CostActions.All(a => a.Execute(ctx));
        }

        if (eb.OperationActions.Count > 0)
        {
            effect.Operation = ctx =>
            {
                foreach (IEgoCardAction action in eb.OperationActions)
                {
                    if (duel.IsEnded)
                        break;
                    action.Execute(ctx);
                }
            };
        }

        card.RegisterEffect(effect);
        return effect;
    }

    private sealed class BlueprintCardScript(EgoCardBlueprint blueprint) : IEgoCardScript
    {
        public void InitializeCard(EgoDuel duel, EgoCard card)
        {
            foreach (string inc in blueprint.IncludedScripts)
                duel.LoadScript(inc);

            foreach (EgoEffectBlueprint eb in blueprint.Effects)
                RegisterEffectBlueprint(duel, card, eb, blueprint.CardCode);
        }
    }
}
