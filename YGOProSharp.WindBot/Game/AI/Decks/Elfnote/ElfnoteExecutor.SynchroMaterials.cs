namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public bool ComboIsStuck()
    {
        bool hasSix = Bot.HasInHand(CardId.ElvenotesRed) || Bot.HasInHand(CardId.ElvenotesBlue) || Bot.HasInHand(CardId.ElvenotesYellow)
            || Bot.HasInMonstersZone(CardId.ElvenotesRed) || Bot.HasInMonstersZone(CardId.ElvenotesBlue) || Bot.HasInMonstersZone(CardId.ElvenotesYellow)
            || Bot.HasInMonstersZone(CardId.ElvenotesWind);
        bool hasChicken = Bot.HasInHand(CardId.JailChicken) || Bot.HasInMonstersZone(CardId.JailChicken) || Bot.HasInGraveyard(CardId.JailChicken)
            || Bot.HasInDeck(CardId.JailChicken);
        if (!hasSix || !hasChicken) return true;
        if (!DefaultCheckWhetherBotCanSearch() || enemyResolvedEffectIdList.Contains(_CardId.AshBlossom))
        {
            if (!Bot.GetMonsters().Any(c => c != null && c.HasType(CardType.Synchro)))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Wind ③ recycle (synchro material → hand) is once per turn; track with Wind+2.
    /// </summary>
    public bool WindGyRecycleAvailable()
    {
        return !activatedCardIdList.Contains(CardId.ElvenotesWind + 2);
    }

    /// <summary>
    /// Accel ② second extra pick: unused Wind ③ and chicken+Wind can make a 7-star that eats Wind.
    /// </summary>
    public bool CanAccelSecondSynchroUseWindForSeven()
    {
        if (!WindGyRecycleAvailable()) return false;
        ClientCard wind = Bot.GetMonsters().FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(CardId.ElvenotesWind));
        if (wind == null) return false;
        ClientCard chicken = Bot.GetMonsters().FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(CardId.JailChicken));
        if (chicken == null) return false;
        return chicken.Level + wind.Level == 7;
    }

    /// <summary>
    /// Accel ② Formula/White 7 materials: chicken + Wind from this candidate list (by code).
    /// Do not queue Bot.GetMonsters() objects — CardSelector.Contains misses them and fills Red.
    /// </summary>
    public IList<ClientCard> SelectAccel2WindChickenMaterials(IList<ClientCard> cards, int min, int max)
    {
        if (!accel2PreferWindChicken || cards == null || cards.Count == 0)
            return null;
        List<ClientCard> ranked = new List<ClientCard>();
        foreach (ClientCard card in cards)
        {
            if (card != null && card.IsCode(CardId.ElvenotesWind) && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.IsCode(CardId.JailChicken) && !ranked.Contains(card))
                ranked.Add(card);
        }
        if (ranked.Count == 0)
            return null;
        foreach (ClientCard card in cards)
        {
            if (card == null || ranked.Contains(card)) continue;
            if (card.IsCode(CardId.ElvenotesRed, CardId.ElvenotesBlue, CardId.ElvenotesYellow))
                continue;
            ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && !ranked.Contains(card))
                ranked.Add(card);
        }
        ElfnoteLog("Accel ② synchro mats prefer Wind+chicken first=" + CardStr(ranked[0])
            + " min=" + min + " max=" + max);
        return Util.CheckSelectCount(ranked, cards, min, max);
    }

    /// <summary>
    /// Prefer unused Wind as a 6-star synchro material so its GY recycle can fire.
    /// </summary>
    public List<ClientCard> PreferWindAmongNonTuners(List<ClientCard> nonTuners)
    {
        if (!WindGyRecycleAvailable()) return nonTuners;
        List<ClientCard> preferred = new List<ClientCard>();
        foreach (ClientCard card in nonTuners)
        {
            if (card != null && card.IsCode(CardId.ElvenotesWind))
                preferred.Add(card);
        }
        foreach (ClientCard card in nonTuners)
        {
            if (card != null && !preferred.Contains(card))
                preferred.Add(card);
        }
        return preferred;
    }

    public List<ClientCard> FindSynchroMaterials(int level, bool avoidCrystalWing, bool forBaronne = false)
    {
        List<ClientCard> monsters = Bot.GetMonsters().Where(c => c != null && c.IsFaceup()).ToList();
        if (avoidCrystalWing)
            monsters = monsters.Where(c => !c.IsCode(CardId.CrystalWing)).ToList();
        // Formula / Baronne are end-board bodies; do not eat them for further synchros.
        // Do not also drop Omega: Assault Blackwing (9) is often chicken + Omega.
        // Chaos Angel uses FindChaosAngelMaterials, not this pool.
        monsters = monsters.Where(c => !c.IsCode(CardId.FormulaAthleteLightning, CardId.BaronneDeFleur)).ToList();
        if (ShouldKeepAssaultBlackwingForBattle())
        {
            monsters = monsters.Where(c => !c.IsCode(CardId.AssaultBlackwing) || c.IsDisabled()).ToList();
            ElfnoteLog("keep Assault Blackwing for battle, not synchro material");
        }
        if (ShouldKeepThousandSpearForRedFieldCost()
            && !(forBaronne && ShouldAllowThousandSpearAsBaronneMaterial()))
        {
            monsters = monsters.Where(c => !c.IsCode(CardId.ThousandSpearDragon)).ToList();
            ElfnoteLog("keep Thousand Spear for opponent-turn Red Field ③, forBaronne=" + forBaronne);
        }
        List<ClientCard> tuners = monsters.Where(c => c.IsTuner()).ToList();
        List<ClientCard> nonTuners = PreferWindAmongNonTuners(monsters.Where(c => !c.IsTuner()).ToList());
        // Accel ② follow-up 9-star: Stardust + chicken. Keep Omega on board.
        if (level == 9)
        {
            ClientCard stardust = monsters.FirstOrDefault(c => c != null && c.IsCode(CardId.StardustDragon));
            ClientCard chicken = monsters.FirstOrDefault(c => c != null && c.IsCode(CardId.JailChicken) && c.IsTuner());
            if (stardust != null && chicken != null && chicken.Level + stardust.Level == 9)
            {
                ElfnoteLog("synchro 9 prefer Stardust+chicken, keep Omega");
                return new List<ClientCard> { chicken, stardust };
            }
        }
        foreach (ClientCard tuner in tuners)
        {
            foreach (ClientCard nonTuner in nonTuners)
            {
                if (tuner.Level + nonTuner.Level == level)
                {
                    List<ClientCard> mats = new List<ClientCard>();
                    mats.Add(tuner);
                    mats.Add(nonTuner);
                    return mats;
                }
            }
        }
        foreach (ClientCard tuner in tuners)
        {
            for (int i = 0; i < nonTuners.Count; ++i)
            {
                for (int j = i + 1; j < nonTuners.Count; ++j)
                {
                    if (tuner.Level + nonTuners[i].Level + nonTuners[j].Level == level)
                    {
                        List<ClientCard> mats = new List<ClientCard>();
                        mats.Add(tuner);
                        mats.Add(nonTuners[i]);
                        mats.Add(nonTuners[j]);
                        return mats;
                    }
                }
            }
        }
        // Two tuners + one non-tuner (chicken + chicken + 6-star = 8 Omega).
        for (int i = 0; i < tuners.Count; ++i)
        {
            for (int j = i + 1; j < tuners.Count; ++j)
            {
                foreach (ClientCard nonTuner in nonTuners)
                {
                    if (tuners[i].Level + tuners[j].Level + nonTuner.Level == level)
                    {
                        List<ClientCard> mats = new List<ClientCard>();
                        mats.Add(tuners[i]);
                        mats.Add(tuners[j]);
                        mats.Add(nonTuner);
                        return mats;
                    }
                }
            }
        }
        return null;
    }

    public bool SelectSynchroMaterials(int level, bool avoidCrystalWing, bool forBaronne = false)
    {
        List<ClientCard> mats = FindSynchroMaterials(level, avoidCrystalWing, forBaronne);
        if (mats == null) return false;
        AI.SelectMaterials(mats);
        return true;
    }
}
