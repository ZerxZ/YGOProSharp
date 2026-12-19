using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Scripting;

/// <summary>
/// 内置经典示例卡脚（由 Roslyn 源生成器 <c>EgoOcgBindingGenerator</c> 自动汇总生成 <c>EgoBuiltInCardScripts.RegisterAll</c>）。
/// </summary>
[EgoBuiltInCardScript(55144522, "Pot of Greed / 强欲之壶")]
public sealed class PotOfGreedScript : IEgoCardScript
{
    public void InitializeCard(EgoDuel duel, EgoCard card)
    {
        EgoEffect e1 = duel.CreateEffect(card);
        e1.Type = EgoEffectType.Activate;
        e1.Code = EgoEffectCode.FreeChain;
        e1.Operation = static ctx => ctx.Duel.Draw(ctx.TriggerPlayer, 2, EgoReason.Effect);
        card.RegisterEffect(e1);
    }
}

[EgoBuiltInCardScript(76103675, "Sparks / 火球")]
public sealed class SparksScript : IEgoCardScript
{
    public void InitializeCard(EgoDuel duel, EgoCard card)
    {
        EgoEffect e1 = duel.CreateEffect(card);
        e1.Type = EgoEffectType.Activate;
        e1.Code = EgoEffectCode.FreeChain;
        e1.Operation = static ctx => ctx.Duel.Damage(1 - ctx.TriggerPlayer, 200, EgoReason.Effect);
        card.RegisterEffect(e1);
    }
}

[EgoBuiltInCardScript(84257639, "Dian Keto the Cure Master / 治疗之神 迪安·凯特")]
public sealed class DianKetoScript : IEgoCardScript
{
    public void InitializeCard(EgoDuel duel, EgoCard card)
    {
        EgoEffect e1 = duel.CreateEffect(card);
        e1.Type = EgoEffectType.Activate;
        e1.Code = EgoEffectCode.FreeChain;
        e1.Operation = static ctx => ctx.Duel.Recover(ctx.TriggerPlayer, 1000, EgoReason.Effect);
        card.RegisterEffect(e1);
    }
}

[EgoBuiltInCardScript(12580477, "Raigeki / 雷击")]
public sealed class RaigekiScript : IEgoCardScript
{
    public void InitializeCard(EgoDuel duel, EgoCard card)
    {
        EgoEffect e1 = duel.CreateEffect(card);
        e1.Type = EgoEffectType.Activate;
        e1.Code = EgoEffectCode.FreeChain;
        e1.Operation = static ctx =>
        {
            List<EgoCard> monsters = ctx.Duel.GetPlayerField(1 - ctx.TriggerPlayer).EnumerateMonsters().ToList();
            for (int i = 0; i < monsters.Count; i++)
                ctx.Duel.Destroy(monsters[i], EgoReason.Effect);
        };
        card.RegisterEffect(e1);
    }
}

[EgoBuiltInCardScript(53129443, "Dark Hole / 黑洞")]
public sealed class DarkHoleScript : IEgoCardScript
{
    public void InitializeCard(EgoDuel duel, EgoCard card)
    {
        EgoEffect e1 = duel.CreateEffect(card);
        e1.Type = EgoEffectType.Activate;
        e1.Code = EgoEffectCode.FreeChain;
        e1.Operation = static ctx =>
        {
            List<EgoCard> monsters = ctx.Duel.GetPlayerField(0).EnumerateMonsters()
                .Concat(ctx.Duel.GetPlayerField(1).EnumerateMonsters())
                .ToList();
            for (int i = 0; i < monsters.Count; i++)
                ctx.Duel.Destroy(monsters[i], EgoReason.Effect);
        };
        card.RegisterEffect(e1);
    }
}

[EgoBuiltInCardScript(41420027, "Solemn Counter / 神之反击")]
public sealed class SolemnCounterScript : IEgoCardScript
{
    public void InitializeCard(EgoDuel duel, EgoCard card)
    {
        EgoEffect e1 = duel.CreateEffect(card);
        e1.Type = EgoEffectType.Activate;
        e1.Code = EgoEffectCode.FreeChain;
        e1.Condition = static ctx => ctx.Duel.CurrentChain.Count > 0;
        e1.Cost = static ctx =>
        {
            int lp = ctx.Duel.GetPlayerField(ctx.TriggerPlayer).LifePoints;
            int cost = Math.Max(1, lp / 2);
            return ctx.Duel.PayLpCost(ctx.TriggerPlayer, cost);
        };
        e1.Operation = static ctx =>
        {
            if (ctx.ChainLinkNumber > 1)
                ctx.Duel.NegateActivation(ctx.ChainLinkNumber - 1);
        };
        card.RegisterEffect(e1);
    }
}
