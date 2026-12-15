namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public bool SuperLibrarianSpSummon()
    {
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (ShouldDeferSynchroForHelldiveBomber())
        {
            ElfnoteLog("skip Librarian: Helldive Bomber first");
            return false;
        }
        if (ShouldPreferWhite10Synchro())
        {
            ElfnoteLog("skip Librarian: prefer White10 after chicken +3");
            return false;
        }
        // White 7 + one chicken + Medius: 5-star eats the last tuner and 7+1 dies.
        // Librarian first only with chicken+chicken+Level4+White7 (leftover tuner for Accel).
        if (CanSynchroEightWithWhite7() && !CanLibrarianThenEightSynchro())
        {
            ElfnoteLog("skip Librarian: White7+chicken for 8, not enough tuners left after 4+1");
            return false;
        }
        // One chicken + Medius + a leftover 6-star (Wind): 4+1 eats the last tuner,
        // leftover 6 cannot make Accel. Keep 6+1 (FA) instead.
        if (!CanLibrarianThenEightSynchro() && CountFaceupChickenOnField() < 2)
        {
            bool sixForSeven = Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && !c.IsTuner() && c.Level == 6
                && !c.IsCode(CardId.CrystalWing, CardId.FormulaAthleteLightning, CardId.BaronneDeFleur, CardId.SuperLibrarian));
            if (sixForSeven)
            {
                ElfnoteLog("skip Librarian: only one chicken, keep 6+1");
                return false;
            }
        }
        if (CanLibrarianThenEightSynchro())
            ElfnoteLog("Librarian then Accel: two chickens + 4-star + White7");
        if (SelectSynchroMaterials(5, false))
            return true;
        return false;
    }

    public bool AccelStardustSpSummon()
    {
        if (ShouldFuwalosCompromiseIdleAccel())
        {
            if (SelectSynchroMaterials(8, false))
            {
                ElfnoteLog("Accel Fuwalos compromise idle 8");
                return true;
            }
            return false;
        }
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (ShouldDeferSynchroForHelldiveBomber())
        {
            ElfnoteLog("skip Accel: Helldive Bomber first");
            return false;
        }
        if (ShouldRerouteChickenSixUnderBanish())
        {
            ElfnoteLog("skip Accel: monster GY redirect, chicken+6 reroute");
            return false;
        }
        bool librarian = Bot.HasInMonstersZone(CardId.SuperLibrarian, true, false, true);
        bool wantNegate = Duel.Player == 0 && !Bot.HasInMonstersZone(CardId.CrystalWing) && !librarian
            && Bot.HasInExtra(CardId.CrystalWing);
        if (wantNegate && !librarian) return false;
        if (!librarian && Bot.HasInMonstersZone(CardId.CrystalWing))
        {
            ElfnoteLog("skip Accel: Crystal Wing already on field");
            return false;
        }
        if (!librarian && ShouldPreferWhite10Synchro())
        {
            ElfnoteLog("skip Accel: prefer White10 after chicken +3");
            return false;
        }
        if (SelectSynchroMaterials(8, false))
            return true;
        return false;
    }

    public bool CrystalWingSpSummon()
    {
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (ShouldDeferSynchroForHelldiveBomber())
        {
            ElfnoteLog("skip Crystal Wing: Helldive Bomber first");
            return false;
        }
        if (ShouldRerouteChickenSixUnderBanish())
        {
            ElfnoteLog("skip Crystal Wing: monster GY redirect, chicken+6 reroute");
            return false;
        }
        if (Bot.HasInMonstersZone(CardId.SuperLibrarian, true, false, true) && Bot.HasInExtra(CardId.AccelSynchroStardust))
            return false;
        if (ShouldPreferWhite10Synchro())
        {
            ElfnoteLog("skip Crystal Wing: prefer White10 after chicken +3");
            return false;
        }
        if (SelectSynchroMaterials(8, false))
            return true;
        return false;
    }

    public bool White10SpSummon()
    {
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (ShouldDeferSynchroForHelldiveBomber())
        {
            ElfnoteLog("skip White10: Helldive Bomber first");
            return false;
        }
        if (!White10EffectStillAvailable())
        {
            ElfnoteLog("skip White10 idle synchro: extra or ② already used");
            return false;
        }
        if (ShouldRerouteChickenSixUnderBanish())
        {
            ElfnoteLog("skip White10: monster GY redirect, chicken+6 reroute");
            return false;
        }
        ClientCard center = GetCenterMonster();
        ClientCard chicken = Bot.GetMonsters().FirstOrDefault(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup());
        if (SelectSynchroMaterials(10, false))
        {
            ElfnoteLog("White10 idle synchro player=" + Duel.Player + " phase=" + Duel.Phase
                + " center=" + CardStr(center) + " centerLv=" + (center != null ? center.Level : 0)
                + " chickenLv=" + (chicken != null ? chicken.Level : 0));
            return true;
        }
        ElfnoteLog("skip White10 idle synchro player=" + Duel.Player + " phase=" + Duel.Phase
            + " center=" + CardStr(center) + " centerLv=" + (center != null ? center.Level : 0)
            + " chickenLv=" + (chicken != null ? chicken.Level : 0)
            + " extraWhite10=" + Bot.HasInExtra(CardId.White10));
        return false;
    }

    public bool BaronneSpSummon()
    {
        if (ShouldFuwalosCompromiseIdleBaronne())
        {
            if (SelectSynchroMaterials(10, false, true))
            {
                ElfnoteLog("Baronne Fuwalos compromise idle 10");
                return true;
            }
            return false;
        }
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (ShouldDeferSynchroForHelldiveBomber())
        {
            ElfnoteLog("skip Baronne: Helldive Bomber first");
            return false;
        }
        if (ShouldKeepSixStarForChickenPlus3())
        {
            ElfnoteLog("skip Baronne: chicken in center, +3 then synchro with the 6-star");
            return false;
        }
        if (!ShouldRerouteChickenSixUnderBanish()
            && CanMakeWhite10Synchro() && Bot.GetMonsters().Any(c => c != null && c.HasSetcode(SetcodeElvenotes)))
        {
            ElfnoteLog("skip Baronne: White 10 is actually makeable");
            return false;
        }
        if (ShouldSummonChaosAngel())
        {
            ElfnoteLog("skip Baronne: prefer Chaos Angel");
            return false;
        }
        if (SelectSynchroMaterials(10, false, true))
            return true;
        return false;
    }

    public bool FormulaAthleteSpSummon()
    {
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (ShouldDeferSynchroForHelldiveBomber())
        {
            ElfnoteLog("skip Formula: Helldive Bomber first");
            return false;
        }
        if (ShouldKeepSixStarForChickenPlus3())
        {
            ElfnoteLog("skip Formula: chicken in center, +3 then synchro with the 6-star");
            return false;
        }
        if (ShouldOpeningWhite10ForMissingPlace())
        {
            ElfnoteLog("skip Formula: opening missing-place White10");
            return false;
        }
        if (ShouldRerouteChickenSixUnderBanish() && Duel.Turn >= 2
            && Bot.HasInExtra(CardId.BlackRoseDragon)
            && ShouldBlackRoseWipe(true))
        {
            ElfnoteLog("skip Formula: monster GY redirect, Black Rose first");
            return false;
        }
        if (!ShouldRerouteChickenSixUnderBanish()
            && (CanChickenLevelForWhite10() || ShouldPreferWhite10Synchro()))
        {
            ElfnoteLog("skip Formula: prefer chicken +3 into White10");
            return false;
        }
        // White 7 + chicken, or two chickens + a 6-star, should make Omega (8) before FA (7).
        if (CanSynchroEightWithWhite7() || CanSynchroEightWithTwoChickens())
        {
            ElfnoteLog("skip Formula: materials exist for 8 first");
            return false;
        }
        if (SelectSynchroMaterials(7, false))
            return true;
        return false;
    }

    public bool PSYOmegaSpSummon()
    {
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (ShouldDeferSynchroForHelldiveBomber())
        {
            ElfnoteLog("skip Omega: Helldive Bomber first");
            return false;
        }
        // White 7 + chicken should go to Accel after Librarian only when 4+1 leaves a tuner.
        if (CanLibrarianThenEightSynchro())
        {
            ElfnoteLog("skip Omega: two chickens + 4-star + White7, Librarian then Accel");
            return false;
        }
        if (SelectSynchroMaterials(8, false))
            return true;
        return false;
    }

    public bool ChaosAngelSpSummon()
    {
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (!ShouldSummonChaosAngel()) return false;
        bool allowFa = EnemyHasChaosAngelBanishTarget();
        List<ClientCard> mats = FindChaosAngelMaterials(allowFa);
        if (mats == null || mats.Count == 0) return false;
        AI.SelectMaterials(mats);
        string matStr = "";
        foreach (ClientCard mat in mats)
            matStr += " " + CardStr(mat);
        ElfnoteLog("Chaos Angel materials" + matStr + " allowFa=" + allowFa);
        return true;
    }
}
