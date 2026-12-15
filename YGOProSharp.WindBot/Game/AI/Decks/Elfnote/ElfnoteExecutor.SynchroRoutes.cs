namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    /// <summary>
    /// Whether Red/Blue/Yellow ③ swap is worth activating on the opponent turn at this timing.
    /// assumeCenterFilled: White 10 SS of multiple bodies will fill center this batch,
    /// so do not judge from the field at the call site alone.
    /// </summary>
    public bool CanRbySwapNow(int cardId, bool assumeCenterFilled)
    {
        if (Duel.Player != 1) return false;
        if (!assumeCenterFilled && GetCenterMonster() == null) return false;
        if (cardId == CardId.ElvenotesRed)
        {
            if (activatedCardIdList.Contains(CardId.ElvenotesRed + 3)) return false;
            return ShouldActivateRedSwap();
        }
        if (cardId == CardId.ElvenotesBlue)
        {
            if (activatedCardIdList.Contains(CardId.ElvenotesBlue + 3)) return false;
            if (Duel.Phase == DuelPhase.End) return false;
            return Enemy.Hand.Count > 0;
        }
        if (cardId == CardId.ElvenotesYellow)
        {
            if (activatedCardIdList.Contains(CardId.ElvenotesYellow + 3)) return false;
            return EnemyHasYellowBounceTarget();
        }
        return false;
    }

    public bool CanRbySwapNow(ClientCard card, bool assumeCenterFilled)
    {
        if (card == null) return false;
        return CanRbySwapNow(card.Id, assumeCenterFilled);
    }

    /// <summary>
    /// Face-up Red/Blue/Yellow in a main side zone can already ③ (sequence&lt;5, not center).
    /// ③ is once per name; pulling another copy from GY does not get a second swap.
    /// </summary>
    public bool HasFaceupRbyReadyToSwap(int cardId)
    {
        foreach (ClientCard card in Bot.GetMonsters())
        {
            if (card == null || !card.IsFaceup() || !card.IsCode(cardId)) continue;
            if (card.Sequence >= 5 || card.Sequence == 2) continue;
            return true;
        }
        return false;
    }

    public bool GyRbyWorthWhite7Pull(int cardId)
    {
        if (!Bot.HasInGraveyard(cardId)) return false;
        if (!CanRbySwapNow(cardId, true)) return false;
        if (HasFaceupRbyReadyToSwap(cardId)) return false;
        return true;
    }

    public bool White10EffectStillAvailable()
    {
        return Bot.HasInExtra(CardId.White10) && !activatedCardIdList.Contains(CardId.White10);
    }

    public bool White7EffectStillAvailable()
    {
        return Bot.HasInExtra(CardId.White7) && !activatedCardIdList.Contains(CardId.White7);
    }

    /// <summary>
    /// Synchro ② after chicken +3 would be negated on the field: Skill Drain, or Number 41
    /// while the summoned body would sit in Defense (White 7 original ATK 0 always Defense).
    /// </summary>
    public bool ElvenotesSynchroSecondWouldBeNegatedOnSummon(int synchroId)
    {
        if (Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)) return true;
        if (!DefaultCheckWhetherNumber41IsActive()) return false;
        NamedCard data = CardDatabase.Get(synchroId);
        if (data == null) return true;
        if (data.Attack == 0) return true;
        if ((Duel.Turn == 1 || Duel.Phase >= DuelPhase.Main2) && data.Attack <= data.Defense) return true;
        if (Duel.Player == 1 && (data.Defense >= data.Attack || data.Attack < 2000)) return true;
        return false;
    }

    /// <summary>
    /// After chicken +3 on the current center body: (center Level + 3) + chicken Level.
    /// Uses live Levels; do not assume the Elvenotes is still 6.
    /// </summary>
    public int GetChickenPlus3SynchroLevel()
    {
        ClientCard center = GetCenterMonster();
        ClientCard chicken = Bot.GetMonsters().FirstOrDefault(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup());
        if (center == null || chicken == null || center.Level < 1) return 0;
        return center.Level + 3 + chicken.Level;
    }

    /// <summary>
    /// Extra synchro chicken +3 would make right now: White 10 (10) or White 7 (7), if ② is still usable.
    /// </summary>
    public int GetChickenDodgeSynchroId()
    {
        int lv = GetChickenPlus3SynchroLevel();
        if (lv == 10 && White10EffectStillAvailable()
            && !ElvenotesSynchroSecondWouldBeNegatedOnSummon(CardId.White10))
            return CardId.White10;
        if (lv == 7 && White7EffectStillAvailable()
            && !ElvenotesSynchroSecondWouldBeNegatedOnSummon(CardId.White7))
            return CardId.White7;
        return 0;
    }

    /// <summary>
    /// Last two links: our center Elvenotes (Red/Blue/Yellow/Wind by code) then opponent
    /// targeting it, or chaining Ghost Ogre (does not target; destroys the activating card).
    /// +3 must make White 10 or White 7 from current Levels.
    /// </summary>
    public bool ShouldChickenPlus3DodgeNegate()
    {
        if (activatedCardIdList.Contains(CardId.JailChicken + 1)) return false;
        if (!Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup()))
            return false;
        if (Duel.CurrentChain == null || Duel.CurrentChain.Count < 2) return false;
        if (Duel.LastChainPlayer != 1) return false;

        ClientCard prev = Duel.CurrentChain[Duel.CurrentChain.Count - 2];
        if (prev == null || prev.Controller != 0) return false;
        if (!IsElvenotesSixStar(prev)) return false;
        if (prev.Location != CardLocation.MonsterZone || prev.Sequence != 2) return false;

        bool targeted = Util.IsChainTarget(prev)
            || (Duel.LastChainTargets != null && Duel.LastChainTargets.Any(t => t != null && t.Equals(prev)));
        ClientCard last = Duel.CurrentChain[Duel.CurrentChain.Count - 1];
        bool ghostOgre = last != null && last.IsCode(_CardId.GhostOgreAndSnowRabbit);
        if (!targeted && !ghostOgre) return false;

        int synchroId = GetChickenDodgeSynchroId();
        if (synchroId == 0) return false;
        ElfnoteLog("Chicken +3 dodge last-1=" + CardStr(prev) + " last=" + CardStr(last)
            + " targeted=" + targeted + " ghostOgre=" + ghostOgre + " synchro=" + synchroId
            + " plus3Lv=" + GetChickenPlus3SynchroLevel());
        return true;
    }

    /// <summary>
    /// Face-up center White 10 whose ② has not been used yet (Main Phase only).
    /// </summary>
    public bool White10OnFieldSecondEffectReady()
    {
        if (activatedCardIdList.Contains(CardId.White10)) return false;
        if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) return false;
        ClientCard white10 = Bot.GetMonsters().FirstOrDefault(c => c != null && c.IsCode(CardId.White10)
            && c.IsFaceup() && c.Sequence == 2 && !c.IsDisabled());
        return white10 != null;
    }

    /// <summary>
    /// Our MP1 when Battle Phase is still available: keep a live Assault Blackwing
    /// (attack-all / pierce / ATK from Synchro materials) instead of eating it.
    /// </summary>
    public bool ShouldKeepAssaultBlackwingForBattle()
    {
        if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || Duel.Turn <= 1)
            return false;
        return Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.AssaultBlackwing)
            && c.IsFaceup() && !c.IsDisabled());
    }

    /// <summary>
    /// Opponent-turn Wind ① White 10 line: Wind into center, ② SS chicken, then +3 synchro White 10 and dismantle.
    /// </summary>
    public bool CanWindEnemyTurnWhite10Line()
    {
        if (!White10EffectStillAvailable())
        {
            ElfnoteLog("Wind enemy White10 line fail: extraW10=" + Bot.HasInExtra(CardId.White10)
                + " w10Used=" + activatedCardIdList.Contains(CardId.White10));
            return false;
        }
        if (!Bot.HasInDeck(CardId.JailChicken))
        {
            ElfnoteLog("Wind enemy White10 line fail: no deck chicken");
            return false;
        }
        if (activatedCardIdList.Contains(CardId.JailChicken + 1))
        {
            ElfnoteLog("Wind enemy White10 line fail: chicken +3 already used");
            return false;
        }
        if (activatedCardIdList.Contains(CardId.ElvenotesWind + 1))
        {
            ElfnoteLog("Wind enemy White10 line fail: Wind ② already used");
            return false;
        }
        // After Wind takes center, keep one zone for chicken
        ClientCard cost = GetWindCostCard();
        int freeAfter = CountFreeMainMonsterZones();
        if (cost != null && cost.Location == CardLocation.MonsterZone)
            freeAfter += 1;
        if (IsCenterEmpty() || (cost != null && GetCenterMonster() == cost))
        {
            // Center empty or the cost is the center monster: after SS Wind occupies center, SS chicken needs at least 1 free main zone
            if (freeAfter < 1)
            {
                ElfnoteLog("Wind enemy White10 line fail: no zone for chicken freeAfter=" + freeAfter);
                return false;
            }
        }
        else
        {
            ElfnoteLog("Wind enemy White10 line fail: cannot enter center cost=" + CardStr(cost));
            return false;
        }
        return true;
    }

    /// <summary>
    /// Opponent-turn Wind ②: whether the deck has a Red/Blue/Yellow that passes the ③ swap check.
    /// </summary>
    public bool DeckHasRbySwapTarget()
    {
        List<int> order = new List<int> { CardId.ElvenotesRed, CardId.ElvenotesBlue, CardId.ElvenotesYellow };
        foreach (int id in order)
        {
            if (!Bot.HasInDeck(id)) continue;
            // Wind is already in center; SS Red/Blue/Yellow into a side zone is enough to swap
            if (CanRbySwapNow(id, true))
                return true;
        }
        return false;
    }

    public bool IsBattlePhaseNow()
    {
        return Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2;
    }

    public bool EnemyHasMonsterThatBeatsChicken()
    {
        NamedCard chickenData = CardDatabase.Get(CardId.JailChicken);
        int chickenAtk = chickenData != null ? chickenData.Attack : 300;
        return Enemy.GetMonsters().Any(c => c != null && c.IsAttack() && c.Attack > chickenAtk);
    }

    /// <summary>
    /// Opponent-turn Wind ②: whether to take the chicken → White 10 line.
    /// </summary>
    public bool WantWindEnemyTurnSsChicken()
    {
        if (IsBattlePhaseNow()) return false;
        if (!Bot.HasInDeck(CardId.JailChicken)) return false;
        if (!White10EffectStillAvailable()) return false;
        if (activatedCardIdList.Contains(CardId.JailChicken + 1)) return false;
        return true;
    }

    public bool CanSynchroLevel(int level)
    {
        List<ClientCard> monsters = Bot.GetMonsters().Where(c => c != null && c.IsFaceup()).ToList();
        List<ClientCard> tuners = monsters.Where(c => c.IsTuner()).ToList();
        List<ClientCard> nonTuners = monsters.Where(c => !c.IsTuner()).ToList();
        foreach (ClientCard tuner in tuners)
        {
            foreach (ClientCard nonTuner in nonTuners)
            {
                if (tuner.Level + nonTuner.Level == level)
                    return true;
            }
        }
        foreach (ClientCard tuner in tuners)
        {
            for (int i = 0; i < nonTuners.Count; ++i)
            {
                for (int j = i + 1; j < nonTuners.Count; ++j)
                {
                    if (tuner.Level + nonTuners[i].Level + nonTuners[j].Level == level)
                        return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// White 10's non-tuner must be Spellcaster. Ancient Fish (9) + chicken (1) is level 10
    /// but cannot make White 10; that pair should go to Baronne.
    /// </summary>
    public bool CanMakeWhite10Synchro()
    {
        if (!White10EffectStillAvailable())
            return false;
        List<ClientCard> monsters = Bot.GetMonsters().Where(c => c != null && c.IsFaceup()).ToList();
        List<ClientCard> tuners = monsters.Where(c => c.IsTuner()).ToList();
        List<ClientCard> spellNonTuners = monsters.Where(c => !c.IsTuner() && c.HasRace(CardRace.SpellCaster)).ToList();
        foreach (ClientCard tuner in tuners)
        {
            foreach (ClientCard nonTuner in spellNonTuners)
            {
                if (tuner.Level + nonTuner.Level == 10)
                    return true;
            }
        }
        foreach (ClientCard tuner in tuners)
        {
            for (int i = 0; i < spellNonTuners.Count; ++i)
            {
                for (int j = i + 1; j < spellNonTuners.Count; ++j)
                {
                    if (tuner.Level + spellNonTuners[i].Level + spellNonTuners[j].Level == 10)
                        return true;
                }
            }
        }
        return false;
    }

    public bool ShouldPreferWhite10Synchro()
    {
        if (ShouldRerouteChickenSixUnderBanish()) return false;
        if (ShouldFuwalosCompromiseIdleBaronne()) return false;
        return CanMakeWhite10Synchro();
    }
}
