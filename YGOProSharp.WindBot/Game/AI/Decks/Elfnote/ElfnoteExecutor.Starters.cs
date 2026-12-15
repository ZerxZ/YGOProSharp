namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public bool WhitePendulumActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Card.Location == CardLocation.Hand)
        {
            if (Duel.Player != 0) return false;
            if (Bot.HasInSpellZone(CardId.WhitePendulum) && Bot.Hand.Count <= 7)
            {
                ElfnoteLog("skip White P place: already on field, hand=" + Bot.Hand.Count);
                return false;
            }
            return NeedPendulumScale();
        }
        return false;
    }

    public bool WhitePendulumDrawActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (!IsPendulumZoneCard(Card)) return false;
        return DefaultCheckWhetherBotCanDraw();
    }

    public bool WhitePendulumRecycleActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Card.Location != CardLocation.Extra || !Card.IsFaceup()) return false;
        return true;
    }

    public bool JailChickenGySearchActivate()
    {
        if (Card.Location != CardLocation.Grave) return false;
        return JailChickenActivate();
    }

    public bool JailChickenActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Card.Location == CardLocation.Grave)
        {
            if (!DefaultCheckWhetherBotCanSearch())
            {
                ElfnoteLog("skip Chicken GY: cannot search");
                return false;
            }
            activatedCardIdList.Add(CardId.JailChicken);
            return true;
        }
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (activatedCardIdList.Contains(CardId.JailChicken + 1)) return false;
            if (ShouldChickenPlus3DodgeNegate())
            {
                chickenDodgeSynchroThisChain = true;
                chickenDodgeSynchroCardId = GetChickenDodgeSynchroId();
                ElfnoteLog("Chicken +3 dodge accept synchro=" + chickenDodgeSynchroCardId
                    + " plus3Lv=" + GetChickenPlus3SynchroLevel());
                activatedCardIdList.Add(CardId.JailChicken + 1);
                return true;
            }
            if (ShouldWaitOwnEnemyTurnDisruption(true, false))
            {
                ElfnoteLog("skip Chicken +3: wait own White7/RedField/White10/Wind");
                return false;
            }
            // Before the first 6+1 White 7, do not +3. Field/GY White 7, or ② already used, means 6+1 is done.
            // Same on going-second first turn if opponent passed. Monster GY redirect: +3 Baronne.
            // Fuwalos opening short line: +3 Baronne (6-star) or Accel (Medius).
            if (IsOpeningComboTurn() && !activatedCardIdList.Contains(CardId.White7)
                && !Bot.HasInMonstersZone(CardId.White7) && !Bot.HasInGraveyard(CardId.White7)
                && !enemyResolvedEffectIdList.Contains(_CardId.LockBird))
            {
                bool fuwalosPlus3 = IsFuwalosOnlyOpeningCompromise()
                    && (CanChickenPlus3Baronne() || CanChickenPlus3Accel());
                bool missingPlacePlus3 = ShouldOpeningWhite10ForMissingPlace();
                if (!fuwalosPlus3 && !missingPlacePlus3
                    && (!ShouldRerouteChickenSixUnderBanish() || !CanChickenPlus3Baronne()))
                    return false;
            }
            ClientCard center = GetCenterMonster();
            if (center == null || center.Level < 1) return false;
            // White7 ② just revived chicken: 7+1 first. Do not +3 a hand-SS'd Yellow into White 10.
            if (CanSynchroEightWithWhite7())
            {
                ElfnoteLog("skip Chicken +3: White7+chicken for 8 first");
                return false;
            }
            // Chicken +3 is Quick; Red/Blue/Yellow ignition is not. After hand-SS the
            // check-monster window lets Chicken fire first and YesNo synchro eats unused ②.
            if (CenterElvenotesStillNeedsIgnition() && !EnemyHasFloodgateMonster())
            {
                ElfnoteLog("skip Chicken +3: unused center ignition ② first center=" + CardStr(center));
                return false;
            }
            // After +3, synchro level is (center + 3) + chicken. White 10 needs this == 10 (6-star in center).
            // White 7 in center is 7+3+1 = 11; keep 7+1 for Crystal Wing / Accel Stardust.
            bool plus3TenExtra = (ShouldRerouteChickenSixUnderBanish() || IsFuwalosOnlyOpeningCompromise())
                ? Bot.HasInExtra(CardId.BaronneDeFleur)
                : Bot.HasInExtra(CardId.White10);
            if (IsFuwalosOnlyOpeningCompromise() && CanChickenPlus3Accel())
            {
                ElfnoteLog("Chicken +3 Accel accept target=" + CardStr(center) + " centerLv=" + center.Level
                    + " chickenLv=" + Card.Level);
                activatedCardIdList.Add(CardId.JailChicken + 1);
                return true;
            }
            if (center.Level + 3 + Card.Level == 10 && plus3TenExtra)
            {
                // Opponent turn hard gate (Q20): after White 10 ② already resolved this turn,
                // do not +3 again for White 10. Own turn keeps Baronne 10-star line.
                if (Duel.Player == 1 && activatedCardIdList.Contains(CardId.White10))
                {
                    ElfnoteLog("skip Chicken +3 enemyTurn: White10 ② already used");
                    return false;
                }
                ElfnoteLog("Chicken +3 accept target=" + CardStr(center) + " centerLv=" + center.Level
                    + " chickenLv=" + Card.Level + " player=" + Duel.Player + " phase=" + Duel.Phase);
                if (ShouldOpeningWhite10ForMissingPlace())
                {
                    _white10.FillMissingZone = true;
                    ElfnoteLog("Chicken +3 opening missing-place White10");
                }
                activatedCardIdList.Add(CardId.JailChicken + 1);
                return true;
            }
            // Chicken in center: +3 itself to 4, then 4+6 with a leftover Yellow/Blue/Red.
            if (center == Card && plus3TenExtra
                && Bot.GetMonsters().Any(c => c != null && c != Card && IsElvenotesSixStar(c) && c.IsFaceup()))
            {
                if (Duel.Player == 1 && activatedCardIdList.Contains(CardId.White10))
                {
                    ElfnoteLog("skip Chicken +3 self enemyTurn: White10 ② already used");
                    return false;
                }
                ElfnoteLog("Chicken +3 self in center, keep the 6-star on the side");
                activatedCardIdList.Add(CardId.JailChicken + 1);
                return true;
            }
        }
        return false;
    }

    public bool JailChickenSummonForWhite10Dodge()
    {
        if (!CheckWhetherCanSummon()) return false;
        if (Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup()))
            return false;
        if (activatedCardIdList.Contains(CardId.JailChicken + 1)) return false;
        if (!White10EffectStillAvailable()) return false;
        if (ElvenotesSynchroSecondWouldBeNegatedOnSummon(CardId.White10)) return false;
        if (Duel.MainPhase == null || Duel.MainPhase.SpecialSummonableCards == null) return false;
        bool canSsRby = Duel.MainPhase.SpecialSummonableCards.Any(c => c != null
            && c.IsCode(CardId.ElvenotesRed, CardId.ElvenotesBlue, CardId.ElvenotesYellow));
        if (!canSsRby) return false;
        ElfnoteLog("NS Chicken first for White10 dodge line");
        nsChickenOffCenterForWhite10 = true;
        summonCount -= 1;
        return true;
    }

    public bool JailChickenSummon()
    {
        if (!CheckWhetherCanSummon()) return false;
        if (CheckShouldNoMoreSpSummon() && CheckHasStopBoard() && !HasChickenAndLevel6OnField())
        {
            if (Bot.GetMonsters().Any(c => c != null && IsElvenotesSixStar(c)))
            {
                summonCount -= 1;
                return true;
            }
            return false;
        }
        if (Bot.GetMonsters().Any(c => c != null && (IsElvenotesSixStar(c) || c.Level == 4)))
        {
            summonCount -= 1;
            return true;
        }
        return false;
    }

    public bool EffectVeilerSummon()
    {
        if (!ShouldNormalSummonVeilerForWhite7()) return false;
        ElfnoteLog("NS Veiler for 6+1 White 7 whiteP=" + WhitePendulumWaitingForElvenotesSs()
            + " blockedSix=" + (HandHasSixStarWaitingToSs() && GetCenterMonster() != null
                && IsElvenotesSixStar(GetCenterMonster())));
        summonCount -= 1;
        return true;
    }

    public bool GreatRighteousThiefSummon()
    {
        if (!CheckWhetherCanSummon()) return false;
        if (Duel.Turn == 1)
        {
            if (Bot.GetMonsterCount() > 0) return false;
            if (Bot.HasInHand(CardId.JailChicken) && HandHasSixStarWaitingToSs())
            {
                ElfnoteLog("skip Thief: Red line NS chicken first");
                return false;
            }
            bool mediusGyLine = CanMediusGySsAfterThiefTribute();
            if (Bot.HasInHand(CardId.MediusTheInnocent)
                && !activatedCardIdList.Contains(CardId.MediusTheInnocent + 1)
                && !mediusGyLine)
            {
                ElfnoteLog("skip Thief: Medius GY would bounce Thief");
                return false;
            }
            int fodder = Bot.Hand.Count(c => c != null && c.IsCode(_CardId.MulcharmyFuwalos, _CardId.MulcharmyPurulia, _CardId.MulcharmyNyalus, CardId.MediusTheInnocent)
                && !c.IsCode(CardId.GreatRighteousThief));
            fodder += Enemy.GetMonsterCount();
            if (!mediusGyLine && fodder < 2) return false;
            ElfnoteLog("Thief summon turn1 mediusGyLine=" + mediusGyLine + " fodder=" + fodder);
            summonCount -= 1;
            return true;
        }
        if (Bot.GetMonsterCount() == 0 && Enemy.GetMonsterCount() > 0)
        {
            ElfnoteLog("Thief tribute summon going-second enemyMon=" + Enemy.GetMonsterCount());
            summonCount -= 1;
            return true;
        }
        return false;
    }
}
