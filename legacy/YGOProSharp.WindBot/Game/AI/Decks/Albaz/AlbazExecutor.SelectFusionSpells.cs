namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    private IList<ClientCard> SelectForNadirServant(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.ToGrave)
        {
            if (summoned)
            {
                if (Bot.HasInDeck(CardId.BlazingCartesiaTheVirtuous))
                {
                    ClientCard lulu = cards.FirstOrDefault(c => c.IsOriginalCode(CardId.DespianLuluwalilith));
                    if (lulu != null)
                    {
                        return Util.CheckSelectCount(new List<ClientCard> { lulu }, cards, min, max);
                    }
                }
                if (!Bot.MonsterZone.Any(c => c != null && c.HasType(CardType.Fusion)) && Bot.HasInDeck(CardId.SpringansKitt))
                {
                    ClientCard ironDragon = cards.FirstOrDefault(c => c.IsOriginalCode(CardId.SprindTheIrondashDragon));
                    if (ironDragon != null)
                    {
                        return Util.CheckSelectCount(new List<ClientCard> { ironDragon }, cards, min, max);
                    }
                }
            }
            NadirServantActivateCheck(cards, true, out ClientCard target);
            if (target != null)
            {
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForFusionDeployment(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        int summonId = FusionDeploymentSpSummonTarget();
        if (summonId > 0)
        {
            if (hint == HintMsg.Confirm)
            {
                if (summonId == CardId.BlazingCartesiaTheVirtuous)
                {
                    ClientCard target = cards.FirstOrDefault(card => card.IsCode(CardId.GranguignolTheDuskDragon));
                    if (target != null)
                    {
                        return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                    }
                }
                else if (summonId == CardId.FallenOfAlbaz)
                {
                    List<ClientCard> shuffleList = Util.ShuffleList(cards);
                    foreach (ClientCard target in shuffleList)
                    {
                        if (target.IsCode(albazFusionMonster))
                        {
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                }
            }
            if (hint == HintMsg.SpSummon)
            {
                foreach (ClientCard target in cards)
                {
                    if (target.IsCode(summonId))
                    {
                        return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                    }
                }
            }
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForBrandedInWhite(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, cancelable) = prompt;
        if (hint == HintMsg.SpSummon)
        {
            BrandedInWhiteFusionTarget(cards, out ClientCard target);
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
            if (fusionTarget.IsCode(CardId.GuardianChimera))
            {
                List<ClientCard> goalMaterialList = ChimeraFusionMaterialList().Intersect(cards).ToList();
                if (goalMaterialList.Count > 0)
                {
                    return Util.CheckSelectCount(goalMaterialList, cards, min, max);
                }
            }
            if (fusionTarget.IsCode(albazFusionMonster))
            {
                // selecting albaz
                if (selectedFusionMaterial.Count == 0)
                {
                    foreach (CardLocation loc in new[] { CardLocation.Grave, CardLocation.MonsterZone, CardLocation.Hand })
                    {
                        ClientCard albaz = cards.Where(c => c.IsCode(CardId.FallenOfAlbaz)).OrderBy(c => c.GetDefensePower()).FirstOrDefault();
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
                    if (Util.IsTurn1OrMain2())
                    {
                        ClientCard duskDragon = cards.FirstOrDefault(c => c.IsCode(CardId.GranguignolTheDuskDragon) && c.Location == CardLocation.MonsterZone && !DefaultCheckWhetherBotWillBeBanished(c));
                        if (duskDragon != null)
                        {
                            selectedFusionMaterial.Add(duskDragon);
                            return Util.CheckSelectCount(new List<ClientCard> { duskDragon }, cards, min, max);
                        }
                    }
                    List<Func<ClientCard, bool>> funcList = new List<Func<ClientCard, bool>>
                    {
                        (c) => c.Location == CardLocation.Grave && !CheckWhetherShouldKeepInGrave(c),
                        (c) => c.Location == CardLocation.MonsterZone && c.GetDefensePower() <= 2000,
                        (c) => c.Location == CardLocation.Hand,
                        (c) => c.Location == CardLocation.Grave,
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
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForBrandedFusion(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.SpSummon)
        {
            Dictionary<int, Func<bool>> brandedFusionCheckDict = new Dictionary<int, Func<bool>>
            {
                {CardId.TitanikladTheAshDragon, () => Enemy.HasInMonstersZone(CardId.KashtiraAriseHeart) },
                {CardId.RindbrummTheStrikingDragon,  () => DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck) && Bot.HasInDeck(CardId.TriBrigadeMercourier)},
                {CardId.AlbionTheSanctifireDragon, () => CheckShouldNoMoreSpSummon(CardLocation.Extra)},
                {CardId.AlbionTheBrandedDragon, () => {
                    bool checkFlag = Bot.Graveyard.Any(c => c != null && c.IsMonster() && c.HasAttribute(CardAttribute.Dark) && !c.IsCode(cannotBeFusionMaterialIdList));
                    checkFlag |= Bot.HasInHandOrHasInMonstersZone(CardId.TriBrigadeMercourier);
                    checkFlag |= Bot.GetMonsters().Any(c => c.GetDefensePower() <= 1800 && c.HasAttribute(CardAttribute.Dark) && !c.IsCode(cannotBeFusionMaterialIdList));
                    return checkFlag;
                } },
                {CardId.LubellionTheSearingDragon, () => !CheckWhetherNegated(true, true, CardType.Monster) && Bot.Hand.Count > 0 },
                {CardId.MirrorjadeTheIcebladeDragon, () => Bot.HasInMonstersZone(new List<int>{
                    CardId.GranguignolTheDuskDragon, CardId.AlbionTheBrandedDragon, CardId.LubellionTheSearingDragon}) }
            };

            foreach (KeyValuePair<int, Func<bool>> pair in brandedFusionCheckDict)
            {
                ClientCard target = cards.FirstOrDefault(card => card.IsCode(pair.Key));
                if (target != null && pair.Value())
                {
                    fusionTarget = target;
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }
        if (hint == HintMsg.FusionMaterial)
        {
            // selecting albaz
            if (selectedFusionMaterial.Count == 0)
            {
                foreach (CardLocation loc in new[] { CardLocation.Deck, CardLocation.Hand, CardLocation.MonsterZone })
                {
                    ClientCard target = cards.FirstOrDefault(c => c.IsOriginalCode(CardId.FallenOfAlbaz) && c.Location == loc);
                    if (target != null)
                    {
                        selectedFusionMaterial.Add(target);
                        return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                    }
                }
            }
            // selecting another material
            if (fusionTarget != null)
            {
                Dictionary<int, List<int>> materialDict = new Dictionary<int, List<int>>
                {
                    { CardId.AlbionTheSanctifireDragon, new List<int>{CardId.BlazingCartesiaTheVirtuous, _CardId.EffectVeiler, CardId.GuidingQuemTheVirtuous} },
                    { CardId.MirrorjadeTheIcebladeDragon, new List<int>{CardId.GranguignolTheDuskDragon, CardId.AlbionTheBrandedDragon, CardId.DespianLuluwalilith } },
                    { CardId.LubellionTheSearingDragon, new List<int>{
                        CardId.DespianTragedy, CardId.BystialSaronir, CardId.AlbionTheShroudedDragon, CardId.AluberTheJesterOfDespia, CardId.TriBrigadeMercourier } },
                    { CardId.TitanikladTheAshDragon, new List<int>{CardId.TheBystialLubellion, CardId.AlbionTheShroudedDragon, CardId.BystialSaronir} },
                    { CardId.RindbrummTheStrikingDragon, new List<int>{CardId.TriBrigadeMercourier, CardId.SpringansKitt } },
                    { CardId.AlbionTheBrandedDragon, new List<int>{CardId.TheBystialLubellion, CardId.BlazingCartesiaTheVirtuous, CardId.GuidingQuemTheVirtuous } }
                };
                materialDict.TryGetValue(fusionTarget.GetOriginCode(), out List<int> checkIdList);
                if (checkIdList != null && checkIdList.Count > 0)
                {
                    foreach (CardLocation location in new List<CardLocation> { CardLocation.Deck, CardLocation.Hand, CardLocation.MonsterZone })
                    {
                        foreach (int checkId in checkIdList)
                        {
                            ClientCard target = cards.FirstOrDefault(c => c.Location == location && c.IsCode(checkId));
                            if (target != null)
                            {
                                selectedFusionMaterial.Add(target);
                                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                            }
                        }
                    }
                }
            }
        }
        return SelectFallback(prompt);
    }
}
