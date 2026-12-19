namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    private delegate List<ClientCard> SelectFusionMaterials(
        List<ClientCard> candidates, List<ClientCard> required,
        List<Func<ClientCard, bool>> requirements, Func<List<ClientCard>, bool> accept);

    private sealed record FusionRule(
        int TargetId,
        List<Func<ClientCard, bool>> Requirements,
        Func<List<ClientCard>, bool> Accept,
        SelectFusionMaterials Select);

    public bool BrandedInRedActivate()
    {
        ClientCard targetCard = BrandedInRedActivateCheck(true);
        if (targetCard != null)
        {
            AI.SelectCard(targetCard);
            SelectSTPlace(Card, true);
            return true;
        }
        return false;
    }

    public ClientCard BrandedInRedActivateCheck(bool updateMaterialList = false)
    {
        if (CheckWhetherNegated(true, true, CardType.Spell) || activatedCardIdList.Contains(CardId.BrandedInRed)) return null;
        if (Duel.CurrentChain.Any(c => c != null && c.Controller == 0 && c.IsCode(CardId.BlazingCartesiaTheVirtuous))) return null;
        if (Duel.CurrentChain.Any(c => c != null && c.Controller == 0 && c.IsCode(CardId.AlbionTheBrandedDragon))
            && !Util.ChainContainPlayer(1)) return null;
        if (nadirActivated) return null;

        List<ClientCard> materialList = Bot.MonsterZone.Where(c => c != null && c.Attack <= 2500 && !c.IsCode(cannotBeFusionMaterialIdList)).ToList();
        materialList.AddRange(Bot.Hand.Where(c => c.IsMonster()
            && !(CheckWhetherCanSummon() &&
                ((!activatedCardIdList.Contains(CardId.AluberTheJesterOfDespia) && c.IsCode(CardId.AluberTheJesterOfDespia))
                || (!activatedCardIdList.Contains(CardId.SpringansKitt) && c.IsCode(CardId.SpringansKitt)))
                )
            )
        );

        List<ClientCard> graveTargetList = Bot.Graveyard.Where(c => c != null && c.IsMonster() && !c.HasType(CardType.Fusion | CardType.Synchro)
                        && (c.IsCode(CardId.FallenOfAlbaz) || c.HasSetcode(SetcodeDespain))).ToList();

        // select targeted monster
        if (Duel.LastChainPlayer == 1)
        {
            // escape grave monster
            List<ClientCard> targetedList = Duel.LastChainTargets.Where(c => c != null && c.Location == CardLocation.Grave && c.Controller == 0
                && !c.HasType(CardType.Fusion | CardType.Synchro) && (c.IsCode(CardId.FallenOfAlbaz) || c.HasSetcode(SetcodeDespain))).ToList();

            if (targetedList.Count > 0)
            {
                foreach (ClientCard target in targetedList)
                {
                    List<ClientCard> newMaterialList = new List<ClientCard>(materialList) { target };
                    BrandedInRedFusionCheck(Bot.ExtraDeck, 0, newMaterialList, new List<ClientCard> { target }, out ClientCard _fusionTarget, out _);
                    if (_fusionTarget != null)
                    {
                        if (updateMaterialList) Logger.DebugWriteLine("Red prepare fusion 1: " + _fusionTarget.Name);
                        return target;
                    }
                }
            }

            // escape target
            ClientCard lastCahinCard = Util.GetLastChainCard();
            if (lastCahinCard != null)
            {
                List<ClientCard> chainTargetList = Duel.LastChainTargets.Where(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone
                        && (!c.IsCode(cannotBeFusionMaterialIdList) || c.Attack <= 2500)).ToList();
                if (chainTargetList.Count > 0)
                {
                    if (lastCahinCard.IsCode(targetNegateIdList))
                    {
                        chainTargetList = chainTargetList.Where(c => c.Attack <= 2500 && !c.IsCode(CardId.AlbionTheBrandedDragon)).ToList();
                    }

                    foreach (ClientCard target in graveTargetList)
                    {
                        List<ClientCard> newMaterialList = new List<ClientCard>(materialList) { target };
                        BrandedInRedFusionCheck(Bot.ExtraDeck, 0, newMaterialList, chainTargetList,
                            out ClientCard _fusionTarget, out List<ClientCard> usedMaterialList);

                        if (_fusionTarget != null)
                        {
                            if (updateMaterialList)
                            {
                                Logger.DebugWriteLine("Red prepare fusion 2: " + _fusionTarget.Name);
                                brandedInRedMaterialList.AddRange(usedMaterialList.Intersect(chainTargetList));
                            }
                            return target;
                        }
                    }
                }
            }
        }

        bool shouldSummonFirst = Duel.Player == 0 && (Duel.Phase <= DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) && !summoned
            && (Bot.HasInHand(new int[] { CardId.AluberTheJesterOfDespia, CardId.GuidingQuemTheVirtuous, CardId.SpringansKitt })
            || Bot.HasInHand(CardId.FallenOfAlbaz) && CheckAlbazFusion(Card));
        bool idleFlag = Duel.Player == 1 || CurrentTiming == -1;

        if (shouldSummonFirst || !idleFlag) return null;

        // for fusion searing dragon
        if (!Bot.MonsterZone.Any(c => c != null && c.HasType(CardType.Fusion)) && Duel.LastChainPlayer != 0
                && !CheckWhetherNegated(true, true, CardType.Monster) && !activatedCardIdList.Contains(CardId.LubellionTheSearingDragon))
        {
            foreach (ClientCard target in graveTargetList)
            {
                List<ClientCard> newMaterialList = new List<ClientCard>(materialList) { target };
                BrandedInRedFusionCheck(Bot.ExtraDeck, CardId.LubellionTheSearingDragon, newMaterialList, new List<ClientCard> { target }, out ClientCard _fusionTarget, out _);
                if (_fusionTarget != null)
                {
                    return target;
                }
            }
        }

        // remove cards
        List<ClientCard> problemCardList = GetProblematicEnemyCardList(false, false, CardType.Monster);
        if (problemCardList.Count > 0 || (Duel.Phase == DuelPhase.End && Duel.Player == 1))
        {
            if (DefaultCheckWhetherBotCanDraw())
            {
                foreach (ClientCard target in graveTargetList)
                {
                    List<ClientCard> newMaterialList = new List<ClientCard>(materialList) { target };
                    BrandedInRedFusionCheck(Bot.ExtraDeck, CardId.GuardianChimera, newMaterialList, new List<ClientCard> { target }, out ClientCard _fusionTarget, out _);
                    if (_fusionTarget != null)
                    {
                        if (updateMaterialList) Logger.DebugWriteLine("Red prepare fusion 3: " + _fusionTarget.Name);
                        return target;
                    }
                }
            }

            foreach (ClientCard target in graveTargetList)
            {
                List<ClientCard> newMaterialList = new List<ClientCard>(materialList) { target };
                BrandedInRedFusionCheck(Bot.ExtraDeck, CardId.BorreloadFuriousDragon, newMaterialList, new List<ClientCard> { target }, out ClientCard _fusionTarget, out _);
                if (_fusionTarget != null)
                {
                    if (updateMaterialList) Logger.DebugWriteLine("Red prepare fusion 4: " + _fusionTarget.Name);
                    return target;
                }
            }
        }

        return null;
    }

    public void BrandedInRedFusionCheck(
        IList<ClientCard> canSummonList, int mustSummonId,
        List<ClientCard> materialList, List<ClientCard> mustMaterialList,
        out ClientCard fusionTarget, out List<ClientCard> selectedFusionMaterialList)
    {
        fusionTarget = null;
        selectedFusionMaterialList = new List<ClientCard>();
        FusionRule[] rules =
        {
            new(
                CardId.MirrorjadeTheIcebladeDragon, new List<Func<ClientCard, bool>>
                {
                    (c) => c.IsCode(CardId.FallenOfAlbaz),
                    (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)
                },
                (l) => !Bot.HasInMonstersZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true) && !Bot.HasInSpellZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true),
                BrandedInRedUsing2SubFunc
            ),
            new(
                CardId.LubellionTheSearingDragon, new List<Func<ClientCard, bool>>
                {
                    (c) => c.IsCode(CardId.FallenOfAlbaz),
                    (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Dark)
                },
                (l) => !Bot.HasInMonstersZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true) && !Bot.HasInSpellZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true)
                    && Bot.Hand.Count(c => !l.Contains(c)) > 0 && !activatedCardIdList.Contains(CardId.LubellionTheSearingDragon),
                BrandedInRedUsing2SubFunc
            ),
            new(
                CardId.GuardianChimera,
                null,
                null,
                BrandedInRedForChimeraFunc
            ),
            new(
                CardId.DespianQuaeritis, new List<Func<ClientCard, bool>>
                {
                    (c) => c.HasSetcode(SetcodeDespain),
                    (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Light | CardAttribute.Dark)
                },
                null,
                BrandedInRedUsing2SubFunc
            ),
            new(
                CardId.BorreloadFuriousDragon, new List<Func<ClientCard, bool>>
                {
                    (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Dark) && c.HasRace(CardRace.Dragon),
                    (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Dark) && c.HasRace(CardRace.Dragon)
                },
                null,
                BrandedInRedUsing2SubFunc
            ),
            new(
                CardId.AlbionTheSanctifireDragon, new List<Func<ClientCard, bool>>
                {
                    (c) => c.IsCode(CardId.FallenOfAlbaz),
                    (c) => !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Light) && c.HasRace(CardRace.SpellCaster)
                },
                (l) => Enemy.Graveyard.Count(c => c != null && c.IsMonster() && c.IsCanRevive())
                    + Bot.Graveyard.Count(c => c != null && !l.Contains(c)) >= 2,
                BrandedInRedUsing2SubFunc
            ),
        };

        foreach (var rule in rules)
        {
            if (mustSummonId > 0 && mustSummonId != rule.TargetId) continue;
            var target = canSummonList.FirstOrDefault(c => c != null && c.IsCode(rule.TargetId));
            if (target == null) continue;
            var materials = rule.Select(materialList, mustMaterialList, rule.Requirements, rule.Accept);
            if (materials.Count == 0) continue;
            fusionTarget = target;
            selectedFusionMaterialList = materials;
            return;
        }
    }

    public List<ClientCard> BrandedInRedUsing2SubFunc(List<ClientCard> materialList, List<ClientCard> mustMaterialList,
        List<Func<ClientCard, bool>> checkFuncList, Func<List<ClientCard>, bool> extraCheckFunc)
    {
        return FusionMaterialPair.Find(materialList, mustMaterialList, checkFuncList[0], checkFuncList[1],
            extraCheckFunc == null ? null : (a, b) => extraCheckFunc([a, b]));
    }

    public List<ClientCard> BrandedInRedForChimeraFunc(List<ClientCard> materialList, List<ClientCard> mustMaterialList,
        List<Func<ClientCard, bool>> checkFuncList, Func<List<ClientCard>, bool> extraCheckFunc)
    {
        List<ClientCard> selectedFusionMaterialList = new List<ClientCard>();

        int enemyCardCount = Enemy.MonsterZone.Count(c => c != null);
        enemyCardCount += Enemy.SpellZone.Count(c => c != null && c.Type != (int)CardType.Spell && c.Type != (int)CardType.Trap);
        if (enemyCardCount == 0 || CheckWhetherNegated(true, true, CardType.Monster))
        {
            return selectedFusionMaterialList;
        }

        List<ClientCard> fieldMaterialList = materialList.Where(c => c.Location == CardLocation.MonsterZone).OrderBy(c => c.Attack).ToList();
        List<ClientCard> handMaterialList = materialList.Where(c => c.Location == CardLocation.Hand || c.Location == CardLocation.Grave).OrderBy(c => c.Attack).ToList();

        // 2 field monster + 1 hand monster
        if (enemyCardCount >= 2)
        {
            foreach (ClientCard handMonster in handMaterialList)
            {
                for (int fieldIndex1 = 0; fieldIndex1 < fieldMaterialList.Count - 1; ++fieldIndex1)
                {
                    ClientCard fieldMonster1 = fieldMaterialList[fieldIndex1];
                    if (fieldMonster1.IsCode(handMonster.Id) || handMonster.IsCode(fieldMonster1.Id)) continue;
                    for (int fieldIndex2 = fieldIndex1 + 1; fieldIndex2 < fieldMaterialList.Count; ++fieldIndex2)
                    {
                        ClientCard fieldMonster2 = fieldMaterialList[fieldIndex2];
                        if (fieldMonster2.IsCode(fieldMonster1.Id) || fieldMonster1.IsCode(fieldMonster2.Id)) continue;
                        if (fieldMonster2.IsCode(handMonster.Id) || handMonster.IsCode(fieldMonster2.Id)) continue;

                        return new List<ClientCard> { handMonster, fieldMonster1, fieldMonster2 };
                    }
                }
            }
        }

        // 1 field monster + 2 hand monster
        foreach (ClientCard fieldMonster in fieldMaterialList)
        {
            for (int handIndex1 = 0; handIndex1 < handMaterialList.Count - 1; ++ handIndex1)
            {
                ClientCard handMonster1 = handMaterialList[handIndex1];
                if (handMonster1.IsCode(fieldMonster.Id) || fieldMonster.IsCode(handMonster1.Id)) continue;
                for (int handIndex2 = handIndex1 + 1; handIndex2 < handMaterialList.Count; ++handIndex2)
                {
                    ClientCard handMonster2 = handMaterialList[handIndex2];
                    if (handMonster2.IsCode(handMonster1.Id) || handMonster1.IsCode(handMonster2.Id)) continue;
                    if (handMonster2.IsCode(fieldMonster.Id) || fieldMonster.IsCode(handMonster2.Id)) continue;

                    return new List<ClientCard> { fieldMonster, handMonster1, handMonster2 };
                }
            }
        }

        return selectedFusionMaterialList;
    }
}
