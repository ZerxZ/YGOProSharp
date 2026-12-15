namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public bool White7Activate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (ShouldWaitOwnChainToResolve())
        {
            ElfnoteLog("skip White7: wait own chain/search to finish");
            return false;
        }
        if (ShouldWaitRedFieldBeforeWhite7())
        {
            ElfnoteLog("skip White7: wait own Red Field ② to resolve");
            return false;
        }
        if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Grave) && CheckShouldNoMoreSpSummon(CardLocation.Hand)) return false;
        if (Duel.Player == 0)
        {
            bool hasChicken = Bot.HasInGraveyard(CardId.JailChicken) || Bot.HasInHand(CardId.JailChicken);
            bool hasOtherElvenotes = Bot.Hand.Any(c => c != null && c.HasSetcode(SetcodeElvenotes) && c.Level <= 6)
                || Bot.Graveyard.Any(c => c != null && c.HasSetcode(SetcodeElvenotes) && c.Level <= 6);
            if (!hasChicken && !hasOtherElvenotes)
                return false;
            activatedCardIdList.Add(CardId.White7);
            return true;
        }
        // Opponent turn: only activate when a real target line exists.
        bool centerFilled = GetCenterMonster() != null;
        bool gyWind = Bot.HasInGraveyard(CardId.ElvenotesWind) && IsCenterEmpty()
            && !activatedCardIdList.Contains(CardId.ElvenotesWind + 1)
            && (WantWindEnemyTurnSsChicken() || DeckHasRbySwapTarget());
        bool gyRby = centerFilled && (
            GyRbyWorthWhite7Pull(CardId.ElvenotesRed)
            || GyRbyWorthWhite7Pull(CardId.ElvenotesBlue)
            || GyRbyWorthWhite7Pull(CardId.ElvenotesYellow));
        bool gyChicken = Bot.HasInGraveyard(CardId.JailChicken) && !activatedCardIdList.Contains(CardId.JailChicken + 1)
            && (HasEightSynchroInExtra() || White10EffectStillAvailable());
        bool handRby = centerFilled && (
            (Bot.HasInHand(CardId.ElvenotesRed) && CanRbySwapNow(CardId.ElvenotesRed, true)
                && !HasFaceupRbyReadyToSwap(CardId.ElvenotesRed))
            || (Bot.HasInHand(CardId.ElvenotesBlue) && CanRbySwapNow(CardId.ElvenotesBlue, true)
                && !HasFaceupRbyReadyToSwap(CardId.ElvenotesBlue))
            || (Bot.HasInHand(CardId.ElvenotesYellow) && CanRbySwapNow(CardId.ElvenotesYellow, true)
                && !HasFaceupRbyReadyToSwap(CardId.ElvenotesYellow)));
        bool mainEndBody = (CurrentTiming & HintTimingMainEnd) != 0
            && Bot.Graveyard.Any(c => c != null && c.HasSetcode(SetcodeElvenotes) && c.Level <= 6
                && !CheckShouldNoMoreSpSummon(CardLocation.Grave));
        if (!gyWind && !gyRby && !gyChicken && !handRby && !mainEndBody)
        {
            ElfnoteLog("skip White7 enemyTurn: no Wind/RBY/Chicken/MainEnd target");
            return false;
        }
        ElfnoteLog("White7 activate enemyTurn gyWind=" + gyWind + " gyRby=" + gyRby
            + " gyChicken=" + gyChicken + " handRby=" + handRby + " mainEnd=" + mainEndBody);
        activatedCardIdList.Add(CardId.White7);
        return true;
    }

    public bool White10Activate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (ShouldWaitOwnChainToResolve(true))
        {
            ElfnoteLog("skip White10: wait own chain/White P recycle so hand 6-star can be SS'd");
            return false;
        }
        // White 10 is registered before White P place. Mixed extra search of White P only
        // draw-filters this turn if ② SS happens after the scale is down.
        if (Duel.Player == 0
            && Bot.HasInHand(CardId.WhitePendulum)
            && NeedPendulumScale()
            && !Bot.HasInSpellZone(CardId.WhitePendulum)
            && !activatedCardIdList.Contains(CardId.WhitePendulum)
            && DefaultCheckWhetherBotCanDraw())
        {
            ElfnoteLog("skip White10: place White P first so ② SS can draw-filter");
            return false;
        }
        if (Card.Sequence != 2) return false;
        if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Deck) && Duel.Player == 0 && CheckHasStopBoard()) return false;
        activatedCardIdList.Add(CardId.White10);
        return true;
    }

    public bool White7SpSummon()
    {
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (ShouldDeferSynchroForHelldiveBomber())
        {
            ElfnoteLog("skip White7: Helldive Bomber first");
            return false;
        }
        if (ShouldRerouteChickenSixUnderBanish())
        {
            ElfnoteLog("skip White7: monster GY redirect, chicken+6 reroute");
            return false;
        }
        if (ShouldOpeningWhite10ForMissingPlace())
        {
            ElfnoteLog("skip White7: opening missing-place White10 first");
            return false;
        }
        // White P may recycle White 7 to Extra after ②. A second copy this turn eats the leftover
        // tuner (chicken + Wind = 7) and blocks Ancient Fish + chicken = Baronne.
        // Do not use spSummoned: bounced back before ② should still remake White 7.
        if (activatedCardIdList.Contains(CardId.White7))
        {
            ElfnoteLog("skip White7: ② already used this turn, leftover mats for Baronne/FA");
            return false;
        }
        if (SelectSynchroMaterials(7, false))
            return true;
        return false;
    }
}
