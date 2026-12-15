namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    public bool AlbaLenatusTheAbyssDragonSpSummon()
    {
        // use albaz + enemy's dragon monster
        List<ClientCard> enemyDragon = Enemy.GetMonsters().Where(c => c != null && c.IsFaceup() && !c.IsCode(cannotBeFusionMaterialIdList) && c.HasRace(CardRace.Dragon)).ToList();
        if (enemyDragon.Count > 0)
        {
            bool successFlag = enemyDragon.Count > 1;
            int bestBotPower = Util.GetBestAttack(Bot);
            successFlag |= enemyDragon.Any(c => c.GetDefensePower() >= bestBotPower);
            if (successFlag)
            {
                if (!enemyDragon.Any(c => c.IsCode(CardId.FallenOfAlbaz)))
                {
                    ClientCard botAlbaz = Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsCode(CardId.FallenOfAlbaz));
                    if (botAlbaz != null)
                    {
                        enemyDragon.Add(botAlbaz);
                    }
                }
                AI.SelectMaterials(enemyDragon);
                return true;
            }
        }

        return false;
    }

    public bool AlbaLenatusTheAbyssDragonActivate()
    {
        if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    public bool GranguignolTheDuskDragonActivate()
    {
        int desc = -1;
        if (ActivateDescription >= Util.GetStringId(CardId.GranguignolTheDuskDragon, 0))
        {
            desc = ActivateDescription - Util.GetStringId(CardId.GranguignolTheDuskDragon, 0);
        }
        Logger.DebugWriteLine("granguignol: " + desc.ToString());

        // send to GY
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.GranguignolTheDuskDragon, 0))
        {
            if (CheckWhetherNegated(true, true, CardType.Monster) || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra | CardLocation.Deck)) return false;
            int checkId = GranguignolTheDuskDragonSendToGYTarget(null, out _);
            if (checkId > 0)
            {
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }
        // spsummon
        if (ActivateDescription == Util.GetStringId(CardId.GranguignolTheDuskDragon, 1))
        {
            if (CheckWhetherNegated(true, Card.Location == CardLocation.MonsterZone, CardType.Monster)) return false;
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }

        return false;
    }

    public int GranguignolTheDuskDragonSendToGYTarget(IList<ClientCard> cards, out ClientCard target)
    {
        bool needSendBranded = Bot.HasInGraveyard(CardId.BrandedRetribution) && Bot.HasInDeck(CardId.BrandedFusion);
        if (Bot.HasInDeck(CardId.BrandedRetribution))
        {
            needSendBranded |= Bot.Graveyard.Any(c => c != null && c.HasType(CardType.Spell | CardType.Trap) && c.HasSetcode(SetcodeBranded)
                && !(fusionToGYFlag && c.IsCode(CardId.BrightestBlazingBrandedKing, CardId.BrandedInHighSpirits)));
            needSendBranded |= !activatedCardIdList.Contains(CardId.AlbionTheShroudedDragon) && !DefaultCheckWhetherBotWillBeBanished(CardType.Spell | CardType.Trap, CardLocation.Deck) && Bot.HasInHandOrInGraveyard(CardId.AlbionTheShroudedDragon);
            needSendBranded |= Duel.CurrentChain.Any(c => c.Controller == 0 && c.Location == CardLocation.Grave && c.IsCode(CardId.BystialSaronir));
        }
        List<KeyValuePair<int, Func<bool>>> checkList = new List<KeyValuePair<int, Func<bool>>>
        {
            new KeyValuePair<int, Func<bool>>(CardId.BystialSaronir, () => !activatedCardIdList.Contains(CardId.BystialSaronir) && needSendBranded),
            new KeyValuePair<int, Func<bool>>(CardId.AlbionTheShroudedDragon, () => !activatedCardIdList.Contains(CardId.AlbionTheShroudedDragon) && needSendBranded ),
            new KeyValuePair<int, Func<bool>>(CardId.AlbionTheBrandedDragon, () => !activatedCardIdList.Contains(CardId.AlbionTheBrandedDragon + 1) && !sendToGYThisTurn.Any(c => c.IsCode(CardId.AlbionTheBrandedDragon)) ),
            new KeyValuePair<int, Func<bool>>(CardId.TitanikladTheAshDragon, () => !activatedCardIdList.Contains(CardId.TitanikladTheAshDragon) && !sendToGYThisTurn.Any(c => c.IsCode(CardId.TitanikladTheAshDragon))
                && Bot.HasInDeck(CardId.GuidingQuemTheVirtuous, CardId.FallenOfAlbaz)),
            new KeyValuePair<int, Func<bool>>(CardId.TheBystialLubellion, () => Bot.HasInMonstersZone(new[] {CardId.AlbionTheBrandedDragon, CardId.TitanikladTheAshDragon})
                && Bot.HasInDeck(CardId.BrandedLost, CardId.BrandedBeast) ),
            new KeyValuePair<int, Func<bool>>(CardId.SprindTheIrondashDragon, () => !activatedCardIdList.Contains(CardId.SprindTheIrondashDragon) && !sendToGYThisTurn.Any(c => c.IsCode(CardId.SprindTheIrondashDragon))
                && Bot.HasInDeck(CardId.SpringansKitt)),
            new KeyValuePair<int, Func<bool>>(CardId.DespianLuluwalilith, () => Bot.HasInDeck(CardId.BlazingCartesiaTheVirtuous, CardId.GuidingQuemTheVirtuous) ),
            new KeyValuePair<int, Func<bool>>(CardId.AlbionTheShroudedDragon, () => true ),
        };

        foreach (KeyValuePair<int, Func<bool>> pair in checkList)
        {
            if (cards == null)
            {
                if ((Bot.HasInDeck(pair.Key) || Bot.HasInExtra(pair.Key)) && pair.Value())
                {
                    target = null;
                    return pair.Key;
                }
            } else
            {
                ClientCard tg = cards.FirstOrDefault(c => c.IsOriginalCode(pair.Key));
                if (tg != null && pair.Value())
                {
                    target = tg;
                    return pair.Key;
                }
            }
        }

        target = null;
        return 0;
    }

    public bool DespianQuaeritisActivate()
    {
        if (Card.Location == CardLocation.MonsterZone && Duel.Phase == DuelPhase.Main1 && !CheckWhetherNegated(true, true, CardType.Monster))
        {
            if ((CurrentTiming & hintTimingMainEnd) != 0 && Duel.Player == 1)
            {
                int bestBotPower = Util.GetBestPower(Bot, false);
                if (Enemy.GetMonsters().Any(c => c.GetDefensePower() >= bestBotPower && c.IsAttack() && !(c.HasType(CardType.Fusion) && c.Level >= 8))) {
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
            }
            if (Duel.Player == 0 && Enemy.GetMonsters().Any(c => c.IsAttack() && !(c.HasType(CardType.Fusion) && c.Level >= 8)))
            {
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }
        if (Card.Location != CardLocation.MonsterZone)
        {
            if (CheckWhetherNegated(true, false, CardType.Monster)) return true;
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }
        return false;
    }

    public bool SprindTheIrondashDragonActivate()
    {
        // search
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }
        // destroy
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
            int moveDest = SprindTheIrondashDragonMoveZone(0, Card);
            if (moveDest > 0)
            {
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }
        return false;
    }

    public int SprindTheIrondashDragonMoveZone(int available = 0, ClientCard selfCard = null)
    {
        int maxZone = -1;
        int maxValue = 0;
        for (int zoneId = 0; zoneId < 5; ++zoneId)
        {
            // check whether can move
            if (Bot.MonsterZone[zoneId] != null) continue;
            int zone = (int)System.Math.Pow(2, zoneId);
            if (available > 0 && (available & zone) == 0) continue;

            int currentValue = SprindTheIrondashDragonDestroyValue(zoneId, selfCard);
            if (currentValue > maxValue)
            {
                maxZone = zone;
                maxValue = currentValue;
            }
        }
        return maxZone;
    }

    public int SprindTheIrondashDragonDestroyValue(int zoneId, ClientCard selfCard = null)
    {
        int value = 0;
        if (zoneId == 1 || zoneId == 3)
        {
            ClientCard botMonsterInExtraZone = Bot.MonsterZone[(zoneId + 9) / 2];
            if (botMonsterInExtraZone != null && botMonsterInExtraZone != selfCard && botMonsterInExtraZone.IsFaceup()) value -= 5;

            ClientCard enemyMonserInExtraZone = Enemy.MonsterZone[(11 - zoneId) / 2];
            if (enemyMonserInExtraZone != null && enemyMonserInExtraZone.IsFaceup()) value += 2;
        }
        ClientCard botSpell = Bot.SpellZone[zoneId];
        if (botSpell != null && botSpell.IsFaceup()) value--;
        ClientCard enemyMonster = Enemy.MonsterZone[5 - zoneId];
        if (enemyMonster != null && enemyMonster.IsFaceup())
        {
            value++;
            if (enemyMonster.IsFloodgate() || enemyMonster.IsMonsterDangerous()) value += 5;
        }
        ClientCard enemySpell = Enemy.SpellZone[5 - zoneId];
        if (enemySpell != null && enemySpell.IsFaceup())
        {
            value++;
            if (enemySpell.IsFloodgate()) value += 5;
        }

        return value;
    }

    public bool TitanikladTheAshDragonActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        return false;
    }

    public bool RindbrummTheStrikingDragonActivate()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
            bool checkFlag = false;

            ClientCard lastChainCard = Util.GetLastChainCard();
            if (lastChainCard != null)
            {
                checkFlag = Duel.LastChainPlayer == 1;
                checkFlag |= Duel.LastChainPlayer == 0 && lastChainCard.IsCode(CardId.MirrorjadeTheIcebladeDragon) && lastChainCard.Location == CardLocation.MonsterZone && Enemy.GetMonsterCount() == 0;
            }

            if (checkFlag)
            {
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckWhetherNegated(true, true, CardType.Monster) || Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(CardId.GuidingQuemTheVirtuous))) return false;

            ClientCard albaz = Bot.Graveyard.FirstOrDefault(c => c.IsOriginalCode(CardId.FallenOfAlbaz));
            bool checkFlag = Card.IsCanRevive() && Enemy.MonsterZone.Any(c => c != null && c.IsFaceup() && c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link));
            bool albazFlag = CheckAlbazFusion(null, out List<ClientCard> materialList) && albaz != null && !spSummoningAlbaz;
            if (albazFlag)
            {
                checkFlag |= materialList.Count > 1;
                if (materialList.Count > 0)
                {
                    ClientCard material = materialList[0];
                    checkFlag |= material.HasType(CardType.Ritual | CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link);
                    checkFlag |= material.IsFloodgate() || material.IsOneForXyz() || Util.GetWorstBotMonster()?.GetDefensePower() < material.Attack;
                    checkFlag |= Duel.Player == 1 && Duel.Phase == DuelPhase.End && Duel.LastChainPlayer == -1;
                }
            }

            if (checkFlag)
            {
                albaz = Bot.Graveyard.Where(c => c.IsCode(CardId.FallenOfAlbaz)).OrderBy(c => c.GetDefensePower()).FirstOrDefault();

                if (checkFlag && albaz != null)
                {
                    spSummoningAlbaz = true;
                    activatedCardIdList.Add(Card.Id + 1);
                    AI.SelectCard(albaz);
                    return true;
                }
            }
        }
        return false;
    }

    public bool AlbionTheBrandedDragonActivate()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
            int fusionTarget = AlbionTheBrandedDragonFusionTarget(Bot.ExtraDeck, out _);
            if (fusionTarget > 0)
            {
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }
        return false;
    }

    public int AlbionTheBrandedDragonFusionTarget(IList<ClientCard> cards, out ClientCard target)
    {
        target = null;
        Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
        {
            {CardId.MirrorjadeTheIcebladeDragon, () => {
                bool checkFlag = !CheckWhetherNegated() && CheckShouldNoMoreSpSummon(CardLocation.Extra);
                checkFlag |= Bot.Graveyard.Any(c => c != null && !sendToGYThisTurn.Contains(c) && !c.IsCode(cannotBeFusionMaterialIdList)
                    && c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link));
                return checkFlag;
            } },
            {CardId.LubellionTheSearingDragon, () =>
            {
                if (!activatedCardIdList.Contains(CardId.LubellionTheSearingDragon))
                {
                    List<ClientCard> checkMaterialList = new List<ClientCard>(Bot.GetMonsters());
                    checkMaterialList.AddRange(Bot.Graveyard);
                    bool albazChecked = false;
                    bool hasOriginalAlbaz = checkMaterialList.Any(c => c.IsOriginalCode(CardId.FallenOfAlbaz));
                    foreach (ClientCard checkCard in checkMaterialList)
                    {
                        if (!albazChecked && checkCard.IsCode(CardId.FallenOfAlbaz) && (!hasOriginalAlbaz || !checkCard.IsOriginalCode(CardId.AlbionTheShroudedDragon)))
                        {
                            albazChecked = true;
                            continue;
                        }
                        if (checkCard.HasAttribute(CardAttribute.Dark)) return true;
                    }
                    if (Bot.HasInHand(CardId.TriBrigadeMercourier) && Bot.Hand.Count >= 2) return true;
                }
                return false;
            } },
            {CardId.BorreloadFuriousDragon, () => {
                if (Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0)
                {
                    int darkDragonCount = Bot.Graveyard.Where(c => c.HasRace(CardRace.Dragon) && c.HasAttribute(CardAttribute.Dark)
                        && !c.IsCode(cannotBeFusionMaterialIdList)
                        && (Duel.Player == 1 || !CheckWhetherShouldKeepInGrave(c)) ).Count();
                    if (Duel.Player == 1 && Bot.GetMonsters().Any(c => c.HasRace(CardRace.Dragon) && c.HasAttribute(CardAttribute.Dark) && !c.IsCode(cannotBeFusionMaterialIdList))) {
                        darkDragonCount ++;
                    }
                    return darkDragonCount >= 2;
                }
                return false;
            } },
            {CardId.AlbionTheSanctifireDragon, () =>
            {
                ClientCard albaz = Bot.Graveyard.FirstOrDefault(c => c.IsCode(CardId.FallenOfAlbaz));
                ClientCard lightSpellcaster = Bot.Graveyard.FirstOrDefault(c => c.HasRace(CardRace.SpellCaster) && c.HasAttribute(CardAttribute.Light));
                int remainMonsterCount = Enemy.GetGraveyardMonsters().Count;
                remainMonsterCount += Bot.Graveyard.Where(c => c.IsMonster() && c != albaz && c != lightSpellcaster).Count();
                remainMonsterCount += Bot.HasInHand(_CardId.MaxxC) ? 1 : 0;
                return remainMonsterCount >= 2;
            } },
            {CardId.RindbrummTheStrikingDragon, () => Bot.HasInGraveyard(CardId.TriBrigadeMercourier) },
            {CardId.DespianQuaeritis, () =>
            {
                bool checkFlag = Enemy.MonsterZone.Any(c => c != null && c.IsFaceup() && c.Attack >= 2500 && !(c.HasType(CardType.Fusion) && c.Level >= 8));
                if (checkFlag)
                {
                    ClientCard despian = Bot.Graveyard.Where(c => c != null && c.HasSetcode(SetcodeDespain) && !CheckWhetherShouldKeepInGrave(c))
                        .OrderBy(c => c.GetDefensePower()).FirstOrDefault();
                    if (despian == null)
                    {
                        despian = Bot.MonsterZone.Where(c => c != null && c.HasSetcode(SetcodeDespain)).OrderBy(c => c.GetDefensePower()).FirstOrDefault();
                    }
                    if (despian != null)
                    {
                        return Bot.Graveyard.Any(c => c.HasAttribute(CardAttribute.Light | CardAttribute.Dark) && !CheckWhetherShouldKeepInGrave(c) && c != despian);
                    }
                }

                return false;
            } },
            {CardId.TitanikladTheAshDragon, () =>
            {
                ClientCard albaz = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsOriginalCode(CardId.FallenOfAlbaz));
                if (albaz == null)
                {
                    albaz = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsCode(CardId.FallenOfAlbaz));
                }
                foreach (ClientCard material in Bot.Graveyard)
                {
                    if (material != null && material != albaz && material.IsMonster() && material.Attack >= 2500 && !material.IsCode(cannotBeFusionMaterialIdList))
                    {
                        bool checkFlag = !Util.IsTurn1OrMain2() && Enemy.GetMonsterCount() == 0;
                        checkFlag |= !CheckWhetherShouldKeepInGrave(material);
                        return checkFlag;
                    }
                }
                return false;
            } },
            {CardId.AlbaLenatusTheAbyssDragon, () =>
            {
                if (Util.GetOneEnemyBetterThanMyBest() == null)
                {
                    ClientCard albaz = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsOriginalCode(CardId.FallenOfAlbaz));
                    if (albaz == null)
                    {
                        albaz = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsCode(CardId.FallenOfAlbaz));
                    }
                    foreach (ClientCard material in Bot.Graveyard)
                    {
                        if (material != null && material != albaz && material.IsMonster() && material.HasRace(CardRace.Dragon) && !material.IsCode(cannotBeFusionMaterialIdList))
                        {
                            return true;
                        }
                    }
                }
                return false;
            } },
            {CardId.GranguignolTheDuskDragon, () =>
            {
                if (cards == null) return false;
                return true;
            } }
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
