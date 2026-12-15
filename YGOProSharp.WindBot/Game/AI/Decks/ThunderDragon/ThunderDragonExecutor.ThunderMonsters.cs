namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private bool CheckThunderRemove()
    {
        if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Hand) && GetRemainingThunderCount() > 0) return true;
        if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Hand) && GetRemainingThunderCount() > 0) return true;
        if (Bot.Hand.Any(card => card != null && card.HasRace(CardRace.Thunder) && !card.IsOriginalCode(CardId.AloofLupine)
           && (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Deck) || HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Deck)))) return true;
        return false;
    }

    private bool ThunderDragonhawkEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            List<ClientCard> banish_cards = new List<ClientCard>();
            List<ClientCard> grave_cards = new List<ClientCard>();
            foreach (var card in Bot.Banished)
                if (card != null && card.HasType(CardType.Monster) && card.HasSetcode(0x11c))
                    banish_cards.Add(card);
            foreach (var card in Bot.Graveyard)
                if (card != null && card.HasType(CardType.Monster) && card.HasSetcode(0x11c))
                    grave_cards.Add(card);
            banish_cards.Sort(CardContainer.CompareCardAttack);
            banish_cards.Reverse();
            grave_cards.Sort(CardContainer.CompareCardAttack);
            grave_cards.Reverse();
            banish_cards.AddRange(grave_cards);
            List<ClientCard> res = new List<ClientCard>();
            foreach (var card in banish_cards)
            {
                if (!activate_ThunderDragonroar && card != null && card.Id == CardId.ThunderDragonroar)
                    res.Add(card);
                else if (!activate_ThunderDragondark && card != null && card.Id == CardId.ThunderDragondark)
                    res.Add(card);
            }
            res.AddRange(banish_cards);
            AI.SelectCard(res);
            handActivated = true;
            activate_ThunderDragonhawk = true;
            return true;

        }
        else
        {
            activate_ThunderDragonhawk = true;
            List<int> cardsid = new List<int>() { CardId.DragonBusterDestructionSword };
            cardsid.AddRange(GetZoneRepeatCardsId(0, Bot.Hand));
            List<ClientCard> resCards = new List<ClientCard>();
            foreach (var card in Bot.Hand)
            {
                if (card != null && cardsid.Contains(card.Id) && resCards.Count(_card => _card != null && _card.Id == card.Id) <= 0)
                {
                    resCards.Add(card);
                }
            }
            if (resCards.Count() <= 0) return false;
            AI.SelectCard(resCards);
            return true;
        }
    }

    private bool ThunderDragonroarEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (handActivated) return false;
            handActivated = true;
            activate_ThunderDragonroar = true;
            if (HasInZoneNoActivate(CardId.ThunderDragonhawk, CardLocation.Grave)
               || HasInZoneNoActivate(CardId.ThunderDragonhawk, CardLocation.Removed))
            {
                AI.SelectCard(CardId.ThunderDragonhawk);
            }
            else AI.SelectCard(CardId.ThunderDragonmatrix, CardId.ThunderDragondark, CardId.ThunderDragonhawk);
            return true;
        }
        else
        {
            if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Deck))
                AI.SelectCard(CardId.ThunderDragondark);
            else if (HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Deck))
                AI.SelectCard(CardId.ThunderDragonmatrix);
            else if (HasInZoneNoActivate(CardId.NormalThunderDragon, CardLocation.Deck))
                AI.SelectCard(CardId.NormalThunderDragon);
            else
                AI.SelectCard(CardId.NormalThunderDragon, CardId.ThunderDragondark, CardId.NormalThunderDragon, CardId.ThunderDragonmatrix);
            activate_ThunderDragonroar = true;
            return true;
        }
    }

    private bool ThunderDragondarkEffect_2()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Duel.Player == 0)
            {
                if (IsShouldChainTunder())
                {
                    activate_ThunderDragondark = true;
                    handActivated = true;
                    return true;
                }
                if (Duel.CurrentChain.Count > 0 || Duel.Phase < DuelPhase.Main1) return false;
                if (handActivated || (Bot.HasInHand(CardId.NormalThunderDragon) && Bot.HasInDeck(CardId.NormalThunderDragon)) || !Bot.HasInExtra(CardId.ThunderDragonColossus)) return false;
                if (!isSummoned && (Bot.HasInHand(CardId.BatterymanSolar) || Bot.HasInHand(CardId.AloofLupine))) return false;
                activate_ThunderDragondark = true;
                handActivated = true;
                return true;
            }
            else
            {
                if (IsShouldChainTunder() || (Duel.Phase == DuelPhase.End
                    && Bot.HasInMonstersZone(CardId.ThunderDragonTitan, true, false, true)
                    && Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0)
                    || (!Bot.HasInMonstersZone(CardId.ThunderDragonTitan, true, false, true)
                    && !Bot.HasInGraveyard(CardId.ThunderDragondark)))
                {
                    activate_ThunderDragondark = true;
                    handActivated = true;
                    return true;
                }
                return false;
            }
        }
        return false;
    }

    private bool ThunderDragondarkEffect()
    {
        if (Card.Location != CardLocation.Hand)
        {
            if (Duel.Player == 0)
            {
                if (handActivated && Bot.HasInDeck(CardId.ThunderDragonlord) &&
                    Bot.Hand.Count(card => card != null && card.HasRace(CardRace.Thunder)) > 0 &&
                    (Bot.HasInMonstersZone(CardId.ThunderDragonColossus) || (!isSummoned && Bot.Hand.Count(card => card != null && card.HasRace(CardRace.Thunder)) > 1)))
                    AI.SelectCard(CardId.ThunderDragonlord);
                else if (HasInZoneNoActivate(CardId.ThunderDragonhawk, CardLocation.Deck) && !Bot.HasInHand(CardId.ThunderDragonhawk))
                    AI.SelectCard(CardId.ThunderDragonhawk);
                else if (handActivated && Bot.Hand.Count(card => card != null && card.HasRace(CardRace.Thunder) && card.Level < 8) > 0
                    && Bot.HasInMonstersZone(CardId.ThunderDragonColossus) && Bot.HasInDeck(CardId.ThunderDragonlord))
                    AI.SelectCard(CardId.ThunderDragonlord);
                else if (HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Deck))
                    AI.SelectCard(CardId.ThunderDragonmatrix);
                else if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Hand) && handActivated
                        && Bot.HasInDeck(CardId.ThunderDragonlord))
                    AI.SelectCard(CardId.ThunderDragonlord);
                else if (Bot.HasInDeck(CardId.ThunderDragonlord) && Bot.GetCardCountInDeck(CardId.NormalThunderDragon) > 1)
                    AI.SelectCard(CardId.ThunderDragonlord);
                else if (handActivated && Bot.HasInHand(CardId.ThunderDragonlord) && Bot.HasInDeck(CardId.ThunderDragonroar))
                    AI.SelectCard(CardId.ThunderDragonroar);
                else if (Bot.GetCardCountInDeck(CardId.NormalThunderDragon) > 1 && !handActivated)
                    AI.SelectCard(CardId.NormalThunderDragon);
                else
                    AI.SelectCard(CardId.ThunderDragonmatrix, CardId.ThunderDragondark, CardId.ThunderDragonroar, CardId.NormalThunderDragon);
                activate_ThunderDragondark = true;
                return true;
            }
            else
            {
                if (!Bot.HasInHand(CardId.ThunderDragonmatrix) && HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Deck)
                    && (Bot.HasInMonstersZone(CardId.ThunderDragonTitan, true, false, true)
                    || (Bot.HasInMonstersZone(CardId.ThunderDragonColossus, true, false, true) && Bot.GetGraveyardMonsters().Count(card => card != null && card.HasRace(CardRace.Thunder)) < 2)))
                    AI.SelectCard(CardId.ThunderDragonmatrix);
                else AI.SelectCard(CardId.ThunderDragonFusion, CardId.ThunderDragonhawk, CardId.ThunderDragonroar, CardId.NormalThunderDragon);
                activate_ThunderDragondark = true;
                return true;
            }
        }
        return false;
    }

    private bool NormalThunderDragonEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        handActivated = true;
        ResetFlag();
        pendingSelections.Add(Select.NormalThunderDragon);
        return true;
    }
}
