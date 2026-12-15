namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    public bool BlazingCartesiaTheVirtuousSummon()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
        bool checkFlag = Bot.HasInHandOrInSpellZone(CardId.BrandedOpening) && !activatedCardIdList.Contains(CardId.AluberTheJesterOfDespia) && Bot.HasInDeck(CardId.AluberTheJesterOfDespia);
        checkFlag |= Bot.HasInHand(CardId.AlbionTheShroudedDragon) && !activatedCardIdList.Contains(CardId.AlbionTheShroudedDragon);
        checkFlag |= Bot.HasInHandOrHasInMonstersZone(CardId.BystialSaronir) && !activatedCardIdList.Contains(CardId.BystialSaronir + 1);
        if (Bot.HasInExtra(CardId.GranguignolTheDuskDragon))
        {
            bool hasMaterial = Bot.Hand.Any(c => c != Card && c.Attack < 2000 && c.HasAttribute(CardAttribute.Light | CardAttribute.Dark));
            hasMaterial |= Bot.MonsterZone.Any(c => c != null && !c.IsCode(cannotBeFusionMaterialIdList) && c.Attack < 2000 && c.HasAttribute(CardAttribute.Light | CardAttribute.Dark));
            checkFlag |= hasMaterial;
        }

        if (checkFlag)
        {
            summoned = true;
            return true;
        }

        return false;
    }

    public bool BlazingCartesiaTheVirtuousActivate()
    {
        // sp summon
        if (Card.Location == CardLocation.Hand)
        {
            if (CheckShouldNoMoreSpSummon(CardLocation.Hand) || CheckWhetherNegated(true, true, CardType.Monster)) return false;
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        // fusion
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
            if (Duel.CurrentChain.Any(c => c != null && c.Controller == 0 && c.IsCode(CardId.BrandedInRed))) return false;
            List<ClientCard> materialList = Bot.MonsterZone.Where(c => c != null && c.Attack <= 2500 && !c.IsCode(cannotBeFusionMaterialIdList)).ToList();
            materialList.AddRange(Bot.Hand.Where(c => c.IsMonster()
                && !(CheckWhetherCanSummon() &&
                    ((!activatedCardIdList.Contains(CardId.AluberTheJesterOfDespia) && c.IsCode(CardId.AluberTheJesterOfDespia))
                    || (!activatedCardIdList.Contains(CardId.SpringansKitt) && c.IsCode(CardId.SpringansKitt)))
                    )
                )
            );

            // escape target
            ClientCard lastCahinCard = Util.GetLastChainCard();
            if (lastCahinCard != null && Duel.LastChainPlayer == 1)
            {
                List<ClientCard> chainTargetList = Duel.LastChainTargets.Where(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone
                        && (!c.IsCode(cannotBeFusionMaterialIdList) || c.Attack <= 2500)).ToList();
                if (chainTargetList.Count > 0)
                {
                    if (lastCahinCard.IsCode(targetNegateIdList))
                    {
                        chainTargetList = chainTargetList.Where(c => c.Attack <= 2500).ToList();
                    }
                    BlazingCartesiaTheVirtuousFusionCheck(Bot.ExtraDeck, 0, materialList, chainTargetList,
                        out ClientCard _fusionTarget, out List<ClientCard> usedMaterialList);

                    if (_fusionTarget != null)
                    {
                        Logger.DebugWriteLine("cartesia prepare fusion1: " + _fusionTarget.Name);
                        cartesiaMaterialList.AddRange(usedMaterialList.Intersect(chainTargetList));
                        activatedCardIdList.Add(Card.Id + 1);
                        return true;
                    }
                }
            }

            // fusion shrouded
            bool skipShroudedFlag = CheckWhetherCanSummon() && !activatedCardIdList.Contains(CardId.AluberTheJesterOfDespia) && Bot.HasInHand(CardId.AluberTheJesterOfDespia);
            skipShroudedFlag |= CheckWhetherCanSummon() && !activatedCardIdList.Contains(CardId.SpringansKitt) && Bot.HasInHand(CardId.SpringansKitt);
            if (!skipShroudedFlag)
            {
                ClientCard shrouded = Duel.CurrentChain.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Hand && c.IsOriginalCode(CardId.AlbionTheShroudedDragon));
                if (shrouded != null)
                {
                    BlazingCartesiaTheVirtuousFusionCheck(Bot.ExtraDeck, 0, materialList, new List<ClientCard> { shrouded },
                        out ClientCard _fusionTarget, out List<ClientCard> usedMaterialList);

                    if (_fusionTarget != null)
                    {
                        Logger.DebugWriteLine("cartesia prepare fusion2: " + _fusionTarget.Name);
                        cartesiaMaterialList.AddRange(usedMaterialList.Intersect(new List<ClientCard> { shrouded }));
                        activatedCardIdList.Add(Card.Id + 1);
                        return true;
                    }
                }
            }

            bool shouldActivateFlag = Duel.Player == 0 && !CheckShouldNoMoreSpSummon(CardLocation.Extra) || Duel.Player == 1;

            // summon mirrorjade
            bool checkMirrorJadeFlag = !(Bot.HasInMonstersZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true) || Bot.HasInSpellZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true))
                && shouldActivateFlag;
            if (checkMirrorJadeFlag)
            {
                BlazingCartesiaTheVirtuousFusionCheck(Bot.ExtraDeck, CardId.MirrorjadeTheIcebladeDragon, materialList, null,
                    out ClientCard _fusionTarget, out _);

                if (_fusionTarget != null)
                {
                    Logger.DebugWriteLine("cartesia prepare fusion3: " + _fusionTarget.Name);
                    cartesiaSummonGoal = CardId.MirrorjadeTheIcebladeDragon;
                    activatedCardIdList.Add(Card.Id + 1);
                    return true;
                }
            }

            // summon dusk dragon
            if (shouldActivateFlag && Duel.Player == 0)
            {
                Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
                {
                    {CardId.BystialSaronir, () => !activatedCardIdList.Contains(CardId.BystialSaronir + 1) && !DefaultCheckWhetherCardIdIsNegated(CardId.BystialSaronir) },
                    {CardId.DespianTragedy, () => !activatedCardIdList.Contains(CardId.DespianTragedy) && !DefaultCheckWhetherCardIdIsNegated(CardId.DespianTragedy) }
                };
                foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
                {
                    ClientCard targetMaterial = materialList.FirstOrDefault(c => c.IsCode(pair.Key));
                    if (targetMaterial != null && pair.Value())
                    {
                        BlazingCartesiaTheVirtuousFusionCheck(Bot.ExtraDeck, CardId.GranguignolTheDuskDragon, materialList, new List<ClientCard> { targetMaterial },
                            out ClientCard _fusionTarget, out List<ClientCard> usedMaterialList);
                        if (_fusionTarget != null)
                        {
                            Logger.DebugWriteLine("cartesia prepare fusion4: " + _fusionTarget.Name);
                            cartesiaSummonGoal = CardId.GranguignolTheDuskDragon;
                            cartesiaMaterialList.Add(targetMaterial);
                            activatedCardIdList.Add(Card.Id + 1);
                            return true;
                        }
                    }
                }
            }

            // summon sanctifire
            if (shouldActivateFlag)
            {
                BlazingCartesiaTheVirtuousFusionCheck(Bot.ExtraDeck, CardId.AlbionTheSanctifireDragon, materialList, new List<ClientCard> { Card},
                    out ClientCard _fusionTarget, out List<ClientCard> usedMaterialList);
                if (_fusionTarget != null)
                {
                    Logger.DebugWriteLine("cartesia prepare fusion5: " + _fusionTarget.Name);
                    cartesiaSummonGoal = CardId.AlbionTheSanctifireDragon;
                    cartesiaMaterialList.Add(Card);
                    activatedCardIdList.Add(Card.Id + 1);
                    return true;
                }
            }

            if (shouldActivateFlag && GetProblematicEnemyMonster(0, true, true, CardType.Monster) != null)
            {
                BlazingCartesiaTheVirtuousFusionCheck(Bot.ExtraDeck, CardId.BorreloadFuriousDragon, materialList, null,
                    out ClientCard _fusionTarget, out _);

                if (_fusionTarget != null)
                {
                    Logger.DebugWriteLine("cartesia prepare fusion6: " + _fusionTarget.Name);
                    cartesiaSummonGoal = CardId.BorreloadFuriousDragon;
                    activatedCardIdList.Add(Card.Id + 1);
                    return true;
                }
            }

            if (shouldActivateFlag)
            {
                bool checkFlag = Duel.Player == 0 && CurrentTiming == -1;
                checkFlag |= Duel.Player == 1 && (CurrentTiming & hintTimingMainEnd) != 0;
                if (checkFlag)
                {
                    BlazingCartesiaTheVirtuousFusionCheck(Bot.ExtraDeck, 0, materialList, null,
                        out ClientCard _fusionTarget, out _);

                    if (_fusionTarget != null)
                    {
                        Logger.DebugWriteLine("cartesia prepare fusion7: " + _fusionTarget.Name);
                        activatedCardIdList.Add(Card.Id + 1);
                        return true;
                    }
                }
            }
        }
        return false;
    }

    public bool BlazingCartesiaTheVirtuousActivateInGrave()
    {
        // recycle
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
            activatedCardIdList.Add(Card.Id + 2);
            return true;
        }
        return false;
    }

    public void BlazingCartesiaTheVirtuousFusionCheck(
        IList<ClientCard> canSummonList, int mustSummonId,
        List<ClientCard> materialList, List<ClientCard> mustMaterialList,
        out ClientCard fusionTarget, out List<ClientCard> selectedFusionMaterialList)
    {
        fusionTarget = null;
        selectedFusionMaterialList = new List<ClientCard>();

        Dictionary<int, List<Func<ClientCard, bool>>> checkDict = new Dictionary<int, List<Func<ClientCard, bool>>>
        {
            {CardId.GranguignolTheDuskDragon, new List<Func<ClientCard, bool>>{
                (c) => c.IsCode(CardId.BlazingCartesiaTheVirtuous),
                (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Light | CardAttribute.Dark)
            } },
            {CardId.AlbionTheSanctifireDragon, new List<Func<ClientCard, bool>>{
                (c) => c.IsCode(CardId.FallenOfAlbaz),
                (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Light) && c.HasRace(CardRace.SpellCaster)
            } },
            {CardId.MirrorjadeTheIcebladeDragon, new List<Func<ClientCard, bool>>
            {
                (c) => c.IsCode(CardId.FallenOfAlbaz),
                (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)
            } },
            {CardId.AlbionTheBrandedDragon, new List<Func<ClientCard, bool>>
            {
                (c) => c.IsCode(CardId.FallenOfAlbaz),
                (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Light)
            } },
            {CardId.LubellionTheSearingDragon, new List<Func<ClientCard, bool>>
            {
                (c) => c.IsCode(CardId.FallenOfAlbaz),
                (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Dark)
            } },
            {CardId.DespianQuaeritis, new List<Func<ClientCard, bool>>
            {
                (c) => c.HasSetcode(SetcodeDespain),
                (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Light | CardAttribute.Dark)
            } },
            {CardId.BorreloadFuriousDragon, new List<Func<ClientCard, bool>>
            {
                (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Dark) && c.HasRace(CardRace.Dragon),
                (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Dark) && c.HasRace(CardRace.Dragon)
            } }
        };
        Dictionary<int, Func<ClientCard, ClientCard, bool>> extraCheckDict = new Dictionary<int, Func<ClientCard, ClientCard, bool>>
        {
            {CardId.AlbionTheSanctifireDragon, (c1, c2) =>
            {
                int reviveCount = Bot.Graveyard.Count(c => c != null && c.IsMonster() && c.IsCanRevive());
                reviveCount += Enemy.Graveyard.Count(c => c != null && c.IsMonster() && c.IsCanRevive());
                if (!DefaultCheckWhetherBotWillBeBanished(CardType.Monster) ||
                    (CurrentTiming & hintTimingMainEnd) > 0 && Util.GetOneEnemyBetterThanValue(Card.GetDefensePower()) != null
                        && Util.GetOneEnemyBetterThanValue(3000) == null)
                {
                    reviveCount += 2;
                }
                return reviveCount >= 2;
            } },
            {CardId.LubellionTheSearingDragon, (c1, c2) => Bot.Hand.Count(c => c != c1 && c != c2) > 0 },
            {CardId.MirrorjadeTheIcebladeDragon, (c1, c2) => !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra) &&
                !Bot.HasInMonstersZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true) && !Bot.HasInSpellZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true) }
        };

        foreach (KeyValuePair<int, List<Func<ClientCard, bool>>> pair in checkDict)
        {
            if (mustSummonId > 0 && mustSummonId != pair.Key) continue;
            ClientCard currentFusionTarget = canSummonList.FirstOrDefault(c => c != null && c.IsCode(pair.Key));
            if (currentFusionTarget == null) continue;
            extraCheckDict.TryGetValue(pair.Key, out var extraCheck);
            var materials = FusionMaterialPair.Find(materialList, mustMaterialList, pair.Value[0], pair.Value[1], extraCheck);
            if (materials.Count == 0) continue;
            fusionTarget = currentFusionTarget;
            selectedFusionMaterialList = materials;
            return;
        }
    }
}
