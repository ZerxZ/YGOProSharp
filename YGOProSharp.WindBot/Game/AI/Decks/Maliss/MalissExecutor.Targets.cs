namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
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

    public bool CheckCanBeTargeted(ClientCard card, bool canBeTarget, CardType selfType)
        => CanTargetByEffect(card, canBeTarget, selfType);

    public bool CheckShouldNotIgnore(ClientCard cards, bool ignore = false)
    {
        return !ignore || (!currentDestroyCardList.Contains(cards) && !currentNegateCardList.Contains(cards));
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
        if (dangerList.Count > 0 && (Duel.Player == 0 || (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2))) resultList.AddRange(dangerList);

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
                    && !resultList.Contains(target) && CheckCanBeTargeted(target, canBeTarget, selfType))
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
        targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card => (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card)) && enemyPlaceThisTurn.Contains(card)).ToList()));
        targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card => (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card)) && !enemyPlaceThisTurn.Contains(card)).ToList()));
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

        ClientCard target = Enemy.MonsterZone.FirstOrDefault(card => card?.Data != null
                && card.IsMonsterShouldBeDisabledBeforeItUseEffect() && card.IsFaceup() && !card.IsShouldNotBeTarget()
                && CheckCanBeTargeted(card, canBeTarget, selfType)
                && !currentNegateCardList.Contains(card));
        if (target != null)
        {
            resultList.Add(target);
        }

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

    public ClientCard GetBestEnemyMonster(bool onlyFaceup = false, bool canBeTarget = false)
    {
        ClientCard card = GetProblematicEnemyMonster(0, canBeTarget);
        if (card != null) return card;
        card = Enemy.MonsterZone.GetHighestAttackMonster(canBeTarget);
        if (card != null) return card;
        List<ClientCard> monsters = Enemy.GetMonsters().Where(c => !canBeTarget || !c.IsShouldNotBeTarget()).ToList();
        if (monsters.Count > 0 && !onlyFaceup) return Util.ShuffleList(monsters)[0];
        return null;
    }

    public ClientCard GetBestEnemySpell(bool onlyFaceup = false, bool canBeTarget = false)
    {
        List<ClientCard> problemEnemySpellList = Enemy.SpellZone.Where(c => c?.Data != null
            && c.IsFloodgate() && c.IsFaceup() && (!canBeTarget || !c.IsShouldNotBeTarget())).ToList();
        if (problemEnemySpellList.Count > 0)
        {
            return Util.ShuffleList(problemEnemySpellList)[0];
        }

        List<ClientCard> spells = Enemy.GetSpells().Where(card => !(card.IsFaceup() && card.IsCode(_CardId.EvenlyMatched))).ToList();

        List<ClientCard> faceUpList = spells.Where(ecard => ecard.IsFaceup() && (ecard.HasType(CardType.Continuous) || ecard.HasType(CardType.Field) || ecard.HasType(CardType.Pendulum))).ToList();
        if (faceUpList.Count > 0)
        {
            return Util.ShuffleList(faceUpList)[0];
        }

        if (spells.Count > 0 && !onlyFaceup)
        {
            return Util.ShuffleList(spells)[0];
        }

        return null;
    }

    public ClientCard GetBestEnemyCard(bool onlyFaceup = false, bool canBeTarget = false, bool checkGrave = false)
    {
        ClientCard card = GetBestEnemyMonster(onlyFaceup, canBeTarget);
        if (card != null) return card;

        card = GetBestEnemySpell(onlyFaceup, canBeTarget);
        if (card != null) return card;

        if (checkGrave && Enemy.Graveyard.Count > 0)
        {
            List<ClientCard> graveMonsterList = Enemy.Graveyard.GetMatchingCards(c => c.IsMonster()).ToList();
            if (graveMonsterList.Count > 0)
            {
                graveMonsterList.Sort(CardContainer.CompareCardAttack);
                graveMonsterList.Reverse();
                return graveMonsterList[0];
            }
            return Util.ShuffleList(Enemy.Graveyard.ToList())[0];
        }

        return null;
    }
}
