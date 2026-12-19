namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private bool IsLastFusionCard()
    {
        int count = 0;
        if (activate_TearlamentsScheiren_2) ++count;
        if (activate_TearlamentsHavnis_2) ++count;
        if (activate_TearlamentsMerrli_2) ++count;
        return count >= 2;
    }

    // 三个墓地效果共用本连锁的额外卡组与素材池，按梅洛、哈弗尼斯、塞壬的顺序响应询问。
    private readonly FusionPlan[] fusionPlans = [new(), new(), new()];

    private sealed class FusionPlan
    {
        public ClientCard Target;
        public bool ChooseTargetLater;
        public int DeferredMaterials;
        public int ReservedMaterials;
        public bool FirstMaterial;

        public void Defer()
        {
            Target = null;
            ReservedMaterials = 0;
            ChooseTargetLater = true;
            DeferredMaterials = 2;
        }

        public void Reset()
        {
            Target = null;
            ChooseTargetLater = false;
            DeferredMaterials = ReservedMaterials = 0;
            FirstMaterial = false;
        }
    }

    private bool CheckFusion(int index, int id)
    {
        if (fusionExtra.Count == 0) return false;
        var route = Duel.Player == 0 ? ChooseOwnTurnFusion() : ChooseOpponentTurnFusion();
        if (route == null) return false;

        var materials = new List<ClientCard>(fusionMaterial);
        materials.Remove(Card);
        materials.RemoveAll(c => c == null || !MatchesFusionRoute(c, route.Value));
        bool mayMill = chainCandidates.Any(c => c?.Id is CardId.AgidotheAncientSentinel
            or CardId.KelbektheAncientVanguard or CardId.TearlamentsSulliek);
        if ((materials.Count == 0 && !mayMill) || (Duel.Player == 0 && HasTwoFusionTriggers()))
        {
            if (!remainCards.Contains(Card)) remainCards.Add(Card);
            return false;
        }

        switch (id)
        {
            case CardId.TearlamentsScheiren: activate_TearlamentsScheiren_2 = true; break;
            case CardId.TearlamentsHavnis: activate_TearlamentsHavnis_2 = true; break;
            case CardId.TearlamentsMerrli: activate_TearlamentsMerrli_2 = true; break;
        }

        if (mayMill) fusionPlans[index].Defer();
        else ReserveFusion(index, route.Value.Target, materials);
        return true;
    }

    private bool HasTwoFusionTriggers() => Duel.CurrentChain
        .Where(c => c != null && c.Controller != 1 && IsFusionTrigger(c.Id))
        .Select(c => c.Id).Distinct().Take(2).Count() == 2;

    private static bool IsFusionTrigger(int id) =>
        id is CardId.TearlamentsMerrli or CardId.TearlamentsHavnis or CardId.TearlamentsScheiren;

    private void ReserveFusion(int index, int target, List<ClientCard> materials)
    {
        materials.Sort(CardContainer.CompareCardAttack);
        var ranked = GetDefaultMaterial(materials);
        var plan = fusionPlans[index];
        plan.Target = fusionExtra.First(c => c.Id == target);
        fusionExtra.Remove(plan.Target);
        var partner = ranked.FirstOrDefault();
        ClientCard third = null;
        if (target == CardId.TearlamentsKaleidoHeart)
        {
            third = partner?.Id == CardId.TearlamentsReinoheart
                ? ranked.ElementAtOrDefault(1)
                : ranked.FirstOrDefault(c => c.Id == CardId.TearlamentsReinoheart);
            if (third == null)
            {
                plan.Defer();
                return;
            }
        }

        // 预留素材只约束同一连锁的后续规划。结算时仍需按实际候选重新排序。
        plan.FirstMaterial = true;
        plan.ReservedMaterials = 1;
        fusionMaterial.Remove(Card);
        if (partner != null)
        {
            fusionMaterial.Remove(partner);
            plan.ReservedMaterials++;
        }
        if (third != null)
        {
            fusionMaterial.Remove(third);
            plan.ReservedMaterials++;
        }
        if (Duel.Player != 0 && index > 0 && fusionPlans[0].Target != null && target == CardId.ElShaddollWinda)
            (fusionPlans[0].Target, plan.Target) = (plan.Target, fusionPlans[0].Target);
    }

    private bool FusionEffect(int id)
    {
        if (!fusionChainStarted) BeginFusionChain();
        int index = id switch
        {
            CardId.TearlamentsHavnis => 1,
            CardId.TearlamentsMerrli => 2,
            _ => 0
        };
        if (!CheckFusion(index, id)) return false;
        SetSpSummon();
        return true;
    }
}
