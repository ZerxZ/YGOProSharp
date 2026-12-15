namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (!ResolvePendingEffects()) return null;
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        if (pendingSelections.Remove(Select.NormalThunderDragon)) return SelectThunderDragonCopies(prompt);
        if (pendingSelections.Remove(Select.ChaosSpaceCost))
        {
            pendingSelections.Add(Select.ChaosSpaceSearch);
            return SelectChaosSpaceCost(prompt);
        }
        if (pendingSelections.Remove(Select.ChaosSpaceSearch)) return SelectChaosSpaceSearch(prompt);
        if (pendingSelections.Remove(Select.ThunderDragonColossus)) return SelectColossusTribute(prompt);
        if (pendingSelections.Remove(Select.AccesscodeTalker)) return SelectAccesscodeCost(prompt);
        if (pendingSelections.Remove(Select.DestroyReplace) && min == max && min is 1 or 2)
            return min == 1 ? SelectColossusProtection(prompt) : SelectTitanProtection(prompt);

        if (hint == HintMsg.FusionMaterial) return SelectThunderFusionMaterials(prompt);
        if (Duel.Phase == DuelPhase.End && hint == HintMsg.AddToHand) return SelectEndPhaseDragon(prompt);
        if (hint == HintMsg.OperateCard) return SelectChaosCreatorTargets(prompt);
        if (pendingSelections.Remove(Select.TheChaosCreator))
        {
            var ranked = cards.ToList();
            ranked.Sort(CardContainer.CompareCardAttack);
            if (ranked.Count == 0) return null;
            if (ranked[0].Attack < ranked[^1].Attack) ranked.Reverse();
            return Util.CheckSelectCount(ranked, cards, min, max);
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private bool ResolvePendingEffects()
    {
        // 替代破坏的询问可能插入其他选卡流程。沿用原有优先级，遇到无法区分的组合则回退。
        if (pendingSelections.Count <= 1) return true;
        if (pendingSelections.Count == 2 && (pendingSelections.Remove(Select.DestroyReplace)
            || pendingSelections.Remove(Select.TheChaosCreator))) return true;
        ResetFlag();
        return false;
    }

    private IList<ClientCard> SelectThunderDragonCopies(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (cards.Count <= 1 || cards.Any(c => c != null && c.Controller != 0)) return null;
        bool needBoth = (Bot.HasInHand(CardId.ChaosSpace) && !activate_ChaosSpace_hand)
            || (Bot.HasInHand(CardId.AloofLupine) && !isSummoned && GetRemainingThunderCount(true) > 0);
        bool keepCopy = (Bot.HasInHand(CardId.ThunderDragonFusion) && !activate_ThunderDragonFusion)
            || HasInZoneNoActivate(CardId.BlackDragonCollapserpent, CardLocation.Hand)
            || HasInZoneNoActivate(CardId.BystialDruiswurm, CardLocation.Hand)
            || HasInZoneNoActivate(CardId.BystialMagnamhut, CardLocation.Hand)
            || HasInZoneNoActivate(CardId.TheBystialLubellion, CardLocation.Hand)
            || HasInZoneNoActivate(CardId.ThunderDragonhawk, CardLocation.Hand);
        int count = needBoth || !keepCopy ? max : min;
        return Util.CheckSelectCount(cards, cards, count, count);
    }

    private IList<ClientCard> SelectEndPhaseDragon(CardSelectionPrompt prompt)
    {
        var ranked = prompt.Cards.Where(c => c != null).OrderBy(c => c.Id switch
        {
            CardId.BystialDruiswurm => 0,
            CardId.WhiteDragonWyverburster or CardId.BlackDragonCollapserpent => 1,
            _ => 2
        }).ToList();
        return ranked.Count == 0 ? null : Util.CheckSelectCount(ranked, prompt.Cards, prompt.Min, prompt.Max);
    }
}
