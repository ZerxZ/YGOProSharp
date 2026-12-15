namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    public bool BrandedInWhiteActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckWhetherNegated(true, false, CardType.Spell)) return false;
            activatedCardIdList.Add(Card.Id + 1);
            SelectSTPlace(Card);
            return true;
        } else
        {
            if (_BrandedInWhiteActivateCheck(true))
            {
                activatedCardIdList.Add(Card.Id);
                SelectSTPlace(Card, true);
                return true;
            }
        }
        return false;
    }

    public bool BrandedInWhiteActivateCheck()
    {
        return _BrandedInWhiteActivateCheck(false);
    }

    public bool _BrandedInWhiteActivateCheck(bool activate = false)
    {
        if (CheckWhetherNegated(true, true, CardType.Spell) || activatedCardIdList.Contains(CardId.BrandedInWhite) || nadirActivated) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra) && Bot.MonsterZone.Any(c => c != null && c.GetDefensePower() >= 2000)) return false;
        if (BrandedInWhiteFusionTarget(Bot.ExtraDeck, out ClientCard _fusionTarget) > 0)
        {
            if (activate) Logger.DebugWriteLine("White prepare fusion: " + _fusionTarget?.Name);
            return true;
        }

        return false;
    }

    public int BrandedInWhiteFusionTarget(IList<ClientCard> cards, out ClientCard target)
    {
        target = null;
        Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
        {
            {CardId.MirrorjadeTheIcebladeDragon, () => {
                if (Bot.HasInMonstersZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true) || Bot.HasInSpellZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true)) return false;
                bool albazFlag = Bot.Graveyard.Any(c => c.IsCode(CardId.FallenOfAlbaz));
                albazFlag |= Bot.MonsterZone.Any(c => c != null && c.IsOriginalCode(CardId.FallenOfAlbaz));
                albazFlag |= Bot.Hand.Any(c => c.IsOriginalCode(CardId.FallenOfAlbaz));
                if (!albazFlag) return false;

                bool checkFlag = Bot.Graveyard.Any(c => c != null && !sendToGYThisTurn.Contains(c) && !c.IsCode(cannotBeFusionMaterialIdList)
                    && c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link));
                checkFlag |= Bot.MonsterZone.Any(c => c != null && !c.IsCode(cannotBeFusionMaterialIdList)
                    && (c.IsCode(albazFusionMonster) || c.IsCode(CardId.GranguignolTheDuskDragon)));
                return checkFlag;
            } },
            {CardId.BorreloadFuriousDragon, () => {
                if (Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0)
                {
                    List<ClientCard> darkDragonList = Bot.Hand.Where(c => c != null && c.IsMonster() && c.HasAttribute(CardAttribute.Dark) && c.HasRace(CardRace.Dragon)).ToList();
                    darkDragonList.AddRange(Bot.MonsterZone.Where(c => c != null && c.IsMonster() && c.HasAttribute(CardAttribute.Dark) && c.HasRace(CardRace.Dragon) && !c.IsCode(cannotBeFusionMaterialIdList)).ToList());
                    List<ClientCard> graveDarkDragonList = Bot.Graveyard.Where(c => c.HasRace(CardRace.Dragon) && c.HasAttribute(CardAttribute.Dark)
                        && !c.IsCode(cannotBeFusionMaterialIdList) && !CheckWhetherShouldKeepInGrave(c) ).ToList();

                    bool hasAlbaz = darkDragonList.Any(c => c.IsCode(CardId.FallenOfAlbaz)) || graveDarkDragonList.Any(c => c.IsCode(CardId.FallenOfAlbaz));
                    int darkDragonCount = darkDragonList.Count;
                    if (hasAlbaz)
                    {
                        darkDragonCount += graveDarkDragonList.Count;
                    }
                    return darkDragonCount >= 2;
                }
                return false;
            } },
            {CardId.GuardianChimera, () =>
            {
                if (CheckWhetherNegated(true, true, CardType.Monster) || DefaultCheckWhetherCardIdIsNegated(CardId.GuardianChimera)) return false;
                int enemyCardCount = Enemy.GetMonsterCount() + Enemy.GetSpellCount();
                if (enemyCardCount == 0) return false;

                return ChimeraFusionMaterialList().Count > 0;
            } },
            {CardId.LubellionTheSearingDragon, () =>
            {
                if (activatedCardIdList.Contains(CardId.LubellionTheSearingDragon)
                    || DefaultCheckWhetherCardIdIsNegated(CardId.LubellionTheSearingDragon)
                    || CheckWhetherNegated(true, true, CardType.Monster))
                {
                    return false;
                }
                List<ClientCard> checkMaterialList = new List<ClientCard>(Bot.Graveyard.Where(c => c != null && c.IsMonster()).OrderBy(c => c.GetDefensePower())).ToList();
                checkMaterialList.AddRange(Bot.GetMonsters().OrderBy(c => c.GetDefensePower()));
                checkMaterialList.AddRange(Bot.Hand);
                ClientCard albaz = checkMaterialList.Where(c => c.IsCode(CardId.FallenOfAlbaz)).OrderBy(c => c.GetDefensePower()).FirstOrDefault();
                ClientCard darkMonster = checkMaterialList.Where(c => c != albaz && c.HasAttribute(CardAttribute.Dark)).FirstOrDefault();
                if (albaz == null || darkMonster == null) return false;
                if (Bot.Hand.Count(c => c != albaz && c != darkMonster && !c.IsCode(CardId.BrandedInWhite)) == 0) return false;

                return true;
            } },
            {CardId.AlbionTheSanctifireDragon, () =>
            {
                List<ClientCard> checkMaterialList = new List<ClientCard>(Bot.Graveyard.Where(c => c != null && c.IsMonster()).OrderBy(c => c.GetDefensePower())).ToList();
                checkMaterialList.AddRange(Bot.GetMonsters().OrderBy(c => c.GetDefensePower()));
                checkMaterialList.AddRange(Bot.Hand);
                ClientCard albaz = checkMaterialList.FirstOrDefault(c => c.IsCode(CardId.FallenOfAlbaz));
                ClientCard lightSpellcaster = checkMaterialList.FirstOrDefault(c => c.HasRace(CardRace.SpellCaster) && c.HasAttribute(CardAttribute.Light));
                if (albaz == null || lightSpellcaster == null) return false;

                int remainMonsterCount = Enemy.GetGraveyardMonsters().Count;
                remainMonsterCount += Bot.Graveyard.Where(c => c.IsMonster() && c != albaz && c != lightSpellcaster).Count();
                remainMonsterCount += Bot.HasInHand(_CardId.MaxxC) ? 1 : 0;
                return remainMonsterCount >= 2;
            } },
            {CardId.RindbrummTheStrikingDragon, () => {
                if (!Bot.HasInGraveyard(CardId.TriBrigadeMercourier)) return false;
                bool albazCheck = Bot.HasInHandOrHasInMonstersZone(CardId.FallenOfAlbaz);
                albazCheck |= Bot.HasInGraveyard(CardId.FallenOfAlbaz);
                return albazCheck;
            } },
            {CardId.DespianQuaeritis, () =>
            {
                bool checkFlag = Enemy.MonsterZone.Any(c => c != null && c.IsFaceup() && c.Attack >= 2500 && !(c.HasType(CardType.Fusion) && c.Level >= 8));
                if (checkFlag)
                {
                    ClientCard despianInGrave = Bot.Graveyard.Where(c => c != null && c.HasSetcode(SetcodeDespain) && !CheckWhetherShouldKeepInGrave(c))
                        .OrderBy(c => c.GetDefensePower()).FirstOrDefault();
                    if (despianInGrave != null)
                    {
                        bool albazCheck = Bot.HasInHandOrHasInMonstersZone(CardId.FallenOfAlbaz);
                        albazCheck |= Bot.HasInGraveyard(CardId.FallenOfAlbaz);
                        return albazCheck;
                    }
                    List<ClientCard> fusionMaterialList = Bot.Hand.Where(c => c.IsMonster()).OrderBy(c => c.GetDefensePower()).ToList();
                    fusionMaterialList.AddRange(Bot.MonsterZone.Where(c => c != null && !c.IsCode(cannotBeFusionMaterialIdList)).OrderBy(c => c.GetDefensePower()).ToList());
                    ClientCard despian = fusionMaterialList.FirstOrDefault(c => c.HasSetcode(SetcodeDespain));
                    if (despian != null)
                    {
                        checkFlag = fusionMaterialList.Any(c => c != despian && c.HasAttribute(CardAttribute.Light | CardAttribute.Dark));
                        checkFlag |= Bot.HasInGraveyard(CardId.FallenOfAlbaz);
                        return checkFlag;
                    }
                }

                return false;
            } },
            {CardId.TitanikladTheAshDragon, () =>
            {
                List<ClientCard> checkMaterialList = new List<ClientCard>(Bot.Graveyard.Where(c => c != null && c.IsMonster()).OrderBy(c => c.GetDefensePower())).ToList();
                checkMaterialList.AddRange(Bot.GetMonsters().OrderBy(c => c.GetDefensePower()));
                checkMaterialList.AddRange(Bot.Hand);
                ClientCard albaz = checkMaterialList.Where(c => c.IsCode(CardId.FallenOfAlbaz)).OrderBy(c => c.GetDefensePower()).FirstOrDefault();

                foreach (ClientCard material in checkMaterialList)
                {
                    if (material != albaz && material.IsMonster() && material.Attack >= 2500 && !material.IsCode(cannotBeFusionMaterialIdList) && !Util.IsTurn1OrMain2())
                    {
                        bool checkFlag = Enemy.GetMonsterCount() == 0 && !CheckWhetherShouldKeepInGrave(material) && (material.IsFacedown() || material.Location != CardLocation.MonsterZone);

                        int expectedAttack = 2900 + material.Level * 100;
                        int botBestPower = Util.GetBestPower(Bot);
                        int beforeBetterCount = Enemy.MonsterZone.Count(c => c != null && c.GetDefensePower() >= botBestPower);
                        int afterBetterCount = Enemy.MonsterZone.Count(c => c != null && c.GetDefensePower() >= expectedAttack);
                        checkFlag |= afterBetterCount < beforeBetterCount;

                        return checkFlag;
                    }
                }
                return false;
            } },
            {CardId.AlbaLenatusTheAbyssDragon, () =>
            {
                if (Util.GetOneEnemyBetterThanMyBest() == null && Duel.MainPhase.CanBattlePhase)
                {
                    ClientCard albaz = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsOriginalCode(CardId.FallenOfAlbaz));
                    if (albaz == null)
                    {
                        albaz = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsCode(CardId.FallenOfAlbaz));
                    }
                    if (albaz == null) return false;
                    foreach (ClientCard material in Bot.Graveyard)
                    {
                        if (material != null && material != albaz && material.IsMonster() && material.HasRace(CardRace.Dragon) && !material.IsCode(cannotBeFusionMaterialIdList))
                        {
                            return true;
                        }
                    }
                }
                return false;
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

    public List<ClientCard> ChimeraFusionMaterialList(bool dragonCheck = true)
    {
        int enemyCardCount = Enemy.GetMonsterCount() + Enemy.GetSpellCount();

        List<ClientCard> fieldMonsterList = Bot.MonsterZone.Where(c => c != null && c.GetDefensePower() <= 2500 && !c.IsCode(cannotBeFusionMaterialIdList))
            .OrderBy(c => c.GetDefensePower()).ToList();
        List<ClientCard> handMonsterList = Bot.Hand.Where(c => c.IsMonster())
            .OrderBy(c => c.GetDefensePower()).ToList();
        // 2 monsters on field + 1 monster in hand
        if (enemyCardCount >= 2 && fieldMonsterList.Count >= 2)
        {
            if (fieldMonsterList.Count < 2 || handMonsterList.Count < 1) return new List<ClientCard>() ;
            foreach (ClientCard handMonster in handMonsterList)
            {
                for (int fieldIndex1 = 0; fieldIndex1 < fieldMonsterList.Count - 1; ++fieldIndex1)
                {
                    ClientCard fieldMonster1 = fieldMonsterList[fieldIndex1];
                    if (fieldMonster1.IsCode(handMonster.Id) || handMonster.IsCode(fieldMonster1.Id)) continue;
                    for (int fieldIndex2 = fieldIndex1 + 1; fieldIndex2 < fieldMonsterList.Count; ++fieldIndex2)
                    {
                        ClientCard fieldMonster2 = fieldMonsterList[fieldIndex2];
                        if (fieldMonster2.IsCode(handMonster.Id) || handMonster.IsCode(fieldMonster2.Id)) continue;
                        if (fieldMonster2.IsCode(fieldMonster1.Id) || fieldMonster1.IsCode(fieldMonster2.Id)) continue;

                        List<ClientCard> materialList = new List<ClientCard> { handMonster, fieldMonster1, fieldMonster2 };
                        bool checkFlag = dragonCheck && materialList.Any(c => c.HasRace(CardRace.Dragon));
                        if (checkFlag)
                        {
                            return materialList;
                        }
                    }
                }
            }
        }
        // 1 monster on field + 2 monsters in hand
        if (enemyCardCount == 1 || fieldMonsterList.Count == 1)
        {
            if (fieldMonsterList.Count < 1 || handMonsterList.Count < 2) return new List<ClientCard>();
            foreach (ClientCard fieldMonster in fieldMonsterList)
            {
                for (int handIndex1 = 0; handIndex1 < handMonsterList.Count - 1; ++handIndex1)
                {
                    ClientCard handMonster1 = handMonsterList[handIndex1];
                    if (handMonster1.IsCode(fieldMonster.Id) || fieldMonster.IsCode(handMonster1.Id)) continue;
                    for (int handIndex2 = handIndex1 + 1; handIndex2 < handMonsterList.Count; ++handIndex2)
                    {
                        ClientCard handMonster2 = handMonsterList[handIndex2];
                        if (handMonster2.IsCode(fieldMonster.Id) || fieldMonster.IsCode(handMonster2.Id)) continue;
                        if (handMonster2.IsCode(handMonster1.Id) || handMonster1.IsCode(handMonster2.Id)) continue;

                        List<ClientCard> materialList = new List<ClientCard> { fieldMonster, handMonster1, handMonster2 };
                        bool checkFlag = dragonCheck && materialList.Any(c => c.HasRace(CardRace.Dragon));
                        if (checkFlag)
                        {
                            return materialList;
                        }
                    }
                }
            }
        }

        return new List<ClientCard>();
    }
}
