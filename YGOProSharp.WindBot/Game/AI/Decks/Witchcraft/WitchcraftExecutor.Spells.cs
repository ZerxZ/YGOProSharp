namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    // activate of Collaboration
    public bool CollaborationActivate()
    {
        if (Card.Location == CardLocation.Grave) return false;
        if (NegatedCheck(true)) return false;
        ClientCard target = Util.GetBestBotMonster(true);
        if (Util.GetOneEnemyBetterThanMyBest() == null)
        {
            if (Enemy.SpellZone.GetFirstMatchingCard(card => card.IsFacedown()) != null
                || Enemy.MonsterZone.GetMatchingCardsCount(card => card.GetDefensePower() < target.Attack) >= 2)
            {
                AI.SelectCard(target);
                SelectSTPlace(null, true);
                ActivatedCards.Add(CardId.Collaboration);
                return true;
            }
        }
        return false;
    }

    // activate of LightningStorm
    public bool LightningStormActivate()
    {
        int bestPower = 0;
        foreach (ClientCard hand in Bot.Hand)
        {
            if (hand.IsMonster() && hand.Level <= 4 && hand.Attack > bestPower) bestPower = hand.Attack;
        }

        int opt = -1;
        // destroy monster
        if (Enemy.MonsterZone.GetFirstMatchingCard(card => card.IsFloodgate() && card.IsAttack()) != null
            || Enemy.MonsterZone.GetMatchingCardsCount(card => card.IsAttack() && card.Attack >= bestPower) >= 2) opt = 0;
        // destroy spell/trap
        else if (Enemy.GetSpellCount() >= 2 || Util.GetProblematicEnemySpell() != null) opt = 1;

        if (opt == -1) return false;

        // only one selection
        if (Enemy.MonsterZone.GetFirstMatchingCard(card => card.IsAttack()) == null
            || Enemy.GetSpellCount() == 0)
        {
            AI.SelectOption(0);
            SelectSTPlace(null, true);
            return true;
        }
        AI.SelectOption(opt);
        SelectSTPlace(null, true);
        return true;
    }

    // activate of PotofExtravagance
    public bool PotofExtravaganceActivate()
    {
        // won't activate if it'll be negate
        if (SpellNegatable()) return false;

        SelectSTPlace(Card, true);
        AI.SelectOption(1);
        return true;
    }

    // activate of DarkRulerNoMore
    public bool DarkRulerNoMoreActivate()
    {
        if (SpellNegatable()) return false;
        if (Enemy.MonsterZone.GetFirstMatchingCard(card => card.IsFloodgate() && !card.IsDisabled()) != null)
        {
            SelectSTPlace(null, true);
            return true;
        }
        return false;
    }

    // activate of Creation
    public bool CreationActivate()
    {
        if (Card.Location == CardLocation.Grave) return false;
        if (NegatedCheck(true)) return false;

        // discard cost ensure
        int least_cost = (Bot.HasInMonstersZone(CardId.Haine) ? 1 : 0) + (Bot.HasInMonstersZone(CardId.MadameVerre) ? 1 : 0);
        int discardable = Bot.Hand.GetMatchingCardsCount(card => card != Card && card.IsSpell()) + CheckRecyclableCount() - 1;
        if (discardable < least_cost) return false;

        // search monster to summon
        bool need_lower = (!summoned || (
            Bot.MonsterZone.GetFirstMatchingCard(card => card.HasSetcode(Witchcraft_setcode)) == null
            && Bot.Hand.GetFirstMatchingCard(card => card.IsMonster() && card.HasSetcode(Witchcraft_setcode) && card.Level <= 4) == null));
        if (need_lower)
        {
            AI.SelectCard(CardId.Schmietta, CardId.Pittore, CardId.Genni, CardId.Potterie, CardId.GolemAruru);
            SelectSTPlace(null, true);
            ActivatedCards.Add(CardId.Creation);
            return true;
        }
        // search GolemAruru
        else
        {
            if (Bot.HasInHand(CardId.GolemAruru)) return false;
            if (Bot.MonsterZone.GetFirstMatchingCard(card => card.IsFaceup() && card.HasSetcode(Witchcraft_setcode)) == null)
            {
                AI.SelectCard(CardId.GolemAruru, CardId.Schmietta, CardId.Pittore, CardId.Genni, CardId.Potterie);
                SelectSTPlace(null, true);
                ActivatedCards.Add(CardId.Creation);
                return true;
            }
            else
            {
                AI.SelectCard(CardId.Schmietta, CardId.Pittore, CardId.Genni, CardId.Potterie, CardId.GolemAruru);
                SelectSTPlace(null, true);
                ActivatedCards.Add(CardId.Creation);
                return true;
            }
        }
    }

    /// <summary>
    /// Check Holiday's target. If nothing should be SS, return 0.
    /// </summary>
    /// <param name="except_card"></param>
    /// <returns></returns>
    public int HolidayCheck(ClientCard except_card = null)
    {
        // SS important first
        List<int> check_list = new List<int> { CardId.Haine, CardId.MadameVerre, CardId.GolemAruru };
        foreach (int cardid in check_list)
        {
            if (Bot.HasInGraveyard(cardid) && Bot.MonsterZone.GetFirstMatchingCard(card => card.IsFaceup() && card.Id == cardid) == null)
            {
                Logger.DebugWriteLine("*** Holiday check 1st: " + cardid.ToString());
                return cardid;
            }
        }
        check_list.Clear();
        if (CheckProblematicCards() == null)
        {
            if (Bot.HasInGraveyard(CardId.GolemAruru) && Bot.MonsterZone.GetFirstMatchingCard(card => card.IsFaceup() && card.HasSetcode(Witchcraft_setcode)) != null)
            {
                Logger.DebugWriteLine("*** Holiday check 2nd: GolemAruru");
                return CardId.GolemAruru;
            }
            check_list.Add(CardId.Schmietta);
            check_list.Add(CardId.Pittore);
            check_list.Add(CardId.Genni);
            check_list.Add(CardId.Potterie);
            foreach (int cardid in check_list)
            {
                if (!UseSSEffect.Contains(cardid) && Bot.Graveyard.GetFirstMatchingCard(card => card.Id == cardid && card != except_card) != null && CheckDiscardableSpellCount(Card) > 0)
                {
                    Logger.DebugWriteLine("*** Holiday check 3rd: " + cardid.ToString());
                    return cardid;
                }
            }
        }
        else
        {
            check_list.Add(CardId.Haine);
            check_list.Add(CardId.MadameVerre);
            check_list.Add(CardId.GolemAruru);
            foreach (int cardid in check_list)
            {
                if (Bot.Graveyard.GetFirstMatchingCard(card => card.Id == cardid && card != except_card) != null)
                {
                    return cardid;
                }
            }
        }
        return 0;
    }

    // activate of Holiday
    public bool HolidayActivate()
    {
        if (Card.Location == CardLocation.Grave) return false;
        if (NegatedCheck(true)) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Grave)) return false;
        int target = HolidayCheck();
        if (target != 0)
        {
            AI.SelectCard(target);
            SelectSTPlace(null, true);
            ActivatedCards.Add(CardId.Holiday);
            return true;
        }
        return false;
    }

    // activate of Draping
    public bool DrapingActivate()
    {
        if (Card.Location == CardLocation.Grave) return false;
        if (NegatedCheck(true)) return false;

        IList<ClientCard> dangerours_spells = Enemy.SpellZone.GetMatchingCards(card => card.IsFloodgate() && !card.IsDisabled() && card.IsSpell());
        IList<ClientCard> dangerours_traps = Enemy.SpellZone.GetMatchingCards(card => card.IsFloodgate() && !card.IsDisabled() && card.IsTrap());
        List<ClientCard> faceup_spells = Enemy.SpellZone.GetMatchingCards(card => card.IsFaceup() && card.IsSpell()).ToList();
        List<ClientCard> faceup_traps = Enemy.SpellZone.GetMatchingCards(card => card.IsFaceup() && card.IsTrap()).ToList();
        List<ClientCard> setcards = Enemy.SpellZone.GetMatchingCards(card => card.IsFacedown()).ToList();
        Util.ShuffleListInPlace(faceup_spells);
        Util.ShuffleListInPlace(faceup_traps);
        Util.ShuffleListInPlace(setcards);
        if (Duel.Player == 0 || Duel.Phase == DuelPhase.End)
        {
            IList<ClientCard> targets_1 = dangerours_spells.Union(dangerours_traps).Union(faceup_spells).Union(faceup_traps).Union(setcards).ToList();
            if (targets_1.Count() == 0) return false;
            AI.SelectCard(targets_1);
            SelectSTPlace(null, true);
            ActivatedCards.Add(CardId.Draping);
            return true;
        }
        IList<ClientCard> targets_2 = dangerours_traps.Union(faceup_traps).ToList();
        if (targets_2.Count() == 0) return false;
        targets_2 = targets_2.Union(dangerours_spells).Union(faceup_spells).Union(setcards).ToList();
        AI.SelectCard(targets_2);
        SelectSTPlace(null, true);
        ActivatedCards.Add(CardId.Draping);
        return true;
    }
}
