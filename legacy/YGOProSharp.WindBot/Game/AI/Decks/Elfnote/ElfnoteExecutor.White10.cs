namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    /// <summary>
    /// Field synchro materials excluding the White 10 that is leaving.
    /// Crystal Wing, Formula, Baronne, and Librarian are end-board bodies, not leftover materials.
    /// </summary>
    public void CountWhite10FollowupSynchroBodies(out int tuners, out int nonTuners)
    {
        tuners = 0;
        nonTuners = 0;
        foreach (ClientCard card in Bot.GetMonsters())
        {
            if (card == null || !card.IsFaceup()) continue;
            if (card.IsCode(CardId.White10, CardId.CrystalWing, CardId.FormulaAthleteLightning,
                CardId.BaronneDeFleur, CardId.SuperLibrarian)) continue;
            if (card.Level <= 0) continue;
            if (card.HasType(CardType.Xyz | CardType.Link)) continue;
            if (card.IsTuner()) tuners++;
            else nonTuners++;
        }
    }

    public bool IsWhite10HandSixStar(ClientCard card)
    {
        return card != null && card.Location == CardLocation.Hand
            && card.IsCode(CardId.ElvenotesRed, CardId.ElvenotesBlue, CardId.ElvenotesYellow);
    }

    public int CountHandCode(int cardId)
    {
        int count = 0;
        foreach (ClientCard card in Bot.Hand)
        {
            if (card != null && card.IsCode(cardId))
                count++;
        }
        return count;
    }

    /// <summary>
    /// Hand 6-star for White 10: unused ② first, then a duplicate copy in hand.
    /// </summary>
    public ClientCard PickWhite10HandSixStar(IList<ClientCard> cards)
    {
        foreach (ClientCard card in cards)
        {
            if (IsWhite10HandSixStar(card) && White10Body2StillAvailable(card.Id))
                return card;
        }
        foreach (ClientCard card in cards)
        {
            if (IsWhite10HandSixStar(card) && CountHandCode(card.Id) >= 2)
                return card;
        }
        foreach (ClientCard card in cards)
        {
            if (IsWhite10HandSixStar(card))
                return card;
        }
        return null;
    }

    public void AddWhite10HandSixStars(List<ClientCard> ranked, IList<ClientCard> cards)
    {
        foreach (ClientCard card in cards)
        {
            if (IsWhite10HandSixStar(card) && White10Body2StillAvailable(card.Id) && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (IsWhite10HandSixStar(card) && CountHandCode(card.Id) >= 2 && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (IsWhite10HandSixStar(card) && !ranked.Contains(card))
                ranked.Add(card);
        }
    }

    public bool White10Body2StillAvailable(int cardId)
    {
        if (cardId == CardId.ElvenotesRed) return CanElvenotesRedSearch();
        if (cardId == CardId.ElvenotesYellow) return !activatedCardIdList.Contains(CardId.ElvenotesYellow);
        if (cardId == CardId.ElvenotesBlue) return !activatedCardIdList.Contains(CardId.ElvenotesBlue);
        return false;
    }

    public ClientCard PickWhite10DeckSixStar(IList<ClientCard> cards)
    {
        List<int> bodyOrder = new List<int> { CardId.ElvenotesRed, CardId.ElvenotesYellow, CardId.ElvenotesBlue };
        foreach (int id in bodyOrder)
        {
            if (Bot.HasInHand(id)) continue;
            if (!White10Body2StillAvailable(id)) continue;
            foreach (ClientCard card in cards)
            {
                if (card != null && card.IsCode(id) && card.Location == CardLocation.Deck)
                    return card;
            }
        }
        return null;
    }

    /// <summary>
    /// Unused Wind ②: White 10's deck slot should SS Wind into z2 so ② can call unused Red.
    /// </summary>
    public bool CanWhite10DeckSsWind(IList<ClientCard> cards)
    {
        if (activatedCardIdList.Contains(CardId.ElvenotesWind + 1))
            return false;
        ClientCard center = GetCenterMonster();
        if (center != null && center.IsCode(CardId.ElvenotesWind) && center.Sequence == 2)
            return false;
        foreach (ClientCard card in cards)
        {
            if (card != null && card.IsCode(CardId.ElvenotesWind) && card.Location == CardLocation.Deck)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Deck slot: if leftover field has more non-tuners than tuners, SS chicken to feed later synchro
    /// (our turn needs 2+ chickens in deck, or 1 deck + 1 hand; opponent turn needs 1).
    /// GY chicken is always taken first on the default path, so count it as the leftover tuner.
    /// Hand + deck chicken is treated as 2 deck chickens; the caller SS the hand copy and a deck 6-star.
    /// Else unused Wind ②, else unused ② Red/Yellow/Blue that is not in hand.
    /// </summary>
    public bool ShouldWhite10DeckSsChicken(IList<ClientCard> cards)
    {
        int tuners;
        int nonTuners;
        CountWhite10FollowupSynchroBodies(out tuners, out nonTuners);
        bool gyChickenCounted = _white10.PickedChickenFromGrave;
        if (!gyChickenCounted)
        {
            foreach (ClientCard card in cards)
            {
                if (card != null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Grave)
                {
                    gyChickenCounted = true;
                    break;
                }
            }
        }
        if (gyChickenCounted)
            tuners++;
        if (nonTuners <= tuners) return false;
        int deckChicken = 0;
        bool hasHandChicken = false;
        foreach (ClientCard card in cards)
        {
            if (card == null) continue;
            if (card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Deck)
                deckChicken++;
            if (card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Hand)
                hasHandChicken = true;
        }
        if (deckChicken <= 0)
            deckChicken = Bot.GetCardCountInDeck(CardId.JailChicken);
        if (Duel.Player == 0) return deckChicken >= 2 || (hasHandChicken && deckChicken >= 1);
        return deckChicken >= 1;
    }

    /// <summary>
    /// White 10 SS: at most 1 from each of GY / hand / deck (script gcheck).
    /// Opponent turn: 4-body White7/Wind lines requiring Red+Blue+Yellow, else fill 3 with RBY, chicken last.
    /// Own turn: Only 2 free main zones, GY White 7 is legal, and 2+ chickens off the field:
    /// SS GY White 7 + one chicken (hand first, else deck while leaving 1 in deck) for 8-synchro.
    /// Our turn, 2+ deck chickens (or 1 deck + 1 hand chicken), leftover non-tuners &lt;= tuners
    /// (Crystal Wing / Formula / Baronne / Librarian ignored), and GY White 7 is legal:
    /// if hand has chicken, SS GY White 7 + hand chicken + deck 6-star; else GY White 7 + deck chicken + hand 6-star.
    /// Otherwise GY chicken + hand 6-star (or hand chicken when keeping 1 in deck), then fill the deck slot
    /// (unused Wind ② first, else unused ② Red/Yellow/Blue, else chicken).
    /// SelectUnselect asks one card at a time; do not confirm (min=0) while a useful deck card remains.
    /// </summary>
    public IList<ClientCard> SelectWhite10SpSummon(IList<ClientCard> cards, int min, int max)
    {
        if (Duel.Player == 1)
            return SelectWhite10SpSummonEnemyTurn(cards, min, max);

        if (_white10.FillMissingZone)
        {
            List<ClientCard> forced = new List<ClientCard>();
            ClientCard gyChicken = null;
            foreach (ClientCard card in cards)
            {
                if (card != null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Grave)
                {
                    gyChicken = card;
                    break;
                }
            }
            int deckId = OpeningYellowPlaceMissing() ? CardId.ElvenotesYellow : CardId.ElvenotesBlue;
            ClientCard deckColor = null;
            foreach (ClientCard card in cards)
            {
                if (card != null && card.IsCode(deckId) && card.Location == CardLocation.Deck)
                {
                    deckColor = card;
                    break;
                }
            }
            if (gyChicken == null || deckColor == null)
            {
                ElfnoteLog("White10 missing-place fallback gyChicken=" + (gyChicken != null)
                    + " deckId=" + deckId + " deckColor=" + (deckColor != null));
            }
            else
            {
                forced.Add(gyChicken);
                forced.Add(deckColor);
                ClientCard handSix = PickWhite10HandSixStar(cards);
                if (handSix != null) forced.Add(handSix);
                ElfnoteLog("White10 missing-place SS " + CardStr(gyChicken) + " + " + CardStr(deckColor)
                    + (handSix != null ? " + " + CardStr(handSix) : ""));
                return FinishWhite10OwnSelect(forced, cards, min, max);
            }
        }

        List<ClientCard> ranked = new List<ClientCard>();
        int tuners;
        int nonTuners;
        CountWhite10FollowupSynchroBodies(out tuners, out nonTuners);
        int deckChicken = 0;
        bool hasGyWhite7 = false;
        bool hasHandElvenotes = false;
        bool hasDeckChickenCard = false;
        bool hasHandChicken = false;
        foreach (ClientCard card in cards)
        {
            if (card == null) continue;
            if (card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Deck)
            {
                deckChicken++;
                hasDeckChickenCard = true;
            }
            if (card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Hand)
                hasHandChicken = true;
            if (card.IsCode(CardId.White7) && card.Location == CardLocation.Grave)
                hasGyWhite7 = true;
            if (IsWhite10HandSixStar(card))
                hasHandElvenotes = true;
        }
        if (deckChicken <= 0)
            deckChicken = Bot.GetCardCountInDeck(CardId.JailChicken);
        int freeMain = CountFreeMainMonsterZones();
        int chickenOffField = CountChickenInHandDeckGrave();
        bool canEight = HasEightSynchroInExtra();
        bool twoZoneWhite7Chicken = _white10.TwoZoneLine
            || (Duel.Player == 0 && freeMain == 2 && hasGyWhite7 && chickenOffField >= 2
                && (hasHandChicken || hasDeckChickenCard)
                && canEight
                && !CheckShouldNoMoreSpSummon(CardLocation.Grave));
        if (twoZoneWhite7Chicken)
        {
            _white10.TwoZoneLine = true;
            ElfnoteLog("White10 two-zone White7+chicken freeMain=" + freeMain + " offFieldChicken=" + chickenOffField);
            ClientCard gyWhite7 = null;
            ClientCard handChicken = null;
            ClientCard deckChickenCard = null;
            foreach (ClientCard card in cards)
            {
                if (card == null) continue;
                if (gyWhite7 == null && card.IsCode(CardId.White7) && card.Location == CardLocation.Grave)
                    gyWhite7 = card;
                if (handChicken == null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Hand)
                    handChicken = card;
                if (deckChickenCard == null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Deck)
                    deckChickenCard = card;
            }
            if (gyWhite7 != null) ranked.Add(gyWhite7);
            // Prefer a hand chicken so at least 1 chicken stays in deck.
            if (handChicken != null)
                ranked.Add(handChicken);
            else if (deckChickenCard != null)
                ranked.Add(deckChickenCard);
            if (ranked.Count > 0)
                ElfnoteLog("White10 SS first=" + CardStr(ranked[0]) + (ranked.Count > 1 ? " second=" + CardStr(ranked[1]) : ""));
            return FinishWhite10OwnSelect(ranked, cards, min, max);
        }
        bool twoChickensKeepOneInDeck = deckChicken >= 2 || (hasHandChicken && hasDeckChickenCard);
        bool gyWhite7HandChicken = hasHandChicken && hasDeckChickenCard;
        // After Crystal Wing, White 10 ② should pull GY White 7 + a chicken (deck/hand), then 7+1 Omega.
        // GY/hand/deck are 1 each, so GY chicken + GY White 7 is illegal; take White 7 from GY.
        bool gyWhite7AfterEight = Duel.Player == 0 && HasEightSynchroOnField() && hasGyWhite7
            && (hasDeckChickenCard || hasHandChicken)
            && HasEightSynchroInExtra()
            && !CheckShouldNoMoreSpSummon(CardLocation.Grave)
            && !CheckShouldNoMoreSpSummon(CardLocation.Deck);
        bool gyWhite7Line = _white10.ReviveWhite7 || gyWhite7AfterEight
            || (Duel.Player == 0 && twoChickensKeepOneInDeck && nonTuners <= tuners
            && hasGyWhite7 && (gyWhite7HandChicken || (hasHandElvenotes && hasDeckChickenCard))
            && !CheckShouldNoMoreSpSummon(CardLocation.Deck));
        if (gyWhite7Line)
        {
            _white10.ReviveWhite7 = true;
            ClientCard gyWhite7 = null;
            ClientCard deckChickenCard = null;
            ClientCard handChicken = null;
            foreach (ClientCard card in cards)
            {
                if (card == null) continue;
                if (gyWhite7 == null && card.IsCode(CardId.White7) && card.Location == CardLocation.Grave)
                    gyWhite7 = card;
                if (deckChickenCard == null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Deck)
                    deckChickenCard = card;
                if (handChicken == null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Hand)
                    handChicken = card;
            }
            if (gyWhite7 != null) ranked.Add(gyWhite7);
            if (handChicken != null)
            {
                ElfnoteLog("White10 GY White7 hand-chicken line tuners=" + tuners + " nonTuners=" + nonTuners);
                ranked.Add(handChicken);
                ClientCard deckSixStar = PickWhite10DeckSixStar(cards);
                if (deckSixStar != null) ranked.Add(deckSixStar);
            }
            else
            {
                ElfnoteLog("White10 GY White7 line tuners=" + tuners + " nonTuners=" + nonTuners
                    + " afterEight=" + gyWhite7AfterEight);
                if (deckChickenCard != null) ranked.Add(deckChickenCard);
                ClientCard handElvenotes = PickWhite10HandSixStar(cards);
                if (handElvenotes != null) ranked.Add(handElvenotes);
            }
            if (ranked.Count > 0)
                ElfnoteLog("White10 SS first=" + CardStr(ranked[0]) + (ranked.Count > 1 ? " second=" + CardStr(ranked[1]) : ""));
            return FinishWhite10OwnSelect(ranked, cards, min, max);
        }

        foreach (ClientCard card in cards)
        {
            if (card != null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Grave && !ranked.Contains(card))
            {
                ranked.Add(card);
                _white10.PickedChickenFromGrave = true;
            }
        }
        bool wantFollowupChicken = ShouldWhite10DeckSsChicken(cards);
        bool takeHandChickenKeepDeck = hasHandChicken && hasDeckChickenCard && wantFollowupChicken;
        if (takeHandChickenKeepDeck)
        {
            foreach (ClientCard card in cards)
            {
                if (card != null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Hand && !ranked.Contains(card))
                    ranked.Add(card);
            }
        }
        else
            AddWhite10HandSixStars(ranked, cards);
        if (!CheckShouldNoMoreSpSummon(CardLocation.Deck))
        {
            bool wantDeckChicken = wantFollowupChicken && !takeHandChickenKeepDeck;
            bool wantDeckWind = !wantDeckChicken && CanWhite10DeckSsWind(cards);
            ElfnoteLog("White10 deck slot tuners=" + tuners + " nonTuners=" + nonTuners
                + " wantChicken=" + wantDeckChicken + " wantWind=" + wantDeckWind
                + " handChickenKeepDeck=" + takeHandChickenKeepDeck);
            if (wantDeckWind)
            {
                foreach (ClientCard card in cards)
                {
                    if (card != null && card.IsCode(CardId.ElvenotesWind) && card.Location == CardLocation.Deck && !ranked.Contains(card))
                        ranked.Add(card);
                }
            }
            if (wantDeckChicken)
            {
                foreach (ClientCard card in cards)
                {
                    if (card != null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Deck && !ranked.Contains(card))
                        ranked.Add(card);
                }
            }
            List<int> bodyOrder = new List<int> { CardId.ElvenotesRed, CardId.ElvenotesYellow, CardId.ElvenotesBlue };
            foreach (int id in bodyOrder)
            {
                if (Bot.HasInHand(id)) continue;
                if (!White10Body2StillAvailable(id)) continue;
                foreach (ClientCard card in cards)
                {
                    if (card != null && card.IsCode(id) && card.Location == CardLocation.Deck && !ranked.Contains(card))
                        ranked.Add(card);
                }
            }
            if (!wantDeckWind)
            {
                foreach (ClientCard card in cards)
                {
                    if (card != null && card.IsCode(CardId.ElvenotesWind) && card.Location == CardLocation.Deck && !ranked.Contains(card))
                        ranked.Add(card);
                }
            }
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.IsCode(CardId.White7) && card.Location == CardLocation.Grave && !ranked.Contains(card))
                ranked.Add(card);
        }
        // GY 6-star is a non-tuner. Skip when field leftover + planned hand/deck (1 each) already
        // balance tuners (e.g. hand Blue + deck Wind with Chicken+White7 on field).
        int plannedTuners = tuners;
        int plannedNonTuners = nonTuners;
        bool countedHand = false;
        bool countedDeck = false;
        bool countedGy = false;
        foreach (ClientCard card in ranked)
        {
            if (card == null) continue;
            bool isTunerMat = card.IsCode(CardId.JailChicken);
            bool isNonTunerMat = card.IsCode(CardId.White7) || IsElvenotesSixStar(card);
            if (!isTunerMat && !isNonTunerMat) continue;
            if (card.Location == CardLocation.Hand)
            {
                if (countedHand) continue;
                countedHand = true;
            }
            else if (card.Location == CardLocation.Deck)
            {
                if (countedDeck) continue;
                countedDeck = true;
            }
            else if (card.Location == CardLocation.Grave)
            {
                if (countedGy) continue;
                countedGy = true;
            }
            else continue;
            if (isTunerMat) plannedTuners++;
            else plannedNonTuners++;
        }
        bool skipGySixStarFlood = plannedNonTuners >= plannedTuners;
        if (!skipGySixStarFlood)
        {
            foreach (ClientCard card in cards)
            {
                if (card != null && IsElvenotesSixStar(card) && card.Location == CardLocation.Grave && !ranked.Contains(card))
                    ranked.Add(card);
            }
        }
        else
            ElfnoteLog("White10 skip GY 6-star flood plannedT=" + plannedTuners + " plannedNT=" + plannedNonTuners);
        foreach (ClientCard card in cards)
        {
            if (card != null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Hand && !ranked.Contains(card))
                ranked.Add(card);
        }
        if (ranked.Count > 0)
            ElfnoteLog("White10 SS first=" + CardStr(ranked[0]) + (ranked.Count > 1 ? " second=" + CardStr(ranked[1]) : ""));
        return FinishWhite10OwnSelect(ranked, cards, min, max);
    }

    public IList<ClientCard> FinishWhite10OwnSelect(List<ClientCard> ranked, IList<ClientCard> cards, int min, int max)
    {
        IList<ClientCard> picked;
        if (ranked.Count == 0 && min == 0)
            picked = new List<ClientCard>();
        else
            picked = Util.CheckSelectCount(ranked, cards, min, max);
        int count = picked != null ? picked.Count : 0;
        List<string> parts = new List<string>();
        if (picked != null)
        {
            foreach (ClientCard card in picked)
            {
                if (card == null) continue;
                parts.Add(CardStr(card));
            }
        }
        ElfnoteLog("White10 SS result min=" + min + " max=" + max + " count=" + count
            + (parts.Count > 0 ? " cards=" + string.Join(",", parts.ToArray()) : ""));
        return picked;
    }
}
