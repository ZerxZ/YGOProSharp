namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private IList<ClientCard> SelectChaosSpaceCost(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> costs = [];
        if (!activate_ThunderDragonroar) costs.AddRange(cards.Where(c => c != null && c.IsCode(CardId.ThunderDragonroar)));
        if (!activate_ThunderDragondark) costs.AddRange(cards.Where(c => c != null && c.IsCode(CardId.ThunderDragondark)));
        costs.AddRange(cards.Where(c => c != null && c.IsCode(CardId.NormalThunderDragon)));
        costs.AddRange(cards.Where(c => c != null && c.IsCode(CardId.ThunderDragonmatrix)));
        return costs.Count == 0 ? null : Util.CheckSelectCount(costs, cards, min, max);
    }

    private IList<ClientCard> SelectChaosSpaceSearch(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        var offered = cards.Where(c => c != null).ToList();
        // 卡组候选的属性可能尚未同步，按候选卡号判断检索分支。
        bool dark = offered.Any(c => c.Id is CardId.BlackDragonCollapserpent or CardId.TheChaosCreator);
        int preferred = 0;
        if (dark)
        {
            if (!summon_BlackDragonCollapserpent && !Bot.HasInHand(CardId.BlackDragonCollapserpent)
                && offered.Any(c => c.IsCode(CardId.BlackDragonCollapserpent))) preferred = CardId.BlackDragonCollapserpent;
        }
        else if (offered.Any(c => c.Id is CardId.WhiteDragonWyverburster or CardId.ThunderDragonlord or CardId.TheBystialLubellion))
            preferred = ChooseChaosSpaceLightDragon(offered);
        else return null;

        if (preferred != 0)
            offered = offered.OrderByDescending(c => c.IsCode(preferred)).ToList();
        else
        {
            offered.Sort(CardContainer.CompareCardLevel);
            if (dark) offered.Reverse();
        }
        return Util.CheckSelectCount(offered, cards, min, max);
    }

    private int ChooseChaosSpaceLightDragon(List<ClientCard> offered)
    {
        bool white = !summon_WhiteDragonWyverburster && !Bot.HasInHand(CardId.WhiteDragonWyverburster)
            && offered.Any(c => c.IsCode(CardId.WhiteDragonWyverburster));
        if (white && (Bot.HasInExtra(CardId.StrikerDragon) || Bot.HasInExtra(CardId.UnionCarrier)))
            return CardId.WhiteDragonWyverburster;
        if (!activate_TheBystialLubellion_hand && (HasInZoneNoActivate(CardId.BystialMagnamhut, CardLocation.Deck)
            || (HasInZoneNoActivate(CardId.BystialDruiswurm, CardLocation.Deck) && !Bot.HasInHand(CardId.TheBystialLubellion)))
            && offered.Any(c => c.IsCode(CardId.TheBystialLubellion))) return CardId.TheBystialLubellion;
        return white ? CardId.WhiteDragonWyverburster : 0;
    }

    private IList<ClientCard> SelectChaosCreatorTargets(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (!cards.Any(c => c?.Location == CardLocation.Removed)) return null;
        pendingSelections.Add(Select.TheChaosCreator);
        var targets = cards.Where(c => c != null && c.Controller is 0 or 1)
            .OrderBy(c => c.Controller)
            .ThenByDescending(c => c.Controller == 0 && c.IsCode(CardId.ThunderDragonColossus, CardId.ThunderDragonTitan))
            .ToList();
        return targets.Count == 0 ? null : Util.CheckSelectCount(targets, cards, min, max);
    }
}
