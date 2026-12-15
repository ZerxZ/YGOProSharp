namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    public bool SPLittleKnightSpSummon()
    {
        if (CheckCanDirectAttack())
        {
            // for attack
            List<ClientCard> materialList = SPLittleKnightSelectMaterial();
            if (materialList.Count() >= 2 && GetMaterialAttack(materialList) < 1600)
            {
                AI.SelectMaterials(materialList);
                return true;
            }
        } else if (!CheckWhetherNegated(true, true, CardType.Monster | CardType.Link) && GetProblematicEnemyCardList(true, selfType: CardType.Monster).Count() > 0)
        {
            // for remove
            List<ClientCard> materialList = SPLittleKnightSelectMaterial(true);
            if (materialList.Count() >= 2 && materialList.Any(card => card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)))
            {
                AI.SelectMaterials(materialList);
                return true;
            }
        }
        return false;
    }

    public List<ClientCard> SPLittleKnightSelectMaterial(bool needToUseEffect = false)
    {
        List<ClientCard> candidates = GetCanBeUsedForLinkMaterial(true)
            .Where(card => card.HasType(CardType.Effect)
                && (!card.HasType(CardType.Link) || card.LinkCount <= 2)).ToList();
        return Util.GetLinkMaterials(candidates, 2, 2, 2).FirstOrDefault(materials =>
            (!needToUseEffect || materials.Any(card => card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)))
            && Util.GetBotAvailZonesFromExtraDeck(materials) > 0) ?? new List<ClientCard>();
    }

    public bool SPLittleKnightActivate()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.SPLittleKnight, 0))
        {
            // banish card
            List<ClientCard> problemCardList = GetProblematicEnemyCardList(true, selfType: CardType.Monster);
            problemCardList.AddRange(GetDangerousCardinEnemyGrave(false));
            problemCardList.AddRange(GetNormalEnemyTargetList(true, true, CardType.Monster));
            problemCardList.AddRange(Enemy.Graveyard.Where(card => card.HasType(CardType.Monster)).OrderByDescending(card => card.Attack));
            problemCardList.AddRange(Enemy.Graveyard.Where(card => !card.HasType(CardType.Monster)));
            if (problemCardList.Count() > 0)
            {
                AI.SelectCard(problemCardList);
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        } else if (ActivateDescription == Util.GetStringId(CardId.SPLittleKnight, 1))
        {
            ClientCard selfMonster = null;
            foreach (ClientCard target in Bot.GetMonsters())
            {
                if (Duel.ChainTargets.Contains(target) && !escapeTargetList.Contains(target))
                {
                    selfMonster = target;
                    break;
                }
            }
            if (selfMonster == null)
            {
                if (Duel.Player == 1)
                {
                    selfMonster = Bot.GetMonsters().Where(card => card.IsAttack()).OrderBy(card => card.Attack).FirstOrDefault();
                    if (!Util.IsOneEnemyBetterThanValue(selfMonster.Attack, true)) selfMonster = null;
                }
            }
            if (selfMonster != null)
            {
                ClientCard nextMonster = null;
                List<ClientCard> selfTargetList = Bot.GetMonsters().Where(card => card != selfMonster).ToList();
                if (Enemy.GetMonsterCount() == 0 && selfTargetList.Count() > 0)
                {
                    selfTargetList.Sort(CompareUsableAttack);
                    nextMonster = selfTargetList[0];
                    escapeTargetList.Add(nextMonster);
                }
                if (Enemy.GetMonsterCount() > 0)
                {
                    nextMonster = GetBestEnemyMonster(false, true, true);
                    currentDestroyCardList.Add(nextMonster);
                }
                if (nextMonster != null)
                {
                    AI.SelectCard(selfMonster);
                    AI.SelectNextCard(nextMonster);
                    escapeTargetList.Add(selfMonster);
                    activatedCardIdList.Add(Card.Id + 1);
                    return true;
                }
            }
        }

        return false;
    }

    public bool MuckrakerFromTheUnderworldSpSummon()
    {
        List<ClientCard> materialList = GetCanBeUsedForLinkMaterial(true, card => card.HasType(CardType.Link));
        if (materialList.Count() < 2) return false;
        bool willBeNegated = CheckWhetherNegated(true, true, CardType.Monster | CardType.Link) && Bot.Hand.Count() > 0;
        bool canRebornAngel = Bot.Graveyard.Any(card => card.IsCanRevive() && card.IsCode(CardId.ChaosAngel)) && !willBeNegated;
        bool canRebornLovely = Bot.Graveyard.Any(card => card.IsCode(CardId.LovelyLabrynthOfTheSilverCastle)) && !willBeNegated;
        int bestAttackGrave = 0;
        bool chaosAngelFlag = GetProblematicEnemyCardList(true, selfType: CardType.Monster).Count() > 0 && !CheckWhetherNegated(true, true, CardType.Monster);
        foreach (ClientCard grave in Bot.Graveyard)
        {
            if (grave.IsMonster() && grave.HasRace(CardRace.Fiend))
            {
                if (!grave.IsCanRevive()) continue;
                if (grave.Attack > bestAttackGrave) bestAttackGrave = grave.Attack;
            }
        }
        for (int idx1 = 0; idx1 < materialList.Count() - 1; ++ idx1)
        {
            ClientCard material1 = materialList[idx1];
            for (int idx2 = idx1 + 1; idx2 < materialList.Count(); ++ idx2)
            {
                ClientCard material2 = materialList[idx1];
                List<ClientCard> currentList = new List<ClientCard> { material1, material2 };
                bool summonFlag = chaosAngelFlag && (canRebornAngel || (currentList.Any(card => card.IsCode(CardId.ChaosAngel)) && !willBeNegated));
                summonFlag |= Enemy.GetMonsterCount() == 0 && canRebornLovely;
                summonFlag |= !activatedCardIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle) && Bot.Graveyard.Any(card => card.Type == (int)CardType.Trap)
                    && currentList.Any(card => card.IsDisabled() && card.IsCode(CardId.LovelyLabrynthOfTheSilverCastle));
                if (CheckCanDirectAttack())
                {
                    summonFlag |= GetBotCurrentTotalAttack() < Enemy.LifePoints && GetBotCurrentTotalAttack(currentList) + bestAttackGrave >= Enemy.LifePoints;
                    summonFlag |= GetMaterialAttack(currentList) < 1000;
                }
                if (summonFlag)
                {
                    AI.SelectMaterials(currentList);
                    return true;
                }
            }
        }
        return false;
    }

    public bool MuckrakerFromTheUnderworldActivate()
    {
        if (ActivateDescription == Util.GetStringId(CardId.MuckrakerFromTheUnderworld, 0))
        {
            if (CheckWhetherNegated()) return false;
            ClientCard chaosAngel = null;
            ClientCard lovely = null;
            ClientCard arianna = null;
            ClientCard bestAttack = null;
            foreach (ClientCard grave in Bot.Graveyard)
            {
                if (grave.IsCode(CardId.ChaosAngel) && grave.ProcCompleted != 0 && !dimensionalBarrierAnnouced.Contains(HintMsg.SYNCHRO)) chaosAngel = grave;
                if (grave.IsCode(CardId.LovelyLabrynthOfTheSilverCastle)) lovely = grave;
                if (grave.IsCode(CardId.AriannaTheLabrynthServant)) arianna = grave;
                if (Card != grave && grave.IsMonster() && grave.HasRace(CardRace.Fiend))
                {
                    if (!grave.IsCanRevive()) continue;
                    if (bestAttack == null || grave.Attack > bestAttack.Attack) bestAttack = grave;
                }
            }

            ClientCard rebornTarget = null;
            if (chaosAngel != null && (GetProblematicEnemyCardList(true, selfType: CardType.Monster).Count() > 0)) rebornTarget = chaosAngel;
            if (rebornTarget == null && lovely != null && Util.GetBestAttack(Enemy) < 2900 &&
                (!activatedCardIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle) || Bot.HasInSpellZoneOrInGraveyard(CardId.BigWelcomeLabrynth))) rebornTarget = lovely;
            if (rebornTarget == null && bestAttack != null && CheckCanDirectAttack()
                    && GetBotCurrentTotalAttack() < Enemy.LifePoints && GetBotCurrentTotalAttack() + bestAttack.Attack >= Enemy.LifePoints) rebornTarget = bestAttack;
            if (rebornTarget == null && arianna != null && Duel.Player == 0 && !activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant)
                && DefaultCheckWhetherBotCanSearch()) rebornTarget = arianna;
            if (rebornTarget == null && bestAttack != null) rebornTarget = bestAttack;
            if (rebornTarget != null)
            {
                AI.SelectCard(rebornTarget);
                AI.SelectNextCard(FurnitureGetCost());
                activatedCardIdList.Contains(Card.Id);
                banSpSummonExceptFiendCount = Math.Max(1, banSpSummonExceptFiendCount);
                return true;
            }
        }

        return false;
    }

    public bool RelinquishedAnimaSpSummon()
    {
        if (CheckWhetherNegated()) return false;
        // summon to use effect
        ClientCard enemyLeftEx = Enemy.MonsterZone[6];
        if (enemyLeftEx != null && enemyLeftEx.HasLinkMarker((int)CardLinkMarker.Top) && !enemyLeftEx.IsShouldNotBeTarget() && !enemyLeftEx.IsShouldNotBeMonsterTarget())
        {
            ClientCard selfMonsterZone1 = Bot.MonsterZone[1];
            if (selfMonsterZone1 == null)
            {
                AI.SelectMaterials(CardId.LabrynthCooclock);
                AI.SelectPlace(Zones.z1);
                return true;
            }
            else if (!selfMonsterZone1.HasType(CardType.Xyz | CardType.Link | CardType.Token) && selfMonsterZone1.Level == 1)
            {
                AI.SelectMaterials(selfMonsterZone1);
                AI.SelectPlace(Zones.z1);
                return true;
            }
        }
        ClientCard enemyRightEx = Enemy.MonsterZone[5];
        if (enemyRightEx != null && enemyRightEx.HasLinkMarker((int)CardLinkMarker.Top) && !enemyRightEx.IsShouldNotBeTarget() && !enemyRightEx.IsShouldNotBeMonsterTarget())
        {
            ClientCard selfMonsterZone3 = Bot.MonsterZone[3];
            if (selfMonsterZone3 == null)
            {
                AI.SelectMaterials(CardId.LabrynthCooclock);
                AI.SelectPlace(Zones.z3);
                return true;
            }
            else if (!selfMonsterZone3.HasType(CardType.Xyz | CardType.Link | CardType.Token) && selfMonsterZone3.Level == 1)
            {
                AI.SelectMaterials(selfMonsterZone3);
                AI.SelectPlace(Zones.z3);
                return true;
            }
        }

        if (Bot.MonsterZone[5] != null || Bot.MonsterZone[6] != null) return false;
        ClientCard enemyMonsterLeft = Enemy.MonsterZone[3];
        ClientCard enemyMonsterRight = Enemy.MonsterZone[1];
        if (Enemy.MonsterZone[6] != null) enemyMonsterLeft = null;
        if (enemyMonsterLeft != null && enemyMonsterLeft.IsFacedown()) enemyMonsterLeft = null;
        if (enemyMonsterLeft != null && (enemyMonsterLeft.IsShouldNotBeMonsterTarget() || enemyMonsterLeft.IsShouldNotBeTarget())) enemyMonsterLeft = null;

        if (Enemy.MonsterZone[5] != null) enemyMonsterRight = null;
        if (enemyMonsterRight != null && (enemyMonsterRight.IsShouldNotBeMonsterTarget() || enemyMonsterRight.IsShouldNotBeTarget())) enemyMonsterRight = null;
        if (enemyMonsterRight != null && enemyMonsterRight.IsFacedown()) enemyMonsterRight = null;

        int place = -1;
        if (enemyMonsterLeft != null && enemyMonsterRight == null) place = Zones.z5;
        if (enemyMonsterLeft == null && enemyMonsterRight != null) place = Zones.z6;
        if (enemyMonsterLeft != null && enemyMonsterRight != null)
        {
            if (enemyMonsterLeft.IsFloodgate() && !enemyMonsterRight.IsFloodgate()) place = Zones.z5;
            else if (!enemyMonsterLeft.IsFloodgate() && enemyMonsterRight.IsFloodgate()) place = Zones.z6;
            else
            {
                if (enemyMonsterLeft.GetDefensePower() >= enemyMonsterRight.GetDefensePower()) place = Zones.z5;
                else place = Zones.z6;
            }
        }
        if (place >= 0)
        {
            AI.SelectMaterials(Bot.GetMonsters().Where(card => card.IsFaceup() && !card.HasType(CardType.Xyz | CardType.Link | CardType.Token) && card.Level == 1)
                .OrderBy(card => card.Attack).ToList());
            AI.SelectPlace(place);
            return true;
        }

        // summon for little knight
        if (Bot.HasInExtra(CardId.SPLittleKnight) && Bot.GetMonsters().Count(card => card.IsFaceup()) >= 2
                && !Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)))
        {
            if (GetProblematicEnemyCardList(true, selfType: CardType.Monster).Count() > 0)
            {
                AI.SelectMaterials(Bot.GetMonsters().Where(card => card.IsFaceup() && !card.HasType(CardType.Xyz | CardType.Link | CardType.Token) && card.Level == 1)
                    .OrderBy(card => card.Attack).ToList());
                return true;
            }
        }
        return false;
    }

    public bool RelinquishedAnimaActivate()
    {
        if (CheckWhetherNegated()) return false;
        activatedCardIdList.Add(Card.Id);
        Dictionary<int, int> placeList = new Dictionary<int, int>{ {1, 6}, {3, 5}, {5, 3}, {6, 1} };
        foreach (KeyValuePair<int, int> placePair in placeList)
        {
            if (Bot.MonsterZone[placePair.Key] == Card && Enemy.MonsterZone[placePair.Value] != null)
            {
                currentDestroyCardList.Add(Enemy.MonsterZone[placePair.Value]);
                break;
            }
        }
        return true;
    }
}
