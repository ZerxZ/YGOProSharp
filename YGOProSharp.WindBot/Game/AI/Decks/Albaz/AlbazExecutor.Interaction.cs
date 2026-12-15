namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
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

    /// <summary>
    /// Check whether'll be negated
    /// </summary>
    /// <param name="isCounter">check whether card itself is disabled.</param>
    public bool CheckWhetherNegated(bool disablecheck = true, bool toFieldCheck = false, CardType type = 0)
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
            if ((toFieldCheck && (((int)type & (int)CardType.Link) == 0)) || Card.IsDefense())
            {
                if (DefaultCheckWhetherNumber41IsActive()) return true;
            }
            if (Enemy.HasInSpellZone(CardId.SkillDrain, true, true)) return true;
        }
        if (disablecheck) return (Card.Location == CardLocation.MonsterZone || Card.Location == CardLocation.SpellZone) && Card.IsDisabled() && Card.IsFaceup();
        return false;
    }

    /// <summary>
    /// Whether spell or trap will be negate. If so, return true.
    /// </summary>
    /// <param name="isCounter">is counter trap</param>
    /// <param name="target">check target</param>
    /// <returns></returns>
    public bool CheckSpellWillBeNegate(bool isCounter = false, ClientCard target = null)
    {
        // target default set
        if (target == null) target = Card;
        // won't negate if not on field
        if (target.Location != CardLocation.SpellZone && target.Location != CardLocation.Hand) return false;

        // negate judge
        if (Enemy.HasInMonstersZone(CardId.NaturalExterio, true) && !isCounter) return true;
        if (target.IsSpell())
        {
            if (Enemy.HasInMonstersZone(CardId.NaturalBeast, true)) return true;
            if (Enemy.HasInSpellZone(CardId.ImperialOrder, true) || Bot.HasInSpellZone(CardId.ImperialOrder, true)) return true;
            if (Enemy.HasInMonstersZone(CardId.SwordsmanLV7, true) || Bot.HasInMonstersZone(CardId.SwordsmanLV7, true)) return true;
        }
        if (target.IsTrap() && (Enemy.HasInSpellZone(CardId.RoyalDecree, true) || Bot.HasInSpellZone(CardId.RoyalDecree, true))) return true;
        if (target.Location == CardLocation.SpellZone && (target.IsSpell() || target.IsTrap()))
        {
            int selfSeq = -1;
            for (int i = 0; i < 5; ++i)
            {
                if (Bot.SpellZone[i] == Card) selfSeq = i;
            }
            if (infiniteImpermanenceList.Contains(selfSeq)) return true;
        }
        // how to get here?
        return false;
    }

    /// <summary>
    /// Check whether last chain card should be disabled.
    /// </summary>
    public bool CheckLastChainShouldNegated()
    {
        ClientCard lastcard = Util.GetLastChainCard();
        if (lastcard == null || lastcard.Controller != 1) return false;
        if (lastcard.IsMonster() && lastcard.HasSetcode(SetcodeTimeLord) && Duel.Phase == DuelPhase.Standby) return false;
        if (notToNegateIdList.Contains(lastcard.Id)) return false;
        if (DefaultCheckWhetherCardIsNegated(lastcard)) return false;
        if (Duel.Turn == 1 && lastcard.IsCode(_CardId.MaxxC)) return false;

        return true;
    }

    /// <summary>
    /// Check whether bot is at advantage.
    /// </summary>
    public bool CheckAtAdvantage()
    {
        if (GetProblematicEnemyMonster() == null && (Duel.Player == 0 || Bot.GetMonsterCount() > 0)) return true;
        return false;
    }

    public bool CheckShouldNoMoreSpSummon()
    {
        if (CheckAtAdvantage() && enemyResolvedEffectIdList.Contains(_CardId.MaxxC) && DefaultCheckWhetherEnemyCanDraw()
            && (Duel.Turn == 1 || Duel.Phase >= DuelPhase.Main2))
        {
            return true;
        }
        return false;
    }

    public bool CheckShouldNoMoreSpSummon(CardLocation loc)
    {
        if (CheckShouldNoMoreSpSummon()) return true;
        if (!DefaultCheckWhetherEnemyCanDraw() || (Duel.Turn > 1 && Duel.Phase < DuelPhase.Main2)) return false;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia) && (loc & CardLocation.Hand) != 0) return true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos) && (loc & (CardLocation.Deck | CardLocation.Extra)) != 0) return true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus) && (loc & (CardLocation.Grave | CardLocation.Removed)) != 0) return true;

        return false;
    }

    public bool CheckWhetherCanSummon()
    {
        return Duel.Player == 0 && Duel.Phase < DuelPhase.End && !summoned;
    }

    /// <summary>
    /// Check whether it should be kept in grave to activate effect.
    /// If should, return true.
    /// </summary>
    /// <param name="c"></param>
    /// <returns></returns>
    public bool CheckWhetherShouldKeepInGrave(ClientCard c)
    {
        if (c.IsCode(CardId.GranguignolTheDuskDragon) && c.Location == CardLocation.Grave) return true;
        if (!c.IsCode(new int[] { CardId.AlbaLenatusTheAbyssDragon, CardId.AlbionTheBrandedDragon, CardId.TitanikladTheAshDragon, CardId.DespianLuluwalilith,
            CardId.SprindTheIrondashDragon}))
        {
            return false;
        }
        return sendToGYThisTurn.Contains(c) && c.Location == CardLocation.Grave;
    }

    public ClientCard GetProblematicEnemyMonster(int attack = 0, bool canBeTarget = false, bool ignoreCurrentDestroy = false, CardType selfType = 0)
    {
        ClientCard floodagateCard = Enemy.GetMonsters().Where(c => c?.Data != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
            && c.IsFloodgate() && c.IsFaceup()
            && CheckCanBeTargeted(c, canBeTarget, selfType)
            && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (floodagateCard != null) return floodagateCard;

        ClientCard dangerCard = Enemy.MonsterZone.Where(c => c?.Data != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
            && c.IsMonsterDangerous() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)
            && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (dangerCard != null) return dangerCard;

        ClientCard invincibleCard = Enemy.MonsterZone.Where(c => c?.Data != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
            && c.IsMonsterInvincible() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)
            && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (invincibleCard != null) return invincibleCard;

        ClientCard equippedCard = Enemy.MonsterZone.Where(c => c?.Data != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
            && c.EquipCards.Count > 0 && CheckCanBeTargeted(c, canBeTarget, selfType)
            && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (equippedCard != null) return equippedCard;

        ClientCard enemyExtraMonster = Enemy.MonsterZone.Where(c => c != null && (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))
            && (c.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz) || (c.HasType(CardType.Link) && c.LinkCount >= 2))
            && CheckCanBeTargeted(c, canBeTarget, selfType) && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (enemyExtraMonster != null) return enemyExtraMonster;

        ClientCard activatingAlbaz = Enemy.MonsterZone.FirstOrDefault(c => c != null && c.IsCode(CardId.FallenOfAlbaz) && !c.IsDisabled()
            && !currentDestroyCardList.Contains(c) && !currentNegateCardList.Contains(c) && Duel.CurrentChain.Contains(c));
        if (activatingAlbaz != null) return activatingAlbaz;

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

    public bool CheckShouldNotIgnore(ClientCard cards, bool ignore = false)
    {
        return !ignore || (!currentDestroyCardList.Contains(cards) && !currentNegateCardList.Contains(cards));
    }

    /// <summary>
    /// check enemy's dangerous card in grave
    /// </summary>
    public List<ClientCard> GetDangerousCardinEnemyGrave(bool onlyMonster = false)
    {
        List<ClientCard> result = Enemy.Graveyard.GetMatchingCards(card =>
            (!onlyMonster || card.IsMonster()) && (card.HasSetcode(SetcodeOrcust) || card.HasSetcode(SetcodePhantom) || card.HasSetcode(SetcodeHorus))).ToList();
        List<int> dangerMonsterIdList = new List<int>{
            99937011, 63542003, 9411399, 28954097, 30680659
        };
        result.AddRange(Enemy.Graveyard.GetMatchingCards(card => dangerMonsterIdList.Contains(card.Id)));
        return result;
    }

    public List<ClientCard> GetProblematicEnemyCardList(bool canBeTarget = false, bool ignoreSpells = false, CardType selfType = 0)
    {
        List<ClientCard> resultList = new List<ClientCard>();

        List<ClientCard> floodagateList = Enemy.MonsterZone.Where(c => c?.Data != null && !currentDestroyCardList.Contains(c)
            && c.IsFloodgate() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
        if (floodagateList.Count > 0) resultList.AddRange(floodagateList);

        List<ClientCard> problemEnemySpellList = Enemy.SpellZone.Where(c => c?.Data != null && !resultList.Contains(c) && !currentDestroyCardList.Contains(c)
            && c.IsFloodgate() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).ToList();
        if (problemEnemySpellList.Count > 0) resultList.AddRange(Util.ShuffleList(problemEnemySpellList));

        List<ClientCard> dangerList = Enemy.MonsterZone.Where(c => c?.Data != null && !resultList.Contains(c) && !currentDestroyCardList.Contains(c)
            && c.IsMonsterDangerous() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
        if (dangerList.Count > 0
            && (Duel.Player == 0 || (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2))) resultList.AddRange(dangerList);

        List<ClientCard> invincibleList = Enemy.MonsterZone.Where(c => c?.Data != null && !resultList.Contains(c) && !currentDestroyCardList.Contains(c)
            && c.IsMonsterInvincible() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
        if (invincibleList.Count > 0) resultList.AddRange(invincibleList);

        List<ClientCard> enemyMonsters = Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c)).OrderByDescending(card => card.Attack).ToList();
        if (enemyMonsters.Count > 0)
        {
            foreach (ClientCard target in enemyMonsters)
            {
                if ((target.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz)
                        || (target.HasType(CardType.Link) && target.LinkCount >= 2))
                    && !resultList.Contains(target) && CheckCanBeTargeted(target, canBeTarget, selfType)
                    )
                {
                    resultList.Add(target);
                }
            }
        }

        List<ClientCard> spells = Enemy.GetSpells().Where(c => c.IsFaceup() && !currentDestroyCardList.Contains(c)
            && c.HasType(CardType.Equip | CardType.Pendulum | CardType.Field | CardType.Continuous) && CheckCanBeTargeted(c, canBeTarget, selfType)
            && !notToDestroySpellTrap.Contains(c.Id)).ToList();
        if (spells.Count > 0 && !ignoreSpells) resultList.AddRange(Util.ShuffleList(spells));

        return resultList;
    }

    public List<ClientCard> GetNormalEnemyTargetList(bool canBeTarget = true, bool ignoreCurrentDestroy = false, CardType selfType = 0)
    {
        List<ClientCard> targetList = GetProblematicEnemyCardList(canBeTarget, selfType: selfType);
        List<ClientCard> enemyMonster = Enemy.GetMonsters().Where(card => card.IsFaceup() && !targetList.Contains(card)
            && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card))).ToList();
        enemyMonster.Sort(CardContainer.CompareCardAttack);
        enemyMonster.Reverse();
        targetList.AddRange(enemyMonster);
        targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card =>
            (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card)) && enemyPlaceThisTurn.Contains(card)).ToList()));
        targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card =>
            (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card)) && !enemyPlaceThisTurn.Contains(card)).ToList()));
        targetList.AddRange(Util.ShuffleList(Enemy.GetMonsters().Where(card => card.IsFacedown() && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card))).ToList()));

        return targetList;
    }

    public List<ClientCard> GetMonsterListForTargetNegate(bool canBeTarget = false, CardType selfType = 0)
    {
        List<ClientCard> resultList = new List<ClientCard>();
        if (CheckWhetherNegated())
        {
            return resultList;
        }

        // negate before used
        ClientCard target = Enemy.MonsterZone.FirstOrDefault(card => card?.Data != null
                && card.IsMonsterShouldBeDisabledBeforeItUseEffect() && card.IsFaceup() && !card.IsShouldNotBeTarget()
                && CheckCanBeTargeted(card, canBeTarget, selfType)
                && !currentNegateCardList.Contains(card));
        if (target != null)
        {
            resultList.Add(target);
        }

        // negate monster effect on the field
        foreach (ClientCard chainingCard in Duel.CurrentChain)
        {
            if (chainingCard.Location == CardLocation.MonsterZone && chainingCard.Controller == 1 && !chainingCard.IsDisabled()
            && CheckCanBeTargeted(chainingCard, canBeTarget, selfType) && !currentNegateCardList.Contains(chainingCard))
            {
                resultList.Add(chainingCard);
            }
        }

        return resultList;
    }
}
