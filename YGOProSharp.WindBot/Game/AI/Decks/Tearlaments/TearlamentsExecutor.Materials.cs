namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private List<ClientCard> GetDefaultMaterial(IList<ClientCard> cards)
    {
        List<ClientCard> priority = [];
        List<ClientCard> freeZone = [];
        List<ClientCard> grave = [];
        List<ClientCard> field = [];
        List<ClientCard> hand = [];
        List<ClientCard> pendingEffects = [];
        List<ClientCard> protectedMonsters = [];

        foreach (var card in Duel.CurrentChain)
        {
            if (card != null && IsFusionTrigger(card.Id) && !HasInList(pendingEffects, card.Id) && cards.Contains(card))
                pendingEffects.Add(card);
        }
        priority.AddRange(remainCards.Where(c => c != null && cards.Contains(c)));

        foreach (var card in cards)
        {
            if (card == null || freeZone.Contains(card) || priority.Contains(card) || pendingEffects.Contains(card) ||
                grave.Contains(card) || field.Contains(card) || hand.Contains(card)) continue;
            if (card.Id == CardId.ElShaddollWinda && card.IsFaceup() && card.Location == CardLocation.MonsterZone && !card.IsDisabled()) priority.Add(card);
            else if (card.Id != CardId.TearlamentsRulkallos && freeZone.Count() <= 0 && card.Location == CardLocation.MonsterZone && Bot.GetMonstersInMainZone().Count > 4)
            {
                freeZone.Add(card);
            }
            else if (card.Location == CardLocation.Grave)
            {
                if (KeepGraveMaterial(card, pendingEffects))
                {
                    pendingEffects.Add(card);
                }
                else grave.Add(card);
            }
            else if (card.Location == CardLocation.Hand)
            {
                if (card.Id == CardId.TearlamentsReinoheart) hand.Insert(0, card);
                else if (Duel.Player == 1 && card.Id == CardId.TearlamentsHavnis && !activate_TearlamentsHavnis_1) pendingEffects.Add(card);
                else hand.Add(card);
            }
            else if (card.Location == CardLocation.MonsterZone)
            {
                if (card.Id == CardId.TearlamentsKitkallos && card.IsDisabled()) pendingEffects.Add(card);
                else if (card.Id == CardId.TearlamentsKitkallos) protectedMonsters.Insert(0, card);
                else if (card.Id == CardId.TearlamentsRulkallos
                    || card.Id == CardId.TearlamentsKaleidoHeart || card.Id == CardId.PredaplantDragostapelia ||
                    (Duel.Player == 1 && card.Id == CardId.ElShaddollWinda)) protectedMonsters.Add(card);
                else field.Add(card);
            }
            else field.Add(card);
        }

        priority.AddRange(freeZone);
        priority.AddRange(grave);
        priority.AddRange(hand);
        priority.AddRange(field);
        priority.AddRange(pendingEffects);
        priority.AddRange(protectedMonsters);
        return priority;
    }

    private bool KeepGraveMaterial(ClientCard card, List<ClientCard> pendingEffects)
    {
        if (card == reservedMillTarget) return true;
        if (HasInList(pendingEffects, card.Id)) return false;
        bool available = card.Id switch
        {
            CardId.TearlamentsScheiren => !activate_TearlamentsScheiren_2,
            CardId.TearlamentsMerrli => !activate_TearlamentsMerrli_2,
            CardId.TearlamentsHavnis => !activate_TearlamentsHavnis_2,
            _ => false
        };
        int candidates = chainCandidates.Count(c => c?.Id == card.Id);
        return (available && candidates > 0) || (candidates == 1 && chainCandidates.Contains(card)
            && Duel.CurrentChain.Any(c => c?.Id == card.Id));
    }

    public override IList<ClientCard> OnSelectFusionMaterial(IList<ClientCard> cards, int min, int max)
    {
        if (AI.HaveSelectedCards()) return null;

        for (int i = fusionPlans.Length - 1; i >= 0; --i)
        {
            var plan = fusionPlans[i];
            bool deferred = plan.DeferredMaterials > 0;
            if (!deferred && plan.ReservedMaterials == 0) continue;
            bool preferReinoheart = deferred || plan.FirstMaterial;
            if (deferred) plan.DeferredMaterials--;
            else
            {
                plan.ReservedMaterials--;
                plan.FirstMaterial = false;
            }

            if (preferReinoheart)
            {
                var keys = cards.Where(c => c?.Id == CardId.TearlamentsReinoheart && c.Location != CardLocation.MonsterZone).ToList();
                if (keys.Count > 0) return Util.CheckSelectCount(keys, cards, min, max);
            }
            // 延后决定时用协议给出的顺序，预留过素材时优先低攻击力。
            var candidates = cards.ToList();
            if (!deferred) candidates.Sort(CardContainer.CompareCardAttack);
            return Util.CheckSelectCount(GetDefaultMaterial(candidates), cards, min, max);
        }
        return base.OnSelectFusionMaterial(cards, min, max);
    }
}
