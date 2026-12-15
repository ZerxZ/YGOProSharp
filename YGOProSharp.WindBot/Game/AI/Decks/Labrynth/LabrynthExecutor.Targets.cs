namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    public ClientCard GetProblematicEnemyMonster(int attack = 0, bool canBeTarget = false, bool ignoreCurrentDestroy = false, CardType selfType = 0)
    {
        List<ClientCard> floodagateList = Enemy.GetMonsters().Where(c => c?.Data != null &&
            c.IsFloodgate() && c.IsFaceup()
            && CheckCanBeTargeted(c, canBeTarget, selfType)
            && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))).OrderByDescending(card => card.Attack).ToList();
        if (floodagateList.Count() > 0) return floodagateList[0];

        List<ClientCard> dangerList = Enemy.MonsterZone.Where(c => c?.Data != null &&
            c.IsMonsterDangerous() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)
            && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))).OrderByDescending(card => card.Attack).ToList();
        if (dangerList.Count() > 0) return dangerList[0];

        List<ClientCard> invincibleList = Enemy.MonsterZone.Where(c => c?.Data != null &&
            c.IsMonsterInvincible() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)
            && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))).OrderByDescending(card => card.Attack).ToList();
        if (invincibleList.Count() > 0) return invincibleList[0];

        List<ClientCard> equippedList = Enemy.MonsterZone.Where(c => c?.Data != null &&
            c.EquipCards.Count() > 0 && CheckCanBeTargeted(c, canBeTarget, selfType)
            && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))).OrderByDescending(card => card.Attack).ToList();
        if (equippedList.Count() > 0) return equippedList[0];

        List<ClientCard> enemyMonsters = Enemy.GetMonsters().OrderByDescending(card => card.Attack).ToList();
        if (enemyMonsters.Count() > 0)
        {
            foreach (ClientCard target in enemyMonsters)
            {
                if ((target.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz)
                        || (target.HasType(CardType.Link) && target.LinkCount >= 2))
                    && CheckCanBeTargeted(target, canBeTarget, selfType) && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(target))
                ) return target;
            }
        }

        if (attack >= 0)
        {
            if (attack == 0)
                attack = Util.GetBestAttack(Bot);
            List<ClientCard> betterList = Enemy.MonsterZone.GetMonsters()
                .Where(card => card.GetDefensePower() >= attack && card.GetDefensePower() > 0 && card.IsAttack() && CheckCanBeTargeted(card, canBeTarget, selfType)
                && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card))).OrderByDescending(card => card.Attack).ToList();
            if (betterList.Count() > 0) return betterList[0];
        }
        return null;
    }

    public List<ClientCard> GetProblematicEnemyCardList(bool canBeTarget = false, bool ignoreSpells = false, CardType selfType = 0)
    {
        List<ClientCard> resultList = new List<ClientCard>();

        List<ClientCard> floodagateList = Enemy.MonsterZone.Where(c => c?.Data != null && !currentDestroyCardList.Contains(c)
            && c.IsFloodgate() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
        if (floodagateList.Count() > 0) resultList.AddRange(floodagateList);

        List<ClientCard> problemEnemySpellList = Enemy.SpellZone.Where(c => c?.Data != null && !resultList.Contains(c) && !currentDestroyCardList.Contains(c)
            && c.IsFloodgate() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).ToList();
        if (problemEnemySpellList.Count() > 0) resultList.AddRange(Util.ShuffleList(problemEnemySpellList));

        List<ClientCard> dangerList = Enemy.MonsterZone.Where(c => c?.Data != null && !resultList.Contains(c) && !currentDestroyCardList.Contains(c)
            && c.IsMonsterDangerous() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
        if (dangerList.Count() > 0
            && (Duel.Player == 0 || (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2))) resultList.AddRange(dangerList);

        List<ClientCard> invincibleList = Enemy.MonsterZone.Where(c => c?.Data != null && !resultList.Contains(c) && !currentDestroyCardList.Contains(c)
            && c.IsMonsterInvincible() && c.IsFaceup() && CheckCanBeTargeted(c, canBeTarget, selfType)).OrderByDescending(card => card.Attack).ToList();
        if (invincibleList.Count() > 0) resultList.AddRange(invincibleList);

        List<ClientCard> enemyMonsters = Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c)).OrderByDescending(card => card.Attack).ToList();
        if (enemyMonsters.Count() > 0)
        {
            foreach(ClientCard target in enemyMonsters)
            {
                if ( (target.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz)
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
        if (spells.Count() > 0 && !ignoreSpells) resultList.AddRange(Util.ShuffleList(spells));

        return resultList;
    }

    public ClientCard GetBestEnemyMonster(bool onlyFaceup = false, bool canBeTarget = false, bool ignoreCurrentDestroy = false, CardType selfType = 0)
    {
        ClientCard card = GetProblematicEnemyMonster(0, canBeTarget, ignoreCurrentDestroy, selfType);
        if (card != null)
            return card;

        card = Enemy.MonsterZone.Where(c => c?.Data != null && c.HasType(CardType.Monster) && c.IsFaceup()
            && CheckCanBeTargeted(c, canBeTarget, selfType) && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(c)))
            .OrderByDescending(c => c.Attack).FirstOrDefault();
        if (card != null)
            return card;

        List<ClientCard> monsters = Enemy.GetMonsters().Where(c => CheckCanBeTargeted(c, canBeTarget, selfType)
            && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))).ToList();

        if (monsters.Count() > 0 && !onlyFaceup)
            return Util.ShuffleList(monsters)[0];

        return null;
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

    public int GetEmptyMainMonsterZoneCount()
    {
        int remainCount = 0;
        for (int idx = 0; idx < 5; ++idx)
        {
            if (Bot.MonsterZone[idx] == null) remainCount++;
        }
        return remainCount;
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
            (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card)) && enemySetThisTurn.Contains(card)).ToList()));
        targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card =>
            (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card)) && !enemySetThisTurn.Contains(card)).ToList()));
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
                && !currentNegateMonsterList.Contains(card));
        if (target != null)
        {
            resultList.Add(target);
        }

        // negate monster effect on the field
        foreach (ClientCard chainingCard in Duel.CurrentChain)
        {
            if (chainingCard.Location == CardLocation.MonsterZone && chainingCard.Controller == 1 && !chainingCard.IsDisabled()
            && CheckCanBeTargeted(chainingCard, canBeTarget, selfType) && !currentNegateMonsterList.Contains(chainingCard))
            {
                resultList.Add(chainingCard);
            }
        }

        return resultList;
    }

    public int GetMaterialAttack(List<ClientCard> materials)
    {
        if (Util.IsTurn1OrMain2()) return 0;
        int result = 0;
        foreach (ClientCard material in materials)
        {
            if (material.IsAttack() || !summonThisTurn.Contains(material)) result += material.Attack;
        }
        return result;
    }

    public int GetBotCurrentTotalAttack(List<ClientCard> exceptList = null)
    {
        if (Util.IsTurn1OrMain2()) return 0;
        int result = 0;
        foreach (ClientCard monster in Bot.GetMonsters())
        {
            if (exceptList != null && exceptList.Contains(monster)) continue;
            if (monster.IsAttack() || !summonThisTurn.Contains(monster)) result += monster.Attack;
        }
        return result;
    }

    public List<ClientCard> GetCanBeUsedForLinkMaterial(bool useAdvancedMonster = false, Func<ClientCard, bool> exceptRule = null)
    {
        List<ClientCard> materialList = Bot.GetMonsters().Where(card => {
            if (card.IsFacedown() || (exceptRule != null && exceptRule(card))) return false;
            if (card.IsCode(CardId.MuckrakerFromTheUnderworld) && summonThisTurn.Contains(card)) return false;
            if (card.IsCode(CardId.LovelyLabrynthOfTheSilverCastle) && !card.IsDisabled() && Bot.HasInSpellZoneOrInGraveyard(CardId.BigWelcomeLabrynth)) return false;
            if ((card.IsCode(CardId.ChaosAngel) || card.IsCode(CardId.LadyLabrynthOfTheSilverCastle))
                && !useAdvancedMonster && (card.IsAttack() || !summonThisTurn.Contains(card))) return false;

            return true;
        }).ToList();
        materialList.Sort(CompareUsableAttack);
        return materialList;
    }

    public bool CheckCanDirectAttack()
    {
        return Enemy.GetMonsterCount() == 0 && !activatedCardIdList.Contains(CardId.SPLittleKnight) && Duel.Turn > 1 && Duel.Player == 0 && Duel.Phase < DuelPhase.Main2;
    }
}
