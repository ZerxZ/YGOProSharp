namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public bool CanSynchroEightWithWhite7()
    {
        // Opponent turn has no idle synchro. 7+1 must not block chicken +3 White 10.
        if (Duel.Player == 1) return false;
        if (!Bot.HasInMonstersZone(CardId.White7)) return false;
        if (!Bot.HasInMonstersZone(CardId.JailChicken)) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        // Crystal still in Extra: real 7+1 line.
        if (Bot.HasInExtra(CardId.CrystalWing)) return true;
        // Accel alone: AccelSpSummon skips when Crystal already sits (unless librarian line).
        if (Bot.HasInExtra(CardId.AccelSynchroStardust)
            && !Bot.HasInMonstersZone(CardId.CrystalWing))
            return true;
        // Omega is the leftover 8 after Crystal Wing already sits (Red opening step 7).
        if (Bot.HasInExtra(CardId.PSYFramelordOmega))
            return true;
        return false;
    }

    /// <summary>
    /// Face-up 6-star + chicken can still make Formula (7) after White 7 / Crystal are already out.
    /// </summary>
    public bool CanSynchroSevenWithChicken()
    {
        if (!HasChickenAndLevel6OnField()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        return Bot.HasInExtra(CardId.FormulaAthleteLightning);
    }

    /// <summary>
    /// Two face-up chickens + a leftover 6-star is 8 (Omega) after Crystal Wing already sits.
    /// </summary>
    public bool CanSynchroEightWithTwoChickens()
    {
        if (CountFaceupChickenOnField() < 2) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (!Bot.HasInExtra(CardId.PSYFramelordOmega) && !Bot.HasInExtra(CardId.CrystalWing)
            && !(Bot.HasInExtra(CardId.AccelSynchroStardust) && !Bot.HasInMonstersZone(CardId.CrystalWing)))
            return false;
        return Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && !c.IsTuner() && c.Level == 6
            && !c.IsCode(CardId.CrystalWing, CardId.FormulaAthleteLightning, CardId.BaronneDeFleur, CardId.SuperLibrarian));
    }

    /// <summary>
    /// Librarian then 8-synchro is only legal when a tuner remains after 4+1:
    /// chicken + chicken + Level 4 (Medius) + White 7. One chicken would be eaten
    /// and 7+1 would die. Crystal already out: Accel is the leftover 8.
    /// </summary>
    public bool CanLibrarianThenEightSynchro()
    {
        if (!Bot.HasInMonstersZone(CardId.White7)) return false;
        if (CountFaceupChickenOnField() < 2) return false;
        if (!Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && c.Level == 4))
            return false;
        if (!Bot.HasInMonstersZone(CardId.CrystalWing)) return false;
        if (Bot.HasInMonstersZone(CardId.SuperLibrarian, true, false, true)) return false;
        if (!Bot.HasInExtra(CardId.AccelSynchroStardust))
            return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        return true;
    }

    public bool CanChickenLevelForWhite10()
    {
        if (!White10EffectStillAvailable())
            return false;
        // +3 is once per turn. After it already made White 10, leftover 6+1 should go to FA,
        // not wait for a second +3 that JailChickenActivate will never accept.
        if (activatedCardIdList.Contains(CardId.JailChicken + 1)) return false;
        ClientCard chicken = Bot.GetMonsters().FirstOrDefault(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup());
        ClientCard center = GetCenterMonster();
        if (chicken == null || center == null || center.Level < 1) return false;
        if (center.IsCode(CardId.White7)) return false;
        return center.Level + 3 + chicken.Level == 10;
    }

    /// <summary>
    /// White 7 / White 10 are Quick Effects. If the current chain is only our cards
    /// (typically our own search), wait for it to finish so the new card can be used.
    /// White 7 does not wait for White P: extra recycle can steal GY chicken.
    /// White 10 does wait for White P: recycle can put a 6-star in hand for the SS.
    /// </summary>
    public bool ShouldWaitOwnChainToResolve(bool waitForWhiteP = false)
    {
        if (Duel.CurrentChain == null || Duel.CurrentChain.Count == 0)
            return false;
        if (Duel.LastChainPlayer == 1)
            return false;
        bool hasWaitable = false;
        foreach (ClientCard card in Duel.CurrentChain)
        {
            if (card != null && card.Controller == 1)
                return false;
            if (card != null && card.IsCode(CardId.WhitePendulum) && !waitForWhiteP)
                continue;
            if (card != null && card.Controller == 0)
                hasWaitable = true;
        }
        return hasWaitable;
    }

    /// <summary>
    /// Opponent turn: if the chain is resolving our White 7 ② / Red Field ② / White 10 ② /
    /// chicken ③ / Wind ① and the opponent has not inserted, wait for it to finish first.
    /// </summary>
    public bool ShouldWaitOwnEnemyTurnDisruption(bool waitForWind, bool waitForChicken)
    {
        if (Duel.CurrentChain == null || Duel.CurrentChain.Count == 0)
            return false;
        if (Duel.LastChainPlayer == 1)
            return false;
        bool hasWaitable = false;
        foreach (ClientCard card in Duel.CurrentChain)
        {
            if (card == null) continue;
            if (card.Controller == 1)
                return false;
            if (card.Controller != 0) continue;
            if (card.IsCode(CardId.White7, CardId.RedField, CardId.White10))
                hasWaitable = true;
            else if (waitForChicken && card.IsCode(CardId.JailChicken))
                hasWaitable = true;
            else if (waitForWind && card.IsCode(CardId.ElvenotesWind))
                hasWaitable = true;
        }
        return hasWaitable;
    }

    /// <summary>
    /// Accel ② skips if our chicken / White 10 / Wind is already on the chain and the
    /// opponent has not chained anything after that link. Opponent opening the chain
    /// (e.g. Mixed Hell God CL1, chicken CL2) still counts as wait; an insert after
    /// those cards does not.
    /// </summary>
    public bool Accel2OwnWaitableOnChain()
    {
        if (Duel.CurrentChain == null || Duel.CurrentChain.Count == 0)
            return false;
        int lastWaitable = -1;
        for (int i = 0; i < Duel.CurrentChain.Count; ++i)
        {
            ClientCard card = Duel.CurrentChain[i];
            if (card == null || card.Controller != 0) continue;
            if (card.IsCode(CardId.JailChicken, CardId.White10, CardId.ElvenotesWind))
                lastWaitable = i;
        }
        if (lastWaitable < 0)
            return false;
        for (int i = lastWaitable + 1; i < Duel.CurrentChain.Count; ++i)
        {
            ClientCard card = Duel.CurrentChain[i];
            if (card != null && card.Controller == 1)
                return false;
        }
        return true;
    }

    /// <summary>
    /// Opponent-turn Accel ②: chicken +3 → White 10 → 解体 → unused center Wind ② first.
    /// Accel ② pays tribute as cost; stacking it with chicken eats the materials before
    /// the follow-up synchro, and firing it before Wind ② skips the missing-color ③.
    /// </summary>
    public bool ShouldWaitChickenWhite10BeforeAccel2()
    {
        if (Duel.Player != 1) return false;
        if (!activatedCardIdList.Contains(CardId.ElvenotesWind + 1)
            && !CheckShouldNoMoreSpSummon(CardLocation.Deck))
        {
            ClientCard windCenter = GetCenterMonster();
            if (windCenter != null && windCenter.IsFaceup() && windCenter.IsCode(CardId.ElvenotesWind))
            {
                ElfnoteLog("skip Accel ②: Wind ② first");
                return true;
            }
        }
        if (Bot.HasInMonstersZone(CardId.White10, true, false, true)
            && !activatedCardIdList.Contains(CardId.White10))
        {
            ElfnoteLog("skip Accel ②: White10 ② first");
            return true;
        }
        if (activatedCardIdList.Contains(CardId.JailChicken + 1)) return false;
        if (!White10EffectStillAvailable()) return false;
        if (CanSynchroEightWithWhite7()) return false;
        if (CenterElvenotesStillNeedsIgnition()) return false;
        ClientCard chicken = null;
        foreach (ClientCard card in Bot.GetMonsters())
        {
            if (card != null && card.IsFaceup() && card.IsCode(CardId.JailChicken))
            {
                chicken = card;
                break;
            }
        }
        if (chicken == null) return false;
        ClientCard center = GetCenterMonster();
        if (center == null || center == chicken || center.Level < 1) return false;
        if (center.Level + 3 + chicken.Level != 10) return false;
        ElfnoteLog("skip Accel ②: chicken +3 White10 first center=" + CardStr(center));
        return true;
    }

    /// <summary>
    /// White 7 must not stack on our Red Field ② unless the opponent inserted after it.
    /// Red Field SS needs a zone at resolution; White 7 resolving first can fill it and drop the negate.
    /// </summary>
    public bool ShouldWaitRedFieldBeforeWhite7()
    {
        if (Duel.CurrentChain == null || Duel.CurrentChain.Count == 0)
            return false;
        if (Duel.LastChainPlayer == 1)
            return false;
        foreach (ClientCard card in Duel.CurrentChain)
        {
            if (card != null && card.Controller == 0 && card.IsCode(CardId.RedField))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Floodgate / dangerous / invincible monsters, plus face-up floodgate S/T.
    /// Sitting Extra and generic continuous S/T are not tight danger.
    /// </summary>
    public bool EnemyHasTightDangerCard()
    {
        foreach (ClientCard monster in Enemy.GetMonsters())
        {
            if (monster == null || monster.Data == null || !monster.IsFaceup()) continue;
            if (monster.IsFloodgate() || monster.IsMonsterDangerous() || monster.IsMonsterInvincible())
                return true;
        }
        foreach (ClientCard spell in Enemy.GetSpells())
        {
            if (spell == null || spell.Data == null || !spell.IsFaceup()) continue;
            if (spell.IsFloodgate())
                return true;
        }
        return false;
    }

    /// <summary>
    /// Jail Gate "danger monster": floodgate / dangerous / invincible,
    /// sitting Extra (Fusion/Ritual/Synchro/Xyz, Link-2+), and attack-position monsters we cannot beat.
    /// </summary>
    public bool EnemyHasTightDangerMonster()
    {
        foreach (ClientCard monster in Enemy.GetMonsters())
        {
            if (monster == null || monster.Data == null || !monster.IsFaceup()) continue;
            if (monster.IsFloodgate() || monster.IsMonsterDangerous() || monster.IsMonsterInvincible())
                return true;
            if (monster.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz)
                || (monster.HasType(CardType.Link) && monster.LinkCount >= 2))
                return true;
        }
        int bestBotAtk = Util.GetBestAttack(Bot);
        foreach (ClientCard monster in Enemy.GetMonsters())
        {
            if (monster == null || !monster.IsFaceup() || !monster.IsAttack()) continue;
            int power = monster.GetDefensePower();
            if (power > 0 && power >= bestBotAtk)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Keep on-field Thousand Spear for opponent-turn Red Field cost (③ only on the opponent turn).
    /// </summary>
    public bool ShouldKeepThousandSpearForRedFieldCost()
    {
        return Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && c.IsCode(CardId.ThousandSpearDragon))
            && Bot.HasInSpellZone(CardId.RedField, true);
    }

    /// <summary>
    /// Baronne may eat Thousand Spear in MP2, or in MP1 when a tight danger card is up and Baronne would not be negated.
    /// </summary>
    public bool ShouldAllowThousandSpearAsBaronneMaterial()
    {
        if (!Bot.HasInExtra(CardId.BaronneDeFleur))
            return false;
        if (CheckWhetherNegated(true, true, CardType.Monster))
            return false;
        if (Duel.Phase == DuelPhase.Main2)
            return true;
        return Duel.Phase == DuelPhase.Main1 && EnemyHasTightDangerCard();
    }

    public bool HasJailGodMonsterInDeck()
    {
        return Bot.HasInDeck(CardId.JailChicken) || Bot.HasInDeck(CardId.MixedHellGod)
            || Bot.HasInDeck(CardId.WhitePendulum) || Bot.HasInDeck(CardId.MediusTheInnocent);
    }

    /// <summary>
    /// ① can still fire after GY ② SS: not used this turn, and deck still has a Jail God monster.
    /// </summary>
    public bool MediusEffect1CanFireAfterGySs()
    {
        return !activatedCardIdList.Contains(CardId.MediusTheInnocent) && HasJailGodMonsterInDeck();
    }

    public bool CanFieldMakeExtraSynchro()
    {
        if (Bot.HasInExtra(CardId.SuperLibrarian) && CanSynchroLevel(5)) return true;
        if ((Bot.HasInExtra(CardId.White7) || Bot.HasInExtra(CardId.FormulaAthleteLightning)
            || Bot.HasInExtra(CardId.BlackRoseDragon) || Bot.HasInExtra(CardId.AssaultBlackwing))
            && CanSynchroLevel(7))
            return true;
        if ((Bot.HasInExtra(CardId.CrystalWing) || Bot.HasInExtra(CardId.AccelSynchroStardust)
            || Bot.HasInExtra(CardId.PSYFramelordOmega) || Bot.HasInExtra(CardId.ChaosAngel))
            && CanSynchroLevel(8))
            return true;
        if ((Bot.HasInExtra(CardId.AncientFishDragon) || Bot.HasInExtra(CardId.ThousandSpearDragon))
            && CanSynchroLevel(9))
            return true;
        if (CanMakeWhite10Synchro()) return true;
        if (Bot.HasInExtra(CardId.BaronneDeFleur) && CanSynchroLevel(10)) return true;
        return false;
    }

    /// <summary>
    /// ① already used: GY ② only if the only tuner is chicken, chicken cannot synchro with
    /// current non-tuners, and bouncing a non-chicken monster would make Librarian.
    /// </summary>
    public bool CanMediusGySsForLibrarianAfterEffect1Used()
    {
        if (!Bot.HasInExtra(CardId.SuperLibrarian))
            return false;
        List<ClientCard> faceup = Bot.GetMonsters().Where(c => c != null && c.IsFaceup()).ToList();
        List<ClientCard> tuners = faceup.Where(c => c.IsTuner()).ToList();
        if (tuners.Count == 0) return false;
        foreach (ClientCard tuner in tuners)
        {
            if (tuner == null || !tuner.IsCode(CardId.JailChicken))
                return false;
        }
        if (CanFieldMakeExtraSynchro()) return false;
        bool chickenOnField = faceup.Any(c => c.IsCode(CardId.JailChicken));
        if (!chickenOnField) return false;
        bool fieldBounce = faceup.Any(c => !c.IsCode(CardId.JailChicken) && !c.HasType(CardType.Synchro));
        bool handBounce = Bot.Hand.Any(c => c != null && c.IsMonster() && !c.IsCode(CardId.JailChicken))
            && Bot.GetMonstersInMainZone().Count < 5;
        return fieldBounce || handBounce;
    }

    /// <summary>
    /// Jail Gate locks non-Jail attacks this turn. Skip in an attack-capable Main 1 when
    /// we already have board advantage (can battle over sitting Extra) and can still extend
    /// or win the battle. Floodgate / invincible / unbeatable Extra still allow Jail Gate.
    /// </summary>
    public bool EnemyHasUnbeatableJailGateDanger()
    {
        int bestBotAtk = Util.GetBestAttack(Bot);
        foreach (ClientCard monster in Enemy.GetMonsters())
        {
            if (monster == null || monster.Data == null || !monster.IsFaceup()) continue;
            if (monster.IsFloodgate() || monster.IsMonsterDangerous() || monster.IsMonsterInvincible())
                return true;
            bool extraBody = monster.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz)
                || (monster.HasType(CardType.Link) && monster.LinkCount >= 2);
            if (extraBody && monster.GetDefensePower() >= bestBotAtk)
                return true;
        }
        foreach (ClientCard monster in Enemy.GetMonsters())
        {
            if (monster == null || !monster.IsFaceup() || !monster.IsAttack()) continue;
            int power = monster.GetDefensePower();
            if (power > 0 && power >= bestBotAtk)
                return true;
        }
        return false;
    }

    public bool ShouldSkipJailGodGateForAttack()
    {
        if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1)
            return false;
        bool canAttackThisTurn = !(Duel.Turn == 1 && Duel.IsFirst);
        if (!canAttackThisTurn) return false;
        if (EnemyHasUnbeatableJailGateDanger()) return false;
        if (CanFieldMakeExtraSynchro() || HandHasSixStarWaitingToSs())
            return true;
        int bestBotAtk = 0;
        foreach (ClientCard monster in Bot.GetMonsters())
        {
            if (monster != null && monster.IsFaceup() && monster.Attack > bestBotAtk)
                bestBotAtk = monster.Attack;
        }
        if (bestBotAtk <= 0) return false;
        if (Enemy.LifePoints <= bestBotAtk) return true;
        if (Enemy.GetMonsterCount() == 0) return true;
        int bestEnemy = 0;
        foreach (ClientCard monster in Enemy.GetMonsters())
        {
            if (monster == null) continue;
            int power = monster.GetDefensePower();
            if (power > bestEnemy) bestEnemy = power;
        }
        return bestBotAtk > bestEnemy;
    }

    public bool HasEightSynchroInExtra()
    {
        return Bot.HasInExtra(new List<int>
        {
            CardId.CrystalWing, CardId.AccelSynchroStardust, CardId.PSYFramelordOmega
        });
    }
}
