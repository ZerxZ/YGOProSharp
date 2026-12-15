namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    public ClientCard GetProblematicEnemyMonster(int attack = 0, bool canBeTarget = false, bool ignoreCurrentDestroy = true, CardType selfType = 0)
    {
        ClientCard floodagateCard = Enemy.GetMonsters().Where(c => c?.Data != null && (!ignoreCurrentDestroy || !currentNegateCardList.Contains(c))
            && c.IsFloodgate() && c.IsFaceup()
            && CheckCanBeTargeted(c, canBeTarget, selfType)
            && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (floodagateCard != null) return floodagateCard;

        ClientCard dangerCard = Enemy.MonsterZone.Where(c => c?.Data != null && (!ignoreCurrentDestroy || !currentNegateCardList.Contains(c))
            && c.IsMonsterDangerous() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)
            && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (dangerCard != null) return dangerCard;

        ClientCard invincibleCard = Enemy.MonsterZone.Where(c => c?.Data != null && (!ignoreCurrentDestroy || !currentNegateCardList.Contains(c))
            && c.IsMonsterInvincible() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)
            && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (invincibleCard != null) return invincibleCard;

        ClientCard equippedCard = Enemy.MonsterZone.Where(c => c?.Data != null && (!ignoreCurrentDestroy || !currentNegateCardList.Contains(c))
            && c.EquipCards.Count > 0 && CheckCanBeTargeted(c, canBeTarget, selfType)
            && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (equippedCard != null) return equippedCard;

        ClientCard enemyExtraMonster = Enemy.MonsterZone.Where(c => c != null && (!ignoreCurrentDestroy || !currentNegateCardList.Contains(c))
            && (c.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz) || (c.HasType(CardType.Link) && c.LinkCount >= 2))
            && CheckCanBeTargeted(c, canBeTarget, selfType) && CheckShouldNotIgnore(c)).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (enemyExtraMonster != null) return enemyExtraMonster;

        ClientCard activatingAlbaz = Enemy.MonsterZone.FirstOrDefault(c => c != null && c.IsCode(68468459) && !c.IsDisabled()
            && !currentNegateCardList.Contains(c) && Duel.CurrentChain.Contains(c));
        if (activatingAlbaz != null) return activatingAlbaz;

        if (attack >= 0)
        {
            if (attack == 0)
                attack = GetBotBestPower();
            ClientCard betterCard = Enemy.MonsterZone.Where(card => card != null
                && card.GetDefensePower() >= attack && card.GetDefensePower() > 0 && card.IsAttack() && CheckCanBeTargeted(card, canBeTarget, selfType)
                && (!ignoreCurrentDestroy || !currentNegateCardList.Contains(card))).OrderByDescending(card => card.Attack).FirstOrDefault();
            if (betterCard != null) return betterCard;
        }
        return null;
    }

    public bool CheckShouldNotIgnore(ClientCard cards, bool ignore = false)
    {
        return !ignore || (!currentNegateCardList.Contains(cards) && !currentNegateCardList.Contains(cards));
    }

    public List<ClientCard> GetProblematicEnemyCardList(bool canBeTarget = false, bool ignoreSpells = false, CardType selfType = 0)
    {
        List<ClientCard> resultList = new List<ClientCard>();

        List<ClientCard> floodagateList = Enemy.MonsterZone.Where(c => c?.Data != null && !currentNegateCardList.Contains(c)
            && c.IsFloodgate() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
        if (floodagateList.Count > 0) resultList.AddRange(floodagateList);

        List<ClientCard> problemEnemySpellList = Enemy.SpellZone.Where(c => c?.Data != null && !resultList.Contains(c) && !currentNegateCardList.Contains(c)
            && c.IsFloodgate() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).ToList();
        if (problemEnemySpellList.Count > 0) resultList.AddRange(Util.ShuffleList(problemEnemySpellList));

        List<ClientCard> dangerList = Enemy.MonsterZone.Where(c => c?.Data != null && !resultList.Contains(c) && !currentNegateCardList.Contains(c)
            && c.IsMonsterDangerous() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
        if (dangerList.Count > 0
            && (Duel.Player == 0 || (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2))) resultList.AddRange(dangerList);

        List<ClientCard> invincibleList = Enemy.MonsterZone.Where(c => c?.Data != null && !resultList.Contains(c) && !currentNegateCardList.Contains(c)
            && c.IsMonsterInvincible() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
        if (invincibleList.Count > 0) resultList.AddRange(invincibleList);

        List<ClientCard> enemyMonsters = Enemy.GetMonsters().Where(c => !currentNegateCardList.Contains(c)).OrderByDescending(card => card.Attack).ToList();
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

        List<ClientCard> spells = Enemy.GetSpells().Where(c => c.IsFaceup() && !currentNegateCardList.Contains(c)
            && c.HasType(CardType.Equip | CardType.Pendulum | CardType.Field | CardType.Continuous) && CheckCanBeTargeted(c, canBeTarget, selfType)).ToList();
        if (spells.Count > 0 && !ignoreSpells) resultList.AddRange(Util.ShuffleList(spells));

        return resultList;
    }

    public List<ClientCard> GetNormalEnemyTargetList(bool canBeTarget = true, bool ignoreCurrentDestroy = true, CardType selfType = 0, bool forNegate = false)
    {
        List<ClientCard> targetList = GetProblematicEnemyCardList(canBeTarget, selfType: selfType);
        List<ClientCard> enemyMonster = Enemy.GetMonsters().Where(card => card.IsFaceup() && !targetList.Contains(card)
            && (!ignoreCurrentDestroy || !currentNegateCardList.Contains(card))
            && (!forNegate || (!card.IsDisabled() && card.HasType(CardType.Effect)))
            ).ToList();
        enemyMonster.Sort(CardContainer.CompareCardAttack);
        enemyMonster.Reverse();
        targetList.AddRange(enemyMonster);
        targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card =>
            (!ignoreCurrentDestroy || !currentNegateCardList.Contains(card)) && enemyPlaceThisTurn.Contains(card) && card.IsFacedown()).ToList()));
        targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card =>
            (!ignoreCurrentDestroy || !currentNegateCardList.Contains(card)) && !enemyPlaceThisTurn.Contains(card) && card.IsFacedown()).ToList()));
        targetList.AddRange(Util.ShuffleList(Enemy.GetMonsters().Where(card => card.IsFacedown()
            && (!ignoreCurrentDestroy || !currentNegateCardList.Contains(card))
            && (!forNegate || (!card.IsDisabled() && card.HasType(CardType.Effect) && card.IsFaceup()))
            ).ToList()));

        return targetList;
    }

    public List<ClientCard> GetNormalEnemySpellTargetList(bool canBeTarget = true, bool ignoreCurrentDestroy = true, CardType selfType = 0, bool forNegate = false)
    {
        List<ClientCard> targetList = GetNormalEnemyTargetList(canBeTarget, ignoreCurrentDestroy, selfType, forNegate);
        return targetList.Where(card => card.HasType(CardType.Spell | CardType.Trap) || card.Location == CardLocation.SpellZone).ToList();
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
                if (chainingCard.HasPosition(CardPosition.Defence) && DefaultCheckWhetherNumber41IsActive()) continue;
                resultList.Add(chainingCard);
            }
        }

        return resultList;
    }
}
