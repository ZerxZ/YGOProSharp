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
/// 多态可扩展卡片发动条件契约：单一事实源同时封装 C# 运行时求值与 Lua / EraScript 代码发射，杜绝重复 switch。
/// </summary>
public interface IEgoCardCondition
{
    bool Evaluate(EgoEffectContext ctx);
    void EmitLuaGuard(StringBuilder sb);
    void EmitEraScriptGuard(StringBuilder sb);
}

/// <summary>
/// 多态可扩展卡片动作契约：单一事实源同时封装运行时执行、可选代价预检与 Lua / EraScript 代码发射。
/// </summary>
public interface IEgoCardAction
{
    bool Execute(EgoEffectContext ctx);
    void EmitLuaCostCheck(StringBuilder sb) { }
    void EmitLua(StringBuilder sb);
    void EmitEraScriptCostCheck(StringBuilder sb) { }
    void EmitEraScript(StringBuilder sb);
}

public sealed record MinLifePointsCondition(int MinLp) : IEgoCardCondition
{
    public bool Evaluate(EgoEffectContext ctx) => ctx.Duel.GetPlayerField(ctx.TriggerPlayer).LifePoints >= MinLp;
    public void EmitLuaGuard(StringBuilder sb) => sb.Append("\tif Duel.GetLP(tp)<").Append(MinLp).AppendLine(" then return false end");
    public void EmitEraScriptGuard(StringBuilder sb) => sb.Append("    if (Duel.GetLP(tp) < ").Append(MinLp).AppendLine(") return false");
}

public sealed record MinOpponentMonstersCondition(int MinCount) : IEgoCardCondition
{
    public bool Evaluate(EgoEffectContext ctx) => ctx.Duel.GetPlayerField(1 - ctx.TriggerPlayer).GetMainMonsterCount() >= MinCount;
    public void EmitLuaGuard(StringBuilder sb) => sb.Append("\tif Duel.GetFieldGroupCount(tp,0,LOCATION_MZONE)<").Append(MinCount).AppendLine(" then return false end");
    public void EmitEraScriptGuard(StringBuilder sb) => sb.Append("    if (Duel.GetFieldGroupCount(tp, 0, LOCATION_MZONE) < ").Append(MinCount).AppendLine(") return false");
}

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
}

public sealed record PayLpCostAction(int Cost) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx) => ctx.Duel.PayLpCost(ctx.TriggerPlayer, Cost);
    public void EmitLuaCostCheck(StringBuilder sb) => sb.Append("\t\tif not Duel.CheckLPCost(tp,").Append(Cost).AppendLine(") then return false end");
    public void EmitLua(StringBuilder sb) => sb.Append("\tDuel.PayLPCost(tp,").Append(Cost).AppendLine(")");
    public void EmitEraScriptCostCheck(StringBuilder sb) => sb.Append("        if (!Duel.CheckLPCost(tp, ").Append(Cost).AppendLine(")) return false");
    public void EmitEraScript(StringBuilder sb) => sb.Append("    Duel.PayLPCost(tp, ").Append(Cost).AppendLine(")");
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
        sb.Append("\tlocal g=Duel.GetMatchingGroup(nil,tp,").Append(selfLoc).AppendLine(",LOCATION_MZONE,nil)");
        sb.AppendLine("\tDuel.Destroy(g,REASON_EFFECT)");
    }

    public void EmitEraScript(StringBuilder sb)
    {
        string selfLoc = IncludeSelfField ? "LOCATION_MZONE" : "0";
        sb.Append("    const g = Duel.GetMatchingGroup(tp, ").Append(selfLoc).AppendLine(", LOCATION_MZONE)");
        sb.AppendLine("    Duel.Destroy(g, REASON_EFFECT)");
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
        sb.AppendLine("\tlocal g=Duel.GetMatchingGroup(nil,tp,0,LOCATION_MZONE,nil)");
        sb.AppendLine("\tDuel.Remove(g,POS_FACEUP,REASON_EFFECT)");
    }

    public void EmitEraScript(StringBuilder sb)
    {
        sb.AppendLine("    const g = Duel.GetMatchingGroup(tp, 0, LOCATION_MZONE)");
        sb.AppendLine("    Duel.Remove(g, POS_FACEUP, REASON_EFFECT)");
    }
}

public sealed record SendSelfToGraveAction(bool AsCost = false) : IEgoCardAction
{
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
}

