namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    public bool GuardianChimeraActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
        return true;
    }

    public bool AlbionTheSanctifireDragonActivate()
    {
        // spsummon from grave
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
            List<ClientCard> allTargetList = Enemy.Graveyard.Where(c => c != null && c.IsMonster() && c.IsCanRevive()).ToList();
            allTargetList.AddRange(Bot.Graveyard.Where(c => c != null && c.IsMonster() && c.IsCanRevive()).ToList());

            List<ClientCard> targetList = new List<ClientCard>();

            // spsummon albaz
            if (CheckAlbazFusion(null, out List<ClientCard> materialList) && !spSummoningAlbaz)
            {
                bool albazFlag = materialList.Count > 1;
                if (materialList.Count > 0)
                {
                    ClientCard material = materialList[0];
                    albazFlag |= material.HasType(CardType.Ritual | CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link);
                    albazFlag |= material.IsFloodgate() || material.IsOneForXyz() || Util.GetWorstBotMonster().GetDefensePower() < material.Attack;
                    albazFlag |= Duel.Player == 1 && Duel.Phase == DuelPhase.End && Duel.LastChainPlayer == -1;
                }

                if (albazFlag)
                {
                    ClientCard albaz = allTargetList.FirstOrDefault(c => c.IsOriginalCode(CardId.FallenOfAlbaz));
                    ClientCard worstMonster = allTargetList.Where(c => c != albaz && !currentDestroyCardList.Contains(c)).OrderBy(c => c.GetDefensePower()).FirstOrDefault();
                    if (albaz != null && worstMonster != null
                        && (GetProblematicEnemyMonster(0, false, false, CardType.Monster) != null || Math.Max(worstMonster.Attack, worstMonster.Defense) <= albaz.Defense))
                    {
                        Logger.DebugWriteLine("Sanctifire 1");
                        targetList.AddRange(new[] { albaz, worstMonster });
                        spSummoningAlbaz = true;
                    }
                }
            }

            // spsummon floogate
            if (targetList.Count == 0)
            {
                ClientCard floogateCard = allTargetList.Where(c => c.IsFloodgate()).OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
                if (floogateCard != null)
                {
                    // select worst monster
                    ClientCard worstMonster = allTargetList.Where(c => c != floogateCard).OrderBy(c => c.GetDefensePower()).FirstOrDefault();
                    if (worstMonster != null)
                    {
                        Logger.DebugWriteLine("Sanctifire 2");
                        targetList.AddRange(new[] { floogateCard, worstMonster });
                    }
                }
            }

            // spsummon target
            if (targetList.Count == 0 && Duel.LastChainPlayer == 1)
            {
                List<ClientCard> targetedList = Duel.LastChainTargets.Intersect(allTargetList).ToList();
                if (targetedList.Count > 0)
                {
                    ClientCard target = Util.ShuffleList(targetedList)[0];
                    ClientCard anotherTarget = null;
                    if (target.GetDefensePower() >= 2000)
                    {
                        // select worst
                        anotherTarget = allTargetList.Where(c => c != target).OrderBy(c => c.GetDefensePower()).FirstOrDefault();
                    } else
                    {
                        // select best
                        anotherTarget = allTargetList.Where(c => c != target).OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
                    }
                    if (anotherTarget != null)
                    {
                        Logger.DebugWriteLine("Sanctifire 3");
                        targetList.AddRange(new[] { target, anotherTarget });
                    }
                }
            }

            // spsummon useful monster
            if (targetList.Count == 0 && Duel.Player == 1 && Duel.Phase == DuelPhase.End)
            {
                Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
                {
                    {CardId.BorreloadFuriousDragon, () => Enemy.GetSpellCount() > 0 },
                    {CardId.MirrorjadeTheIcebladeDragon, () => !Bot.HasInMonstersZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true) && !Bot.HasInSpellZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true) },
                    {CardId.AluberTheJesterOfDespia, () => !activatedCardIdList.Contains(CardId.AluberTheJesterOfDespia) },
                    {CardId.SpringansKitt, () => !activatedCardIdList.Contains(CardId.SpringansKitt + 1) },
                };

                foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
                {
                    ClientCard target = allTargetList.FirstOrDefault(c => c.IsCode(pair.Key));
                    if (target != null && pair.Value())
                    {
                        // select worst
                        ClientCard anotherTarget = allTargetList.Where(c => c != target).OrderBy(c => c.GetDefensePower()).FirstOrDefault();
                        targetList.Add(target);
                        targetList.Add(anotherTarget);
                        Logger.DebugWriteLine("Sanctifire 4");
                        break;
                    }
                }
            }

            // avoid evenly match
            if (targetList.Count == 0 && Duel.Player == 1 && Enemy.Hand.Count > 0 && Enemy.GetMonsterCount() + Enemy.GetSpellCount() == 0 && (CurrentTiming & hintBattleStart) > 0)
            {
                ClientCard summonTarget = allTargetList.OrderByDescending(c => c.Attack).FirstOrDefault();
                Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
                {
                    {CardId.MirrorjadeTheIcebladeDragon, () => !Bot.HasInMonstersZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true) && !Bot.HasInSpellZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true) },
                    {CardId.AluberTheJesterOfDespia, () => !activatedCardIdList.Contains(CardId.AluberTheJesterOfDespia) },
                };
                foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
                {
                    ClientCard target = allTargetList.FirstOrDefault(c => c.IsCode(pair.Key));
                    if (target != null && pair.Value())
                    {
                        summonTarget = target;
                        break;
                    }
                }
                if (summonTarget != null)
                {
                    // select worst
                    ClientCard anotherTarget = allTargetList.Where(c => c != summonTarget).OrderBy(c => c.GetDefensePower()).FirstOrDefault();
                    targetList.Add(summonTarget);
                    targetList.Add(anotherTarget);
                    Logger.DebugWriteLine("Sanctifire 5");
                }
            }

            if (targetList.Count > 0)
            {
                AI.SelectMaterials(targetList, HintMsg.SpSummon);
                currentDestroyCardList.AddRange(targetList);
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }
        // spsummon itself
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
            List<ClientCard> botCards = new List<ClientCard> { Bot.MonsterZone[2], Bot.MonsterZone[5], Bot.MonsterZone[6] };
            List<ClientCard> enemyCards = new List<ClientCard> { Enemy.MonsterZone[2], Enemy.MonsterZone[5], Enemy.MonsterZone[6] };
            if (enemyCards.Any(c => c != null && (c.IsFloodgate() || c.IsMonsterDangerous()))) return true;
            return botCards.Select(c => c == null ? 0 : c.GetDefensePower()).Sum() < enemyCards.Select(c => c == null ? 0 : c.GetDefensePower()).Sum();
        }
        return false;
    }

    public bool MirrorjadeTheIcebladeDragonActivate()
    {
        if (Card.Location != CardLocation.MonsterZone)
        {
            if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
            return true;
        }
        if (Card.Location == CardLocation.MonsterZone)
        {
            bool checkFlag = GetProblematicEnemyMonster(0, false, false, CardType.Monster) != null;
            if (Enemy.GetMonsterCount() > 0)
            {
                checkFlag |= Duel.Player == 1 && Duel.Phase == DuelPhase.End && Duel.LastChainPlayer != 0;
                int enemyBattlePower = Enemy.BattlingMonster == null ? 0 : Enemy.BattlingMonster.GetDefensePower();
                int botBattlePower = Bot.BattlingMonster == null ? 0 : Bot.BattlingMonster.GetDefensePower();
                checkFlag |= enemyBattlePower > 0 && enemyBattlePower > botBattlePower && Duel.LastChainPlayer != 0 && !currentDestroyCardList.Contains(Enemy.BattlingMonster);
                checkFlag |= DefaultOnBecomeTarget() && Duel.LastChainPlayer != 0;
            }
            if (Duel.CurrentChain.Any(c => c.IsCode(CardId.NibiruThePrimalBeing) && !DefaultCheckWhetherCardIdIsNegated(CardId.NibiruThePrimalBeing)))
            {
                checkFlag |= Enemy.GetMonsterCount() > 0;
                checkFlag |= Bot.HasInMonstersZone(new[] { CardId.TheBystialLubellion, CardId.DespianTragedy, CardId.TriBrigadeMercourier });
            }

            if (checkFlag)
            {
                Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
                {
                    {CardId.AlbionTheBrandedDragon,
                        () =>!sendToGYThisTurn.Any(c => c.IsCode(CardId.AlbionTheBrandedDragon)) && !DefaultCheckWhetherCardIdIsNegated(CardId.AlbionTheBrandedDragon)
                        && !(Duel.Player == 0 && Bot.HasInMonstersZone(CardId.AlbionTheBrandedDragon) && Bot.HasInGraveyard(CardId.TheBystialLubellion))},
                    {CardId.RindbrummTheStrikingDragon,
                        () => Duel.Player == 1 && Bot.Graveyard.Any(c => c.IsOriginalCode(CardId.FallenOfAlbaz)) && Bot.Hand.Count > 0
                            && !activatedCardIdList.Contains(CardId.FallenOfAlbaz) && !DefaultCheckWhetherCardIdIsNegated(CardId.FallenOfAlbaz)},
                    {CardId.TitanikladTheAshDragon, () => Bot.HasInDeck(CardId.GuidingQuemTheVirtuous)},
                    {CardId.SprindTheIrondashDragon, () => Bot.HasInDeck(CardId.SpringansKitt)},
                    {CardId.AlbaLenatusTheAbyssDragon, () => Bot.HasInDeck(CardId.FusionDeployment, CardId.BrandedFusion) },
                    {CardId.LubellionTheSearingDragon, () => true },
                    {CardId.AlbionTheSanctifireDragon, () => true }
                };

                foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
                {
                    if (Bot.HasInExtra(pair.Key) && pair.Value())
                    {
                        AI.SelectCard(pair.Key);
                        return true;
                    }
                }
            }
        }
        return false;
    }

    public bool BorreloadFuriousDragonActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster)) return false;

        // destroy dangerous card
        List<ClientCard> dangerList = GetProblematicEnemyCardList(true, false, CardType.Monster);
        if (dangerList.Count > 0)
        {
            ClientCard botTarget = Bot.GetMonsters().OrderBy(c => c.GetDefensePower() + (c.IsCode(albazFusionMonster) ? 1 : 0)).FirstOrDefault();
            if (botTarget != null)
            {
                AI.SelectCard(botTarget);
                AI.SelectNextCard(dangerList);
                currentDestroyCardList.Add(botTarget);
                currentDestroyCardList.Add(dangerList[0]);
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }

        List<ClientCard> enemyTargetList = GetNormalEnemyTargetList(true, true, CardType.Monster);

        // become target
        if (Duel.LastChainPlayer == 1)
        {
            List<ClientCard> targetedBotMonsterList = Duel.LastChainTargets.Where(c => c.Location == CardLocation.MonsterZone && c.Controller == 0).ToList();
            ClientCard lastChainCard = Util.GetLastChainCard();
            List<ClientCard> becomeTargetDestroyList = enemyTargetList.Where(c => c.Location == CardLocation.MonsterZone).ToList();
            if (becomeTargetDestroyList.Count == 0)
            {
                becomeTargetDestroyList = enemyTargetList.Where(c => c.Location == CardLocation.SpellZone
                    && (c != lastChainCard || c.HasType(CardType.Continuous | CardType.Equip | CardType.Field | CardType.Pendulum))).ToList();
            }
            // if it's a negate effect, only destroy not important monster
            if (lastChainCard != null && lastChainCard.IsCode(targetNegateIdList))
            {
                targetedBotMonsterList = targetedBotMonsterList.Where(c => !c.IsCode(CardId.BlazingCartesiaTheVirtuous) || c.Attack < 2500).OrderBy(c => c.Attack).ToList();
            }
            if (targetedBotMonsterList.Count > 0 && becomeTargetDestroyList.Count > 0)
            {
                AI.SelectCard(targetedBotMonsterList);
                AI.SelectNextCard(becomeTargetDestroyList);
                currentDestroyCardList.Add(targetedBotMonsterList[0]);
                currentDestroyCardList.Add(becomeTargetDestroyList[0]);
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }

        // end phase
        if (Duel.Player == 1 && Duel.Phase == DuelPhase.End && enemyTargetList.Count > 0)
        {
            List<ClientCard> botTargetList = Bot.MonsterZone.Where(c => c != null && c.GetDefensePower() <= 2500).OrderBy(c => c.GetDefensePower()).ToList();
            if (botTargetList.Count > 0)
            {
                AI.SelectCard(botTargetList);
                AI.SelectNextCard(enemyTargetList);
                currentDestroyCardList.Add(botTargetList[0]);
                currentDestroyCardList.Add(enemyTargetList[0]);
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }

        return false;
    }

    public bool LubellionTheSearingDragonActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
        if (Card.Location == CardLocation.MonsterZone)
        {
            int fusionTarget = LubellionTheSearingDragonFusionTarget(Bot.ExtraDeck, out _);
            if (fusionTarget > 0)
            {
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }
        return false;
    }

    public int LubellionTheSearingDragonFusionTarget(IList<ClientCard> cards, out ClientCard target)
    {
        target = null;
        bool hasAlbaz = Bot.Banished.Any(c => c != null && c.IsFaceup() && c.IsOriginalCode(CardId.FallenOfAlbaz));
        hasAlbaz |= Bot.Graveyard.Any(c => c != null && c.IsFaceup() && c.IsOriginalCode(CardId.FallenOfAlbaz));
        Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
        {
            {CardId.MirrorjadeTheIcebladeDragon, () => hasAlbaz && !DefaultCheckWhetherCardIdIsNegated(CardId.MirrorjadeTheIcebladeDragon) },
            {CardId.GranguignolTheDuskDragon, () => Bot.HasInBanished(CardId.BlazingCartesiaTheVirtuous) },
            {CardId.BorreloadFuriousDragon, () =>
            {
                int darkDragonCount = Bot.Banished.Where(c => c.IsFaceup() && c.HasRace(CardRace.Dragon) && c.HasAttribute(CardAttribute.Dark)
                        && !c.IsCode(cannotBeFusionMaterialIdList) ).Count();
                darkDragonCount += Bot.Graveyard.Where(c => c.HasRace(CardRace.Dragon) && c.HasAttribute(CardAttribute.Dark)
                        && !c.IsCode(cannotBeFusionMaterialIdList)
                        && (Duel.Player == 1 || !CheckWhetherShouldKeepInGrave(c)) ).Count();
                return darkDragonCount >= 2;
            } },
            {CardId.RindbrummTheStrikingDragon, () => hasAlbaz && Bot.HasInBanished(CardId.TriBrigadeMercourier) },
            {CardId.TitanikladTheAshDragon, () =>
            {
                if (!hasAlbaz) return false;
                ClientCard enemyMonster = Util.GetBestEnemyMonster(true);
                ClientCard botMonster = Util.GetBestBotMonster(true);
                int enemyPower = enemyMonster == null ? 0 : enemyMonster.GetDefensePower();
                int botPower = botMonster == null ? 0 : botMonster.Attack;
                if (enemyPower > 0 && enemyPower >= botPower)
                {
                    List<ClientCard> materialList = new List<ClientCard>(Bot.Banished);
                    materialList.AddRange(Bot.Graveyard);
                    foreach (ClientCard material in materialList)
                    {
                        if (material != null && material.IsFaceup() && material.Attack >= 2500 && (2900 + material.Level >= enemyPower))
                        {
                            return true;
                        }
                    }
                }
                return false;
            } },
            {CardId.DespianQuaeritis, () => {
                if (!Enemy.MonsterZone.Any(c => c != null && c.IsFaceup() && c.Attack > 2500 && !(c.HasType(CardType.Fusion) && c.Level >= 8))) return false;
                bool checkFlag = Bot.Banished.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeDespain));
                checkFlag |= Bot.Graveyard.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeDespain));

                return checkFlag;
            } },
            {CardId.AlbaLenatusTheAbyssDragon, () => hasAlbaz && !Bot.HasInExtra(CardId.AlbionTheBrandedDragon) },
            {CardId.AlbionTheBrandedDragon, () => {
                if (activatedCardIdList.Contains(CardId.AlbionTheBrandedDragon) || DefaultCheckWhetherCardIdIsNegated(CardId.AlbionTheBrandedDragon)) return false;
                bool checkFlag = Bot.Banished.Any(c => c != null && c.IsFaceup() && c.HasAttribute(CardAttribute.Light));
                checkFlag |= Bot.Graveyard.Any(c => c != null && c.IsFaceup() && c.HasAttribute(CardAttribute.Light));

                return checkFlag;
            }}
        };

        foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
        {
            target = cards.FirstOrDefault(card => card.IsCode(pair.Key));
            if (target != null && pair.Value())
            {
                return pair.Key;
            }
        }

        target = null;
        return 0;
    }
}
