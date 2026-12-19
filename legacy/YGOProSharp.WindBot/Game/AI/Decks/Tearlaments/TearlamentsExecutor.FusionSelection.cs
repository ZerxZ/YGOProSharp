namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private IList<ClientCard> SelectFusionTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, cancelable) = prompt;
        for (int i = fusionPlans.Length - 1; i >= 0; --i)
        {
            var plan = fusionPlans[i];
            if (plan.ChooseTargetLater)
            {
                plan.ChooseTargetLater = false;
                if (Duel.Player != 0) return SelectOpponentTurnFusion(prompt, plan);
                if (SelectOwnTurnFusion(prompt, plan) is { } selected) return selected;
            }
            if (plan.Target == null) continue;
            if (!cards.Contains(plan.Target)) return null;
            var target = plan.Target;
            plan.Target = null;
            return Util.CheckSelectCount([target], cards, min, max);
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private IList<ClientCard> SelectOwnTurnFusion(CardSelectionPrompt prompt, FusionPlan plan)
    {
        var (cards, min, max, _, _) = prompt;
        var dragostapelia = cards.Where(c => c?.Id == CardId.PredaplantDragostapelia).ToList();
        if (dragostapelia.Count > 0 && Bot.HasInMonstersZone(CardId.ElShaddollWinda, true, false, true))
            return Util.CheckSelectCount(dragostapelia, cards, min, max);

        var kitkallos = cards.Where(c => c?.Id == CardId.TearlamentsKitkallos).ToList();
        if (kitkallos.Count > 0 && ((!activate_TearlamentsKitkallos_1 && HasFusionTriggerInDeck()) || !activate_TearlamentsKitkallos_2))
        {
            summonedKitkallos = true;
            return Util.CheckSelectCount(kitkallos, cards, min, max);
        }

        var kaleido = cards.Where(c => c?.Id == CardId.TearlamentsKaleidoHeart).ToList();
        if (kaleido.Count > 0 && CanPlanFusion(flag: FusionOptions.TearlamentsKaleidoHeart))
        {
            plan.DeferredMaterials++;
            return Util.CheckSelectCount(kaleido, cards, min, max);
        }

        var rulkallos = cards.Where(c => c?.Id == CardId.TearlamentsRulkallos).ToList();
        if (Bot.Graveyard.Any(c => c?.Id == CardId.TearlamentsKitkallos)
            || (Bot.MonsterZone.Any(c => c?.Id == CardId.TearlamentsKitkallos && c.IsFaceup()) && rulkallos.Count > 0))
        {
            activate_TearlamentsRulkallos_2 = false;
            return Util.CheckSelectCount(rulkallos, cards, min, max);
        }
        if (dragostapelia.Count > 0 && CanPlanFusion(flag: FusionOptions.PredaplantDragostapelia))
            return Util.CheckSelectCount(dragostapelia, cards, min, max);

        if (kitkallos.Count == 0) return null;
        var material = GetDefaultMaterial(fusionMaterial);
        int onField = material.Count(c => c?.Id == CardId.TearlamentsKitkallos && c.Location == CardLocation.MonsterZone);
        if (material.Count <= 2 && ((onField > 0 && activate_TearlamentsKitkallos_1) || onField > 1))
        {
            if (dragostapelia.Count > 0)
            {
                activate_TearlamentsRulkallos_2 = false;
                return Util.CheckSelectCount(dragostapelia, cards, min, max);
            }
            summonedKitkallos = true;
        }
        return Util.CheckSelectCount(kitkallos, cards, min, max);
    }

    private IList<ClientCard> SelectOpponentTurnFusion(CardSelectionPrompt prompt, FusionPlan plan)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> res = cards.Where(card => card != null && card.Id == CardId.TearlamentsKitkallos).ToList();

        if (res.Count > 0 && !activate_TearlamentsKitkallos_1 && HasFusionTriggerInDeck() && Bot.GetMonstersInMainZone().Count < 4)
        {
            summonedKitkallos = true;
            return Util.CheckSelectCount(res, cards, min, max);
        }

        res = cards.Where(card => card != null && card.Id == CardId.TearlamentsRulkallos).ToList();
        if (res.Count > 0) return Util.CheckSelectCount(res, cards, min, max);
        res = cards.Where(card => card != null && card.Id == CardId.TearlamentsKaleidoHeart).ToList();

        if (res.Count > 0 && ShouldRemoveWithKaleidoHeart())
        {
            plan.DeferredMaterials++;
            return Util.CheckSelectCount(res, cards, min, max);
        }

        res = cards.Where(card => card != null && card.Id == CardId.ElShaddollWinda).ToList();
        if (res.Count > 0) return Util.CheckSelectCount(res, cards, min, max);
        res = cards.Where(card => card != null && card.Id == CardId.PredaplantDragostapelia).ToList();
        if (res.Count > 0 && CanPlanFusion(flag: FusionOptions.PredaplantDragostapelia))
        {
            return Util.CheckSelectCount(res, cards, min, max);
        }
        res = cards.Where(card => card != null && card.Id == CardId.TearlamentsKaleidoHeart).ToList();
        if (res.Count > 0 && CanPlanFusion(flag: FusionOptions.TearlamentsKaleidoHeart))
        {
            return Util.CheckSelectCount(res, cards, min, max);
        }
        res = cards.Where(card => card != null && card.Id == CardId.TearlamentsKitkallos).ToList();
        if (res.Count > 0)
        {
            summonedKitkallos = true;
            return Util.CheckSelectCount(res, cards, min, max);
        }
        return null;
    }
}
