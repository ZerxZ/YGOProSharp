namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public List<ClientCard> GetDangerousCardinEnemyGrave(bool onlyMonster = false)
    {
        List<ClientCard> result = Enemy.Graveyard.GetMatchingCards(card =>
            (!onlyMonster || card.IsMonster()) && (card.HasSetcode(SetcodeOrcust) || card.HasSetcode(SetcodePhantomKnight) || card.HasSetcode(SetcodeHorus))).ToList();
        List<int> dangerMonsterIdList = new List<int>
        {
            99937011, 63542003, 9411399, 28954097, 30680659
        };
        result.AddRange(Enemy.Graveyard.GetMatchingCards(card => dangerMonsterIdList.Contains(card.Id)));
        return result;
    }

    public ClientCard GetProblematicEnemyMonster(int attack = 0, bool canBeTarget = false, bool ignoreCurrentDestroy = false, CardType selfType = 0)
    {
        ClientCard floodagateCard = Enemy.GetMonsters().Where(c => c != null && c.Data != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
            && c.IsFloodgate() && c.IsFaceup()
            && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (floodagateCard != null) return floodagateCard;

        ClientCard dangerCard = Enemy.MonsterZone.Where(c => c != null && c.Data != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
            && c.IsMonsterDangerous() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (dangerCard != null) return dangerCard;

        ClientCard invincibleCard = Enemy.MonsterZone.Where(c => c != null && c.Data != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
            && c.IsMonsterInvincible() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (invincibleCard != null) return invincibleCard;

        ClientCard equippedCard = Enemy.MonsterZone.Where(c => c != null && c.Data != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
            && c.EquipCards.Count > 0 && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (equippedCard != null) return equippedCard;

        ClientCard enemyExtraMonster = Enemy.MonsterZone.Where(c => c != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
            && (c.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz) || (c.HasType(CardType.Link) && c.LinkCount >= 2))
            && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (enemyExtraMonster != null) return enemyExtraMonster;

        if (attack >= 0)
        {
            if (attack == 0)
                attack = Util.GetBestAttack(Bot);
            ClientCard betterCard = Enemy.MonsterZone.Where(card => card != null
                && card.GetDefensePower() >= attack && card.GetDefensePower() > 0 && card.IsAttack() && CheckCanBeTargeted(card, canBeTarget, selfType)
                && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(card))).OrderByDescending(card => card.Attack).FirstOrDefault();
            if (betterCard != null) return betterCard;
        }
        return null;
    }

    public List<ClientCard> GetProblematicEnemyCardList(bool canBeTarget = false, bool ignoreSpells = false, CardType selfType = 0)
    {
        List<ClientCard> resultList = new List<ClientCard>();

        List<ClientCard> floodagateList = Enemy.MonsterZone.Where(c => c != null && c.Data != null && !currentDestroyCardList.Contains(c)
            && c.IsFloodgate() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
        if (floodagateList.Count > 0) resultList.AddRange(floodagateList);

        List<ClientCard> problemEnemySpellList = Enemy.SpellZone.Where(c => c != null && c.Data != null && !resultList.Contains(c) && !currentDestroyCardList.Contains(c)
            && c.IsFloodgate() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).ToList();
        if (problemEnemySpellList.Count > 0) resultList.AddRange(problemEnemySpellList);

        List<ClientCard> dangerList = Enemy.MonsterZone.Where(c => c != null && c.Data != null && !resultList.Contains(c) && !currentDestroyCardList.Contains(c)
            && c.IsMonsterDangerous() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
        if (dangerList.Count > 0
            && (Duel.Player == 0 || (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2))) resultList.AddRange(dangerList);

        List<ClientCard> invincibleList = Enemy.MonsterZone.Where(c => c != null && c.Data != null && !resultList.Contains(c) && !currentDestroyCardList.Contains(c)
            && c.IsMonsterInvincible() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
        if (invincibleList.Count > 0) resultList.AddRange(invincibleList);

        List<ClientCard> enemyMonsters = Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c)).OrderByDescending(card => card.Attack).ToList();
        foreach (ClientCard target in enemyMonsters)
        {
            if ((target.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz)
                    || (target.HasType(CardType.Link) && target.LinkCount >= 2))
                && !resultList.Contains(target) && CheckCanBeTargeted(target, canBeTarget, selfType))
            {
                resultList.Add(target);
            }
        }

        List<ClientCard> spells = Enemy.GetSpells().Where(c => c.IsFaceup() && !currentDestroyCardList.Contains(c)
            && c.HasType(CardType.Equip | CardType.Pendulum | CardType.Field | CardType.Continuous) && CheckCanBeTargeted(c, canBeTarget, selfType)
            && !NotToDestroySpellTrap.Contains(c.Id)).ToList();
        if (spells.Count > 0 && !ignoreSpells) resultList.AddRange(spells);

        return resultList;
    }

    /// <summary>
    /// Baronne ① destroy order. Same ranking as Apophis / Swordsoul GetNormalEnemyTargetList.
    /// </summary>
    public List<ClientCard> GetNormalEnemyTargetList(bool canBeTarget = true, bool ignoreCurrentDestroy = true, CardType selfType = 0)
    {
        List<ClientCard> targetList = GetProblematicEnemyCardList(canBeTarget, false, selfType);
        List<ClientCard> enemyMonster = Enemy.GetMonsters().Where(card => card != null && card.IsFaceup() && !targetList.Contains(card)
            && (!ignoreCurrentDestroy || !currentNegateCardList.Contains(card))
            && !currentDestroyCardList.Contains(card)).ToList();
        enemyMonster.Sort(CardContainer.CompareCardAttack);
        enemyMonster.Reverse();
        targetList.AddRange(enemyMonster);
        targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card =>
            card != null && (!ignoreCurrentDestroy || !currentNegateCardList.Contains(card))
            && !currentDestroyCardList.Contains(card)
            && enemyPlaceThisTurn.Contains(card) && card.IsFacedown()).ToList()));
        targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card =>
            card != null && (!ignoreCurrentDestroy || !currentNegateCardList.Contains(card))
            && !currentDestroyCardList.Contains(card)
            && !enemyPlaceThisTurn.Contains(card) && card.IsFacedown()).ToList()));
        targetList.AddRange(Util.ShuffleList(Enemy.GetMonsters().Where(card => card != null && card.IsFacedown()
            && (!ignoreCurrentDestroy || !currentNegateCardList.Contains(card))
            && !currentDestroyCardList.Contains(card)).ToList()));
        return targetList;
    }

    public List<ClientCard> GetMonsterListForTargetNegate(bool canBeTarget = false, CardType selfType = 0)
    {
        // Match Ryzeal / Albaz / Apophis: only pre-negate floodgates, or monsters currently chaining.
        // Do not Veiler every face-up Effect monster (e.g. freshly summoned Yellow).
        List<ClientCard> resultList = new List<ClientCard>();
        if (CheckWhetherNegated())
            return resultList;

        ClientCard target = Enemy.MonsterZone.FirstOrDefault(card => card != null && card.Data != null
                && card.IsMonsterShouldBeDisabledBeforeItUseEffect() && card.IsFaceup() && !card.IsShouldNotBeTarget()
                && CheckCanBeTargeted(card, canBeTarget, selfType)
                && !IsAlreadyMarkedNegate(card));
        if (target != null)
            resultList.Add(target);

        foreach (ClientCard chainingCard in Duel.CurrentChain)
        {
            if (chainingCard == null || chainingCard.Controller != 1) continue;
            if (chainingCard.Location != CardLocation.MonsterZone || chainingCard.IsDisabled()) continue;
            if (!CheckCanBeTargeted(chainingCard, canBeTarget, selfType)) continue;
            if (IsAlreadyMarkedNegate(chainingCard)) continue;
            if (chainingCard.HasPosition(CardPosition.Defence) && DefaultCheckWhetherNumber41IsActive()) continue;
            if (!CheckCardShouldNegate(chainingCard)) continue;
            resultList.Add(chainingCard);
        }

        return resultList;
    }

    public bool IsAlreadyMarkedNegate(ClientCard card)
    {
        if (card == null) return false;
        if (preferNegateCard != null)
        {
            if (preferNegateCard == card) return true;
            if (preferNegateCard.Id == card.Id && preferNegateCard.Controller == card.Controller
                && preferNegateCard.Location == card.Location && preferNegateCard.Sequence == card.Sequence)
                return true;
        }
        foreach (ClientCard marked in currentNegateCardList)
        {
            if (marked == null) continue;
            if (marked == card) return true;
            if (marked.Id == card.Id && marked.Controller == card.Controller
                && marked.Location == card.Location && marked.Sequence == card.Sequence)
                return true;
        }
        return false;
    }

    public bool ShouldSkipAncientFishDestroy(ClientCard card)
    {
        if (card == null) return true;
        if (card.IsDisabled()) return true;
        if (IsAlreadyMarkedNegate(card)) return true;
        if (currentDestroyCardList.Contains(card)) return true;
        if (redFieldPendingNegateTarget != null)
        {
            if (redFieldPendingNegateTarget == card) return true;
            if (redFieldPendingNegateTarget.Id == card.Id
                && redFieldPendingNegateTarget.Controller == card.Controller
                && redFieldPendingNegateTarget.Location == card.Location
                && redFieldPendingNegateTarget.Sequence == card.Sequence)
                return true;
        }
        return false;
    }

    public List<ClientCard> GetAncientFishDestroyTargets()
    {
        List<ClientCard> result = new List<ClientCard>();
        List<ClientCard> problems = GetProblematicEnemyCardList(true, false, 0);
        foreach (ClientCard card in problems)
        {
            if (ShouldSkipAncientFishDestroy(card)) continue;
            result.Add(card);
        }
        return result;
    }

    /// <summary>
    /// Same as Apophis swamp: only opponent cards that are face-up on the field on the current chain.
    /// Hand activations (Maxx C, etc.) cannot be hit by Red Field ② (NegateAnyFilter / LOCATION_ONFIELD).
    /// </summary>
    public bool EnemyHasFaceupCardOnChain()
    {
        if (Duel.CurrentChain == null || Duel.CurrentChain.Count == 0) return false;
        foreach (ClientCard card in Duel.CurrentChain)
        {
            if (card == null || card.Controller != 1) continue;
            if (!card.IsOnField() || !card.IsFaceup()) continue;
            if (!CheckCardShouldNegate(card)) continue;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Decide whether Red Field ② should spend the negate.
    /// Chain face-up on-field cards first (Apophis swamp);
    /// sitting floodgate / dangerous / invincible / continuous S/T via GetProblematicEnemyCardList.
    /// Generic sitting Extra (e.g. freshly summoned enemy White 7) is not enough — wait for their activation on chain
    /// (Crystal Wing / Baronne / Red Field can answer then). Do not burn Red Field on summon alone.
    /// </summary>
    public bool EnemyHasWorthNegate()
    {
        if (EnemyHasFaceupCardOnChain())
            return true;
        List<ClientCard> problems = GetProblematicEnemyCardList(false, false, CardType.Monster | CardType.Spell | CardType.Trap);
        foreach (ClientCard card in problems)
        {
            if (card == null || !card.IsFaceup()) continue;
            if (!CheckCardShouldNegate(card)) continue;
            bool serious = card.IsFloodgate() || card.IsMonsterDangerous() || card.IsMonsterInvincible()
                || (card.IsSpell() || card.IsTrap());
            bool onlyGenericExtra = card.IsMonster()
                && (card.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz)
                    || (card.HasType(CardType.Link) && card.LinkCount >= 2))
                && !serious;
            // Sitting Extra without floodgate: wait for the activation chain (Apophis-style).
            if (onlyGenericExtra)
                continue;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Red Field disable pick order: chain (newest first), then problematic, then other face-up candidates.
    /// </summary>
    public List<ClientCard> GetRedFieldDisableOrder(IList<ClientCard> cards)
    {
        List<ClientCard> picked = new List<ClientCard>();
        if (Duel.CurrentChain != null)
        {
            for (int i = Duel.CurrentChain.Count - 1; i >= 0; i--)
            {
                ClientCard chainCard = Duel.CurrentChain[i];
                if (chainCard == null || chainCard.Controller != 1) continue;
                if (!chainCard.IsOnField() || !chainCard.IsFaceup()) continue;
                if (!cards.Contains(chainCard) || picked.Contains(chainCard)) continue;
                if (!CheckCardShouldNegate(chainCard)) continue;
                picked.Add(chainCard);
            }
        }
        List<ClientCard> problems = GetProblematicEnemyCardList(false, false, CardType.Monster | CardType.Spell | CardType.Trap);
        foreach (ClientCard card in problems)
        {
            if (card != null && cards.Contains(card) && !picked.Contains(card) && CheckCardShouldNegate(card))
                picked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.IsFaceup() && card.Controller == 1 && !picked.Contains(card)
                && CheckCardShouldNegate(card))
                picked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.IsFaceup() && !picked.Contains(card))
                picked.Add(card);
        }
        return picked;
    }

    public void SetRedFieldPendingNegate()
    {
        List<ClientCard> negateCandidates = new List<ClientCard>();
        foreach (ClientCard monster in Enemy.GetMonsters())
        {
            if (monster != null && monster.IsFaceup())
                negateCandidates.Add(monster);
        }
        foreach (ClientCard spell in Enemy.GetSpells())
        {
            if (spell != null && spell.IsFaceup())
                negateCandidates.Add(spell);
        }
        List<ClientCard> negateOrder = GetRedFieldDisableOrder(negateCandidates);
        if (negateOrder.Count > 0)
        {
            redFieldPendingNegateTarget = negateOrder[0];
            ElfnoteLog("Red Field pending negate " + CardStr(redFieldPendingNegateTarget));
        }
    }
}
