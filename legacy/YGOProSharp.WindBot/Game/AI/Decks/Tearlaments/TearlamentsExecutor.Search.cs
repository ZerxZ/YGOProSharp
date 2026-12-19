namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private IList<ClientCard> SelectSearchTargets(CardSelectionPrompt prompt)
    {
        var (cards, _, max, _, _) = prompt;
        List<int> ids = [CardId.HeraldofOrangeLight, CardId.HeraldofGreenLight, CardId.DivineroftheHerald];
        if (!Bot.HasInSpellZoneOrInGraveyard(CardId.DivineroftheHerald) && (Bot.HasInHand(CardId.HeraldofOrangeLight) || Bot.HasInHand(CardId.HeraldofGreenLight)))
        {
            ids.Clear();
            ids.AddRange(new List<int>() { CardId.DivineroftheHerald, CardId.HeraldofOrangeLight, CardId.HeraldofGreenLight });
        }
        ids.AddRange(RankSearchTargets().Distinct());
        IList<ClientCard> res = CardsIdToClientCards(ids, cards, false);
        return res.Count > 0 ? Util.CheckSelectCount(res, cards, max, max) : null;
    }

    private IList<ClientCard> SelectSprightElfTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        IList<ClientCard> res = new List<ClientCard>();
        List<int> ids = [];
        if (Duel.Player == 0)
        {
            if (HasInList(cards, CardId.TearlamentsMerrli) && !activate_TearlamentsMerrli_1 && HasFusionInDecks())
            {
                ids.Add(CardId.TearlamentsMerrli);
            }
            else if (HasInList(cards, CardId.DivineroftheHerald) && !activate_DivineroftheHerald)
            {
                ids.Add(CardId.DivineroftheHerald);
            }
            else if (HasInList(cards, CardId.TearlamentsMerrli) && !activate_TearlamentsMerrli_1)
            {
                ids.Add(CardId.TearlamentsMerrli);
            }
            else if (HasInList(cards, CardId.IP) && Bot.ExtraDeck.Count(card => card != null && card.LinkCount > 2) > 0)
            {
                ids.Add(CardId.IP);
            }
            else
            {
                ids = new List<int>() { CardId.DivineroftheHerald, CardId.TearlamentsMerrli, CardId.HeraldofOrangeLight, CardId.HeraldofGreenLight };
            }
        }
        else
        {
            if (HasInList(cards, CardId.DivineroftheHerald) && !activate_DivineroftheHerald && HasFusionTriggerInDeck()
                && ((Bot.HasInDeck(CardId.AgidotheAncientSentinel) && !activate_AgidotheAncientSentinel_2)
                || (Bot.HasInDeck(CardId.KelbektheAncientVanguard) && !activate_KelbektheAncientVanguard_2)))
            {
                ids.Add(CardId.DivineroftheHerald);
            }
            if (HasInList(cards, CardId.TearlamentsMerrli) && !activate_TearlamentsMerrli_1 &&
                CanPlanFusion(-1, -1, true) && HasFusionTriggerInDeck())
            {
                ids.Add(CardId.TearlamentsMerrli);
            }
            else if (HasInList(cards, CardId.DivineroftheHerald) && Bot.HasInExtra(CardId.ElderEntityNtss) && GetZoneCards(CardLocation.Onfield, Enemy).Any(card => card != null && !card.IsShouldNotBeTarget()))
            {
                ids.Add(CardId.DivineroftheHerald);
            }
            else if (HasInList(cards, CardId.IP) && Bot.ExtraDeck.Any(card => card != null && card.LinkCount > 2))
            {
                ids.Add(CardId.IP);
            }
            else
            {
                ids = new List<int>() { CardId.DivineroftheHerald, CardId.TearlamentsMerrli, CardId.HeraldofOrangeLight, CardId.HeraldofGreenLight };
            }
        }
        res = CardsIdToClientCards(ids, cards, false);
        return res.Count > 0 ? Util.CheckSelectCount(res, cards, min, max) : null;
    }

    private IList<ClientCard> SelectForKitkallos(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (!isYgoPro) pendingKitkallosSearch = false;
        List<int> ids = [];
        if (Duel.Player == 0) RankKitkallosOnOwnTurn(cards, ids);
        else RankKitkallosOnOpponentTurn(cards, ids);

        var res = CardsIdToClientCards(ids, cards, false);
        if (res.Count <= 0 || (Bot.HasInMonstersZone(CardId.ElShaddollWinda, true, false, true) && specialSummonedUnderWinda)) kitkallosToHand = true;
        return res.Count > 0 ? Util.CheckSelectCount(res, cards, min, max) : null;
    }

    private void RankKitkallosOnOwnTurn(IList<ClientCard> cards, List<int> ids)
    {
        if (!activate_TearlamentsScheiren_1 && !Bot.HasInHand(CardId.TearlamentsScheiren) && HasInList(cards, CardId.TearlamentsScheiren) && !AllActivated()) ids.Add(CardId.TearlamentsScheiren);
        if (!activate_TearlamentsMerrli_1 && !Bot.HasInHand(CardId.TearlamentsMerrli) && HasInList(cards, CardId.TearlamentsMerrli) && !AllActivated()) ids.Add(CardId.TearlamentsMerrli);
        if (!Bot.HasInHand(CardId.TearlamentsHavnis) && HasInList(cards, CardId.TearlamentsHavnis)) ids.Add(CardId.TearlamentsHavnis);
        if (!activate_TearlamentsReinoheart_1 && !Bot.HasInHand(CardId.TearlamentsReinoheart) && HasInList(cards, CardId.TearlamentsReinoheart)) ids.Add(CardId.TearlamentsReinoheart);
        if (ids.Count() <= 0 && !activate_TearlamentsKitkallos_2)
        {
            List<ClientCard> should_spsummon_cards = GetZoneCards(CardLocation.Grave | CardLocation.Hand, Bot);
            should_spsummon_cards = should_spsummon_cards.Where(card => card != null && card.HasSetcode(TearlamentsSetcode) && card.HasType(CardType.Monster)).ToList();
            if (should_spsummon_cards.Count() <= 0)
            {
                if (HasInList(cards, CardId.TearlamentsScheiren)) ids.Add(CardId.TearlamentsScheiren);
                if (HasInList(cards, CardId.TearlamentsMerrli)) ids.Add(CardId.TearlamentsMerrli);
                if (HasInList(cards, CardId.TearlamentsReinoheart)) ids.Add(CardId.TearlamentsReinoheart);
                if (HasInList(cards, CardId.TearlamentsHavnis)) ids.Add(CardId.TearlamentsHavnis);
            }
        }
        if (HasInList(cards, CardId.TearlamentsScream) && !activate_TearlamentsScream_1) ids.Add(CardId.TearlamentsScream);
        if (HasInList(cards, CardId.TearlamentsSulliek) && chainCandidates.Count(card => card != null && card.Id == CardId.TearlamentsScream) <= 0) ids.Add(CardId.TearlamentsSulliek);
        if (HasInList(cards, CardId.PrimevalPlanetPerlereino) && !activate_PrimevalPlanetPerlereino_1) ids.Add(CardId.PrimevalPlanetPerlereino);
        if (ids.Count > 0)
        {
            kitkallosToHand = true;
        }
        else
        {
            if (CanPlanFusion(TearlamentsSetcode, (int)CardRace.Aqua))
            {
                if (!activate_TearlamentsHavnis_2 && HasInList(cards, CardId.TearlamentsHavnis)) ids.Add(CardId.TearlamentsHavnis);
                if (!activate_TearlamentsScheiren_2 && HasInList(cards, CardId.TearlamentsScheiren)) ids.Add(CardId.TearlamentsScheiren);
                if (!activate_TearlamentsMerrli_2 && HasInList(cards, CardId.TearlamentsMerrli)) ids.Add(CardId.TearlamentsMerrli);
                if (ids.Count > 0) kitkallosToHand = false;
            }
        }
    }

    private void RankKitkallosOnOpponentTurn(IList<ClientCard> cards, List<int> ids)
    {
        if (CanPlanFusion(TearlamentsSetcode, (int)CardRace.Aqua, true))
        {
            if (!activate_TearlamentsHavnis_2 && HasInList(cards, CardId.TearlamentsHavnis) && !Bot.HasInHand(CardId.TearlamentsHavnis)) ids.Add(CardId.TearlamentsHavnis);
            if (!activate_TearlamentsScheiren_2 && HasInList(cards, CardId.TearlamentsScheiren) && !Bot.HasInHand(CardId.TearlamentsScheiren)) ids.Add(CardId.TearlamentsScheiren);
            if (!activate_TearlamentsMerrli_2 && HasInList(cards, CardId.TearlamentsMerrli) && !Bot.HasInHand(CardId.TearlamentsMerrli)) ids.Add(CardId.TearlamentsMerrli);
            if (!activate_TearlamentsHavnis_2 && HasInList(cards, CardId.TearlamentsHavnis) && !ids.Contains(CardId.TearlamentsHavnis)) ids.Add(CardId.TearlamentsHavnis);
            if (!activate_TearlamentsScheiren_2 && HasInList(cards, CardId.TearlamentsScheiren) && !ids.Contains(CardId.TearlamentsScheiren)) ids.Add(CardId.TearlamentsScheiren);
            if (!activate_TearlamentsMerrli_2 && HasInList(cards, CardId.TearlamentsMerrli) && !ids.Contains(CardId.TearlamentsMerrli)) ids.Add(CardId.TearlamentsMerrli);
        }
        if (ids.Count > 0) kitkallosToHand = false;
        else
        {
            if (!Bot.HasInHand(CardId.TearlamentsHavnis) && !activate_TearlamentsHavnis_1 && HasInList(cards, CardId.TearlamentsHavnis))
            {
                ids.Add(CardId.TearlamentsHavnis);
                kitkallosToHand = true;
            }
            else if (!activate_TearlamentsReinoheart_2 && HasInList(cards, CardId.TearlamentsReinoheart) && Bot.Hand.Any(card => card != null && card.HasSetcode(TearlamentsSetcode)))
            {
                ids.Add(CardId.TearlamentsReinoheart);
                kitkallosToHand = false;
            }
            else if (!activate_TearlamentsSulliek_2 && HasInList(cards, CardId.TearlamentsSulliek))
            {
                ids.Add(CardId.TearlamentsSulliek);
                kitkallosToHand = false;
            }
            else
            {
                if (!Bot.HasInHand(CardId.PrimevalPlanetPerlereino) && HasInList(cards, CardId.PrimevalPlanetPerlereino)) ids.Add(CardId.PrimevalPlanetPerlereino);
                if (!Bot.HasInHand(CardId.TearlamentsScheiren) && HasInList(cards, CardId.TearlamentsScheiren)) ids.Add(CardId.TearlamentsScheiren);
                if (!Bot.HasInHand(CardId.TearlamentsMerrli) && HasInList(cards, CardId.TearlamentsMerrli)) ids.Add(CardId.TearlamentsMerrli);
                if (!Bot.HasInHand(CardId.TearlamentsReinoheart) && HasInList(cards, CardId.TearlamentsReinoheart)) ids.Add(CardId.TearlamentsReinoheart);
                if (!Bot.HasInHand(CardId.TearlamentsScream) && HasInList(cards, CardId.TearlamentsScream)) ids.Add(CardId.TearlamentsScream);
                if (!Bot.HasInHand(CardId.TearlamentsSulliek) && HasInList(cards, CardId.TearlamentsSulliek)) ids.Add(CardId.TearlamentsSulliek);
                kitkallosToHand = true;
            }
        }
    }

    private List<int> RankSearchTargets()
    {
        List<int> ids = [];
        if (!activate_TearlamentsScheiren_1 && !Bot.HasInHand(CardId.TearlamentsScheiren) && Bot.HasInDeck(CardId.TearlamentsScheiren) && Bot.Hand.Count(card => card != null && card.HasType(CardType.Monster)) > 0) ids.Add(CardId.TearlamentsScheiren);
        if (!activate_TearlamentsMerrli_1 && !Bot.HasInHand(CardId.TearlamentsMerrli) && Bot.HasInDeck(CardId.TearlamentsMerrli) && (!summoned || !activate_TearlamentsKitkallos_2)) ids.Add(CardId.TearlamentsMerrli);
        if (!activate_TearlamentsReinoheart_1 && !Bot.HasInHand(CardId.TearlamentsReinoheart) && Bot.HasInDeck(CardId.TearlamentsReinoheart)) ids.Add(CardId.TearlamentsReinoheart);
        if (!activate_TearlamentsScheiren_1 && !Bot.HasInHand(CardId.TearlamentsScheiren) && Bot.HasInDeck(CardId.TearlamentsScheiren)) ids.Add(CardId.TearlamentsScheiren);
        if (!activate_TearlamentsHavnis_1 && !Bot.HasInHand(CardId.TearlamentsHavnis) && Bot.HasInDeck(CardId.TearlamentsHavnis))
        {
            if (Duel.Player == 0 && (Duel.Phase != DuelPhase.End || AllActivated())) ids.Add(CardId.TearlamentsHavnis);
            else ids.Insert(0, CardId.TearlamentsHavnis);
        }
        ids.AddRange(new List<int>() { CardId.TearlamentsScheiren, CardId.TearlamentsMerrli, CardId.TearlamentsHavnis, CardId.TearlamentsReinoheart });
        return ids;
    }
}
