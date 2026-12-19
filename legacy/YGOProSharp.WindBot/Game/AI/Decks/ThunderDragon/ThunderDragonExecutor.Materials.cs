namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private IList<ClientCard> SelectColossusTribute(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (cards.Count < 2) return null;
        var ranked = cards.ToList();
        ranked.Sort(CardContainer.CompareCardAttack);
        for (int i = 1; i < ranked.Count; ++i)
        {
            int id = ranked[i].Id;
            if (id is not (CardId.ThunderDragonroar or CardId.ThunderDragondark or CardId.ThunderDragonmatrix)) continue;
            if (id == CardId.ThunderDragonroar && Bot.GetMonstersInMainZone().Count >= 5) continue;
            if (HasInZoneNoActivate(id, CardLocation.MonsterZone)) (ranked[i], ranked[0]) = (ranked[0], ranked[i]);
        }
        return Util.CheckSelectCount(ranked, cards, min, max);
    }

    private IList<ClientCard> SelectAccesscodeCost(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        var costs = cards.Where(c => c != null).ToList();
        if (costs.Count == 0) return null;
        costs.Sort(CardContainer.CompareCardAttack);
        costs = costs.OrderByDescending(c => c.Location == CardLocation.Grave).ToList();
        int index = GetAttIndex((CardAttribute)costs[0].Attribute);
        if (index > 0) selectAtt[index] = true;
        return Util.CheckSelectCount(costs, cards, min, max);
    }

    private IList<ClientCard> SelectThunderFusionMaterials(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        var materials = cards.Where(c => c?.Location == CardLocation.Removed).ToList();
        materials.AddRange(cards.Where(c => c?.Location == CardLocation.Grave)
            .OrderBy(c => c.Id is CardId.ThunderDragonroar or CardId.ThunderDragondark));
        var monsters = cards.Where(c => c?.Location == CardLocation.MonsterZone).ToList();
        monsters.Sort(CardContainer.CompareCardAttack);
        materials.AddRange(monsters);
        return materials.Count == 0 ? null : Util.CheckSelectCount(materials, cards, min, max);
    }

    private IList<ClientCard> SelectColossusProtection(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        var sorted = cards.Where(c => c != null).ToList();
        if (sorted.Count == 0) return null;
        sorted.Sort(CardContainer.CompareCardAttack);
        var costs = sorted.Where(HasBanishTrigger).Reverse().ToList();
        costs.AddRange(sorted.Where(c => !HasBanishTrigger(c)));
        return Util.CheckSelectCount(costs, cards, min, max);
    }

    private bool HasBanishTrigger(ClientCard card) =>
        (card.Id == CardId.ThunderDragonroar && !activate_ThunderDragonroar && Bot.GetMonstersInMainZone().Count < 5)
        || (card.Id == CardId.ThunderDragondark && !activate_ThunderDragondark);

    private IList<ClientCard> SelectTitanProtection(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> costs = [];
        void Prefer(int id)
        {
            if (cards.FirstOrDefault(c => c?.Id == id) is { } card) costs.Add(card);
        }
        if (!activate_ThunderDragonroar && Bot.GetMonstersInMainZone().Count < 5) Prefer(CardId.ThunderDragonroar);
        if (!activate_ThunderDragondark) Prefer(CardId.ThunderDragondark);
        if (!activate_ThunderDragonhawk && !GetZoneRepeatCardsId(0, Bot.Hand).Contains(-1)) Prefer(CardId.ThunderDragonhawk);
        if (HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Deck)) Prefer(CardId.ThunderDragonmatrix);

        costs.AddRange(cards.Where(c => c != null && c.Id != CardId.ChaosSpace && c.Id != CardId.ThunderDragonFusion));
        var others = cards.Where(c => c != null && !c.HasRace(CardRace.Thunder)).ToList();
        others.Sort(CardContainer.CompareCardAttack);
        others.Reverse();
        costs.AddRange(others);
        return costs.Count == 0 ? null : Util.CheckSelectCount(costs, cards, min, max);
    }
}
