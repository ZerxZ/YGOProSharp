namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private bool DivineroftheHeraldSummon()
    {
        if ((Bot.HasInDeck(CardId.KelbektheAncientVanguard) && !activate_KelbektheAncientVanguard_2)
            || (Bot.HasInDeck(CardId.AgidotheAncientSentinel) && !activate_AgidotheAncientSentinel_2))
        {
            summoned = true;
            return true;
        }
        return false;
    }

    private bool EvaEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        List<ClientCard> cards = Bot.GetGraveyardMonsters().Where(card => card != null && card.HasAttribute(CardAttribute.Light) && card.HasRace(CardRace.Fairy) && card != Card).ToList();
        if (cards.Count <= 0) return false;
        activate_Eva = true;
        return true;
    }

    private bool DivineroftheHeraldEffect()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (Duel.Player == 0)
            {
                if (!CanSpecialSummon() && !Bot.HasInDeck(CardId.MudoratheSwordOracle) && !Bot.HasInDeck(CardId.KeldotheSacredProtector)) return false;
                if ((AllActivated() || Bot.ExtraDeck.Count(card => card != null && card.HasType(CardType.Fusion) && card.Id != CardId.ElderEntityNtss) <= 0)
                    && !Bot.HasInDeck(CardId.MudoratheSwordOracle) && !Bot.HasInDeck(CardId.KeldotheSacredProtector)) return false;
                if ((activate_KelbektheAncientVanguard_2 || !Bot.HasInDeck(CardId.KelbektheAncientVanguard))
                   && (activate_AgidotheAncientSentinel_2 || !Bot.HasInDeck(CardId.AgidotheAncientSentinel)) && Bot.HasInExtra(CardId.SprightElf))
                {
                    List<ClientCard> cards = Bot.GetMonsters().Where(card => card != null && card.IsFaceup() && !avoidLinking.Contains(card.Id) && card != Card).ToList();
                    if (cards.Count() >= 1) return false;
                }
            }
            activate_DivineroftheHerald = true;
            return true;
        }
        else
        {
            return true;
        }
    }

    private bool MudoratheSwordOracleEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.Location == CardLocation.Hand)
        {
            if ((Bot.Hand.Count(card => card != null && card.Id == CardId.AgidotheAncientSentinel) <= 0 || activate_AgidotheAncientSentinel_2)
                && (Bot.Hand.Count(card => card != null && card.Id == CardId.KelbektheAncientVanguard) <= 0 || activate_KelbektheAncientVanguard_2) &&
                !summoned && !Bot.HasInHand(CardId.MudoratheSwordOracle) && !Bot.HasInHand(CardId.KeldotheSacredProtector)) return false;
            IList<int> cardsid = new List<int>();
            if (!activate_AgidotheAncientSentinel_2) cardsid.Add(CardId.AgidotheAncientSentinel);
            if (!activate_KelbektheAncientVanguard_2) cardsid.Add(CardId.KelbektheAncientVanguard);
            cardsid.Add(CardId.KeldotheSacredProtector);
            cardsid.Add(CardId.MudoratheSwordOracle);
            AI.SelectCard(cardsid);
            SetSpSummon();
            return true;
        }
        else if (Card.Location == CardLocation.Grave)
        {
            ClientCard chain_card = Util.GetLastChainCard();
            if (chain_card != null && chain_card.Controller == 0) return false;
            if (GetZoneCards(CardLocation.Grave, Enemy).Count() <= 0 && Bot.Deck.Count >= 3) return false;
            if ((Duel.CurrentChain == null || Duel.CurrentChain.Count <= 0) && Bot.Deck.Count >= 3) return false;
            if (Duel.CurrentChain.Any(card => card != null && card.Controller == 0 && (card.Id == CardId.MudoratheSwordOracle || card.Id == CardId.KeldotheSacredProtector) || card.Id == CardId.NaelshaddollAriel)) return false;
            if (Duel.CurrentChain.Any(card => card != null && card.Controller == 0 && card.Id == CardId.ShaddollBeast) && Bot.Deck.Count <= 0)
            {
                return true;
            }
            foreach (var card in Duel.ChainTargets)
            {
                if (card == null) continue;
                if ((card == Card && (Bot.Deck.Count < 5 || Enemy.Graveyard.Count(ccard => ccard != null && !avoidShuffling.Contains(ccard.Id)) > 0))
                    || (card.Controller == 1 && card.Location == CardLocation.Grave))
                {
                    return true;
                }
            }
            foreach (var card in Duel.CurrentChain)
            {
                if (card == null || card.Controller == 0 || card.Location != CardLocation.Grave) continue;
                if (shufflePriorities.Contains(card.Id))
                {
                    return true;
                }
            }
            if (Duel.Phase == DuelPhase.End && Bot.Deck.Count < 3 && Bot.Graveyard.Count > 0)
            {
                return true;
            }
            return false;
        }
        else
        {
            if (Duel.Phase == DuelPhase.End && Bot.Deck.Count < 3 && Bot.Graveyard.Count > 0)
            {
                return true;
            }
            return false;
        }
    }

    private bool AgidotheAncientSentinelEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (Duel.Player == 1)
            {
                //if (!activate_AgidotheAncientSentinel_2 && (Bot.HasInHand(CardId.HeraldofOrangeLight) || Bot.HasInHand(CardId.HeraldofGreenLight))
                //    && Bot.Hand.Count(card => card != null && card.Id == CardId.AgidotheAncientSentinel) <= 1) return false;
                return false;
            }
            else
            {
                if ((!Bot.HasInGraveyard(CardId.KelbektheAncientVanguard) && !Bot.HasInGraveyard(CardId.MudoratheSwordOracle)
                    && !Bot.HasInGraveyard(CardId.KeldotheSacredProtector) && Bot.Hand.Count(card => card != null && card.Id == CardId.AgidotheAncientSentinel) <= 1)
                    || Bot.GetMonstersInMainZone().Count >= 4) return false;
            }
            if (!activate_AgidotheAncientSentinel_2 && (Bot.HasInHand(CardId.HeraldofOrangeLight) || Bot.HasInHand(CardId.HeraldofGreenLight))
               && Bot.Hand.Count(card => card != null && card.Id == CardId.AgidotheAncientSentinel) <= 1) return false;
            SetSpSummon();
            return true;
        }
        else
        {
            if (AllActivated() && !Duel.CurrentChain.Any(card => card != null && card.Controller == 0 && (card.Id == CardId.TearlamentsHavnis || card.Id == CardId.TearlamentsMerrli || card.Id == CardId.TearlamentsScheiren))) return false;
            activate_AgidotheAncientSentinel_2 = true;
            return true;
        }
    }

    private bool KelbektheAncientVanguardEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (Duel.LastChainPlayer == 0) return false;
            if ((Bot.HasInHand(CardId.HeraldofOrangeLight) || Bot.HasInHand(CardId.HeraldofGreenLight))
                && !activate_KelbektheAncientVanguard_2) return false;
            List<ClientCard> cards = Enemy.GetMonsters();
            cards.Sort(CardContainer.CompareCardAttack);
            cards.Reverse();
            AI.SelectCard(cards);

            SetSpSummon();
            return true;
        }
        else
        {
            if (AllActivated() && !Duel.CurrentChain.Any(card => card != null && card.Controller == 0 && (card.Id == CardId.TearlamentsHavnis || card.Id == CardId.TearlamentsMerrli || card.Id == CardId.TearlamentsScheiren))) return false;
            activate_KelbektheAncientVanguard_2 = true;
            return true;
        }
    }
}