public sealed record StatBoostSelfAction(int Delta, bool IsDefense = false) : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        if (IsDefense)
            ctx.Duel.AddDefenseModifier(ctx.Handler, Delta, EgoResetFlags.PhaseEnd);
        else
            ctx.Duel.AddAttackModifier(ctx.Handler, Delta, EgoResetFlags.PhaseEnd);
        return true;
    }

    public void EmitLua(StringBuilder sb)
    {
        string codeName = IsDefense ? "EFFECT_UPDATE_DEFENSE" : "EFFECT_UPDATE_ATTACK";
        sb.AppendLine("\tlocal c=e:GetHandler()");
        sb.AppendLine("\tlocal e1=Effect.CreateEffect(c)");
        sb.AppendLine("\te1:SetType(EFFECT_TYPE_SINGLE)");
        sb.Append("\te1:SetCode(").Append(codeName).AppendLine(")");
        sb.Append("\te1:SetValue(").Append(Delta).AppendLine(")");
        sb.AppendLine("\te1:SetReset(RESET_EVENT+RESETS_STANDARD+RESET_PHASE+PHASE_END)");
        sb.AppendLine("\tc:RegisterEffect(e1)");
    }

    public void EmitEraScript(StringBuilder sb)
    {
        string codeName = IsDefense ? "EFFECT_UPDATE_DEFENSE" : "EFFECT_UPDATE_ATTACK";
        sb.AppendLine("    const h = e.GetHandler()");
        sb.AppendLine("    const boost = Effect.CreateEffect(h)");
        sb.AppendLine("    boost.SetType(EFFECT_TYPE_SINGLE)");
        sb.Append("    boost.SetCode(").Append(codeName).AppendLine(")");
        sb.Append("    boost.SetValue(").Append(Delta).AppendLine(")");
        sb.AppendLine("    boost.SetReset(RESET_EVENT | RESETS_STANDARD | RESET_PHASE_END)");
        sb.AppendLine("    h.RegisterEffect(boost)");
    }
}

public sealed record NegatePreviousChainAction : IEgoCardAction
{
    public bool Execute(EgoEffectContext ctx)
    {
        if (ctx.ChainLinkNumber > 1)
            ctx.Duel.NegateActivation(ctx.ChainLinkNumber - 1);
        return true;
    }

    public void EmitLua(StringBuilder sb)
    {
        sb.AppendLine("\tlocal ch=Duel.GetCurrentChain()");
        sb.AppendLine("\tif ch>1 then Duel.NegateActivation(ch-1) end");
    }

    public void EmitEraScript(StringBuilder sb)
    {
        sb.AppendLine("    const ch = Duel.GetCurrentChain()");
        sb.AppendLine("    if (ch > 1) { Duel.NegateActivation(ch - 1) }");
    }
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
}

public sealed class EgoEffectBlueprint
{
    public string Name { get; init; } = "effect";
    public uint Description { get; init; }
    public EgoEffectType Type { get; init; } = EgoEffectType.Activate;
    public EgoEffectCode Code { get; init; } = EgoEffectCode.FreeChain;
    public CardLocation Range { get; init; }
    public int CountLimit { get; init; }
    public uint CountLimitCode { get; init; }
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
/// 一份蓝图同时支持直接纯 C# 执行、导出 YGOPro/EDOPro Lua 脚本及导出真正 EraScript（<c>.ers</c>）源码。
/// </summary>
public sealed class EgoCardBlueprint
{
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

    private sealed class BlueprintCardScript(EgoCardBlueprint blueprint) : IEgoCardScript
    {
        public void InitializeCard(EgoDuel duel, EgoCard card)
        {
            foreach (string inc in blueprint.IncludedScripts)
                duel.LoadScript(inc);

            foreach (EgoEffectBlueprint eb in blueprint.Effects)
            {
                EgoEffect effect = duel.CreateEffect(card);
                effect.Description = eb.Description;
                effect.Type = eb.Type;
                effect.Code = eb.Code;
                effect.Range = eb.Range;
                effect.CountLimit = eb.CountLimit;
                effect.CountLimitCode = eb.CountLimitCode != 0 ? eb.CountLimitCode : (eb.CountLimit > 0 ? blueprint.CardCode : 0U);

                if (eb.Conditions.Count > 0)
                    effect.Condition = ctx => eb.Conditions.All(c => c.Evaluate(ctx));

                if (eb.CostActions.Count > 0)
                    effect.Cost = ctx => eb.CostActions.All(a => a.Execute(ctx));

                if (eb.OperationActions.Count > 0)
                    effect.Operation = ctx =>
                    {
                        foreach (IEgoCardAction action in eb.OperationActions)
                            action.Execute(ctx);
                    };

                card.RegisterEffect(effect);
            }
        }
    }
}
