namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public bool EffectVeilerActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        List<ClientCard> shouldNegateList = GetMonsterListForTargetNegate(true, CardType.Monster);
        if (shouldNegateList.Count > 0)
        {
            ClientCard last = Util.GetLastChainCard();
            if (last != null && last.IsCode(CardId.ElvenotesWind) && last.Controller == 1 && shouldNegateList.Count == 1)
                return false;
            ClientCard target = shouldNegateList[0];
            if (last != null && last.Controller == 1 && last.Location == CardLocation.MonsterZone
                && shouldNegateList.Contains(last))
                target = last;
            preferNegateCard = target;
            ElfnoteLog("Veiler prefer " + CardStr(target));
            return true;
        }
        return false;
    }

    public bool AshBlossomActivate()
    {
        if (CheckWhetherNegated(true) || !CheckLastChainShouldNegated()) return false;
        ClientCard last = Util.GetLastChainCard();
        if (DefaultAshBlossomAndJoyousSpring())
        {
            if (last != null)
                currentNegateCardList.Add(last);
            return true;
        }
        return false;
    }

    public bool BaronneNegateActivate()
    {
        if (ActivateDescription != Util.GetStringId(CardId.BaronneDeFleur, 1) && ActivateDescription != -1)
            return false;
        if (CheckWhetherNegated(true) || !CheckLastChainShouldNegated()) return false;
        ClientCard last = Util.GetLastChainCard();
        if (last != null) currentNegateCardList.Add(last);
        return true;
    }

    public bool BaronneDestroyActivate()
    {
        if (ActivateDescription == Util.GetStringId(CardId.BaronneDeFleur, 1))
            return false;
        if (Duel.Phase == DuelPhase.Standby || ActivateDescription == Util.GetStringId(CardId.BaronneDeFleur, 2))
            return BaronneStandbyReviveActivate();
        if (CheckWhetherNegated(true)) return false;
        List<ClientCard> targetList = GetNormalEnemyTargetList(true, false);
        if (targetList.Count == 0) return false;
        currentDestroyCardList.Add(targetList[0]);
        ElfnoteLog("Baronne ① destroy " + CardStr(targetList[0]));
        return true;
    }

    public bool BaronneStandbyReviveActivate()
    {
        // TODO: Baronne ③ Standby — return this card to Extra, SS a GY monster Level 9 or lower.
        return false;
    }

    public bool CrystalWingActivate()
    {
        if (CheckWhetherNegated(true) || !CheckLastChainShouldNegated()) return false;
        ClientCard last = Util.GetLastChainCard();
        if (last == null || !last.IsMonster()) return false;
        if (last != null) currentNegateCardList.Add(last);
        return true;
    }

    public bool FormulaAthleteActivate()
    {
        if (CheckWhetherNegated(true) || !CheckLastChainShouldNegated()) return false;
        ClientCard last = Util.GetLastChainCard();
        if (last == null || (!last.IsSpell() && !last.IsTrap())) return false;
        currentNegateCardList.Add(last);
        return true;
    }

    public bool GreatRighteousThiefNegateActivate()
    {
        if (CheckWhetherNegated(true) || !CheckLastChainShouldNegated()) return false;
        if (ActivateDescription == Util.GetStringId(CardId.GreatRighteousThief, 2)) return false;
        ClientCard last = Util.GetLastChainCard();
        if (last == null) return false;
        if (last.Location != CardLocation.Hand && last.Location != CardLocation.Grave && last.Location != CardLocation.Removed)
            return false;
        currentNegateCardList.Add(last);
        return true;
    }

    public bool GreatRighteousThiefBattleActivate()
    {
        if (ActivateDescription != Util.GetStringId(CardId.GreatRighteousThief, 2) && ActivateDescription != -1)
            return false;
        if (Duel.Phase < DuelPhase.BattleStart || Duel.Phase > DuelPhase.Battle) return false;
        return Enemy.GetMonsters().Any(c => c != null && c.IsAttack());
    }

    public bool AccelStardustActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (ActivateDescription == Util.GetStringId(CardId.AccelSynchroStardust, 0) || ActivateDescription == -1)
        {
            if (Bot.HasInGraveyard(CardId.JailChicken) && !CheckShouldNoMoreSpSummon(CardLocation.Grave))
            {
                activatedCardIdList.Add(CardId.AccelSynchroStardust);
                return true;
            }
            if (ActivateDescription == Util.GetStringId(CardId.AccelSynchroStardust, 0))
                return Bot.Graveyard.Any(c => c != null && c.IsTuner() && c.Level <= 2);
        }
        if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) return false;
        bool librarian = Bot.HasInMonstersZone(CardId.SuperLibrarian, true, false, true);
        if (Duel.Player == 0 && librarian)
        {
            activatedCardIdList.Add(CardId.AccelSynchroStardust + 1);
            return true;
        }
        if (Duel.Player == 1)
        {
            if (Accel2OwnWaitableOnChain())
            {
                ElfnoteLog("skip Accel ②: own chicken/White10/Wind on chain, opponent has not inserted after");
                return false;
            }
            if (ShouldWaitChickenWhite10BeforeAccel2())
                return false;
            activatedCardIdList.Add(CardId.AccelSynchroStardust + 1);
            return true;
        }
        return false;
    }

    public bool StardustDragonActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        ClientCard last = Util.GetLastChainCard();
        if (last == null) return true;
        return Duel.LastChainPlayer == 1;
    }

    public bool IsExtraDeckMonster(ClientCard card)
    {
        if (card == null) return false;
        return card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link);
    }

    public bool IsOwnUsedUpOmegaRecycleCard(ClientCard card)
    {
        if (card == null || card.Controller != 0) return false;
        if (card.IsCode(CardId.ElvenotesWind))
            return activatedCardIdList.Contains(CardId.ElvenotesWind)
                || activatedCardIdList.Contains(CardId.ElvenotesWind + 1);
        if (card.IsCode(CardId.JailChicken))
            return activatedCardIdList.Contains(CardId.JailChicken)
                || activatedCardIdList.Contains(CardId.JailChicken + 1);
        if (card.IsCode(CardId.MediusTheInnocent))
            return activatedCardIdList.Contains(CardId.MediusTheInnocent);
        if (card.IsCode(CardId.InnocentArt))
            return artSearched;
        return activatedCardIdList.Contains(card.Id);
    }

    /// <summary>
    /// Omega GY shuffle: Red/Green Field, enemy dangerous GY, own extra except
    /// White 10 / White 7, then used-up main, then White 10 / White 7.
    /// Return null so default OnSelectCard continues when none of those match.
    /// </summary>
    public IList<ClientCard> SelectOmegaGyToDeck(IList<ClientCard> cards, int min, int max)
    {
        List<string> candParts = new List<string>();
        if (cards != null)
        {
            foreach (ClientCard card in cards)
            {
                if (card == null) continue;
                candParts.Add(CardStr(card) + " p" + card.Controller);
            }
        }
        ElfnoteLog("PSY Omega GY ToDeck min=" + min + " max=" + max
            + " candidates=" + string.Join(",", candParts.ToArray()));

        if (cards == null)
            return null;

        ClientCard omegaSelf = Duel.GetCurrentChainCard();
        List<ClientCard> pool = new List<ClientCard>();
        foreach (ClientCard card in cards)
        {
            if (card == null) continue;
            if (omegaSelf != null && card == omegaSelf) continue;
            if (card.Controller == 0 && card.Location == CardLocation.Grave
                && card.IsCode(CardId.PSYFramelordOmega))
                continue;
            pool.Add(card);
        }

        List<ClientCard> ranked = new List<ClientCard>();
        string reason = null;
        int[] fieldIds = new int[] { CardId.RedField, CardId.GreenField };
        foreach (int fieldId in fieldIds)
        {
            foreach (ClientCard card in pool)
            {
                if (ranked.Contains(card)) continue;
                if (card.Controller != 0 || card.Location != CardLocation.Grave) continue;
                if (!card.IsCode(fieldId)) continue;
                if (reason == null) reason = card.IsCode(CardId.RedField) ? "red field" : "green field";
                ranked.Add(card);
            }
        }

        List<ClientCard> dangerGy = GetDangerousCardinEnemyGrave(false);
        foreach (ClientCard danger in dangerGy)
        {
            if (danger == null || !pool.Contains(danger) || ranked.Contains(danger)) continue;
            if (reason == null) reason = "enemy danger GY";
            ranked.Add(danger);
        }

        foreach (ClientCard card in pool)
        {
            if (ranked.Contains(card)) continue;
            if (card.Location != CardLocation.Grave || card.Controller != 0) continue;
            if (!IsExtraDeckMonster(card)) continue;
            if (card.IsCode(CardId.White10, CardId.White7)) continue;
            if (reason == null) reason = "extra";
            ranked.Add(card);
        }
        foreach (ClientCard card in pool)
        {
            if (ranked.Contains(card)) continue;
            if (card.Location != CardLocation.Grave || card.Controller != 0) continue;
            if (IsExtraDeckMonster(card) || !IsOwnUsedUpOmegaRecycleCard(card)) continue;
            if (reason == null) reason = "used main";
            ranked.Add(card);
        }
        foreach (ClientCard card in pool)
        {
            if (ranked.Contains(card)) continue;
            if (card.Location != CardLocation.Grave || card.Controller != 0) continue;
            if (!card.IsCode(CardId.White10)) continue;
            if (reason == null) reason = "extra White10";
            ranked.Add(card);
        }
        foreach (ClientCard card in pool)
        {
            if (ranked.Contains(card)) continue;
            if (card.Location != CardLocation.Grave || card.Controller != 0) continue;
            if (!card.IsCode(CardId.White7)) continue;
            if (reason == null) reason = "extra White7";
            ranked.Add(card);
        }

        if (ranked.Count == 0)
        {
            ElfnoteLog("PSY Omega GY ToDeck default");
            return null;
        }

        IList<ClientCard> picked = Util.CheckSelectCount(ranked, cards, min, max);
        string pickStr = (picked != null && picked.Count > 0) ? CardStr(picked[0]) + " p" + picked[0].Controller : "none";
        ElfnoteLog("PSY Omega GY ToDeck pick=" + pickStr + " reason=" + reason);
        return picked;
    }

    public bool PSYOmegaActivate()
    {
        if (CheckWhetherNegated(true)) return false;

        if (Card.Location == CardLocation.Grave)
        {
            int dangerGy = GetDangerousCardinEnemyGrave(false).Count;
            bool redFieldGy = Bot.HasInGraveyard(CardId.RedField);
            ElfnoteLog("PSY Omega GY recycle activate dangerGy=" + dangerGy
                + " redFieldGy=" + redFieldGy + " enemyGy=" + Enemy.Graveyard.Count);
            if (dangerGy > 0 || redFieldGy)
                return true;
            return Enemy.Graveyard.Count > 0;
        }

        if (Card.Location != CardLocation.MonsterZone)
            return false;

        // ② opponent Standby: send 1 banished card to GY.
        if (Duel.Phase == DuelPhase.Standby)
            return Duel.Player == 1 && (Bot.Banished.Any(c => c != null) || Enemy.Banished.Any(c => c != null));

        // ① Quick: script allows Main1 or Main2. Strategy: first turn or Main 2
        // (do not banish again in later-turn Main 1 right after returning from banished).
        if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
            return false;
        if (Enemy.Hand.Count <= 0)
            return false;
        if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 0)
            return false;
        if (Duel.Player == 0 && Duel.Turn != 1 && Duel.Phase != DuelPhase.Main2)
            return false;
        ElfnoteLog("PSY Omega ① banish hand player=" + Duel.Player + " phase=" + Duel.Phase
            + " turn=" + Duel.Turn + " enemyHand=" + Enemy.Hand.Count);
        return true;
    }

    public bool ChaosAngelActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        return EnemyHasChaosAngelBanishTarget();
    }

    public bool MaxxCActivate()
    {
        if (CheckWhetherNegated(true) || Duel.LastChainPlayer == 0 || !DefaultCheckWhetherBotCanDraw()) return false;
        return DefaultMaxxC();
    }

    public bool MulcharmyFuwalosActivate()
    {
        if (CheckWhetherNegated(true) || Duel.Player == 0) return false;
        if (!DefaultCheckWhetherBotCanDraw() || Duel.CurrentChain.Any(c => c.IsCode(_CardId.LockBird))) return false;
        if (Duel.Phase > DuelPhase.Main1) return false;
        if (CountActivatedMulcharmy() >= 2) return false;
        activatedCardIdList.Add(_CardId.MulcharmyFuwalos);
        return true;
    }

    public bool MulcharmyPuruliaActivate()
    {
        if (CheckWhetherNegated(true) || Duel.Player == 0) return false;
        if (!DefaultCheckWhetherBotCanDraw() || Duel.CurrentChain.Any(c => c.IsCode(_CardId.LockBird))) return false;
        if (Duel.Phase > DuelPhase.Main1) return false;
        // Script flag 84192580 <= 1: Fuwalos + Purulia (and Nyalus) may fire twice in total.
        if (CountActivatedMulcharmy() >= 2) return false;
        activatedCardIdList.Add(_CardId.MulcharmyPurulia);
        return true;
    }

    public int CountActivatedMulcharmy()
    {
        int n = 0;
        foreach (int id in activatedCardIdList)
        {
            if (id == _CardId.MulcharmyFuwalos || id == _CardId.MulcharmyPurulia || id == _CardId.MulcharmyNyalus)
                n++;
        }
        return n;
    }

    public bool LockBirdActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Duel.Player == 0) return false;
        return true;
    }
}
