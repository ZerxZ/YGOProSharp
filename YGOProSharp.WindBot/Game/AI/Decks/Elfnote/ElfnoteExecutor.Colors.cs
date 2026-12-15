namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public bool ElvenotesRedSpSummon()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
        // Same as Blue/Yellow: Purulia only skips extra hand SS after a stop board.
        // Empty going-first still starts Red. Keep the Fuwalos+empty-center exception.
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand) && CheckHasStopBoard())
        {
            if (!(enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos) && IsCenterEmpty()))
            {
                ElfnoteLog("skip Red SS: no more hand SS after stop board");
                return false;
            }
        }
        if (CheckShouldNoMoreSpSummon() && CheckHasStopBoard()) return false;
        if (!IsCenterEmpty() && Card.Location == CardLocation.Hand) return false;
        if (ShouldSsYellowFirstAfterEightSynchro())
        {
            ElfnoteLog("skip Red SS: Yellow first after 8-synchro to place Red Field");
            return false;
        }
        if (ShouldSsYellowFirstToPlaceRedField())
        {
            ElfnoteLog("skip Red SS: Yellow first to place Red Field");
            return false;
        }
        // White7 ② chicken: do 7+1 Crystal/Accel before hand-SS Red/Blue/Yellow.
        if (CanSynchroEightWithWhite7())
        {
            ElfnoteLog("skip Red SS: White7+chicken for 8 first");
            return false;
        }
        if (CanSynchroSevenWithChicken())
        {
            ElfnoteLog("skip Red SS: 6+1 Formula first");
            return false;
        }
        if (!DefaultCheckWhetherBotCanSearch()
            && !Bot.HasInHand(CardId.JailChicken) && !Bot.HasInMonstersZone(CardId.JailChicken)
            && !Bot.HasInGraveyard(CardId.JailChicken))
        {
            ElfnoteLog("skip Red SS: cannot search and no chicken for 6+1");
            return false;
        }
        spSummonedCardIdList.Add(CardId.ElvenotesRed);
        return true;
    }

    public bool ElvenotesBlueSpSummon()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand) && CheckHasStopBoard()) return false;
        if (!IsCenterEmpty()) return false;
        if (ShouldSsYellowFirstAfterEightSynchro())
        {
            ElfnoteLog("skip Blue SS: Yellow first after 8-synchro to place Red Field");
            return false;
        }
        if (ShouldSsYellowFirstToPlaceRedField())
        {
            ElfnoteLog("skip Blue SS: Yellow first to place Red Field");
            return false;
        }
        if (CanSynchroEightWithWhite7())
        {
            ElfnoteLog("skip Blue SS: White7+chicken for 8 first");
            return false;
        }
        if (CanSynchroSevenWithChicken())
        {
            ElfnoteLog("skip Blue SS: 6+1 Formula first");
            return false;
        }
        if (Duel.Player == 0 && Bot.HasInHand(CardId.ElvenotesWind) && !activatedCardIdList.Contains(CardId.ElvenotesBlue)
            && Bot.HasInHand(CardId.ElvenotesRed) && IsCenterEmpty())
        {
            bool redStillUseful = DefaultCheckWhetherBotCanSearch()
                || Bot.HasInHand(CardId.JailChicken) || Bot.HasInMonstersZone(CardId.JailChicken)
                || Bot.HasInGraveyard(CardId.JailChicken);
            if (redStillUseful) return false;
        }
        spSummonedCardIdList.Add(CardId.ElvenotesBlue);
        return true;
    }

    public bool ElvenotesYellowSpSummon()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand) && CheckHasStopBoard()) return false;
        if (!IsCenterEmpty()) return false;
        if (ShouldKeepGyChickenForMixedHellGod())
        {
            ElfnoteLog("skip Yellow SS: keep GY chicken for Mixed Hell God pendulum");
            return false;
        }
        // After White7 SS chicken, 7+1 Crystal/Accel first. Yellow places Red Field only after the 8.
        if (CanSynchroEightWithWhite7())
        {
            ElfnoteLog("skip Yellow SS: White7+chicken for 8 first");
            return false;
        }
        if (CanSynchroSevenWithChicken())
        {
            ElfnoteLog("skip Yellow SS: 6+1 Formula first");
            return false;
        }
        ElfnoteLog("Yellow SS to center");
        spSummonedCardIdList.Add(CardId.ElvenotesYellow);
        return true;
    }

    public bool ElvenotesRedActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Duel.Player == 0 && (ActivateDescription == Util.GetStringId(CardId.ElvenotesRed, 0) || ActivateDescription == -1))
        {
            if (Card.Location != CardLocation.MonsterZone)
            {
                ElfnoteLog("skip Red ②: desc=" + ActivateDescription + " loc=" + Card.Location
                    + " canSearch=" + DefaultCheckWhetherBotCanSearch()
                    + " alreadyUsed=" + activatedCardIdList.Contains(CardId.ElvenotesRed)
                    + " deckTarget=" + HasElvenotesSearchTargetInDeck());
                return false;
            }
            if (!DefaultCheckWhetherBotCanSearch())
            {
                ElfnoteLog("skip Red ②: cannot search desc=" + ActivateDescription + " loc=" + Card.Location
                    + " canSearch=False alreadyUsed=" + activatedCardIdList.Contains(CardId.ElvenotesRed)
                    + " deckTarget=" + HasElvenotesSearchTargetInDeck());
                return false;
            }
            if (!HasElvenotesSearchTargetInDeck())
            {
                ElfnoteLog("skip Red ②: no deck Elvenotes desc=" + ActivateDescription + " loc=" + Card.Location
                    + " canSearch=True alreadyUsed=" + activatedCardIdList.Contains(CardId.ElvenotesRed)
                    + " deckTarget=False");
                return false;
            }
            activatedCardIdList.Add(CardId.ElvenotesRed);
            return true;
        }
        if (Duel.Player == 1 && Card.Location == CardLocation.MonsterZone && Card.Sequence != 2)
        {
            ClientCard center = GetCenterMonster();
            if (center == null || center.Sequence != 2) return false;
            // Bounce resolves first. Do not stack on Veiler/Imperm or the negate target leaves the field.
            if (Duel.CurrentChain != null)
            {
                foreach (ClientCard chainCard in Duel.CurrentChain)
                {
                    if (chainCard == null || chainCard.Controller != 0) continue;
                    if (targetNegateIdList.Contains(chainCard.Id))
                    {
                        ElfnoteLog("skip Red swap: already chained a targeting negate");
                        return false;
                    }
                }
            }
            if (!ShouldActivateRedSwap())
                return false;
            activatedCardIdList.Add(CardId.ElvenotesRed + 3);
            return true;
        }
        if (Duel.Player == 0)
        {
            ElfnoteLog("skip Red ②: desc=" + ActivateDescription + " loc=" + Card.Location
                + " canSearch=" + DefaultCheckWhetherBotCanSearch()
                + " alreadyUsed=" + activatedCardIdList.Contains(CardId.ElvenotesRed)
                + " deckTarget=" + HasElvenotesSearchTargetInDeck());
        }
        return false;
    }

    public bool ElvenotesBlueActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Duel.Player == 0 && Card.Location == CardLocation.MonsterZone
            && (ActivateDescription == Util.GetStringId(CardId.ElvenotesBlue, 0) || ActivateDescription == -1)
            && Bot.GetSpellCountWithoutField() < 5)
        {
            bool needGreen = Bot.HasInDeck(CardId.GreenField) && !Bot.HasInSpellZone(CardId.GreenField) && !Bot.HasInHand(CardId.GreenField);
            bool hasMedius = Bot.HasInHand(CardId.MediusTheInnocent);
            bool artInDeck = Bot.HasInDeck(CardId.InnocentArt);
            bool greenInDeck = Bot.HasInDeck(CardId.GreenField);
            ElfnoteLog("Blue ② activate needGreen=" + needGreen + " hasMedius=" + hasMedius
                + " artInDeck=" + artInDeck + " greenInDeck=" + greenInDeck);
            if (!DefaultCheckWhetherBotCanSearch() && !needGreen)
            {
                ElfnoteLog("skip Blue place: cannot search Art and no Green Field need");
                return false;
            }
            if (!Bot.HasInDeck(CardId.GreenField) && !Bot.HasInDeck(CardId.InnocentArt))
                return false;
            activatedCardIdList.Add(CardId.ElvenotesBlue);
            return true;
        }
        if (Duel.Player == 1 && Card.Location == CardLocation.MonsterZone && Card.Sequence != 2 && GetCenterMonster() != null)
        {
            if (Enemy.Hand.Count <= 0) return false;
            activatedCardIdList.Add(CardId.ElvenotesBlue + 3);
            return true;
        }
        return false;
    }

    public bool ElvenotesYellowActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Duel.Player == 0 && Card.Location == CardLocation.MonsterZone)
        {
            if (Bot.HasInSpellZone(CardId.RedField, true, true)) return false;
            if (!Bot.HasInDeck(CardId.RedField) && !Bot.HasInHand(CardId.RedField)) return false;
            activatedCardIdList.Add(CardId.ElvenotesYellow);
            return true;
        }
        if (Duel.Player == 1 && Card.Location == CardLocation.MonsterZone && Card.Sequence != 2 && GetCenterMonster() != null)
        {
            bool bounce = EnemyHasYellowBounceTarget();
            if (!bounce)
            {
                ElfnoteLog("skip Yellow swap: no face-up S/T that can return to hand");
                return false;
            }
            activatedCardIdList.Add(CardId.ElvenotesYellow + 3);
            return true;
        }
        return false;
    }

    public bool ElvenotesWindActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Card.Location == CardLocation.Hand)
        {
            ClientCard dodge = GetWindDodgeTarget();
            if (dodge != null)
            {
                ElfnoteLog("Wind dodge negate, send " + CardStr(dodge));
                activatedCardIdList.Add(CardId.ElvenotesWind);
                return true;
            }
            if (CheckShouldNoMoreSpSummon(CardLocation.Deck) || CheckShouldNoMoreSpSummon())
            {
                bool fuwalosWind = IsFuwalosOnlyOpeningCompromise() && Duel.Player == 0
                    && (Bot.HasInDeck(CardId.JailChicken)
                        || (Bot.HasInHand(CardId.JailChicken) && CheckWhetherCanSummon()));
                if (!fuwalosWind)
                    return false;
            }
            if (Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby)
                return false;
            if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 0)
                return false;
            ClientCard cost = GetWindCostCard(Card);
            if (cost == null) return false;
            if (cost.HasType(CardType.Synchro)) return false;
            if (!IsCenterEmpty() && GetCenterMonster() != cost)
                return false;
            // Place then ② first. Wind is registered before on-field Green Field, so skip here.
            if (Duel.Player == 0
                && Bot.HasInSpellZone(CardId.GreenField)
                && !activatedCardIdList.Contains(CardId.GreenField)
                && GetGreenFieldCostMonster() != null)
            {
                ElfnoteLog("skip Wind hand: unused Green Field ② first");
                return false;
            }
            if (Duel.Player == 0 && CanSynchroEightWithWhite7())
            {
                ElfnoteLog("skip Wind hand: keep White7+chicken for 8");
                return false;
            }
            // Red + Wind: treat Wind as absent until the Red 6+1 line is done.
            // After NS chicken the old "chicken still in hand" skip expires; do not dump
            // the used Red to put Wind in z2 (White 7 never synchros, Wind stays center).
            if (Duel.Player == 0 && HasChickenAndLevel6OnField())
            {
                ElfnoteLog("skip Wind hand: 6+1 on field, treat as no Wind");
                return false;
            }
            // Red searched chicken: NS chicken for 6+1. Do not dump the 6-star to SS Wind.
            if (CheckWhetherCanSummon() && Bot.HasInHand(CardId.JailChicken)
                && Bot.GetMonsters().Any(c => c != null && IsElvenotesSixStar(c) && c.IsFaceup()))
            {
                ElfnoteLog("skip Wind hand: NS chicken for 6+1, treat as no Wind");
                return false;
            }
            ClientCard centerNow = GetCenterMonster();
            if (Duel.Player == 0 && centerNow != null && centerNow.IsCode(CardId.JailChicken))
            {
                ElfnoteLog("skip Wind hand: keep chicken in center");
                return false;
            }
            if (Duel.Player == 0)
            {
                if (cost.IsCode(CardId.ElvenotesRed, CardId.ElvenotesBlue, CardId.ElvenotesYellow) && cost.Location == CardLocation.Hand)
                    return false;
            }
            // Wind ② is once per name. After recycling the used Wind, a second copy from hand
            // cannot search and would dump Green Field for a vanilla body. Keep it for the opponent turn.
            if (Duel.Player == 0 && activatedCardIdList.Contains(CardId.ElvenotesWind + 1))
            {
                ElfnoteLog("skip Wind hand: ② already used, keep for opponent turn");
                return false;
            }
            if (Duel.Player == 1)
            {
                if (ShouldWaitOwnEnemyTurnDisruption(false, true))
                {
                    ElfnoteLog("skip Wind hand: wait own White7/RedField/White10/Chicken");
                    return false;
                }
                bool inMain = Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2;
                bool white10Line = CanWindEnemyTurnWhite10Line();
                if (inMain)
                {
                    if (!white10Line)
                    {
                        ElfnoteLog("skip Wind hand enemy Main: White10 line unavailable");
                        return false;
                    }
                    ElfnoteLog("Wind hand enemy Main: White10 line");
                    activatedCardIdList.Add(CardId.ElvenotesWind);
                    return true;
                }
                // Battle: block direct attack when empty board.
                if (IsBattlePhaseNow() && Bot.GetMonsterCount() == 0 && Bot.UnderAttack
                    && Bot.BattlingMonster == null && Enemy.BattlingMonster != null)
                {
                    NamedCard windData = CardDatabase.Get(CardId.ElvenotesWind);
                    int windAtk = windData != null ? windData.Attack : 2000;
                    int enemyAtk = Enemy.BattlingMonster.Attack;
                    if (enemyAtk < windAtk || enemyAtk >= Bot.LifePoints)
                    {
                        ElfnoteLog("Wind hand enemy Battle: block direct atk=" + enemyAtk);
                        activatedCardIdList.Add(CardId.ElvenotesWind);
                        return true;
                    }
                    return false;
                }
                // Outside Main: RBY disruption via Wind ② if Wind can enter center.
                if (!white10Line
                    && !activatedCardIdList.Contains(CardId.ElvenotesWind + 1)
                    && (IsCenterEmpty() || GetCenterMonster() == cost)
                    && DeckHasRbySwapTarget())
                {
                    ElfnoteLog("Wind hand enemy outside Main: RBY swap line");
                    activatedCardIdList.Add(CardId.ElvenotesWind);
                    return true;
                }
                ElfnoteLog("skip Wind hand enemy: no White10/Battle/RBY line");
                return false;
            }
            activatedCardIdList.Add(CardId.ElvenotesWind);
            return true;
        }
        if (Card.Location == CardLocation.MonsterZone && Card.Sequence == 2)
        {
            if (CheckShouldNoMoreSpSummon(CardLocation.Deck))
            {
                bool fuwalosWind2 = IsFuwalosOnlyOpeningCompromise()
                    && Bot.HasInDeck(CardId.JailChicken)
                    && !Bot.HasInMonstersZone(CardId.JailChicken)
                    && !Bot.HasInHand(CardId.JailChicken);
                if (!fuwalosWind2)
                {
                    ElfnoteLog("skip Wind ②: no more deck SS");
                    return false;
                }
                ElfnoteLog("Wind ② Fuwalos: SS chicken from deck");
            }
            activatedCardIdList.Add(CardId.ElvenotesWind + 1);
            return true;
        }
        return false;
    }

    public bool ElvenotesWindGyRecycleActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Card.Location != CardLocation.Grave) return false;
        ElfnoteLog("Wind GY recycle after synchro material");
        activatedCardIdList.Add(CardId.ElvenotesWind + 2);
        return true;
    }
}
