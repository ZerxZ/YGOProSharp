namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    /// <summary>
    /// Our-turn Red Field should revive chicken (or a missing White 7/10) to extend synchro,
    /// not dump used Yellow to revive Blue while Wind is already a 6-star on field.
    /// White 7 ② can revive chicken for free — do not spend Red Field first.
    /// After eight-synchro + Yellow placed Red Field, dump Yellow to revive chicken if Red/Blue/Yellow still need the center.
    /// </summary>
    public bool ShouldActivateRedFieldOnOurTurn()
    {
        bool white7OnChain = false;
        if (Duel.CurrentChain != null)
        {
            foreach (ClientCard card in Duel.CurrentChain)
            {
                if (card != null && card.Controller == 0 && card.IsCode(CardId.White7))
                {
                    white7OnChain = true;
                    break;
                }
            }
        }
        // White7Activate flags the card when the chain is built, not when it resolves.
        // Treat a White 7 still on the chain as unused so Red Field does not stack on it.
        bool white7CanReviveChicken = Bot.HasInMonstersZone(CardId.White7)
            && (!activatedCardIdList.Contains(CardId.White7) || white7OnChain)
            && (Bot.HasInGraveyard(CardId.JailChicken) || Bot.HasInHand(CardId.JailChicken));
        if (white7CanReviveChicken)
            return false;

        // White 10 ② returns itself and SS up to 3. Reviving first fills the zone White 10 needs.
        if (White10OnFieldSecondEffectReady())
            return false;

        ClientCard center = GetCenterMonster();
        if (CenterYellowStillNeedsToPlaceRedField())
            return false;

        bool gyChicken = Bot.HasInGraveyard(CardId.JailChicken) && !Bot.HasInMonstersZone(CardId.JailChicken);
        bool gyWhite7 = Bot.HasInGraveyard(CardId.White7) && !Bot.HasInMonstersZone(CardId.White7);
        bool gyWhite10 = Bot.HasInGraveyard(CardId.White10) && !Bot.HasInMonstersZone(CardId.White10);
        bool hasSix = Bot.GetMonsters().Any(c => c != null && IsElvenotesSixStar(c) && c.IsFaceup());
        bool extraOk = !CheckShouldNoMoreSpSummon(CardLocation.Extra);

        if (center != null && center.IsCode(CardId.ElvenotesYellow) && activatedCardIdList.Contains(CardId.ElvenotesYellow))
        {
            if (gyChicken && HandHasSixStarWaitingToSs())
            {
                ElfnoteLog("Red Field: dump used Yellow to revive chicken, Red/Blue/Yellow can still SS to center");
                return true;
            }
            // Keep Yellow as the 6-star. Fall through: revive chicken with a non-Yellow cost for +3 White 10.
        }

        if (gyChicken && extraOk)
        {
            if (hasSix && White7EffectStillAvailable())
                return true;
            if (Bot.HasInMonstersZone(CardId.White7)
                && (Bot.HasInExtra(CardId.AccelSynchroStardust) || Bot.HasInExtra(CardId.CrystalWing)))
                return true;
            if (!activatedCardIdList.Contains(CardId.JailChicken + 1) && White10EffectStillAvailable()
                && center != null && IsElvenotesSixStar(center) && center.Level + 3 + 1 == 10)
            {
                ElfnoteLog("Red Field: revive chicken, keep 6-star for +3 White 10");
                return true;
            }
            if (center != null && center.Level == 9 && White10EffectStillAvailable())
                return true;
            if (Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && c.Level == 4)
                && Bot.HasInExtra(CardId.SuperLibrarian))
                return true;
        }

        // Tuner already on field: revive GY White 7 for 7+1 (Crystal Wing / Accel).
        if (gyWhite7 && extraOk && Bot.HasInMonstersZone(CardId.JailChicken)
            && (Bot.HasInExtra(CardId.AccelSynchroStardust) || Bot.HasInExtra(CardId.CrystalWing)))
        {
            ElfnoteLog("Red Field: revive White 7 for 7+1, chicken already on field");
            return true;
        }

        if (gyWhite7 || gyWhite10)
            return true;

        return false;
    }

    /// <summary>
    /// Reviving chicken with Red Field would immediately enable a synchro
    /// (6+1 White 7, 6+1 Formula after White 7 is already made, 7+1, +3 White 10, 9+1, or Librarian).
    /// Empty field does not.
    /// </summary>
    public bool RedFieldChickenEnablesSynchro()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        ClientCard center = GetCenterMonster();
        bool hasSix = Bot.GetMonsters().Any(c => c != null && IsElvenotesSixStar(c) && c.IsFaceup());
        if (hasSix && White7EffectStillAvailable())
            return true;
        if (hasSix && Bot.HasInExtra(CardId.FormulaAthleteLightning))
            return true;
        if (Bot.HasInMonstersZone(CardId.White7)
            && (Bot.HasInExtra(CardId.AccelSynchroStardust) || Bot.HasInExtra(CardId.CrystalWing)))
            return true;
        if (!activatedCardIdList.Contains(CardId.JailChicken + 1) && White10EffectStillAvailable()
            && center != null && IsElvenotesSixStar(center) && center.Level + 3 + 1 == 10)
            return true;
        if (center != null && center.Level == 9 && White10EffectStillAvailable())
            return true;
        if (Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && c.Level == 4)
            && Bot.HasInExtra(CardId.SuperLibrarian))
            return true;
        return false;
    }

    public bool ShouldPreferRedFieldGyWhite7()
    {
        if (!Bot.HasInGraveyard(CardId.White7) || Bot.HasInMonstersZone(CardId.White7))
            return false;
        bool chickenOnField = Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup());
        bool canEight = Bot.HasInExtra(new List<int> { CardId.CrystalWing, CardId.AccelSynchroStardust, CardId.PSYFramelordOmega });
        if (chickenOnField && canEight)
            return true;
        return !RedFieldChickenEnablesSynchro();
    }

    /// <summary>
    /// Mixed P spending the hand chicken is worse than letting a 6-star SS first, then NS chicken.
    /// Also skip when a 6/4-star is already out, or Wind can still jump to center.
    /// </summary>
    public bool ShouldNsChickenInsteadOfMixedHandSs()
    {
        if (!CheckWhetherCanSummon()) return false;
        if (!Bot.HasInHand(CardId.JailChicken) || Bot.HasInMonstersZone(CardId.JailChicken))
            return false;
        if (Bot.GetMonsters().Any(c => c != null && (IsElvenotesSixStar(c) || c.Level == 4)))
            return true;
        if (HandHasSixStarWaitingToSs() && IsCenterEmpty())
            return true;
        if (CanWindJumpToCenter())
            return true;
        return false;
    }

    public bool CanMixedHellGodPendulumSs()
    {
        if (Bot.HasInGraveyard(CardId.JailChicken) && !CheckShouldNoMoreSpSummon(CardLocation.Grave))
            return true;
        if (Bot.HasInHand(CardId.JailChicken) && !Bot.HasInMonstersZone(CardId.JailChicken)
            && !CheckShouldNoMoreSpSummon(CardLocation.Hand))
        {
            bool skipForNs = ShouldNsChickenInsteadOfMixedHandSs();
            ElfnoteLog("Mixed P hand chicken canSummon=" + CheckWhetherCanSummon()
                + " skipForNs=" + skipForNs
                + " botMon=" + Bot.GetMonsterCount()
                + " enemyMon=" + Enemy.GetMonsterCount()
                + " handSix=" + HandHasSixStarWaitingToSs()
                + " handRed=" + Bot.HasInHand(CardId.ElvenotesRed)
                + " handBlue=" + Bot.HasInHand(CardId.ElvenotesBlue)
                + " handYellow=" + Bot.HasInHand(CardId.ElvenotesYellow)
                + " handWind=" + Bot.HasInHand(CardId.ElvenotesWind)
                + " emptyFieldThief=" + (Bot.GetMonsterCount() == 0 && Enemy.GetMonsterCount() > 0));
            if (skipForNs)
            {
                ElfnoteLog("skip Mixed P hand chicken: NS chicken after 6-star SS");
                return false;
            }
            return true;
        }
        return false;
    }

    public bool InnocentArtCanStillSearchMedius()
    {
        if (artSearched) return false;
        if (!DefaultCheckWhetherBotCanSearch()) return false;
        if (!Bot.HasInDeck(CardId.MediusTheInnocent)) return false;
        return Bot.HasInHand(CardId.InnocentArt) || Bot.HasInSpellZone(CardId.InnocentArt);
    }

    public bool JailGatePredictedMillWouldBeBanished()
    {
        bool chickenAlready = Bot.HasInMonstersZone(CardId.JailChicken) || Bot.HasInGraveyard(CardId.JailChicken);
        bool deckBanish = CheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
        bool extraBanish = CheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra);
        bool extraMill = Bot.HasInExtra(CardId.WhitePendulum) || Bot.HasInExtra(CardId.MixedHellGod);
        bool deckMill = Bot.HasInDeck(CardId.JailChicken) || Bot.HasInDeck(CardId.MixedHellGod)
            || Bot.HasInDeck(CardId.WhitePendulum);
        // Mill must land in GY or Gate's optional search does not resolve.
        if (!chickenAlready && Bot.HasInDeck(CardId.JailChicken) && !deckBanish)
            return false;
        if (extraMill && !extraBanish)
            return false;
        if (deckMill && !deckBanish)
            return false;
        return true;
    }

    /// <summary>
    /// Mixed P option 2: destroy self to Extra, ① searches Jail Gate, then Gate searches Medius.
    /// Requires Gate unused and not already in hand/field. Innocent Art searches Medius first.
    /// Skip when Medius is already in hand or on field: Gate is for searching Medius, not a leftover mill.
    /// </summary>
    public bool CanMixedHellGodPendulumAtkBuff()
    {
        if (activatedCardIdList.Contains(CardId.JailGodGate)) return false;
        if (Bot.HasInHand(CardId.JailGodGate) || Bot.HasInSpellZone(CardId.JailGodGate)) return false;
        if (!DefaultCheckWhetherBotCanSearch()) return false;
        if (!Bot.HasInDeck(CardId.JailGodGate)) return false;
        if (!Bot.HasInDeck(CardId.MediusTheInnocent)) return false;
        if (Bot.HasInHand(CardId.MediusTheInnocent)) return false;
        if (Bot.HasInMonstersZone(CardId.MediusTheInnocent)) return false;
        if (ShouldSkipJailGodGateForAttack()) return false;
        if (InnocentArtCanStillSearchMedius()) return false;
        if (CheckWhetherBotWillBeBanished()) return false;
        if (JailGatePredictedMillWouldBeBanished()) return false;
        return true;
    }

    public int CountFreeMainMonsterZones()
    {
        return 5 - Bot.GetMonstersInMainZone().Count;
    }

    public int CountChickenInHandDeckGrave()
    {
        int count = Bot.GetCardCountInDeck(CardId.JailChicken);
        foreach (ClientCard card in Bot.Hand)
        {
            if (card != null && card.IsCode(CardId.JailChicken))
                count++;
        }
        foreach (ClientCard card in Bot.Graveyard)
        {
            if (card != null && card.IsCode(CardId.JailChicken))
                count++;
        }
        return count;
    }

    /// <summary>
    /// Field still has tuner + non-tuner and Extra has a synchro we would try,
    /// so Mixed P should wait for that synchro to free a main zone.
    /// </summary>
    public bool CanSynchroToFreeMainZone()
    {
        if (Duel.Player != 0) return false;
        if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        bool tuner = false;
        bool nonTuner = false;
        foreach (ClientCard card in Bot.GetMonsters())
        {
            if (card == null || !card.IsFaceup() || card.Level <= 0) continue;
            if (card.HasType(CardType.Xyz | CardType.Link)) continue;
            if (card.IsTuner()) tuner = true;
            else nonTuner = true;
        }
        if (!tuner || !nonTuner) return false;
        return Bot.HasInExtra(CardId.White7) || Bot.HasInExtra(CardId.SuperLibrarian)
            || Bot.HasInExtra(CardId.AccelSynchroStardust) || Bot.HasInExtra(CardId.CrystalWing)
            || Bot.HasInExtra(CardId.White10) || Bot.HasInExtra(CardId.BaronneDeFleur)
            || Bot.HasInExtra(CardId.FormulaAthleteLightning) || Bot.HasInExtra(CardId.PSYFramelordOmega)
            || Bot.HasInExtra(CardId.ChaosAngel) || Bot.HasInExtra(CardId.BlackRoseDragon)
            || Bot.HasInExtra(CardId.AncientFishDragon) || Bot.HasInExtra(CardId.ThousandSpearDragon)
            || Bot.HasInExtra(CardId.AssaultBlackwing);
    }
}
