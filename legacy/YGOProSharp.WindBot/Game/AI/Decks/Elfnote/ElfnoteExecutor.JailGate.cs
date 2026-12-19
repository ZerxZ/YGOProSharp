namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    /// <summary>
    /// Jail Gate mill: chicken first; if chicken is already on field/GY, mill extra White P, not the deck copy.
    /// </summary>
    public IList<ClientCard> SelectJailGateMill(IList<ClientCard> cards, int min, int max)
    {
        bool chickenAlready = Bot.HasInMonstersZone(CardId.JailChicken) || Bot.HasInGraveyard(CardId.JailChicken);
        List<ClientCard> gyOk = new List<ClientCard>();
        foreach (ClientCard card in cards)
        {
            if (card != null && !CheckWhetherBotWillBeBanished(card) && !gyOk.Contains(card))
                gyOk.Add(card);
        }
        IList<ClientCard> millPool = gyOk.Count > 0 ? gyOk : cards;
        ElfnoteLog("Jail Gate mill, chicken already=" + chickenAlready + " gyOk=" + gyOk.Count);
        if (!chickenAlready && millPool.Any(c => c != null && c.IsCode(CardId.JailChicken)
            && !CheckWhetherBotWillBeBanished(c)))
            return PreferCards(millPool, new List<int> { CardId.JailChicken, CardId.MixedHellGod, CardId.WhitePendulum }, min, max);

        List<ClientCard> millRanked = new List<ClientCard>();
        foreach (ClientCard card in millPool)
        {
            if (card != null && card.IsCode(CardId.WhitePendulum) && card.Location == CardLocation.Extra && !millRanked.Contains(card))
                millRanked.Add(card);
        }
        foreach (ClientCard card in millPool)
        {
            if (card != null && card.IsCode(CardId.MixedHellGod) && card.Location == CardLocation.Extra && !millRanked.Contains(card))
                millRanked.Add(card);
        }
        foreach (ClientCard card in millPool)
        {
            if (card != null && card.IsCode(CardId.WhitePendulum) && !millRanked.Contains(card))
                millRanked.Add(card);
        }
        foreach (ClientCard card in millPool)
        {
            if (card != null && card.IsCode(CardId.MixedHellGod) && !millRanked.Contains(card))
                millRanked.Add(card);
        }
        foreach (ClientCard card in millPool)
        {
            if (card != null && card.IsCode(CardId.JailChicken) && !millRanked.Contains(card))
                millRanked.Add(card);
        }
        if (millRanked.Count > 0)
            ElfnoteLog("Jail Gate mill pick " + CardStr(millRanked[0]));
        return Util.CheckSelectCount(millRanked, millPool, min, max);
    }

    public IList<ClientCard> SelectMixedHellGodSearch(IList<ClientCard> cards, int min, int max)
    {
        // SelectUnselect finish step: min=0 means "OK / no more cards", not a second search.
        if (min == 0)
            return new List<ClientCard>();

        bool needChicken = !HasUsableOneStar();
        bool wantWhiteP = cards.Any(c => c != null && c.IsCode(CardId.WhitePendulum)) && CountOwnedWhitePendulum() < 2;
        bool canTrigger = CanTriggerWhitePendulumThisTurn();
        // Gate is for NS Medius. Skip if Medius is already in hand/field or ① already used.
        bool wantGate = cards.Any(c => c != null && c.IsCode(CardId.JailGodGate))
            && !Bot.HasInHand(CardId.JailGodGate) && !Bot.HasInSpellZone(CardId.JailGodGate)
            && !activatedCardIdList.Contains(CardId.JailGodGate)
            && Duel.Player == 0
            && DefaultCheckWhetherBotCanSearch()
            && CheckWhetherCanSummon()
            && !Bot.HasInHand(CardId.MediusTheInnocent)
            && !Bot.HasInMonstersZone(CardId.MediusTheInnocent)
            && !activatedCardIdList.Contains(CardId.MediusTheInnocent)
            && !Bot.GetMonsters().Any(c => c != null && IsElvenotesSixStar(c) && c.IsFaceup())
            && !HandHasSixStarWaitingToSs();
        List<int> order;
        bool p2Gate = activatedCardIdList.Contains(CardId.MixedHellGod + 1)
            && cards.Any(c => c != null && c.IsCode(CardId.JailGodGate));
        if (p2Gate)
        {
            order = new List<int> { CardId.JailGodGate, CardId.JailChicken, CardId.WhitePendulum, CardId.MixedHellGod };
        }
        else if (needChicken)
            order = new List<int> { CardId.JailChicken, CardId.JailGodGate, CardId.WhitePendulum, CardId.MixedHellGod };
        else if (wantGate)
            order = new List<int> { CardId.JailGodGate, CardId.WhitePendulum, CardId.MixedHellGod, CardId.JailChicken };
        else if (wantWhiteP && canTrigger)
            order = new List<int> { CardId.WhitePendulum, CardId.JailChicken, CardId.MixedHellGod, CardId.JailGodGate };
        else if (wantWhiteP)
            order = new List<int> { CardId.WhitePendulum, CardId.MixedHellGod, CardId.JailChicken, CardId.JailGodGate };
        else
            order = new List<int> { CardId.MixedHellGod, CardId.WhitePendulum, CardId.JailChicken, CardId.JailGodGate };
        ElfnoteLog("Mixed extra search needChicken=" + needChicken + " canTriggerWhiteP=" + canTrigger
            + " wantWhiteP=" + wantWhiteP + " wantGate=" + wantGate + " p2Gate=" + p2Gate);
        return PreferCards(cards, order, min, max);
    }

    public int PickMixedHellGodPendulumOption(IList<int> options)
    {
        int ssIdx = options.IndexOf(Util.GetStringId(CardId.MixedHellGod, 1));
        int atkIdx = options.IndexOf(Util.GetStringId(CardId.MixedHellGod, 2));
        if (ssIdx < 0 && atkIdx < 0)
            return -1;

        bool gyJail = Bot.HasInGraveyard(CardId.JailChicken);
        bool handJail = Bot.HasInHand(CardId.JailChicken);
        bool fieldJail = Bot.HasInMonstersZone(CardId.JailChicken);
        bool hasZone = CountFreeMainMonsterZones() >= 1;
        int pick = atkIdx >= 0 ? atkIdx : ssIdx;
        if (ssIdx >= 0 && hasZone && gyJail && !CheckShouldNoMoreSpSummon(CardLocation.Grave))
            pick = ssIdx;
        else if (ssIdx >= 0 && hasZone && handJail && !fieldJail && !CheckShouldNoMoreSpSummon(CardLocation.Hand)
            && !ShouldNsChickenInsteadOfMixedHandSs())
            pick = ssIdx;
        else if (atkIdx >= 0 && CanMixedHellGodPendulumAtkBuff())
        {
            pick = atkIdx;
            // MixedHellGod + 1: P option 2, Extra ① should search Jail Gate.
            if (!activatedCardIdList.Contains(CardId.MixedHellGod + 1))
                activatedCardIdList.Add(CardId.MixedHellGod + 1);
        }
        ElfnoteLog("Mixed P option=" + pick + " gyChicken=" + gyJail + " handChicken=" + handJail
            + " fieldChicken=" + fieldJail + " hasZone=" + hasZone
            + " searchGate=" + activatedCardIdList.Contains(CardId.MixedHellGod + 1));
        return pick;
    }

    public bool JailGodGateActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        if (Card.Location == CardLocation.Grave)
        {
            if (!EnemyMonsterAcceptsJailGateBanish(Enemy.BattlingMonster)) return false;
            activatedCardIdList.Add(CardId.JailGodGate + 1);
            return true;
        }
        if (!DefaultCheckWhetherBotCanSearch())
        {
            ElfnoteLog("skip Jail Gate: cannot search");
            return false;
        }
        if (JailGatePredictedMillWouldBeBanished())
        {
            ElfnoteLog("skip Jail Gate: mill would be banished, search cannot resolve");
            return false;
        }
        if (Bot.HasInHand(CardId.InnocentArt) && !artSearched && Bot.HasInDeck(CardId.MediusTheInnocent))
        {
            ElfnoteLog("skip Jail Gate: let Innocent Art search first");
            return false;
        }
        if (CheckShouldNoMoreSpSummon() && CheckHasStopBoard()) return false;
        // After turn 1 Main 1: a face-up synchro is already a board; Gate would lock non-Jail attacks.
        if (!Util.IsTurn1OrMain2()
            && Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && c.HasType(CardType.Synchro)))
        {
            ElfnoteLog("skip Jail Gate: Main1 after turn 1, face-up synchro on field");
            return false;
        }
        if (ShouldSkipJailGodGateForAttack())
        {
            ElfnoteLog("skip Jail Gate: attack-capable Main 1, no danger, can extend or battle");
            return false;
        }
        if (!Bot.HasInDeck(CardId.JailChicken) && !Bot.HasInDeck(CardId.MixedHellGod) && !Bot.HasInDeck(CardId.WhitePendulum)
            && !Bot.HasInExtra(CardId.MixedHellGod) && !Bot.HasInExtra(CardId.WhitePendulum))
            return false;
        activatedCardIdList.Add(CardId.JailGodGate);
        return true;
    }

    public bool InnocentArtActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        if (Card.Location == CardLocation.Hand)
        {
            if (!activatedCardIdList.Contains(CardId.ElvenotesBlue) && Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.ElvenotesBlue) && c.IsFaceup()))
            {
                ElfnoteLog("skip Innocent Art from hand: wait for Blue ②");
                return false;
            }
            return DefaultCheckWhetherBotCanSearch();
        }
        if (!DefaultCheckWhetherBotCanSearch())
        {
            ElfnoteLog("skip Innocent Art: cannot search");
            return false;
        }
        if (!Bot.HasInDeck(CardId.MediusTheInnocent)) return false;
        artSearched = true;
        activatedCardIdList.Add(CardId.InnocentArt);
        return true;
    }

    public bool MediusSummon()
    {
        if (!CheckWhetherCanSummon()) return false;
        if (activatedCardIdList.Contains(CardId.MediusTheInnocent))
        {
            ElfnoteLog("skip Medius NS: ① already used");
            return false;
        }
        if (CheckShouldNoMoreSpSummon() && CheckHasStopBoard()) return false;
        // Red (or any 6-star) already on field + chicken in hand: NS chicken for 6+1.
        // NS Medius instead spends the Normal Summon; if ① is negated we stall with chicken stuck in hand.
        bool chickenInHand = Bot.HasInHand(CardId.JailChicken);
        bool sixOnField = Bot.GetMonsters().Any(c => c != null && IsElvenotesSixStar(c) && c.IsFaceup());
        if (chickenInHand && sixOnField)
        {
            ElfnoteLog("skip Medius NS: NS chicken for 6+1, keep Medius in hand");
            return false;
        }
        summonCount -= 1;
        return true;
    }

    public bool MediusActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckShouldNoMoreSpSummon(CardLocation.Grave)) return false;
            if (!ShouldRerouteChickenSixUnderBanish()
                && (CanChickenLevelForWhite10() || ShouldPreferWhite10Synchro()))
            {
                ElfnoteLog("skip Medius GY: prefer White10 after chicken +3");
                return false;
            }
            bool effect1CanFire = MediusEffect1CanFireAfterGySs();
            bool librarianLine = CanMediusGySsForLibrarianAfterEffect1Used();
            if (!effect1CanFire && !librarianLine)
            {
                ElfnoteLog("skip Medius GY: ① cannot fire after SS and no Librarian line");
                return false;
            }
            ElfnoteLog("Medius GY SS effect1CanFire=" + effect1CanFire + " librarianLine=" + librarianLine);
            activatedCardIdList.Add(CardId.MediusTheInnocent + 1);
            return true;
        }
        if (activatedCardIdList.Contains(CardId.MediusTheInnocent))
        {
            ElfnoteLog("skip Medius ①: already used this turn");
            return false;
        }
        if (!DefaultCheckWhetherBotCanSearch())
        {
            if (CheckShouldNoMoreSpSummon(CardLocation.Deck) || !Bot.HasInDeck(CardId.JailChicken)
                || Bot.GetMonstersInMainZone().Count >= 5)
            {
                ElfnoteLog("skip Medius ①: cannot search and cannot SS chicken");
                return false;
            }
            ElfnoteLog("Medius ①: cannot search, SS chicken instead");
        }
        activatedCardIdList.Add(CardId.MediusTheInnocent);
        return true;
    }

    public bool MixedHellGodActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Card.Location == CardLocation.Hand)
        {
            if (activatedCardIdList.Contains(CardId.MixedHellGod))
            {
                ElfnoteLog("skip Mixed place: pendulum already used this turn");
                return false;
            }
            if (Bot.HasInSpellZone(CardId.MixedHellGod))
            {
                ElfnoteLog("skip Mixed place: already in pendulum zone");
                return false;
            }
            bool canSsPlace = CanMixedHellGodPendulumSs();
            bool canBuffPlace = CanMixedHellGodPendulumAtkBuff();
            ElfnoteLog("Mixed P2 check handMedius=" + Bot.HasInHand(CardId.MediusTheInnocent)
                + " fieldMedius=" + Bot.HasInMonstersZone(CardId.MediusTheInnocent)
                + " effect1Used=" + activatedCardIdList.Contains(CardId.MediusTheInnocent)
                + " deckMedius=" + Bot.HasInDeck(CardId.MediusTheInnocent)
                + " deckGate=" + Bot.HasInDeck(CardId.JailGodGate)
                + " ss=" + canSsPlace + " p2=" + canBuffPlace);
            if (!canSsPlace && !canBuffPlace)
            {
                ElfnoteLog("skip Mixed place: no jail SS target and no Gate-search P2");
                return false;
            }
            bool need = NeedPendulumScale();
            ElfnoteLog("Mixed place from hand needScale=" + need
                + " ss=" + canSsPlace + " p2=" + canBuffPlace);
            return need;
        }
        if (IsPendulumZoneCard(Card))
        {
            bool canSs = CanMixedHellGodPendulumSs();
            bool canBuff = CanMixedHellGodPendulumAtkBuff();
            ElfnoteLog("Mixed P2 check handMedius=" + Bot.HasInHand(CardId.MediusTheInnocent)
                + " fieldMedius=" + Bot.HasInMonstersZone(CardId.MediusTheInnocent)
                + " effect1Used=" + activatedCardIdList.Contains(CardId.MediusTheInnocent)
                + " deckMedius=" + Bot.HasInDeck(CardId.MediusTheInnocent)
                + " deckGate=" + Bot.HasInDeck(CardId.JailGodGate)
                + " ss=" + canSs + " p2=" + canBuff);
            if (!canSs && !canBuff)
            {
                ElfnoteLog("skip Mixed P: cannot SS jail and no Gate-search P2");
                return false;
            }
            if (canSs && CountFreeMainMonsterZones() < 1 && CanSynchroToFreeMainZone())
            {
                ElfnoteLog("skip Mixed P: no main zone, wait for synchro");
                return false;
            }
            ElfnoteLog("Mixed P activate gyChicken=" + Bot.HasInGraveyard(CardId.JailChicken)
                + " handChicken=" + Bot.HasInHand(CardId.JailChicken)
                + " fieldChicken=" + Bot.HasInMonstersZone(CardId.JailChicken)
                + " freeMain=" + CountFreeMainMonsterZones()
                + " p2=" + canBuff);
            activatedCardIdList.Add(CardId.MixedHellGod);
            return true;
        }
        if (Card.Location == CardLocation.Extra)
        {
            if (!DefaultCheckWhetherBotCanSearch())
            {
                ElfnoteLog("skip Mixed extra search: cannot search");
                return false;
            }
            return true;
        }
        return Card.Location == CardLocation.Grave;
    }
}
