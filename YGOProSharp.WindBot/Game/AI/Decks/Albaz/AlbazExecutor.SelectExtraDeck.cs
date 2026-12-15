namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    private IList<ClientCard> SelectForGranguignolTheDuskDragon(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.ToGrave)
        {
            GranguignolTheDuskDragonSendToGYTarget(cards, out ClientCard target);
            if (target != null)
            {
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        if (hint == HintMsg.SpSummon)
        {
            Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
        {
            {CardId.DespianQuaeritis, () => Enemy.MonsterZone.Any(c => c != null && c.IsFaceup() && c.Attack >= Util.GetBestPower(Bot) && !(c.HasType(CardType.Fusion) && c.Level >= 8)) },
            {CardId.GuidingQuemTheVirtuous, () => Bot.HasInMonstersZone(CardId.MirrorjadeTheIcebladeDragon) || Util.GetOneEnemyBetterThanValue(1500) == null },
            {CardId.DespianLuluwalilith, () => !(Duel.Player == 0 && Bot.HasInHandOrInSpellZone(CardId.BrandedFusion)) }
        };

            foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
            {
                ClientCard target = cards.FirstOrDefault(c => c.IsOriginalCode(pair.Key));
                if (target != null && pair.Value())
                {
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForDespianQuaeritis(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
        {
            {CardId.FallenOfAlbaz, () => CheckAlbazFusion() },
            {CardId.GuidingQuemTheVirtuous, () => !DefaultCheckWhetherCardIdIsNegated(CardId.GuidingQuemTheVirtuous) },
            {CardId.AluberTheJesterOfDespia, () => !DefaultCheckWhetherCardIdIsNegated(CardId.AluberTheJesterOfDespia) },
            {CardId.DespianTragedy, () => true }
        };

        foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
        {
            ClientCard target = cards.FirstOrDefault(card => card.IsCode(pair.Key));
            if (target != null && pair.Value())
            {
                fusionTarget = target;
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForSprindTheIrondashDragon(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
        {
            {CardId.FallenOfAlbaz, () => CheckAlbazFusion() },
            {CardId.SpringansKitt, () => !DefaultCheckWhetherCardIdIsNegated(CardId.SpringansKitt) }
        };

        foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
        {
            ClientCard target = cards.FirstOrDefault(card => card.IsCode(pair.Key));
            if (target != null && pair.Value())
            {
                fusionTarget = target;
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForTitanikladTheAshDragon(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
        {
            {CardId.FallenOfAlbaz, () => CheckAlbazFusion() },
            {CardId.GuidingQuemTheVirtuous, () => !DefaultCheckWhetherCardIdIsNegated(CardId.GuidingQuemTheVirtuous) }
        };

        foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
        {
            ClientCard target = cards.FirstOrDefault(card => card.IsCode(pair.Key));
            if (target != null && pair.Value())
            {
                fusionTarget = target;
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForRindbrummTheStrikingDragon(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.SpSummon)
        {
            Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
            {
                {CardId.FallenOfAlbaz, () => CheckAlbazFusion() },
                {CardId.RindbrummTheStrikingDragon, () => true },
                {CardId.AlbionTheShroudedDragon, () => true }
            };
            foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
            {
                ClientCard target = cards.FirstOrDefault(c => c.IsOriginalCode(pair.Key));
                if (target != null && pair.Value())
                {
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }
        if (hint == HintMsg.ReturnToHand)
        {
            List<ClientCard> problemList = GetProblematicEnemyCardList(false, true, CardType.Monster).Intersect(cards).OrderByDescending(c => c.GetDefensePower()).ToList();
            if (problemList.Count > 0)
            {
                return Util.CheckSelectCount(problemList, cards, min, max);
            }
            ClientCard worstBotMonster = Util.GetWorstBotMonster();
            int worstBotPower = worstBotMonster == null ? 0 : worstBotMonster.GetDefensePower();
            List<ClientCard> dangerList = cards.Where(c => c.IsFaceup() && c.Controller == 1 && c.GetDefensePower() > worstBotPower).OrderByDescending(c => c.GetDefensePower()).ToList();
            if (dangerList.Count > 0)
            {
                return Util.CheckSelectCount(dangerList, cards, min, max);
            }
            List<int> checkIdList = new List<int> { CardId.AluberTheJesterOfDespia, CardId.SpringansKitt };
            foreach (int checkId in checkIdList)
            {
                ClientCard target = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(checkId));
                if (target != null)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
            List<ClientCard> enemyMonsterList = cards.Where(c => c.Controller == 1).OrderByDescending(c => c.GetDefensePower()).ToList();
            if (enemyMonsterList.Count > 0)
            {
                return Util.CheckSelectCount(enemyMonsterList, cards, min, max);
            }
            return Util.CheckSelectCount(cards.Where(c => c.Controller == 0).OrderByDescending(c => c.GetDefensePower()).ToList(), cards, min, max);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForAlbionTheBrandedDragon(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, cancelable) = prompt;
        if (hint == HintMsg.SpSummon)
        {
            AlbionTheBrandedDragonFusionTarget(cards, out ClientCard target);
            if (target != null)
            {
                fusionTarget = target;
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        if (hint == HintMsg.FusionMaterial && fusionTarget != null)
        {
            if (fusionTarget.IsCode(CardId.BorreloadFuriousDragon))
            {
                // select 2 dark dragon monster
                foreach (CardLocation loc in new[] { CardLocation.Grave, CardLocation.Hand, CardLocation.MonsterZone })
                {
                    List<ClientCard> cardsInLoc = cards.Where(c => c.Location == loc).OrderBy(c => c.GetDefensePower()).ToList();
                    int banishedAlbazCount = Bot.Banished.Where(c => c.IsOriginalCode(CardId.FallenOfAlbaz)).Count();
                    banishedAlbazCount += selectedFusionMaterial.Where(c => c.IsOriginalCode(CardId.FallenOfAlbaz)).Count();
                    foreach (ClientCard target in cardsInLoc)
                    {
                        // keep albaz
                        if (target.IsOriginalCode(CardId.FallenOfAlbaz) && banishedAlbazCount > 0)
                        {
                            continue;
                        }
                        selectedFusionMaterial.Add(target);
                        return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                    }
                }
            }
            if (fusionTarget.IsCode(CardId.DespianQuaeritis))
            {
                // select despain
                if (selectedFusionMaterial.Count == 0)
                {
                    foreach (CardLocation loc in new[] { CardLocation.Grave, CardLocation.Hand, CardLocation.MonsterZone })
                    {
                        List<ClientCard> cardsInLoc = cards.Where(c => c.Location == loc && c.HasSetcode(SetcodeDespain) && (loc != CardLocation.Grave || !CheckWhetherShouldKeepInGrave(c)))
                            .OrderBy(c => c.GetDefensePower()).ToList();
                        if (cardsInLoc.Count > 0)
                        {
                            selectedFusionMaterial.Add(cardsInLoc[0]);
                            return Util.CheckSelectCount(cardsInLoc, cards, min, max);
                        }
                    }
                }
                // select light/dark
                else
                {
                    foreach (CardLocation loc in new[] { CardLocation.Grave, CardLocation.Hand, CardLocation.MonsterZone })
                    {
                        List<ClientCard> cardsInLoc = cards.Where(c => c.Location == loc && c.HasAttribute(CardAttribute.Light | CardAttribute.Dark) && (loc != CardLocation.Grave || !CheckWhetherShouldKeepInGrave(c)))
                            .OrderBy(c => c.GetDefensePower()).ToList();
                        if (cardsInLoc.Count > 0)
                        {
                            if (!activatedCardIdList.Contains(CardId.TriBrigadeMercourier + 1))
                            {
                                ClientCard mercourier = cardsInLoc.FirstOrDefault(c => c.IsCode(CardId.TriBrigadeMercourier));
                                if (mercourier != null)
                                {
                                    selectedFusionMaterial.Add(mercourier);
                                    return Util.CheckSelectCount(new List<ClientCard> { mercourier }, cards, min, max);
                                }
                            }
                            if (!activatedCardIdList.Contains(CardId.DespianTragedy) && Bot.HasInDeck(CardId.AluberTheJesterOfDespia, CardId.GuidingQuemTheVirtuous))
                            {
                                ClientCard tragedy = cardsInLoc.FirstOrDefault(c => c.IsCode(CardId.DespianTragedy));
                                if (tragedy != null)
                                {
                                    selectedFusionMaterial.Add(tragedy);
                                    return Util.CheckSelectCount(new List<ClientCard> { tragedy }, cards, min, max);
                                }
                            }

                            selectedFusionMaterial.Add(cardsInLoc[0]);
                            return Util.CheckSelectCount(cardsInLoc, cards, min, max);
                        }
                    }
                }
            }
            if (fusionTarget.IsCode(albazFusionMonster))
            {
                // selecting albaz
                if (selectedFusionMaterial.Count == 0)
                {
                    foreach (CardLocation loc in new[] { CardLocation.Grave, CardLocation.MonsterZone, CardLocation.Hand })
                    {
                        ClientCard albaz = cards.Where(c => c.IsCode(CardId.FallenOfAlbaz) && c.Location == loc).OrderBy(c => c.GetDefensePower()).FirstOrDefault();
                        if (albaz != null)
                        {
                            selectedFusionMaterial.Add(albaz);
                            return Util.CheckSelectCount(new List<ClientCard> { albaz }, cards, min, max);
                        }
                    }
                }
                else
                {
                    if (fusionTarget.IsOriginalCode(CardId.AlbaLenatusTheAbyssDragon) && cancelable)
                    {
                        return null;
                    }
                    List<Func<ClientCard, bool>> funcList = new List<Func<ClientCard, bool>>
                    {
                        (c) => c.Location == CardLocation.Grave && !CheckWhetherShouldKeepInGrave(c),
                        (c) => c.Location == CardLocation.MonsterZone && c.GetDefensePower() <= 2000,
                        (c) => c.Location == CardLocation.Grave,
                        (c) => c.Location == CardLocation.Hand,
                        (c) => c.Location == CardLocation.MonsterZone
                    };
                    foreach (Func<ClientCard, bool> func in funcList)
                    {
                        List<ClientCard> targetList = cards.Where(c => func(c)).OrderBy(c => c.GetDefensePower()).ToList();
                        if (targetList.Count > 0)
                        {
                            selectedFusionMaterial.Add(targetList[0]);
                            return Util.CheckSelectCount(new List<ClientCard> { targetList[0] }, cards, min, max);
                        }
                    }
                }
            }
        }
        if (hint == HintMsg.OperateCard)
        {
            Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
            {
                {CardId.BrandedInHighSpirits, () => Bot.HasInMonstersZone(CardId.GuidingQuemTheVirtuous) && BrandedInHighSpiritsActivateCheck() },
                {CardId.BrightestBlazingBrandedKing, () => Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.IsCode(albazFusionMonster)) },
                {CardId.BrandedInRed, () => Bot.Graveyard.Any(c => c != null && (c.HasSetcode(SetcodeDespain) || c.IsCode(CardId.FallenOfAlbaz))) },
                {CardId.BrandedRetribution, () => Bot.Graveyard.Where(c => c != null && c.IsCode(albazFusionMonster)).Count() > 1 },
                {CardId.BrandedFusion, () => Bot.HasInDeck(CardId.FallenOfAlbaz) },
                {CardId.BrandedBeast, () => Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeBystial)) },
                {CardId.BrandedLost, () => true },
                {CardId.BrandedInWhite, () => true }
            };

            foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
            {
                ClientCard target = cards.FirstOrDefault(c => c.IsOriginalCode(pair.Key));
                if (target != null && pair.Value())
                {
                    fusionTarget = target;
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForDespianLuluwalilith(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.Disable)
        {
            List<ClientCard> enemyCardList = cards.Where(c => c.IsFaceup() && c.Controller == 1).ToList();
            List<ClientCard> problemCardList = GetProblematicEnemyCardList(false, false, 0).Intersect(enemyCardList).ToList();
            if (problemCardList.Count > 0)
            {
                return Util.CheckSelectCount(Util.ShuffleList(problemCardList), cards, min, max);
            }
            List<ClientCard> monsterList = GetMonsterListForTargetNegate(false, 0).Intersect(enemyCardList).ToList();
            if (monsterList.Count > 0)
            {
                return Util.CheckSelectCount(Util.ShuffleList(monsterList), cards, min, max);
            }
            if (enemyCardList.Count > 0)
            {
                return Util.CheckSelectCount(Util.ShuffleList(enemyCardList), cards, min, max);
            }
        }
        if (hint == HintMsg.SpSummon)
        {
            foreach (CardLocation loc in new[] { CardLocation.Deck, CardLocation.Hand })
            {
                foreach (int checkId in new List<int> { CardId.BlazingCartesiaTheVirtuous, CardId.GuidingQuemTheVirtuous })
                {
                    ClientCard target = cards.FirstOrDefault(c => c.Location == loc && c.IsOriginalCode(checkId));
                    if (target != null)
                    {
                        return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                    }
                }
            }
        }
        return SelectFallback(prompt);
    }
}
