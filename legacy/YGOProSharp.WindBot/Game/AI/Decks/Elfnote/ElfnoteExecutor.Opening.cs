namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public ClientCard GetCenterMonster()
    {
        return Bot.MonsterZone[2];
    }

    public bool IsCenterEmpty()
    {
        return Bot.MonsterZone[2] == null;
    }

    public bool IsElvenotesSixStar(ClientCard card)
    {
        if (card == null) return false;
        return card.IsCode(CardId.ElvenotesRed, CardId.ElvenotesBlue, CardId.ElvenotesYellow, CardId.ElvenotesWind);
    }

    public bool IsPendulumZoneCard(ClientCard card)
    {
        if (card == null) return false;
        if (card.Location == CardLocation.PendulumZone) return true;
        if (card.Location == CardLocation.SpellZone && (card.Sequence == 0 || card.Sequence == 4)) return true;
        return false;
    }

    public bool HasChickenAndLevel6OnField()
    {
        bool chicken = Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup());
        bool six = Bot.GetMonsters().Any(c => c != null && IsElvenotesSixStar(c) && c.IsFaceup());
        return chicken && six;
    }

    public int CountFaceupChickenOnField()
    {
        return Bot.GetMonsters().Count(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup());
    }

    /// <summary>
    /// Keep the 6-star that chicken +3 will turn into White 10 (or Baronne under GY redirect).
    /// Chicken in center: leftover 6-star on the side. 6-star in center: chicken on field
    /// (or Normal Summonable from hand) about to +3 it. GY chicken alone cannot +3 this turn.
    /// If a hand Red/Blue/Yellow can still SS, we dump Yellow instead to free z2.
    /// </summary>
    public bool ShouldKeepSixStarForChickenPlus3()
    {
        if (activatedCardIdList.Contains(CardId.JailChicken + 1)) return false;
        if (HandHasSixStarWaitingToSs()) return false;
        // Own turn + monster GY redirect: keep the 6-star for +3 Baronne even before chicken is NS'd.
        if (Duel.Player == 0 && MonstersLeavingFieldWillBeBanished())
            return CanChickenPlus3Baronne();
        if (IsFuwalosOnlyOpeningCompromise())
            return CanChickenPlus3Baronne();
        if (!White10EffectStillAvailable())
            return false;
        ClientCard center = GetCenterMonster();
        if (center == null) return false;
        if (center.IsCode(CardId.JailChicken))
            return Bot.GetMonsters().Any(c => c != null && c != center && IsElvenotesSixStar(c) && c.IsFaceup());
        if (IsElvenotesSixStar(center) && center.Level + 3 + 1 == 10)
        {
            if (Bot.HasInMonstersZone(CardId.JailChicken)) return true;
            // Hand chicken can NS for +3; GY chicken needs revive and must not block Green Field ②.
            if (Bot.HasInHand(CardId.JailChicken) && CheckWhetherCanSummon()) return true;
        }
        return false;
    }

    public bool White7StillWantsGyChicken()
    {
        return Bot.HasInMonstersZone(CardId.White7)
            && !activatedCardIdList.Contains(CardId.White7)
            && Bot.HasInGraveyard(CardId.JailChicken);
    }

    public bool CanWindJumpToCenter()
    {
        if (!Bot.HasInHand(CardId.ElvenotesWind)) return false;
        if (activatedCardIdList.Contains(CardId.ElvenotesWind) && Bot.Hand.Count(c => c.IsCode(CardId.ElvenotesWind)) == 0)
            return false;
        ClientCard cost = GetWindCostCard();
        if (cost == null) return false;
        if (IsCenterEmpty()) return true;
        ClientCard center = GetCenterMonster();
        return center != null && center == cost;
    }

    public bool IsUsedElvenotesBody(ClientCard card)
    {
        if (card == null || !card.IsFaceup()) return false;
        if (card.IsCode(CardId.ElvenotesBlue) && activatedCardIdList.Contains(CardId.ElvenotesBlue)) return true;
        if (card.IsCode(CardId.ElvenotesRed) && !CanElvenotesRedSearch()) return true;
        if (card.IsCode(CardId.ElvenotesYellow) && activatedCardIdList.Contains(CardId.ElvenotesYellow)) return true;
        return false;
    }

    /// <summary>
    /// Red ② searches a different 0x1d8 monster from the Main Deck (not another Red).
    /// </summary>
    public bool HasElvenotesSearchTargetInDeck()
    {
        return Bot.HasInDeck(CardId.ElvenotesBlue)
            || Bot.HasInDeck(CardId.ElvenotesYellow)
            || Bot.HasInDeck(CardId.ElvenotesWind)
            || Bot.HasInDeck(CardId.JailChicken)
            || Bot.HasInDeck(CardId.WhitePendulum);
    }

    public bool CanElvenotesRedSearch()
    {
        if (activatedCardIdList.Contains(CardId.ElvenotesRed)) return false;
        if (!DefaultCheckWhetherBotCanSearch()) return false;
        return HasElvenotesSearchTargetInDeck();
    }

    public bool ShouldKeepGyChickenForMixedHellGod()
    {
        if (activatedCardIdList.Contains(CardId.MixedHellGod)) return false;
        if (!Bot.HasInGraveyard(CardId.JailChicken)) return false;
        // Mixed P option 1 needs a free main zone; otherwise Red Field may revive the chicken.
        if (CountFreeMainMonsterZones() < 1) return false;
        return Bot.HasInHand(CardId.MixedHellGod) || Bot.HasInSpellZone(CardId.MixedHellGod);
    }

    public bool HasEightSynchroOnField()
    {
        return Bot.GetMonsters().Any(c => c != null && c.IsFaceup()
            && c.IsCode(CardId.CrystalWing, CardId.AccelSynchroStardust));
    }

    /// <summary>
    /// After Crystal Wing / Accel Stardust, Yellow in hand should take center first:
    /// place Red Field, then dump Yellow to revive chicken so leftover Red/Blue can SS.
    /// Wind cannot SS Yellow from deck while it sits in hand.
    /// </summary>
    public bool ShouldSsYellowFirstAfterEightSynchro()
    {
        if (Duel.Player != 0) return false;
        if (!Bot.HasInHand(CardId.ElvenotesYellow)) return false;
        if (HasEightSynchroOnField()) return true;
        if (IsFuwalosOnlyOpeningCompromise()
            && Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && c.IsCode(CardId.BaronneDeFleur)))
            return true;
        return false;
    }

    /// <summary>
    /// Red Field can still be placed (not on field, copy in deck/hand, Yellow ② unused)
    /// but is not down yet. Hand-SS Yellow first when we can follow with a tuner:
    /// unused NS plus a 1-star in hand (chicken / Veiler), or chicken already in GY.
    /// </summary>
    public bool ShouldSsYellowFirstToPlaceRedField()
    {
        if (Duel.Player != 0) return false;
        if (!Bot.HasInHand(CardId.ElvenotesYellow)) return false;
        if (spSummonedCardIdList.Contains(CardId.ElvenotesYellow)) return false;
        if (activatedCardIdList.Contains(CardId.ElvenotesYellow)) return false;
        if (Bot.HasInSpellZone(CardId.RedField, true, true)) return false;
        if (!Bot.HasInDeck(CardId.RedField) && !Bot.HasInHand(CardId.RedField)) return false;
        bool nsWithOneStar = CheckWhetherCanSummon()
            && Bot.Hand.Any(c => c != null && c.IsCode(CardId.JailChicken, _CardId.EffectVeiler));
        bool gyChicken = Bot.HasInGraveyard(CardId.JailChicken);
        return nsWithOneStar || gyChicken;
    }

    /// <summary>
    /// Red/Blue/Yellow hand SS is once per name (oath). A leftover copy in hand cannot take center
    /// if that name already Special Summoned this turn.
    /// </summary>
    public bool HandHasSixStarWaitingToSs()
    {
        if (Bot.HasInHand(CardId.ElvenotesRed) && !spSummonedCardIdList.Contains(CardId.ElvenotesRed))
            return true;
        if (Bot.HasInHand(CardId.ElvenotesBlue) && !spSummonedCardIdList.Contains(CardId.ElvenotesBlue))
            return true;
        if (Bot.HasInHand(CardId.ElvenotesYellow) && !spSummonedCardIdList.Contains(CardId.ElvenotesYellow))
            return true;
        return false;
    }

    /// <summary>
    /// Chicken GY ③ has not resolved yet (White 7 just used chicken as material). Search order
    /// matches OnSelectCard: Blue then Yellow then Red, if that name can still inherent-SS.
    /// </summary>
    public bool ChickenGySearchWillAddHandSixStar()
    {
        if (Duel.Player != 0) return false;
        if (!DefaultCheckWhetherBotCanSearch()) return false;
        if (activatedCardIdList.Contains(CardId.JailChicken)) return false;
        if (!Bot.HasInGraveyard(CardId.JailChicken)) return false;
        if (Bot.HasInDeck(CardId.ElvenotesBlue) && !spSummonedCardIdList.Contains(CardId.ElvenotesBlue)
            && !Bot.HasInHand(CardId.ElvenotesBlue) && !activatedCardIdList.Contains(CardId.ElvenotesBlue))
            return true;
        if (Bot.HasInDeck(CardId.ElvenotesYellow) && !spSummonedCardIdList.Contains(CardId.ElvenotesYellow)
            && !Bot.HasInHand(CardId.ElvenotesYellow) && !activatedCardIdList.Contains(CardId.ElvenotesYellow))
            return true;
        if (Bot.HasInDeck(CardId.ElvenotesRed) && !spSummonedCardIdList.Contains(CardId.ElvenotesRed)
            && !Bot.HasInHand(CardId.ElvenotesRed))
            return true;
        return false;
    }

    /// <summary>
    /// Other lines that should run instead of spending the Normal Summon on Veiler.
    /// </summary>
    public bool HasOtherElfnoteExtensionWithoutVeiler()
    {
        if (Bot.HasInHand(CardId.JailChicken)
            && Bot.GetMonsters().Any(c => c != null && IsElvenotesSixStar(c) && c.IsFaceup()))
            return true;
        if (HasChickenAndLevel6OnField())
            return true;
        if (CanWindJumpToCenter())
            return true;
        if (CanMixedHellGodPendulumSs())
            return true;
        if (IsCenterEmpty() && HandHasSixStarWaitingToSs())
            return true;
        if (Bot.HasInSpellZone(CardId.GreenField) && !CheckShouldNoMoreSpSummon(CardLocation.Deck))
        {
            ClientCard center = GetCenterMonster();
            bool canEnterCenter = IsCenterEmpty() || IsUsedElvenotesBody(center);
            if (canEnterCenter && (WantGreenFieldSummonWind() || Bot.HasInDeck(CardId.JailChicken)
                || Bot.HasInDeck(CardId.ElvenotesYellow) || Bot.HasInDeck(CardId.ElvenotesBlue)
                || Bot.HasInDeck(CardId.ElvenotesRed)))
                return true;
        }
        return false;
    }

    /// <summary>
    /// White P in PZONE (or still placeable from hand) and its draw has not fired.
    /// </summary>
    public bool WhitePendulumWaitingForElvenotesSs()
    {
        if (!DefaultCheckWhetherBotCanDraw()) return false;
        if (activatedCardIdList.Contains(CardId.WhitePendulum)) return false;
        if (Bot.HasInSpellZone(CardId.WhitePendulum)) return true;
        return Bot.HasInHand(CardId.WhitePendulum) && NeedPendulumScale();
    }

    /// <summary>
    /// NS Veiler for 6+1 White 7 when there is no other extension, Extra still has a White 7
    /// whose ② is unused, and either White P needs an Elvenotes SS, or a hand 6-star is blocked
    /// by the center 6-star.
    /// </summary>
    public bool ShouldNormalSummonVeilerForWhite7()
    {
        if (!CheckWhetherCanSummon()) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (!White7EffectStillAvailable())
            return false;
        if (activatedCardIdList.Contains(CardId.White7)) return false;
        if (!Bot.GetMonsters().Any(c => c != null && IsElvenotesSixStar(c) && c.IsFaceup()))
            return false;
        if (HasOtherElfnoteExtensionWithoutVeiler()) return false;
        ClientCard center = GetCenterMonster();
        bool blockedHandSix = HandHasSixStarWaitingToSs()
            && center != null && IsElvenotesSixStar(center);
        return WhitePendulumWaitingForElvenotesSs() || blockedHandSix;
    }

    /// <summary>
    /// Unused Yellow in center can still ignition-place Red Field. Chicken +3 is Quick and
    /// would synchro that Yellow away before the place can fire.
    /// </summary>
    public bool CenterYellowStillNeedsToPlaceRedField()
    {
        if (Duel.Player != 0) return false;
        ClientCard center = GetCenterMonster();
        if (center == null || !center.IsCode(CardId.ElvenotesYellow)) return false;
        if (activatedCardIdList.Contains(CardId.ElvenotesYellow)) return false;
        if (Bot.HasInSpellZone(CardId.RedField, true, true)) return false;
        return Bot.HasInDeck(CardId.RedField) || Bot.HasInHand(CardId.RedField);
    }

    /// <summary>
    /// Face-up enemy monster with the floodgate tag only (not Extra type / ATK).
    /// </summary>
    public bool EnemyHasFloodgateMonster()
    {
        return Enemy.GetMonsters().Any(c => c != null && c.IsFaceup() && c.IsFloodgate());
    }

    /// <summary>
    /// Center Red/Blue/Yellow still has a useful own-turn ignition ② (search / place).
    /// Chicken +3 is Quick and would synchro that body away in the summon window.
    /// </summary>
    public bool CenterElvenotesStillNeedsIgnition()
    {
        if (Duel.Player != 0) return false;
        ClientCard center = GetCenterMonster();
        if (center == null || !center.IsFaceup()) return false;
        if (DefaultCheckWhetherCardIsNegated(center)) return false;
        if (Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)) return false;
        if (center.IsDefense() && DefaultCheckWhetherNumber41IsActive()) return false;
        if (center.IsCode(CardId.ElvenotesRed))
            return CanElvenotesRedSearch();
        if (center.IsCode(CardId.ElvenotesBlue))
        {
            if (activatedCardIdList.Contains(CardId.ElvenotesBlue)) return false;
            if (Bot.GetSpellCountWithoutField() >= 5) return false;
            bool needGreen = Bot.HasInDeck(CardId.GreenField)
                && !Bot.HasInSpellZone(CardId.GreenField) && !Bot.HasInHand(CardId.GreenField);
            if (!DefaultCheckWhetherBotCanSearch() && !needGreen) return false;
            return Bot.HasInDeck(CardId.GreenField) || Bot.HasInDeck(CardId.InnocentArt);
        }
        if (center.IsCode(CardId.ElvenotesYellow))
            return CenterYellowStillNeedsToPlaceRedField();
        return false;
    }
}
