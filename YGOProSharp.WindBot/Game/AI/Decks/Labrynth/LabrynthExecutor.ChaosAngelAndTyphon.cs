namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    public bool ChaosAngelSpSummonWith2Monster()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra, false)) return false;

        List<ClientCard> level2MonsterList = new List<ClientCard>();
        List<ClientCard> level4MonsterList = new List<ClientCard>();
        List<ClientCard> level6MonsterList = new List<ClientCard>();
        List<ClientCard> level8MonsterList = new List<ClientCard>();
        foreach (ClientCard monster in Bot.GetMonsters())
        {
            if (monster.IsFaceup() && !monster.HasType(CardType.Xyz | CardType.Link) && monster.HasAttribute(CardAttribute.Light | CardAttribute.Dark))
            {
                if (monster.Level == 2) level2MonsterList.Add(monster);
                if (monster.Level == 4) level4MonsterList.Add(monster);
                if (monster.Level == 6) level6MonsterList.Add(monster);
                if (monster.Level == 8) level8MonsterList.Add(monster);
            }
        }
        level2MonsterList.Sort(CompareUsableAttack);
        level4MonsterList.Sort(CompareUsableAttack);
        level6MonsterList.Sort(CompareUsableAttack);
        level8MonsterList.Sort(CompareUsableAttack);
        bool checkFlag = GetProblematicEnemyCardList(true, selfType: CardType.Monster).Count() > 0 && !CheckWhetherNegated(true, true, CardType.Monster);
        ClientCard BestEnemyMonster = Util.GetBestEnemyMonster();
        if (BestEnemyMonster != null && Util.GetBestPower(Bot, true) <= Util.GetBestPower(Enemy))
        {
            checkFlag |= Util.GetBestPower(Enemy) <= 3500;
            checkFlag |= !BestEnemyMonster.IsShouldNotBeTarget() && !BestEnemyMonster.IsShouldNotBeMonsterTarget();
        }
        // 4+6
        if (level4MonsterList.Count() > 0 && level6MonsterList.Count() > 0)
        {
            List<ClientCard> materials = new List<ClientCard>{level4MonsterList[0], level6MonsterList[0]};
            bool summonFlag = checkFlag;
            if (Enemy.GetMonsterCount() == 0 && Duel.Phase < DuelPhase.Main2)
                summonFlag |= GetBotCurrentTotalAttack() < Enemy.LifePoints && GetBotCurrentTotalAttack(materials) + 3500 >= Enemy.LifePoints;
            if (summonFlag)
            {
                AI.SelectMaterials(materials);
                return true;
            }
        }
        // 2+8
        if (level2MonsterList.Count() > 0 && level8MonsterList.Count() > 0)
        {
            foreach (ClientCard level2 in level2MonsterList)
            {
                foreach (ClientCard level8 in level8MonsterList)
                {
                    List<ClientCard> materials = new List<ClientCard>{level2, level8};
                    if (checkFlag && !(level8.IsCode(CardId.LovelyLabrynthOfTheSilverCastle) && !level8.IsDisabled() && Bot.HasInSpellZoneOrInGraveyard(CardId.BigWelcomeLabrynth)))
                    {
                        AI.SelectMaterials(materials);
                        return true;
                    }
                    if (Enemy.GetMonsterCount() == 0 && GetMaterialAttack(materials) < 3500 && Duel.Phase < DuelPhase.Main2)
                    {
                        if (GetBotCurrentTotalAttack() < Enemy.LifePoints && GetBotCurrentTotalAttack(materials) + 3500 >= Enemy.LifePoints)
                        {
                            AI.SelectMaterials(materials);
                            return true;
                        }
                    }
                }
            }
        }
        return false;
    }

    public bool ChaosAngelSpSummonWith3Monster()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra, false)) return false;

        List<ClientCard> level2MonsterList = new List<ClientCard>();
        List<ClientCard> level4MonsterList = new List<ClientCard>();
        foreach (ClientCard monster in Bot.GetMonsters())
        {
            if (monster.IsFaceup() && !monster.HasType(CardType.Xyz | CardType.Link) && monster.HasAttribute(CardAttribute.Light | CardAttribute.Dark))
            {
                if (monster.Level == 2) level2MonsterList.Add(monster);
                if (monster.Level == 4) level4MonsterList.Add(monster);
            }
        }
        level2MonsterList.Sort(CompareUsableAttack);
        level4MonsterList.Sort(CompareUsableAttack);
        bool checkFlag = GetProblematicEnemyCardList(true, selfType: CardType.Monster).Count() > 0 && !CheckWhetherNegated(true, true, CardType.Monster);
        ClientCard BestEnemyMonster = Util.GetBestEnemyMonster();
        if (BestEnemyMonster != null && Util.GetBestPower(Bot, true) <= Util.GetBestPower(Enemy))
        {
            checkFlag |= Util.GetBestPower(Enemy) <= 3500;
            checkFlag |= !BestEnemyMonster.IsShouldNotBeTarget() && !BestEnemyMonster.IsShouldNotBeMonsterTarget();
        }
        // 2+4+4
        if (level2MonsterList.Count() >= 1 && level4MonsterList.Count() >= 2)
        {
            foreach (ClientCard level2 in level2MonsterList)
            {
                for (int level4Index1 = 0; level4Index1 < level4MonsterList.Count() - 1; ++level4Index1)
                {
                    ClientCard level41 = level4MonsterList[level4Index1];
                    for (int level4Index2 = level4Index1 + 1; level4Index2 < level4MonsterList.Count(); ++level4Index2)
                    {
                        ClientCard level42 = level4MonsterList[level4Index2];
                        List<ClientCard> materials = new List<ClientCard> { level2, level41, level42 };
                        bool summonFlag = checkFlag;
                        if (Enemy.GetMonsterCount() == 0 && Duel.Phase < DuelPhase.Main2)
                            summonFlag |= GetBotCurrentTotalAttack() < Enemy.LifePoints && GetBotCurrentTotalAttack(materials) + 3500 >= Enemy.LifePoints;
                        if (summonFlag)
                        {
                            AI.SelectMaterials(materials);
                            return true;
                        }
                    }
                }
            }
        }
        return false;
    }

    public bool ChaosAngelActivate()
    {
        List<ClientCard> targetList = GetNormalEnemyTargetList(true, true, CardType.Monster);
        if (targetList.Count() > 0)
        {
            AI.SelectCard(targetList);
            currentDestroyCardList.Add(targetList[0]);
            return true;
        }

        return false;
    }

    public bool SummonForTYPHONCheck()
    {
        if (!Bot.HasInExtra(CardId.SuperStarslayerTYPHON) || Bot.GetMonsters().Any(card => card.IsFaceup())) return false;
        if (enemySpSummonFromExLastTurn < 2 && enemySpSummonFromExThisTurn < 2) return false;
        if (Card.Level > 4) return false;

        int currentAttack = 0;
        YGOProSharp.Core.Cards.NamedCard cardData = CardDatabase.Get(Card.Id);
        if (cardData != null) currentAttack = cardData.Attack;
        List<ClientCard> summonList = Bot.Hand.Where(card => card.IsMonster() && card.Level <= 4).ToList();
        foreach (ClientCard checkCard in summonList)
        {
            cardData = CardDatabase.Get(checkCard.Id);
            if (cardData != null && cardData.Attack < currentAttack) return false;
        }

        return true;
    }

    public bool SuperStarslayerTYPHONSpSummon()
    {
        ClientCard material = Bot.GetMonsters().Where(card => card.IsFaceup()).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (material == null || (material.Attack >= 2900 && material.Owner == 0)) return false;

        bool checkFlag = GetProblematicEnemyMonster(material.Attack) != null;
        checkFlag |= material.Level <= 4;
        checkFlag &= !(material.HasType(CardType.Link) && Duel.Phase >= DuelPhase.Main2);
        if (checkFlag)
        {
            Logger.DebugWriteLine("*** TYPHON select: " + material.Name ?? "UnkonwCard");
            AI.SelectMaterials(material);
            return true;
        }

        return false;
    }

    public bool SuperStarslayerTYPHONActivate()
    {
        if (CheckWhetherNegated()) return false;
        List<ClientCard> targetList = new List<ClientCard>();
        targetList.AddRange(Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c) &&
            c.IsFloodgate() && c.IsFaceup()).OrderByDescending(card => card.Attack));
        targetList.AddRange(Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c) &&
            c.IsMonsterDangerous() && c.IsFaceup()).OrderByDescending(card => card.Attack));
        targetList.AddRange(Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c) &&
            c.IsMonsterInvincible() && c.IsFaceup()).OrderByDescending(card => card.Attack));
        targetList.AddRange(Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c) &&
            c.GetDefensePower() >= Util.GetBestAttack(Bot) && c.IsAttack()).OrderByDescending(card => card.Attack));
        if (Duel.Phase >= DuelPhase.Main2)
            targetList.AddRange(Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c) &&
            c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link | CardType.SpSummon)).OrderByDescending(card => card.Attack));

        if (targetList.Count() > 0)
        {
            targetList.AddRange(Enemy.GetMonsters().Where(card => card.IsFaceup() && !targetList.Contains(card)).OrderByDescending(card => card.Attack));
            targetList.AddRange(Util.ShuffleList(Enemy.GetMonsters().Where(card => card.IsFacedown() && !targetList.Contains(card)).ToList()));
            targetList.AddRange(Util.ShuffleList(Bot.GetMonsters().Where(card => card.IsFacedown() && !targetList.Contains(card)).ToList()));
            targetList.AddRange(Bot.GetMonsters().Where(card => card.IsFaceup() && !targetList.Contains(card)).OrderBy(card => card.Attack));
            AI.SelectCard(Card.Overlays);
            Logger.DebugWriteLine("TYPHON first target: " + targetList[0]?.Name ?? "UNKNOWN");
            AI.SelectNextCard(targetList);
            return true;
        }

        return false;
    }
}
