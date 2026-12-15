namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private bool S_SpSummon()
    {
        if (Duel.Player != 0) return RespondWithBystial();
        if (Duel.CurrentChain.Count > 0) return false;
        AI.SelectCard(BystialBanishCosts());
        return true;
    }

    private static bool IsLightOrDark(ClientCard card) =>
        card != null && (card.HasAttribute(CardAttribute.Light) || card.HasAttribute(CardAttribute.Dark));

    private List<ClientCard> BystialBanishCosts()
    {
        int[] priority = [CardId.ThunderDragonroar, CardId.ThunderDragondark, CardId.ThunderDragonmatrix];
        foreach (int id in priority)
        {
            if (id == CardId.ThunderDragonroar && Bot.GetMonstersInMainZone().Count >= 4) continue;
            if (HasInZoneNoActivate(id, CardLocation.Grave)) return Bot.Graveyard.Where(c => c?.Id == id).ToList();
        }
        if (Bot.HasInGraveyard(CardId.ChaosSpace) && !activate_ChaosSpace_grave)
            return Bot.Graveyard.Where(c => c != null && NotSpSummonCardsId.Contains(c.Id)).ToList();

        var costs = Enemy.Graveyard.Where(IsLightOrDark).ToList();
        costs.AddRange(Bot.Graveyard.Where(IsLightOrDark)
            .Where(c => !c.IsCode(CardId.TheBystialLubellion) || c.HasRace(CardRace.Thunder))
            .OrderBy(c => c.HasRace(CardRace.Thunder)));
        return costs;
    }

    private bool RespondWithBystial()
    {
        if (Duel.Phase < DuelPhase.Battle && Duel.CurrentChain.Count == 0) return false;
        var last = Util.GetLastChainCard();
        if (IsLightOrDark(last) && last.Controller != 0 && last.Location == CardLocation.Grave)
        {
            AI.SelectCard(last);
            return true;
        }

        var bystials = Duel.CurrentChain.Where(c => c?.Id is CardId.BystialDruiswurm or CardId.BystialMagnamhut).ToList();
        if (Duel.CurrentChain.Count > 0 && bystials.Count == 0 && Duel.LastChainPlayer == 1 && Enemy.Graveyard.Any(IsLightOrDark))
        {
            var monsters = Enemy.GetGraveyardMonsters();
            monsters.Reverse();
            AI.SelectCard(monsters);
            return true;
        }
        if (bystials.Any(c => c.Controller == 0)) return false;
        var costs = Enemy.Graveyard.Where(IsLightOrDark).ToList();
        var own = Bot.Graveyard.Where(IsLightOrDark).ToList();
        costs.AddRange(own.Where(HasBanishTrigger));
        if (costs.Count == 0) return false;
        costs.AddRange(own.Where(c => !HasBanishTrigger(c)));
        AI.SelectCard(costs);
        return true;
    }

    private bool BystialDruiswurmEffect()
    {
        if (Card.Location == CardLocation.Hand) return S_SpSummon();
        else
        {
            List<ClientCard> cards = Enemy.GetMonsters();
            cards.Sort(CardContainer.CompareCardAttack);
            cards.Reverse();
            AI.SelectCard(cards);
            return true;
        }
    }

    private bool BystialMagnamhutEffect()
    {
        if (Card.Location == CardLocation.Hand) return S_SpSummon();
        return true;
    }

    private bool TheBystialLubellionEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (HasInZoneNoActivate(CardId.BystialMagnamhut, CardLocation.Deck) && !Bot.HasInHand(CardId.BystialMagnamhut))
                AI.SelectCard(CardId.BystialMagnamhut);
            else if (HasInZoneNoActivate(CardId.BystialDruiswurm, CardLocation.Deck) && !Bot.HasInHand(CardId.BystialDruiswurm))
                AI.SelectCard(CardId.BystialDruiswurm);
            else
                AI.SelectCard(CardId.BystialDruiswurm, CardId.BystialMagnamhut);
            activate_TheBystialLubellion_hand = true;
            return true;
        }
        return Card.Location == CardLocation.MonsterZone;
    }

    private bool TheBystialLubellionSummon()
    {
        if (Bot.HasInGraveyard(CardId.TheBystialLubellion) && Card.Location == CardLocation.Hand) return false;
        if (Card.Location == CardLocation.Hand && activate_TheBystialLubellion_hand && !Bot.HasInGraveyard(CardId.TheBystialLubellion)) { summon_TheBystialLubellion = true; return true; }
        if (Card.Location == CardLocation.Grave) { summon_TheBystialLubellion = true; return true; }
        return false;
    }
}
