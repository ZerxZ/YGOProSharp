namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        if (AI.HaveSelectedPosition())
            return 0;

        NamedCard cardData = CardDatabase.Get(cardId);
        if (cardData != null)
        {
            int cardAttack = cardData.Attack;
            // FA printed ATK is 0; on-field ATK is Level*300 (7 → 2100).
            if (cardId == CardId.FormulaAthleteLightning)
            {
                cardAttack = 2100;
                if (Util.IsTurn1OrMain2())
                {
                    if (positions.Contains(CardPosition.FaceUpDefence))
                        return CardPosition.FaceUpDefence;
                    if (positions.Contains(CardPosition.FaceDownDefence))
                        return CardPosition.FaceDownDefence;
                }
            }
            // Follow Apophis: turn 1 / Main 2 onward, ATK <= DEF → Defense
            if (Duel.Turn == 1 || Duel.Phase >= DuelPhase.Main2)
            {
                if (cardAttack <= cardData.Defense)
                {
                    if (positions.Contains(CardPosition.FaceUpDefence))
                        return CardPosition.FaceUpDefence;
                    if (positions.Contains(CardPosition.FaceDownDefence))
                        return CardPosition.FaceDownDefence;
                }
            }
            // Opponent turn: higher DEF, or an enemy monster that beats this ATK → Defense
            if (Duel.Player == 1)
            {
                if (cardData.Defense >= cardAttack || Util.IsOneEnemyBetterThanValue(cardAttack, true) || cardAttack < 2000)
                {
                    if (positions.Contains(CardPosition.FaceUpDefence))
                        return CardPosition.FaceUpDefence;
                    if (positions.Contains(CardPosition.FaceDownDefence))
                        return CardPosition.FaceDownDefence;
                }
            }
            int bestBotAttack = Math.Max(Util.GetBestPower(Bot, true), cardAttack);
            if (Util.IsAllEnemyBetterThanValue(bestBotAttack, true))
            {
                if (positions.Contains(CardPosition.FaceUpDefence))
                    return CardPosition.FaceUpDefence;
                if (positions.Contains(CardPosition.FaceDownDefence))
                    return CardPosition.FaceDownDefence;
            }
        }

        if (cardData != null && cardData.Attack == 0 && cardId != CardId.FormulaAthleteLightning
            && positions.Contains(CardPosition.FaceUpDefence))
            return CardPosition.FaceUpDefence;

        if (cardId == CardId.FormulaAthleteLightning)
            return 0;

        return base.OnSelectPosition(cardId, positions);
    }

    public bool ElfnoteMonsterRepos()
    {
        if (Card == null || !Card.IsFaceup()) return false;

        ClientCard center = Bot.MonsterZone[2];
        bool lockedByWhite10 = center != null && center.IsCode(CardId.White10) && center.IsFaceup() && !center.IsDisabled()
            && Card.Sequence != 2;
        bool white7OffCenter = Card.IsCode(CardId.White7) && Card.Sequence != 2;

        // White 10 locks attacks from non-center: flip to Defense
        if (lockedByWhite10)
            return Card.IsAttack();
        // White 7 ATK boost is off when not in center: flip to Defense
        if (white7OffCenter && Card.IsAttack())
            return true;

        // Match OnSelectPosition: opponent turn / Main 2 / turn 1, stay Defense if that is the correct position
        if (Duel.Player == 1 || Util.IsTurn1OrMain2())
        {
            if (Card.Defense >= Card.Attack && Card.IsAttack())
                return true;
            if (Duel.Player == 1 && Util.IsOneEnemyBetterThanValue(Card.Attack, true) && Card.IsAttack())
                return true;
            int bestBotAttack = Math.Max(Util.GetBestPower(Bot, true), Card.Attack);
            if (Util.IsAllEnemyBetterThanValue(bestBotAttack, true) && Card.IsAttack())
                return true;
        }
        return false;
    }

    public override bool OnSelectYesNo(int desc)
    {
        ChainInfo yesNoSolving = Duel.GetCurrentSolvingChainInfo();
        // L1: opponent turn after Chicken +3. Script only asks synchro YesNo if a matching Extra synchro is summonable.
        if (Duel.Player == 1 && activatedCardIdList.Contains(CardId.JailChicken + 1))
        {
            int solvingId = yesNoSolving != null ? yesNoSolving.ActivateId : 0;
            ElfnoteLog("YesNo after Chicken +3 enemyTurn askedSynchro="
                + (desc == Util.GetStringId(CardId.JailChicken, 2))
                + " desc=" + desc
                + " expectSynchro=" + Util.GetStringId(CardId.JailChicken, 2)
                + " solvingId=" + solvingId
                + " extraWhite10=" + Bot.HasInExtra(CardId.White10)
                + " phase=" + Duel.Phase);
        }
        if (yesNoSolving != null && yesNoSolving.IsActivateCode(CardId.JailChicken))
        {
            ElfnoteLog("YesNo during Chicken desc=" + desc
                + " expectSynchro=" + Util.GetStringId(CardId.JailChicken, 2)
                + " player=" + Duel.Player + " phase=" + Duel.Phase
                + " extraWhite10=" + Bot.HasInExtra(CardId.White10));
        }

        if (desc == Util.GetStringId(CardId.White7, 1))
        {
            // Own turn: keep levels for 7+1 Crystal / Accel / Omega.
            if (Duel.Player == 0 && Bot.HasInMonstersZone(CardId.White7) && Bot.HasInMonstersZone(CardId.JailChicken)
                && HasEightSynchroInExtra())
                return false;
            // Librarian 4+4 only when that line is real.
            if (Bot.HasInExtra(CardId.SuperLibrarian) && Bot.HasInMonstersZone(CardId.JailChicken)
                && Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.White7)))
            {
                if (Bot.HasInMonstersZone(CardId.MediusTheInnocent) || Bot.GetMonsters().Count(c => c != null && c.Level == 4) > 0)
                    return true;
                if (!Bot.HasInExtra(CardId.CrystalWing) && !Bot.HasInExtra(CardId.AccelSynchroStardust)
                    && !Bot.HasInMonstersZone(CardId.CrystalWing) && !Bot.HasInMonstersZone(CardId.AccelSynchroStardust))
                    return true;
            }
            // Opponent turn: script lowers BOTH fields. Do not drop our unused Wind ② (6→3)
            // and do not strip an enemy that is already negated.
            if (Duel.Player == 1)
            {
                bool keepWindLevel = Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.ElvenotesWind)
                    && c.IsFaceup() && c.Level >= 4)
                    && !activatedCardIdList.Contains(CardId.ElvenotesWind + 1);
                if (keepWindLevel)
                {
                    ElfnoteLog("White7 level-down YesNo enemyTurn: keep Wind level for ②");
                    return false;
                }
                bool enemyHigh = Enemy.GetMonsters().Any(c => c != null && c.IsFaceup() && c.Level >= 4
                    && !c.IsDisabled() && !IsAlreadyMarkedNegate(c));
                ElfnoteLog("White7 level-down YesNo enemyTurn enemyHigh=" + enemyHigh);
                return enemyHigh;
            }
            return false;
        }

        if (desc == Util.GetStringId(CardId.JailGodGate, 2))
        {
            if (!DefaultCheckWhetherBotCanSearch())
            {
                ElfnoteLog("Jail Gate search YesNo: cannot search");
                return false;
            }
            bool canSearch = Bot.HasInDeck(CardId.MediusTheInnocent) || Bot.HasInDeck(CardId.MixedHellGod);
            ElfnoteLog("Jail Gate search YesNo=" + canSearch);
            return canSearch;
        }

        if (desc == Util.GetStringId(CardId.JailChicken, 2))
        {
            // Script asks this after RegisterEffect(+3). Client Level often still shows the old value
            // (own-turn log: centerLv=6 here, then 9 only after the chain ends). Treat +3 as applied.
            if (chickenDodgeSynchroThisChain)
            {
                ElfnoteLog("Chicken synchro YesNo dodge synchro=" + chickenDodgeSynchroCardId
                    + " extraWhite10=" + Bot.HasInExtra(CardId.White10) + " answer=True");
                return true;
            }
            if (_white10.FillMissingZone || ShouldOpeningWhite10ForMissingPlace())
            {
                bool extraWhite10Missing = Bot.HasInExtra(CardId.White10);
                ElfnoteLog("Chicken synchro YesNo: opening missing-place White10 extra="
                    + extraWhite10Missing + " answer=" + extraWhite10Missing);
                return extraWhite10Missing;
            }
            // Chicken's YesNo synchro is Elfnote-only (White 7 / White 10). Under monster GY
            // redirect or Fuwalos Baronne short line, +3 is for idle Baronne 9+1; refuse so
            // White 10 is not made here.
            if ((ShouldRerouteChickenSixUnderBanish() || IsFuwalosOnlyOpeningCompromise())
                && Bot.HasInExtra(CardId.BaronneDeFleur))
            {
                ElfnoteLog("Chicken synchro YesNo: idle Baronne not White10 fuwalos="
                    + IsFuwalosOnlyOpeningCompromise());
                return false;
            }
            ClientCard center = GetCenterMonster();
            ClientCard chicken = Bot.GetMonsters().FirstOrDefault(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup());
            if (center != null && center.IsCode(CardId.JailChicken))
            {
                bool selfPlus3 = Bot.HasInExtra(CardId.White10)
                    && Bot.GetMonsters().Any(c => c != null && c != center && IsElvenotesSixStar(c) && c.IsFaceup());
                ElfnoteLog("Chicken synchro YesNo self-center lv=" + center.Level + " extraWhite10=" + Bot.HasInExtra(CardId.White10)
                    + " sixStar=" + selfPlus3 + " answer=" + selfPlus3
                    + " player=" + Duel.Player + " phase=" + Duel.Phase);
                return selfPlus3;
            }
            int chickenLv = chicken != null ? chicken.Level : 1;
            int centerLv = center != null ? center.Level : 0;
            bool extraWhite10 = Bot.HasInExtra(CardId.White10);
            bool alreadyTen = extraWhite10 && center != null && centerLv + chickenLv == 10;
            bool plus3MakesTen = extraWhite10 && center != null && centerLv + 3 + chickenLv == 10;
            bool answer = alreadyTen || plus3MakesTen;
            if (answer && CenterYellowStillNeedsToPlaceRedField() && !EnemyHasFloodgateMonster())
            {
                ElfnoteLog("Chicken synchro YesNo: unused Yellow should place Red Field first"
                    + " extraWhite10=" + extraWhite10 + " answer=False");
                return false;
            }
            ElfnoteLog("Chicken synchro YesNo center=" + CardStr(center) + " centerLv=" + centerLv
                + " chickenLv=" + chickenLv + " extraWhite10=" + extraWhite10
                + " alreadyTen=" + alreadyTen + " plus3MakesTen=" + plus3MakesTen
                + " answer=" + answer
                + " player=" + Duel.Player + " phase=" + Duel.Phase);
            return answer;
        }

        if (desc == Util.GetStringId(CardId.RedField, 1))
            return EnemyHasWorthNegate();

        if (desc == Util.GetStringId(CardId.ElvenotesRed, 1))
            return Duel.Player == 1 && Bot.GetMonsters().Any(c => c != null && c.Level <= 6 && c.IsFaceup() && c.HasSetcode(SetcodeElvenotes));

        // Bounce after swap. Skip monsters already marked for Veiler/Imperm.
        if (desc == Util.GetStringId(CardId.ElvenotesRed, 2))
            return GetRedBounceableMonsters().Count > 0;

        if (desc == Util.GetStringId(CardId.ElvenotesBlue, 2))
            return Enemy.Hand.Count > 0 && Duel.Player == 1;

        if (desc == Util.GetStringId(CardId.ElvenotesYellow, 2))
            return Duel.Player == 1 && EnemyHasYellowBounceTarget();

        if (desc == Util.GetStringId(CardId.BlackRoseDragon, 0))
            return ShouldBlackRoseWipe();

        if (desc == Util.GetStringId(CardId.ThousandSpearDragon, 3))
            return Enemy.Hand.Count > 0;

        if (desc == Util.GetStringId(CardId.AccelSynchroStardust, 1)
            || desc == Util.GetStringId(CardId.AccelSynchroStardust, 2))
        {
            return Bot.HasInMonstersZone(CardId.JailChicken) || Bot.HasInGraveyard(CardId.JailChicken)
                || Bot.GetMonsters().Any(c => c != null && c.IsTuner());
        }

        return base.OnSelectYesNo(desc);
    }

    public override int OnSelectOption(IList<int> options)
    {
        if (options.Count == 2 && options.Contains(1190) && options.Contains(1152))
        {
            ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
            if (solving != null && solving.IsActivateCode(CardId.MediusTheInnocent))
            {
                bool maxx = enemyResolvedEffectIdList.Contains(_CardId.MaxxC);
                bool noZone = Bot.GetMonstersInMainZone().Count >= 5;
                ClientCard selectedHint = null;
                bool mixedPUsed = activatedCardIdList.Contains(CardId.MixedHellGod);
                if (!DefaultCheckWhetherBotCanSearch())
                    return options.IndexOf(1152);
                if (ShouldFuwalosMediusSsChickenFromDeck())
                    return options.IndexOf(1152);
                if (Bot.HasInGraveyard(CardId.JailChicken) && !mixedPUsed)
                    return options.IndexOf(1190);
                if (maxx || noZone)
                    return options.IndexOf(1190);
                if (selectedHint != null && selectedHint.IsCode(CardId.WhitePendulum))
                    return options.IndexOf(1190);
                if (selectedHint != null && selectedHint.IsCode(CardId.MixedHellGod))
                    return options.IndexOf(1190);
                if (CheckShouldNoMoreSpSummon(CardLocation.Deck))
                    return options.IndexOf(1190);
                return options.IndexOf(1152);
            }
        }

        ChainInfo current = Duel.GetCurrentChainCard() != null ? null : Duel.GetCurrentSolvingChainInfo();
        ClientCard chainCard = Duel.GetCurrentChainCard();
        if (chainCard != null && chainCard.IsCode(CardId.MixedHellGod) && chainCard.Location == CardLocation.SpellZone)
        {
            int mixedPick = PickMixedHellGodPendulumOption(options);
            if (mixedPick >= 0)
                return mixedPick;
        }
        if (current != null && current.IsActivateCode(CardId.MixedHellGod))
        {
            int mixedPick = PickMixedHellGodPendulumOption(options);
            if (mixedPick >= 0)
                return mixedPick;
        }

        return base.OnSelectOption(options);
    }
}
