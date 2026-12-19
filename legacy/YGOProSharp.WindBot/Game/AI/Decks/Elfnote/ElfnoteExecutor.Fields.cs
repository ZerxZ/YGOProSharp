namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public bool GreenFieldActivateFromHand()
    {
        if (Card.Location != CardLocation.Hand) return false;
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        if (Bot.HasInSpellZone(CardId.GreenField)) return false;
        if (!activatedCardIdList.Contains(CardId.ElvenotesBlue))
            return false;
        ElfnoteLog("activate Green Field from hand after Blue ②");
        return true;
    }

    public bool GreenFieldActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        if (Card.Location == CardLocation.Hand)
        {
            if (Bot.HasInSpellZone(CardId.GreenField)) return false;
            ElfnoteLog("activate Green Field from hand");
            return true;
        }
        if (CheckShouldNoMoreSpSummon(CardLocation.Deck) && !ShouldFuwalosGreenFieldSummonRed())
            return false;
        if (ShouldFuwalosGreenFieldSummonRed())
        {
            ElfnoteLog("Green Field ② Fuwalos: send center Blue, SS Red");
            activatedCardIdList.Add(CardId.GreenField);
            return true;
        }
        if (ShouldKeepSixStarForChickenPlus3())
        {
            ElfnoteLog("skip Green Field ②: keep 6-star for chicken +3");
            return false;
        }
        if (CountFaceupChickenOnField() >= 2 && !WantGreenFieldSummonWind())
        {
            bool canSsSix = Bot.HasInDeck(CardId.ElvenotesYellow) || Bot.HasInDeck(CardId.ElvenotesBlue)
                || Bot.HasInDeck(CardId.ElvenotesRed);
            if (!canSsSix)
            {
                ElfnoteLog("skip Green Field ②: already have enough chickens");
                return false;
            }
        }
        CardAttribute greenAvoid = 0;
        if (WantGreenFieldSummonWind())
            greenAvoid = CardAttribute.Wind;
        else if (Bot.HasInDeck(CardId.JailChicken))
            greenAvoid = CardAttribute.Fire;
        ClientCard greenCost = GetGreenFieldCostMonster(greenAvoid);
        if (greenCost == null)
        {
            string remain = "";
            foreach (ClientCard monster in Bot.Hand.Concat(Bot.GetMonsters()))
            {
                if (monster != null && monster.IsMonster())
                    remain += " " + CardStr(monster);
            }
            ElfnoteLog("skip Green Field ②: no cost" + remain);
            return false;
        }
        ElfnoteLog("Green Field ② will cost " + CardStr(greenCost)
            + " deckSsOk=" + GreenFieldDeckHasSsForCost(greenCost));
        if (greenCost.IsCode(CardId.ElvenotesYellow) && activatedCardIdList.Contains(CardId.ElvenotesYellow))
        {
            ElfnoteLog("skip Green Field ②: do not send Yellow after placing Red Field");
            return false;
        }
        if (!Bot.HasInDeck(CardId.ElvenotesWind) && !Bot.HasInDeck(CardId.JailChicken)
            && !Bot.HasInDeck(CardId.ElvenotesYellow) && !Bot.HasInDeck(CardId.ElvenotesBlue)
            && !Bot.HasInDeck(CardId.ElvenotesRed))
            return false;
        if (WantGreenFieldSummonWind())
        {
            if (!IsCenterEmpty())
            {
                ClientCard center = GetCenterMonster();
                // Spec: dump used Blue / used Red fodder so Wind can enter z2. Yellow that placed Red Field stays.
                if (!CanGreenFieldSendCenterForWind(center))
                {
                    ElfnoteLog("skip Green Field: Wind cannot go to center without sending used fodder, center=" + CardStr(center));
                    return false;
                }
                ElfnoteLog("Green Field: send center " + CardStr(center) + " so Wind can go to z2");
            }
        }
        activatedCardIdList.Add(CardId.GreenField);
        return true;
    }

    public bool RedFieldActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Trap)) return false;
        // Continuous trap: cannot activate from hand. Yellow ② places it face-up, otherwise Set it.
        if (Card.Location == CardLocation.Hand)
            return false;

        // e1 (flip only): no SetDescription → desc 0.
        // e4 (② SS/negate): aux.Stringid(id, 0) → GetStringId(RedField, 0).
        int effect2Desc = Util.GetStringId(CardId.RedField, 0);
        ElfnoteLog("Red Field ActivateDescription=" + ActivateDescription
            + " effect2Desc=" + effect2Desc
            + " facedown=" + Card.IsFacedown()
            + " loc=" + Card.Location);

        if (ActivateDescription == 0)
        {
            // Attack lock only matters in Battle while a monster sits in z2.
            if (Card.IsFacedown() && Card.Location == CardLocation.SpellZone)
            {
                bool inBattle = Duel.Phase >= DuelPhase.BattleStart && Duel.Phase < DuelPhase.Main2;
                if (inBattle && GetCenterMonster() != null)
                {
                    ElfnoteLog("flip set Red Field: Battle, center occupied desc=" + ActivateDescription);
                    return true;
                }
            }
            ElfnoteLog("skip Red Field flip desc=" + ActivateDescription);
            return false;
        }
        if (ActivateDescription != effect2Desc)
        {
            ElfnoteLog("skip Red Field: unknown ActivateDescription=" + ActivateDescription);
            return false;
        }

        if (Duel.Player == 1)
        {
            if (Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby)
                return false;
            bool wantNegate = EnemyHasWorthNegate();
            if (!wantNegate)
            {
                ElfnoteLog("skip Red Field enemy turn: nothing to negate, do not revive");
                return false;
            }
            bool gyWhite7 = Bot.HasInGraveyard(CardId.White7);
            bool gyWhite10 = Bot.HasInGraveyard(CardId.White10);
            bool gyBoss = gyWhite7 || gyWhite10;
            if (!gyBoss)
            {
                bool canRevive = Bot.Graveyard.Any(c => c != null && c.HasSetcode(SetcodeElvenotes));
                if (canRevive)
                {
                    ElfnoteLog("Red Field ② enemy turn revive no-boss desc=" + ActivateDescription);
                    SetRedFieldPendingNegate();
                }
                return canRevive;
            }
            bool preferSpear = Bot.HasInMonstersZone(CardId.ThousandSpearDragon) && wantNegate;
            ClientCard cost = GetRedFieldCostMonster(gyWhite7, gyWhite10, preferSpear, wantNegate);
            if (cost == null)
            {
                ElfnoteLog("skip Red Field enemy turn: no cost wantNegate=" + wantNegate);
                return false;
            }
            if (cost.IsCode(CardId.ThousandSpearDragon) && !wantNegate)
                return false;
            ElfnoteLog("Red Field ② enemy turn cost " + CardStr(cost)
                + " wantNegate=" + wantNegate + " desc=" + ActivateDescription);
            SetRedFieldPendingNegate();
            activatedCardIdList.Add(CardId.RedField);
            return true;
        }
        if (ShouldKeepGyChickenForMixedHellGod())
        {
            ElfnoteLog("skip Red Field: keep GY chicken for Mixed Hell God pendulum");
            return false;
        }
        if (ShouldWaitOwnChainToResolve())
        {
            ElfnoteLog("skip Red Field: own chain, opponent has not inserted, do not revive");
            return false;
        }
        if (!ShouldActivateRedFieldOnOurTurn())
        {
            if (White10OnFieldSecondEffectReady())
                ElfnoteLog("skip Red Field: White 10 ② first");
            else
                ElfnoteLog("skip Red Field: wait to revive chicken for extra synchro");
            return false;
        }
        bool reviveWhite7 = Bot.HasInGraveyard(CardId.White7) && !Bot.HasInMonstersZone(CardId.White7);
        bool reviveWhite10 = Bot.HasInGraveyard(CardId.White10) && !Bot.HasInMonstersZone(CardId.White10);
        bool preferWhite7 = ShouldPreferRedFieldGyWhite7();
        ClientCard selfCost = preferWhite7
            ? GetRedFieldCostMonster(true, false, false, false)
            : GetRedFieldCostMonster(reviveWhite7, reviveWhite10, false, false);
        if (selfCost == null) return false;
        bool hasSixNow = Bot.GetMonsters().Any(c => c != null && IsElvenotesSixStar(c) && c.IsFaceup());
        ElfnoteLog("Red Field ② our turn cost " + CardStr(selfCost)
            + " hasSix=" + hasSixNow
            + " chickenOnField=" + Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup())
            + " chickenEnables=" + RedFieldChickenEnablesSynchro()
            + " preferWhite7=" + preferWhite7
            + " center=" + CardStr(GetCenterMonster())
            + " desc=" + ActivateDescription);
        activatedCardIdList.Add(CardId.RedField);
        return true;
    }
}
