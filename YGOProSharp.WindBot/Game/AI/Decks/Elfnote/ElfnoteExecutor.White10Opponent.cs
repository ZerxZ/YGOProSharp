namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public ClientCard FindWhite10Candidate(IList<ClientCard> cards, int cardId, CardLocation loc)
    {
        if (_white10.OpponentTurnPicks.Contains(cardId))
            return null;
        foreach (ClientCard card in cards)
        {
            if (card != null && card.IsCode(cardId) && card.Location == loc)
                return card;
        }
        return null;
    }

    public bool White10EnemySkipCode(List<ClientCard> picked, int cardId)
    {
        if (_white10.OpponentTurnPicks.Contains(cardId)) return true;
        if (picked != null && picked.Any(p => p != null && p.IsCode(cardId))) return true;
        if (Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && c.IsCode(cardId))) return true;
        return false;
    }

    public IList<ClientCard> FinishWhite10EnemySelect(List<ClientCard> ranked, IList<ClientCard> cards, int min, int max)
    {
        if (ranked.Count == 0 && min == 0)
            return new List<ClientCard>();
        IList<ClientCard> result = Util.CheckSelectCount(ranked, cards, min, max);
        if (result != null)
        {
            foreach (ClientCard card in result)
            {
                if (card != null && !_white10.OpponentTurnPicks.Contains(card.Id))
                    _white10.OpponentTurnPicks.Add(card.Id);
            }
        }
        return result;
    }

    /// <summary>
    /// Opponent-turn White 10 ②: who sits in z2. Unused Wind ② needs center.
    /// Else chicken, so Red/Blue/Yellow can ③ from a side main zone (the z2 body cannot ③).
    /// Else Yellow-Red-Blue.
    /// </summary>
    public int White10EnemyTurnCenterCardId()
    {
        bool wind2 = !activatedCardIdList.Contains(CardId.ElvenotesWind + 1);
        if (wind2 && _white10.OpponentTurnPicks.Contains(CardId.ElvenotesWind))
            return CardId.ElvenotesWind;
        if (_white10.OpponentTurnPicks.Contains(CardId.JailChicken))
            return CardId.JailChicken;
        if (_white10.OpponentTurnPicks.Contains(CardId.ElvenotesYellow))
            return CardId.ElvenotesYellow;
        if (_white10.OpponentTurnPicks.Contains(CardId.ElvenotesRed))
            return CardId.ElvenotesRed;
        if (_white10.OpponentTurnPicks.Contains(CardId.ElvenotesBlue))
            return CardId.ElvenotesBlue;
        if (_white10.OpponentTurnPicks.Contains(CardId.ElvenotesWind))
            return CardId.ElvenotesWind;
        return 0;
    }

    public bool White10EnemyTurnWantsThisCardInCenter(int cardId)
    {
        int want = White10EnemyTurnCenterCardId();
        if (want != 0)
            return cardId == want;
        if (cardId == CardId.ElvenotesWind && !activatedCardIdList.Contains(CardId.ElvenotesWind + 1))
            return true;
        if (cardId == CardId.JailChicken)
            return true;
        if (cardId == CardId.ElvenotesYellow || cardId == CardId.ElvenotesRed || cardId == CardId.ElvenotesBlue)
            return true;
        return false;
    }

    /// <summary>
    /// Opponent-turn White 10 dismantle picks: prefer a 4-body three-color line (White 7 / Wind),
    /// otherwise fill 3 with Red-Blue-Yellow, chicken as fallback.
    /// </summary>
    public IList<ClientCard> SelectWhite10SpSummonEnemyTurn(IList<ClientCard> cards, int min, int max)
    {
        // Script: GY / hand / deck at most 1 each. SelectUnselect must not pick a 4th body.
        if (min == 0 && _white10.OpponentTurnPicks.Count >= 3)
            return new List<ClientCard>();

        List<ClientCard> ranked = new List<ClientCard>();
        // White 10 returning to Extra frees one zone
        int freeAfter = CountFreeMainMonsterZones() + 1;
        if (Bot.MonsterZone[2] != null && Bot.MonsterZone[2].IsCode(CardId.White10))
        {
            // White10 itself is in main zone; already counted in GetMonstersInMainZone
        }

        ClientCard gyWhite7 = FindWhite10Candidate(cards, CardId.White7, CardLocation.Grave);
        ClientCard windGy = FindWhite10Candidate(cards, CardId.ElvenotesWind, CardLocation.Grave);
        ClientCard windDeck = FindWhite10Candidate(cards, CardId.ElvenotesWind, CardLocation.Deck);
        ClientCard windHand = FindWhite10Candidate(cards, CardId.ElvenotesWind, CardLocation.Hand);
        ClientCard windPick = windGy ?? windDeck ?? windHand;
        bool alreadyWind = _white10.OpponentTurnPicks.Contains(CardId.ElvenotesWind);

        List<int> rbyIds = new List<int> { CardId.ElvenotesRed, CardId.ElvenotesBlue, CardId.ElvenotesYellow };

        // Line 1: GY White7 + hand 1 + deck 1, White7 ② pulls the missing color. Need 4 zones.
        if (freeAfter >= 4 && gyWhite7 != null && !activatedCardIdList.Contains(CardId.White7)
            && !CheckShouldNoMoreSpSummon(CardLocation.Grave))
        {
            ClientCard handPick = null;
            ClientCard deckPick = null;
            List<int> have = new List<int>();
            // Prefer RBY that pass swap (batch fills center)
            foreach (int id in rbyIds)
            {
                if (handPick == null)
                {
                    ClientCard h = FindWhite10Candidate(cards, id, CardLocation.Hand);
                    if (h != null) { handPick = h; have.Add(id); }
                }
            }
            foreach (int id in rbyIds)
            {
                if (have.Contains(id)) continue;
                if (deckPick == null)
                {
                    ClientCard d = FindWhite10Candidate(cards, id, CardLocation.Deck);
                    if (d != null) { deckPick = d; have.Add(id); }
                }
            }
            // Missing color must be in GY for White7 ② (not the ones already picked)
            bool thirdInGy = false;
            foreach (int id in rbyIds)
            {
                if (have.Contains(id)) continue;
                if (Bot.HasInGraveyard(id))
                {
                    thirdInGy = true;
                    have.Add(id);
                    break;
                }
            }
            bool threeColors = thirdInGy && have.Contains(CardId.ElvenotesRed) && have.Contains(CardId.ElvenotesBlue)
                && have.Contains(CardId.ElvenotesYellow);
            if (threeColors && handPick != null && deckPick != null)
            {
                // Placement order: Yellow first among RBY, then White7
                ClientCard yellow = null;
                if (handPick.IsCode(CardId.ElvenotesYellow)) yellow = handPick;
                else if (deckPick.IsCode(CardId.ElvenotesYellow)) yellow = deckPick;
                if (yellow != null) ranked.Add(yellow);
                ranked.Add(gyWhite7);
                if (!ranked.Contains(handPick)) ranked.Add(handPick);
                if (!ranked.Contains(deckPick)) ranked.Add(deckPick);
                ElfnoteLog("White10 enemy 4-body White7 line");
                return FinishWhite10EnemySelect(ranked, cards, min, max);
            }
        }

        // Line 2: one Wind (GY-deck-hand) + GY 1 + hand 1, Wind ② pulls missing from deck.
        // SelectUnselect: after the Wind slot is taken, do not pick a second Wind from hand/deck.
        if (freeAfter >= 4 && (windPick != null || alreadyWind) && !activatedCardIdList.Contains(CardId.ElvenotesWind + 1)
            && !CheckShouldNoMoreSpSummon(CardLocation.Deck))
        {
            ClientCard gyPick = null;
            ClientCard handPick = null;
            List<int> have = new List<int>();
            foreach (int id in rbyIds)
            {
                if (gyPick == null)
                {
                    ClientCard g = FindWhite10Candidate(cards, id, CardLocation.Grave);
                    if (g != null) { gyPick = g; have.Add(id); }
                }
            }
            foreach (int id in rbyIds)
            {
                if (have.Contains(id)) continue;
                if (handPick == null)
                {
                    ClientCard h = FindWhite10Candidate(cards, id, CardLocation.Hand);
                    if (h != null) { handPick = h; have.Add(id); }
                }
            }
            bool thirdInDeck = false;
            int missingId = 0;
            foreach (int id in rbyIds)
            {
                if (have.Contains(id)) continue;
                if (Bot.HasInDeck(id))
                {
                    thirdInDeck = true;
                    missingId = id;
                    have.Add(id);
                    break;
                }
            }
            bool threeColors = have.Contains(CardId.ElvenotesRed) && have.Contains(CardId.ElvenotesBlue)
                && have.Contains(CardId.ElvenotesYellow);
            // Wind must be able to enter center (White10 leaves z2 empty)
            if (threeColors && gyPick != null && handPick != null && thirdInDeck && missingId != 0)
            {
                if (windPick != null)
                    ranked.Add(windPick);
                if (!ranked.Contains(gyPick)) ranked.Add(gyPick);
                if (!ranked.Contains(handPick)) ranked.Add(handPick);
                _white10.MissingWindTarget = missingId;
                ElfnoteLog("White10 enemy 4-body Wind line missingDeck=" + missingId
                    + (alreadyWind ? " windAlreadyPicked" : ""));
                return FinishWhite10EnemySelect(ranked, cards, min, max);
            }
        }

        // Fallback: fill up to 3 unique Red-Blue-Yellow (pass swap first), then ATK.
        // Same name only once (do not SS hand Blue + GY Blue). Chicken/Wind pad if colors < 3.
        List<ClientCard> picked = new List<ClientCard>();
        bool usedGy = false, usedHand = false, usedDeck = false;
        foreach (int id in rbyIds)
        {
            if (picked.Count >= 3) break;
            if (White10EnemySkipCode(picked, id)) continue;
            if (!CanRbySwapNow(id, true)) continue;
            ClientCard pick = null;
            if (!usedGy) pick = FindWhite10Candidate(cards, id, CardLocation.Grave);
            if (pick != null) { picked.Add(pick); usedGy = true; continue; }
            if (!usedHand) pick = FindWhite10Candidate(cards, id, CardLocation.Hand);
            if (pick != null) { picked.Add(pick); usedHand = true; continue; }
            if (!usedDeck) pick = FindWhite10Candidate(cards, id, CardLocation.Deck);
            if (pick != null) { picked.Add(pick); usedDeck = true; continue; }
        }
        if (picked.Count < 3)
        {
            List<ClientCard> rbyAll = cards.Where(c => c != null
                && (c.IsCode(CardId.ElvenotesRed) || c.IsCode(CardId.ElvenotesBlue) || c.IsCode(CardId.ElvenotesYellow))
                && !picked.Contains(c)).OrderByDescending(c => c.Attack).ToList();
            foreach (ClientCard card in rbyAll)
            {
                if (picked.Count >= 3) break;
                if (White10EnemySkipCode(picked, card.Id)) continue;
                if (card.Location == CardLocation.Grave && usedGy) continue;
                if (card.Location == CardLocation.Hand && usedHand) continue;
                if (card.Location == CardLocation.Deck && usedDeck) continue;
                picked.Add(card);
                if (card.Location == CardLocation.Grave) usedGy = true;
                else if (card.Location == CardLocation.Hand) usedHand = true;
                else if (card.Location == CardLocation.Deck) usedDeck = true;
            }
        }
        if (picked.Count < 3)
        {
            ClientCard chicken = null;
            if (!White10EnemySkipCode(picked, CardId.JailChicken))
            {
                if (!usedGy) chicken = FindWhite10Candidate(cards, CardId.JailChicken, CardLocation.Grave);
                if (chicken == null && !usedHand) chicken = FindWhite10Candidate(cards, CardId.JailChicken, CardLocation.Hand);
                if (chicken == null && !usedDeck) chicken = FindWhite10Candidate(cards, CardId.JailChicken, CardLocation.Deck);
            }
            if (chicken != null)
            {
                picked.Add(chicken);
                if (chicken.Location == CardLocation.Grave) usedGy = true;
                else if (chicken.Location == CardLocation.Hand) usedHand = true;
                else if (chicken.Location == CardLocation.Deck) usedDeck = true;
            }
        }
        if (picked.Count < 3)
        {
            List<ClientCard> others = cards.Where(c => c != null && c.HasSetcode(SetcodeElvenotes)
                && !picked.Contains(c)).OrderByDescending(c => c.Attack).ToList();
            foreach (ClientCard card in others)
            {
                if (picked.Count >= 3) break;
                if (White10EnemySkipCode(picked, card.Id)) continue;
                if (card.Location == CardLocation.Grave && usedGy) continue;
                if (card.Location == CardLocation.Hand && usedHand) continue;
                if (card.Location == CardLocation.Deck && usedDeck) continue;
                picked.Add(card);
                if (card.Location == CardLocation.Grave) usedGy = true;
                else if (card.Location == CardLocation.Hand) usedHand = true;
                else if (card.Location == CardLocation.Deck) usedDeck = true;
            }
        }

        // Rank for SelectUnselect: Yellow first (center), then Red, Blue, rest
        foreach (ClientCard card in picked)
        {
            if (card != null && card.IsCode(CardId.ElvenotesYellow) && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in picked)
        {
            if (card != null && card.IsCode(CardId.ElvenotesRed) && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in picked)
        {
            if (card != null && card.IsCode(CardId.ElvenotesBlue) && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in picked)
        {
            if (card != null && !ranked.Contains(card))
                ranked.Add(card);
        }
        if (ranked.Count > 0)
        {
            string pickedStr = "";
            foreach (ClientCard card in ranked)
                pickedStr += " " + CardStr(card);
            ElfnoteLog("White10 enemy fallback min=" + min + " max=" + max + " count=" + ranked.Count + pickedStr);
        }
        return FinishWhite10EnemySelect(ranked, cards, min, max);
    }
}
