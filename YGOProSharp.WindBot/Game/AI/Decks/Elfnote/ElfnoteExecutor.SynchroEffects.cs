namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    /// <summary>
    /// Black Rose ① is a going-second reset. Do not blow up Crystal Wing / Omega / FA
    /// for a face-up pendulum scale (e.g. enemy White P).
    /// Own terminals stay unless the opponent has a live floodgate or invincible monster
    /// worth the reset. Enemy Red Field is only an attack restriction (it is listed as
    /// Floodgate); disabled floodgates/invincibles also do not justify wiping.
    /// A floodgate monster is only a hard threat if we have no face-up monster with
    /// higher ATK (run over it instead of wiping). Floodgate S/T still count.
    /// Hard threats (live floodgate / invincible / dangerous) wipe even with leftover
    /// own cards. Extra bodies and non-floodgate face-up S/T are soft: same leftover
    /// bar as enemy field count >= 2. forSummon applies leftover; ① does not.
    /// </summary>
    public bool ShouldBlackRoseWipe(bool forSummon = false)
    {
        if (Duel.Turn == 1) return false;

        List<ClientCard> problems = GetProblematicEnemyCardList(false, false, 0);
        bool enemyFloodgate = false;
        bool enemyInvincible = false;
        bool enemyDangerous = false;
        foreach (ClientCard card in problems)
        {
            if (card == null || card.IsDisabled()) continue;
            if (card.IsCode(CardId.RedField)) continue;
            if (card.IsFloodgate())
            {
                if (!card.IsMonster()
                    || !Bot.GetMonsters().Any(m => m != null && m.IsFaceup() && m.Attack > card.Attack))
                    enemyFloodgate = true;
            }
            if (card.IsMonsterInvincible()) enemyInvincible = true;
            if (card.IsMonsterDangerous()) enemyDangerous = true;
        }

        bool ownTerminal = false;
        foreach (ClientCard monster in Bot.GetMonsters())
        {
            if (monster == null || !monster.IsFaceup() || monster.IsCode(CardId.BlackRoseDragon))
                continue;
            if (monster.IsCode(CardId.CrystalWing, CardId.AccelSynchroStardust, CardId.PSYFramelordOmega,
                CardId.FormulaAthleteLightning, CardId.BaronneDeFleur, CardId.SuperLibrarian))
            {
                ownTerminal = true;
                break;
            }
        }

        if (ownTerminal && !enemyFloodgate && !enemyInvincible)
            return false;
        bool hardThreat = enemyFloodgate || enemyInvincible || enemyDangerous;
        if (hardThreat)
            return true;
        if (problems.Count == 0 && Enemy.GetFieldCount() < 2)
            return false;
        if (!forSummon)
            return true;

        List<ClientCard> mats = FindSynchroMaterials(7, false);
        int own = Bot.GetFieldCount();
        int enemy = Enemy.GetFieldCount();
        int leftover = mats != null ? own - mats.Count : own;
        if (mats == null || leftover >= 2 || own > enemy)
        {
            ElfnoteLog("skip Black Rose soft/count: leftover=" + leftover
                + " own=" + own + " enemy=" + enemy + " mats=" + (mats != null ? mats.Count : 0)
                + " problems=" + problems.Count);
            return false;
        }
        return true;
    }

    public bool BlackRoseSpSummon()
    {
        if (Duel.Turn == 1) return false;
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (!ShouldBlackRoseWipe(true))
        {
            ElfnoteLog("skip Black Rose: no board worth wiping");
            return false;
        }
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra) && GetProblematicEnemyCardList().Count == 0) return false;
        if (Duel.Player == 0 && Duel.Turn > 1)
        {
            if (SelectSynchroMaterials(7, false))
                return true;
        }
        return false;
    }

    public bool AncientFishSpSummon()
    {
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (ShouldDeferSynchroForHelldiveBomber())
        {
            ElfnoteLog("skip Ancient Fish: Helldive Bomber first");
            return false;
        }
        if (CheckThousandSpearGoingFirstLine() || CheckThousandSpearGoingSecondLine())
            return false;
        if (SelectSynchroMaterials(9, true))
            return true;
        return false;
    }

    public bool ThousandSpearSpSummon()
    {
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (ShouldDeferSynchroForHelldiveBomber())
        {
            ElfnoteLog("skip Thousand Spear: Helldive Bomber first");
            return false;
        }
        if (!(CheckThousandSpearGoingFirstLine() || CheckThousandSpearGoingSecondLine()))
            return false;
        if (SelectSynchroMaterials(9, true))
            return true;
        return false;
    }

    public bool AssaultBlackwingSpSummon()
    {
        if (Duel.Turn == 1) return false;
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (ShouldDeferSynchroForHelldiveBomber())
        {
            ElfnoteLog("skip Assault Blackwing: Helldive Bomber first");
            return false;
        }
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra) && Enemy.LifePoints > 4000) return false;
        int atk = 0;
        foreach (ClientCard card in Bot.GetMonsters())
        {
            if (card != null && card.HasType(CardType.Synchro))
                atk += card.Attack;
        }
        if (atk + 3000 < Enemy.LifePoints && Enemy.GetMonsterCount() == 0) return false;
        if (SelectSynchroMaterials(9, true))
            return true;
        return false;
    }

    public bool HelldiveBomberSpSummon()
    {
        if (Duel.Turn == 1) return false;
        if (ShouldSkipExtraSynchroForFuwalosCompromise()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (!HelldiveBomberDestroyEffectCanApply())
        {
            ElfnoteLog("skip Helldive Bomber: ① used or cannot apply");
            return false;
        }
        if (Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && c.IsCode(CardId.HelldiveBomber) && !c.IsDisabled()))
        {
            ElfnoteLog("skip Helldive Bomber: ① already on field");
            return false;
        }
        List<ClientCard> mats = FindSynchroMaterials(7, true);
        if (mats == null)
        {
            ElfnoteLog("skip Helldive Bomber: no 7 mats");
            return false;
        }
        int dmg = EstimateBomberDamage(mats, true);
        if (dmg <= Enemy.LifePoints)
        {
            ElfnoteLog("skip Helldive Bomber: damage=" + dmg + " enemyLP=" + Enemy.LifePoints);
            return false;
        }
        AI.SelectMaterials(mats);
        ElfnoteLog("Helldive Bomber SS damage=" + dmg + " enemyLP=" + Enemy.LifePoints);
        return true;
    }

    public bool ThousandSpearActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        bool hasDanger = GetDangerousCardinEnemyGrave(false).Count > 0 || GetProblematicEnemyCardList(false, false, 0).Count > 0;
        if (ActivateDescription == Util.GetStringId(CardId.ThousandSpearDragon, 0) || (ActivateDescription == -1 && Duel.LastChainPlayer != 1))
        {
            if (!EnemyHasThousandSpearBanishWorth()) return false;
            int removable = Enemy.GetMonsterCount() + Enemy.GetSpellCount() + Enemy.Graveyard.Count;
            if (removable < 2) return false;
            activatedCardIdList.Add(CardId.ThousandSpearDragon);
            return true;
        }
        if (ActivateDescription == Util.GetStringId(CardId.ThousandSpearDragon, 1))
        {
            if (!hasDanger) return false;
            if (Bot.Hand.Count(c => c != null && !c.IsCode(_CardId.AshBlossom, _CardId.MaxxC, _CardId.LockBird, _CardId.EffectVeiler)) == 0)
                return false;
            activatedCardIdList.Add(CardId.ThousandSpearDragon + 1);
            return true;
        }
        if (ActivateDescription == Util.GetStringId(CardId.ThousandSpearDragon, 2) || Card.Location == CardLocation.Grave)
        {
            activatedCardIdList.Add(CardId.ThousandSpearDragon + 2);
            return true;
        }
        return false;
    }

    public bool HelldiveBomberActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Duel.Phase != DuelPhase.Main2) return false;
        if (activatedCardIdList.Contains(CardId.HelldiveBomber)) return false;
        if (EstimateBomberDamage() <= 0) return false;
        activatedCardIdList.Add(CardId.HelldiveBomber);
        return true;
    }

    public bool BlackRoseActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        int destroyDesc = Util.GetStringId(CardId.BlackRoseDragon, 0);
        if (ActivateDescription != destroyDesc && ActivateDescription != -1)
            return false;
        if (!ShouldBlackRoseWipe())
        {
            ElfnoteLog("skip Black Rose ①: would destroy own terminal board");
            return false;
        }
        return true;
    }

    public bool AncientFishActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        int drawDesc = Util.GetStringId(CardId.AncientFishDragon, 0);
        int destroyDesc = Util.GetStringId(CardId.AncientFishDragon, 1);
        if (ActivateDescription == drawDesc
            || (ActivateDescription == -1 && ActivateDescription != destroyDesc && !activatedCardIdList.Contains(CardId.AncientFishDragon)))
        {
            activatedCardIdList.Add(CardId.AncientFishDragon);
            return true;
        }
        List<ClientCard> destroyTargets = GetAncientFishDestroyTargets();
        if (destroyTargets.Count == 0)
        {
            ElfnoteLog("skip Ancient Fish ②: no destroy target besides pending negate/disabled");
            return false;
        }
        return true;
    }

    public bool SuperLibrarianActivate()
    {
        return true;
    }

    public bool SpellSetCheck()
    {
        // Continuous spells (Green Field, Innocent Art, Jail God Gate) must be activated face-up.
        // Red Field is a continuous trap: Set it unless Yellow can still place it face-up this turn.
        if (Card.IsCode(CardId.GreenField, CardId.InnocentArt, CardId.JailGodGate))
            return false;
        if (Card.IsCode(CardId.RedField))
        {
            if (Bot.HasInSpellZone(CardId.RedField)) return false;
            // Yellow places Red Field face-up. Set only when Yellow can no longer place it this turn.
            // Turn 1 has no Main2: if Yellow cannot SS (center occupied), Set in Main1 before End.
            if (!activatedCardIdList.Contains(CardId.ElvenotesYellow))
            {
                bool yellowOnField = Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.ElvenotesYellow) && c.IsFaceup());
                if (yellowOnField)
                {
                    ElfnoteLog("skip set Red Field: Yellow on field can still place");
                    return false;
                }
                if (Bot.HasInHand(CardId.ElvenotesYellow) && IsCenterEmpty())
                {
                    ElfnoteLog("skip set Red Field: Yellow in hand can SS to center");
                    return false;
                }
            }
            // Main 2 after Battle. No attacking monster → Main 1 goes to End, set now.
            if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1)
                return false;
            ElfnoteLog("set Red Field");
            return true;
        }
        if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1)
            return false;
        if (Card.IsTrap() || Card.HasType(CardType.QuickPlay))
        {
            ElfnoteLog("set " + CardStr(Card));
            return true;
        }
        return false;
    }
}
