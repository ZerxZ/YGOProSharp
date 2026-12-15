namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public void ElfnoteLog(string message)
    {
        Logger.DebugWriteLine("[Elfnote] " + message);
    }

    public string CardStr(ClientCard card)
    {
        if (card == null) return "null";
        string name = card.Name ?? card.Id.ToString();
        return name + "@" + card.Location.ToString() + "#" + card.Sequence;
    }

    /// <summary>
    /// Same on-field card: live zone object vs chain snapshot / select candidate.
    /// ClientCard.Equals is reference-only, so Id+controller+location+sequence.
    /// </summary>
    public bool SameFieldCard(ClientCard a, ClientCard b) => a.MatchesSnapshot(b);

    public bool CheckCanBeTargeted(ClientCard card, bool canBeTarget, CardType selfType)
    {
        if (card == null) return true;
        if (canBeTarget)
        {
            if (card.IsShouldNotBeTarget()) return false;
            if (((int)selfType & (int)CardType.Monster) > 0 && card.IsShouldNotBeMonsterTarget()) return false;
            if (((int)selfType & (int)CardType.Spell) > 0 && card.IsShouldNotBeSpellTrapTarget()) return false;
            if (((int)selfType & (int)CardType.Trap) > 0
                && (card.IsShouldNotBeSpellTrapTarget() && !card.IsDisabled())) return false;
        }
        return true;
    }

    public bool CheckWhetherNegated(bool disablecheck = true, bool toFieldCheck = false, CardType type = 0, bool ignore41 = false)
    {
        bool isMonster = type == 0 && Card.IsMonster();
        isMonster |= ((int)type & (int)CardType.Monster) != 0;
        bool isSpellOrTrap = type == 0 && (Card.IsSpell() || Card.IsTrap());
        isSpellOrTrap |= (((int)type & (int)CardType.Spell) != 0) || (((int)type & (int)CardType.Trap) != 0);
        bool isCounter = ((int)type & (int)CardType.Counter) != 0;
        if (isSpellOrTrap && toFieldCheck && CheckSpellWillBeNegate(isCounter))
            return true;
        if (DefaultCheckWhetherCardIsNegated(Card)) return true;
        if (isMonster && (toFieldCheck || Card.Location == CardLocation.MonsterZone))
        {
            if (!ignore41 && ((toFieldCheck && (((int)type & (int)CardType.Link) == 0)) || Card.IsDefense()))
            {
                if (DefaultCheckWhetherNumber41IsActive()) return true;
            }
            if (Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)) return true;
        }
        if (disablecheck) return (Card.Location == CardLocation.MonsterZone || Card.Location == CardLocation.SpellZone) && Card.IsDisabled() && Card.IsFaceup();
        return false;
    }

    public bool CheckSpellWillBeNegate(bool isCounter = false, ClientCard target = null)
    {
        if (target == null) target = Card;
        if (target.Location != CardLocation.SpellZone && target.Location != CardLocation.Hand) return false;
        if (Enemy.HasInMonstersZone(_CardId.NaturalExterio, true) && !isCounter) return true;
        if (target.IsSpell())
        {
            if (Enemy.HasInMonstersZone(_CardId.NaturiaBeast, true)) return true;
            if (Enemy.HasInSpellZone(_CardId.ImperialOrder, true) || Bot.HasInSpellZone(_CardId.ImperialOrder, true)) return true;
            if (Enemy.HasInMonstersZone(_CardId.SwordsmanLV7, true) || Bot.HasInMonstersZone(_CardId.SwordsmanLV7, true)) return true;
        }
        if (target.IsTrap() && (Enemy.HasInSpellZone(_CardId.RoyalDecreel, true) || Bot.HasInSpellZone(_CardId.RoyalDecreel, true))) return true;
        return DefaultCheckWhetherSpellActivateWillBeNegated(target);
    }

    public bool CheckLastChainShouldNegated()
    {
        ClientCard lastcard = Util.GetLastChainCard();
        if (lastcard == null || lastcard.Controller != 1) return false;
        return CheckCardShouldNegate(lastcard);
    }

    public bool CheckCardShouldNegate(ClientCard card)
    {
        if (card == null) return false;
        if (currentNegateCardList.Contains(card)) return false;
        if (card.IsMonster() && card.HasSetcode(SetcodeTimeLord) && Duel.Phase == DuelPhase.Standby) return false;
        if (NotToNegateIdList.Contains(card.Id)) return false;
        if (card.HasSetcode(_Setcode.Danger) && card.Location == CardLocation.Hand) return false;
        if (card.IsMonster() && card.Location == CardLocation.MonsterZone && card.HasPosition(CardPosition.Defence))
        {
            if (DefaultCheckWhetherNumber41IsActive()) return false;
        }
        if (DefaultCheckWhetherCardIsNegated(card)) return false;
        if (Duel.Player == 1 && card.IsCode(_CardId.MulcharmyPurulia, _CardId.MulcharmyFuwalos, _CardId.MulcharmyNyalus)) return false;
        if (card.IsDisabled()) return false;
        if (CheckAtAdvantage() && Duel.Player == 0 && card.IsCode(_CardId.MulcharmyPurulia, _CardId.MulcharmyFuwalos, _CardId.MaxxC))
            return false;
        return true;
    }

    public bool CheckAtAdvantage()
    {
        if (GetProblematicEnemyMonster() != null) return false;
        if (!(Duel.Player == 0 || Bot.GetMonsterCount() > 0)) return false;
        // G stop: empty opponent field is not enough; need an Elfnote stop board (1/2/3).
        return CheckHasStopBoard();
    }

    public bool CheckHasStopBoard()
    {
        bool extraWhite10 = Bot.HasInExtra(CardId.White10);
        bool windCanJumpCenter = CanWindJumpToCenter();
        if (windCanJumpCenter && Bot.HasInDeck(CardId.JailChicken) && extraWhite10)
            return true;
        if (HasChickenAndLevel6OnField() && extraWhite10)
            return true;
        bool hasSynchro = Bot.GetMonsters().Any(c => c != null && c.HasType(CardType.Synchro) && c.IsFaceup());
        bool gyWhite = Bot.HasInGraveyard(CardId.White7) || Bot.HasInGraveyard(CardId.White10);
        bool hasRedField = Bot.HasInSpellZone(CardId.RedField, true, true) || Bot.HasInHand(CardId.RedField) || Bot.HasInDeck(CardId.RedField);
        if ((hasSynchro || gyWhite) && hasRedField)
            return true;
        return false;
    }

    public bool CheckShouldNoMoreSpSummon()
    {
        if (CheckAtAdvantage() && enemyResolvedEffectIdList.Contains(_CardId.MaxxC) && DefaultCheckWhetherEnemyCanDraw())
            return true;
        return false;
    }

    public bool CheckShouldNoMoreSpSummon(CardLocation loc)
    {
        if (CheckShouldNoMoreSpSummon()) return true;
        if (!DefaultCheckWhetherEnemyCanDraw() || (Duel.Turn > 1 && Duel.Phase < DuelPhase.Main2)) return false;
        if (!CheckAtAdvantage() && Duel.Player == 0 && Duel.Turn > 1)
        {
            if (GetProblematicEnemyCardList(false, false, 0).Count > 0)
                return false;
        }
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia) && (loc & CardLocation.Hand) != 0) return true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos) && (loc & (CardLocation.Deck | CardLocation.Extra)) != 0) return true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus) && (loc & (CardLocation.Grave | CardLocation.Removed)) != 0) return true;
        return false;
    }

    public bool CheckWhetherCanSummon()
    {
        return Duel.Player == 0 && Duel.Phase < DuelPhase.End && summonCount > 0;
    }

    /// <summary>
    /// First combo turn: going-first turn 1, or going-second first turn after opponent
    /// passed (empty field). Use going-first expansion (6+1 White 7 before chicken +3).
    /// Going second can still attack; do not reuse this for Battle / Black Rose / Assault.
    /// </summary>
    public bool IsOpeningComboTurn()
    {
        if (Duel.Player != 0) return false;
        if (Duel.Turn == 1) return true;
        if (Duel.Turn == 2 && !Duel.IsFirst
            && Enemy.GetMonsterCount() == 0 && Enemy.GetSpellCount() == 0)
            return true;
        return false;
    }

    /// <summary>
    /// EFFECT_CANNOT_REMOVE: Artifact Lancea until end of the turn it resolved,
    /// Imperial Iron Wall while face-up and not disabled.
    /// </summary>
    public bool BanishRedirectPrevented()
    {
        return resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
            || Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true)
            || Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true);
    }

    /// <summary>
    /// Wrap Default GY-redirect checks, then Medius GY ② leave-field redirect.
    /// Iron Wall / Lancea are checked first so even that Medius can still go to the GY.
    /// </summary>
    public bool CheckWhetherBotWillBeBanished(ClientCard card = null)
    {
        if (BanishRedirectPrevented()) return false;
        if (DefaultCheckWhetherBotWillBeBanished(card)) return true;
        if (card != null && mediusSsByOwnGyEffect.Contains(card)) return true;
        return false;
    }

    public bool CheckWhetherBotWillBeBanished(CardType type, CardLocation location)
    {
        if (BanishRedirectPrevented()) return false;
        return DefaultCheckWhetherBotWillBeBanished(type, location);
    }

    public bool MonstersLeavingFieldWillBeBanished()
    {
        return CheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone);
    }

    /// <summary>
    /// Own turn, chicken + 6-star on field, monsters sent to GY would be banished:
    /// do not make White 7 / Crystal / Accel / White 10.
    /// </summary>
    public bool ShouldRerouteChickenSixUnderBanish()
    {
        if (Duel.Player != 0) return false;
        if (!HasChickenAndLevel6OnField()) return false;
        return MonstersLeavingFieldWillBeBanished();
    }

    /// <summary>
    /// Opening combo turn, opponent resolved Fuwalos only (no Purulia / Maxx C) and can still draw.
    /// Short Baronne / Accel lines instead of hard-stopping all Extra/Deck SS.
    /// </summary>
    public bool IsFuwalosOnlyOpeningCompromise()
    {
        if (!IsOpeningComboTurn()) return false;
        if (!enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)) return false;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia)) return false;
        if (enemyResolvedEffectIdList.Contains(_CardId.MaxxC)) return false;
        if (!DefaultCheckWhetherEnemyCanDraw()) return false;
        return true;
    }

    /// <summary>
    /// Non-whitelist Extra synchros stay off during the Fuwalos short line (Turn 2 opening
    /// does not Extra-gate, so White 7 / Librarian / Crystal must skip here).
    /// </summary>
    public bool ShouldSkipExtraSynchroForFuwalosCompromise()
    {
        return IsFuwalosOnlyOpeningCompromise();
    }

    /// <summary>
    /// Chicken +3 on Medius (or self in center with leftover Medius) makes 8 for Accel.
    /// </summary>
    public bool CanChickenPlus3Accel()
    {
        if (activatedCardIdList.Contains(CardId.JailChicken + 1)) return false;
        if (!Bot.HasInExtra(CardId.AccelSynchroStardust))
            return false;
        if (!Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup()))
            return false;
        ClientCard center = GetCenterMonster();
        if (center == null) return false;
        if (center.IsCode(CardId.MediusTheInnocent) && center.Level + 3 + 1 == 8)
            return true;
        if (center.IsCode(CardId.JailChicken)
            && Bot.GetMonsters().Any(c => c != null && c != center && c.IsCode(CardId.MediusTheInnocent) && c.IsFaceup()))
            return true;
        return false;
    }

    /// <summary>
    /// After chicken +3, idle Baronne 9+1 (chicken YesNo refused so White 10 is not made).
    /// </summary>
    public bool ShouldFuwalosCompromiseIdleBaronne()
    {
        if (!IsFuwalosOnlyOpeningCompromise()) return false;
        if (!activatedCardIdList.Contains(CardId.JailChicken + 1)) return false;
        if (!Bot.HasInExtra(CardId.BaronneDeFleur))
            return false;
        return CanSynchroLevel(10);
    }

    /// <summary>
    /// After chicken +3, idle Accel 7+1 or 4+4 with Medius.
    /// </summary>
    public bool ShouldFuwalosCompromiseIdleAccel()
    {
        if (!IsFuwalosOnlyOpeningCompromise()) return false;
        if (!activatedCardIdList.Contains(CardId.JailChicken + 1)) return false;
        if (!Bot.HasInExtra(CardId.AccelSynchroStardust))
            return false;
        if (!Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup()))
            return false;
        ClientCard center = GetCenterMonster();
        if (center == null) return false;
        if (center.IsCode(CardId.MediusTheInnocent))
            return true;
        if (center.IsCode(CardId.JailChicken)
            && Bot.GetMonsters().Any(c => c != null && c != center && c.IsCode(CardId.MediusTheInnocent) && c.IsFaceup()))
            return true;
        return false;
    }

    /// <summary>
    /// Opening combo: chicken GY search already used, no RBY/Wind in hand, field chicken +
    /// spent 6-star, Blue or Yellow still needs to place. +3 White 10 instead of idle 6+1.
    /// Abort if Fuwalos already resolved (Extra SS would draw).
    /// </summary>
    public bool OpeningYellowPlaceMissing()
    {
        if (Bot.HasInSpellZone(CardId.RedField, true, true)) return false;
        return Bot.HasInDeck(CardId.RedField) || Bot.HasInHand(CardId.RedField);
    }

    public bool OpeningBluePlaceMissing()
    {
        bool needGreen = Bot.HasInDeck(CardId.GreenField)
            && !Bot.HasInSpellZone(CardId.GreenField) && !Bot.HasInHand(CardId.GreenField);
        if (needGreen) return true;
        if (!Bot.HasInDeck(CardId.InnocentArt)) return false;
        if (Bot.HasInHand(CardId.MediusTheInnocent)) return false;
        if (!DefaultCheckWhetherBotCanSearch()) return false;
        return true;
    }

    public bool ShouldOpeningWhite10ForMissingPlace()
    {
        if (!IsOpeningComboTurn()) return false;
        if (IsFuwalosOnlyOpeningCompromise()) return false;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)) return false;
        if (!activatedCardIdList.Contains(CardId.JailChicken)) return false;
        if (Bot.HasInHand(CardId.ElvenotesRed) || Bot.HasInHand(CardId.ElvenotesBlue)
            || Bot.HasInHand(CardId.ElvenotesYellow) || Bot.HasInHand(CardId.ElvenotesWind))
            return false;
        if (!HasChickenAndLevel6OnField()) return false;
        if (CenterElvenotesStillNeedsIgnition()) return false;
        if (!OpeningYellowPlaceMissing() && !OpeningBluePlaceMissing()) return false;
        if (!White10EffectStillAvailable()) return false;
        if (GetChickenPlus3SynchroLevel() != 10) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (ShouldRerouteChickenSixUnderBanish()) return false;
        return true;
    }

    /// <summary>
    /// Blue placed Green Field: send used Blue, SS Red from deck, then the Baronne line.
    /// </summary>
    public bool ShouldFuwalosGreenFieldSummonRed()
    {
        if (!IsFuwalosOnlyOpeningCompromise()) return false;
        if (activatedCardIdList.Contains(CardId.GreenField)) return false;
        if (!activatedCardIdList.Contains(CardId.ElvenotesBlue)) return false;
        if (!Bot.HasInDeck(CardId.ElvenotesRed)) return false;
        ClientCard center = GetCenterMonster();
        if (center == null || !center.IsCode(CardId.ElvenotesBlue)) return false;
        if (CheckWhetherBotWillBeBanished(center)) return false;
        return IsGreenFieldAcceptableCost(center, CardAttribute.Fire);
    }

    /// <summary>
    /// Medius opening under Fuwalos: SS chicken from deck. Gate line (GY chicken + Mixed
    /// still available) keeps adding Mixed instead.
    /// </summary>
    public bool ShouldFuwalosMediusSsChickenFromDeck()
    {
        if (!IsFuwalosOnlyOpeningCompromise()) return false;
        if (Bot.HasInGraveyard(CardId.JailChicken) && !activatedCardIdList.Contains(CardId.MixedHellGod))
        {
            if (Bot.HasInDeck(CardId.MixedHellGod) || Bot.HasInHand(CardId.MixedHellGod)
                || Bot.HasInSpellZone(CardId.MixedHellGod))
                return false;
        }
        return Bot.HasInDeck(CardId.JailChicken);
    }

    /// <summary>
    /// Chicken +3 on a 6-star makes 10 with chicken; Baronne is still in Extra.
    /// Hand chicken that can still Normal Summon counts (same geometry as keep-six).
    /// </summary>
    public bool CanChickenPlus3Baronne()
    {
        if (activatedCardIdList.Contains(CardId.JailChicken + 1)) return false;
        if (!Bot.HasInExtra(CardId.BaronneDeFleur))
            return false;
        ClientCard center = GetCenterMonster();
        if (center == null) return false;
        if (center.IsCode(CardId.JailChicken))
            return Bot.GetMonsters().Any(c => c != null && c != center && IsElvenotesSixStar(c) && c.IsFaceup());
        if (IsElvenotesSixStar(center) && center.Level + 3 + 1 == 10)
        {
            if (Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup()))
                return true;
            if (Bot.HasInHand(CardId.JailChicken) && CheckWhetherCanSummon()) return true;
        }
        return false;
    }
}
