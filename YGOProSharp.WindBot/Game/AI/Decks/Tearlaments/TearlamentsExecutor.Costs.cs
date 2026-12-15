namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private IList<ClientCard> SelectHandCost(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        IList<int> ids = new List<int>();
        if (!activate_AgidotheAncientSentinel_2) ids.Add(CardId.AgidotheAncientSentinel);
        if (!activate_KelbektheAncientVanguard_2) ids.Add(CardId.KelbektheAncientVanguard);
        if (CanPlanFusion(TearlamentsSetcode, (int)CardRace.Aqua))
        {
            if (activate_TearlamentsScheiren_1 && !activate_TearlamentsScheiren_2) ids.Add(CardId.TearlamentsScheiren);
            if (summoned && !activate_TearlamentsMerrli_2) ids.Add(CardId.TearlamentsMerrli);
            if (!activate_TearlamentsHavnis_2) ids.Add(CardId.TearlamentsHavnis);
            if (!activate_TearlamentsMerrli_2) ids.Add(CardId.TearlamentsMerrli);
            if (!activate_TearlamentsScheiren_2) ids.Add(CardId.TearlamentsScheiren);
        }
        if (Enemy.GetSpellCount() > 0) ids.Add(CardId.ShaddollDragon);
        if (Bot.Deck.Count > 0) ids.Add(CardId.ShaddollBeast);
        if (Enemy.Graveyard.Count > 0) ids.Add(CardId.NaelshaddollAriel);
        if (!activate_Eva && Bot.Graveyard.Count(card => card != null && card.HasAttribute(CardAttribute.Light) && card.HasRace(CardRace.Fairy)) > 0
           && (Bot.HasInDeck(CardId.HeraldofGreenLight) || Bot.HasInDeck(CardId.HeraldofOrangeLight))) ids.Add(CardId.Eva);
        if (((Bot.HasInHand(CardId.HeraldofOrangeLight) || Bot.HasInHand(CardId.HeraldofGreenLight))
            && Bot.Hand.Count(card => card != null && card.HasRace(CardRace.Fairy)) > 2)
            || (!Bot.HasInHand(CardId.HeraldofOrangeLight) && !Bot.HasInHand(CardId.HeraldofGreenLight)))
        {
            ids.Add(CardId.MudoratheSwordOracle);
            ids.Add(CardId.KeldotheSacredProtector);
        }
        if (!activate_TearlamentsScream_2 && Bot.HasInDeck(CardId.TearlamentsSulliek)) ids.Add(CardId.TearlamentsScream);
        if (!activate_TearlamentsSulliek_2) ids.Add(CardId.TearlamentsSulliek);
        if (!activate_TearlamentsReinoheart_2 && HasInList(cards, CardId.TearlamentsReinoheart)) ids.Add(CardId.TearlamentsReinoheart);
        if (!cards.Any(card => card != null && !card.HasRace(CardRace.Fairy)))
        {
            ids.Add(CardId.HeraldofGreenLight);
            ids.Add(CardId.HeraldofOrangeLight);
        }
        ids = ids.Distinct().ToList();
        IList<ClientCard> res = CardsIdToClientCards(ids, cards, false);
        List<ClientCard> temp = new List<ClientCard>(cards);
        foreach (var card in cards)
        {
            if (temp.Count <= 1) break;
            if ((!summoned && card.Id == CardId.DivineroftheHerald)
                || card.Id == CardId.HeraldofOrangeLight || card.Id == CardId.HeraldofGreenLight
                || (!summoned && card.Id == CardId.TearlamentsMerrli && !activate_TearlamentsHavnis_1))
            {
                temp.Remove(card);
            }
        }
        temp.Sort(CardContainer.CompareCardAttack);
        return res.Count > 0 ? Util.CheckSelectCount(res, cards, min, max) : Util.CheckSelectCount(temp, cards, min, max);
    }

    private IList<ClientCard> SelectMillTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<int> cardsid = [];
        if (HasInList(cards, CardId.AgidotheAncientSentinel) && !activate_AgidotheAncientSentinel_2 && !AllActivated())
        {
            if (HasInList(cards, CardId.KelbektheAncientVanguard) && !activate_KelbektheAncientVanguard_2 && Bot.HasInHand(CardId.AgidotheAncientSentinel))
            {
                cardsid.Add(CardId.KelbektheAncientVanguard);
            }
            else cardsid.Add(CardId.AgidotheAncientSentinel);
        }
        else if (HasInList(cards, CardId.KelbektheAncientVanguard) && !activate_KelbektheAncientVanguard_2 && !AllActivated())
        {
            cardsid.Add(CardId.KelbektheAncientVanguard);
        }
        else if (HasInList(cards, CardId.ElderEntityNtss) && GetZoneCards(CardLocation.Onfield, Enemy).Count(card => card != null && !card.IsShouldNotBeTarget()) > 0)
        {
            cardsid.Add(CardId.ElderEntityNtss);
        }
        if (HasInList(cards, CardId.Eva) && !activate_Eva &&
            (Bot.HasInDeck(CardId.HeraldofOrangeLight) || Bot.HasInDeck(CardId.HeraldofGreenLight)))
            cardsid.Add(CardId.Eva);
        if (HasInList(cards, CardId.MudoratheSwordOracle)) cardsid.Add(CardId.MudoratheSwordOracle);
        if (HasInList(cards, CardId.KeldotheSacredProtector)) cardsid.Add(CardId.KeldotheSacredProtector);
        if (CanPlanFusion())
        {
            if (cards.Any(card => card != null && card.Id == CardId.TearlamentsHavnis) && !activate_TearlamentsHavnis_2) cardsid.Add(CardId.TearlamentsHavnis);
            if (cards.Any(card => card != null && card.Id == CardId.TearlamentsMerrli) && !activate_TearlamentsMerrli_2) cardsid.Add(CardId.TearlamentsMerrli);
            if (cards.Any(card => card != null && card.Id == CardId.TearlamentsScheiren) && !activate_TearlamentsScheiren_2) cardsid.Add(CardId.TearlamentsScheiren);
        }
        if (cards.Any(card => card != null && card.Id == CardId.TearlamentsSulliek) && !activate_TearlamentsSulliek_2) cardsid.Add(CardId.TearlamentsSulliek);
        if (cards.Any(card => card != null && card.Id == CardId.TearlamentsScream) && !activate_TearlamentsScream_2 && Bot.HasInDeck(CardId.TearlamentsSulliek)) cardsid.Add(CardId.TearlamentsScream);
        IList<ClientCard> res = CardsIdToClientCards(cardsid, cards, false);
        if (res.Count > 0) reservedMillTarget = res[0];
        return res.Count > 0 ? Util.CheckSelectCount(res, cards, min, max) : null;
    }

    private IList<ClientCard> SelectFieldCost(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        var kitkallos = cards.Where(c => c?.Id == CardId.TearlamentsKitkallos).ToList();
        if (!activate_TearlamentsKitkallos_3 && kitkallos.Count > 0 && HasFusionTriggerInDeck()
            && CanPlanFusion(TearlamentsSetcode, (int)CardRace.Aqua))
            return Util.CheckSelectCount(kitkallos, cards, min, max);
        if (CanPlanFusion())
        {
            int id = ChooseFusionCost(cards);
            var preferred = id == 0 ? kitkallos : cards
                .Where(c => c?.Id == id && c.Location is CardLocation.Hand or CardLocation.MonsterZone)
                .OrderBy(c => Bot.GetMonstersInMainZone().Count < 5
                    ? c.Location != CardLocation.Hand
                    : c.Location != CardLocation.MonsterZone).ToList();
            if (preferred.Count > 0) return Util.CheckSelectCount(preferred, cards, min, max);
        }

        if (!activate_TearlamentsKaleidoHeart_2 && CanSpecialSummon() && HasInList(cards, CardId.TearlamentsKaleidoHeart))
            return Util.CheckSelectCount(cards.Where(c => c?.Id == CardId.TearlamentsKaleidoHeart).ToList(), cards, min, max);
        if (!activate_TearlamentsRulkallos_2 && CanSpecialSummon() && HasInList(cards, CardId.TearlamentsRulkallos))
            return Util.CheckSelectCount(cards.Where(c => c?.Id == CardId.TearlamentsRulkallos).ToList(), cards, min, max);

        var fallback = cards.Where(c => c?.Location == CardLocation.SpellZone).ToList();
        fallback.AddRange(cards.Where(c => c?.Location == CardLocation.Hand));
        var others = cards.Where(c => c != null && c.Location is not (CardLocation.SpellZone or CardLocation.Hand)).ToList();
        others.Sort(CardContainer.CompareCardAttack);
        fallback.AddRange(others);
        return Util.CheckSelectCount(fallback, cards, min, max);
    }

    private int ChooseFusionCost(IList<ClientCard> cards)
    {
        if (!activate_TearlamentsScheiren_2 && HasInList(cards, CardId.TearlamentsScheiren)) return CardId.TearlamentsScheiren;
        if (!activate_TearlamentsHavnis_2 && HasInList(cards, CardId.TearlamentsHavnis)) return CardId.TearlamentsHavnis;
        if (!activate_TearlamentsMerrli_2 && HasInList(cards, CardId.TearlamentsMerrli)) return CardId.TearlamentsMerrli;
        var reinoheart = cards.FirstOrDefault(c => c?.Location == CardLocation.Hand && c.Id == CardId.TearlamentsReinoheart);
        if (!activate_TearlamentsReinoheart_2 && (HasUnusedTrigger(CardLocation.Hand)
            || (Bot.Hand.Any(c => c != null && c != reinoheart && c.HasSetcode(TearlamentsSetcode)) && HasUnusedTrigger(CardLocation.Deck))))
            return CardId.TearlamentsReinoheart;
        return 0;
    }
}
