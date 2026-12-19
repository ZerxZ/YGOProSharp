namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public bool AdamancipatorRisen_DragiteSpSummon()
    {
        if (!Bot.HasInMonstersZone(CardId.SwordsoulGrandmaster_Chixiao, true))
        {
            return false;
        }
        bool containWaterMonsterInGY = Bot.Graveyard.Any(card => card.IsMonster() && card.HasAttribute(CardAttribute.Water));
        bool canContainWaterInGY = containWaterMonsterInGY;
        canContainWaterInGY |= Bot.GetMonsters().Any(card => card.HasAttribute(CardAttribute.Water) && card.IsFaceup());
        if (!canContainWaterInGY)
        {
            return false;
        }

        SelectLevel8SynchroMaterial(false, !containWaterMonsterInGY);
        return true;
    }

    public bool DracoBerserkerOfTheTenyiSpSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra))
        {
            return false;
        }

        SelectLevel8SynchroMaterial(true);
        return true;
    }

    public bool SwordsoulGrandmaster_ChixiaoSpSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra))
        {
            return false;
        }
        if (CheckAtAdvantage() && !DefaultCheckWhetherBotCanSearch())
        {
            return false;
        }
        if (!activatedCardIdList.Contains(CardId.SwordsoulGrandmaster_Chixiao))
        {
            SelectLevel8SynchroMaterial(true);
            return true;
        }

        return false;
    }

    public bool BaxiaBrightnessOfTheYangZingSpSummon()
    {
        if (CheckAtAdvantage())
        {
            return false;
        }

        List<ClientCard> problemList = GetProblematicEnemyCardList(true);
        if (problemList.Count() > 1 && !activatedCardIdList.Contains(CardId.BaxiaBrightnessOfTheYangZing + 1))
        {
            SelectLevel8SynchroMaterial(true);
            return true;
        }
        if (problemList.Count() == 1 && Bot.GetSpellCount() > 0 && !activatedCardIdList.Contains(CardId.BaxiaBrightnessOfTheYangZing + 2))
        {
            bool checkFlag = false;
            if (!activatedCardIdList.Contains(CardId.SwordsoulOfMoYe) && SwordsoulOfMoYeEffectCheck() && Bot.HasInGraveyard(CardId.SwordsoulOfMoYe))
            {
                checkFlag = true;
            }
            if (!activatedCardIdList.Contains(CardId.SwordsoulOfTaia) && Bot.HasInGraveyard(CardId.SwordsoulOfTaia))
            {
                checkFlag = true;
            }
            if (checkFlag)
            {
                SelectLevel8SynchroMaterial(true);
                return true;
            }
        }

        return false;
    }

    public void SelectLevel8SynchroMaterial(bool needWyrmNonTuner = false, bool needWaterNonTuner = false)
    {
        List<ClientCard> tunerList = Bot.GetMonsters().Where(card => card.IsFaceup() && card.IsTuner() && card.Level < 8).ToList();
        List<ClientCard> nonTunerList = Bot.GetMonsters().Where(card => card.IsFaceup() && !card.IsTuner() && card.Level < 8
            && (!needWyrmNonTuner || card.HasRace(CardRace.Wyrm) && (!needWaterNonTuner || card.HasAttribute(CardAttribute.Water)))).ToList();
        tunerList.Sort(CardContainer.CompareCardAttack);
        nonTunerList.Sort(CardContainer.CompareCardAttack);

        List<ClientCard> materialList = new List<ClientCard>();
        foreach (ClientCard tuner in tunerList)
        {
            materialList.Clear();
            materialList.Add(tuner);
            if (tuner.Level == 4)
            {
                // use moye first
                if (activatedCardIdList.Contains(CardId.SwordsoulOfMoYe))
                {
                    ClientCard moye = nonTunerList.GetFirstMatchingCard(card => card.IsCode(CardId.SwordsoulOfMoYe));
                    if (moye != null)
                    {
                        materialList.Add(moye);
                        AI.SelectMaterials(materialList);
                        return;
                    }
                }

                // use taia
                if (activatedCardIdList.Contains(CardId.SwordsoulOfTaia) && !needWaterNonTuner)
                {
                    ClientCard taia = nonTunerList.GetFirstMatchingCard(card => card.IsCode(CardId.SwordsoulOfTaia));
                    if (taia != null)
                    {
                        materialList.Add(taia);
                        AI.SelectMaterials(materialList);
                        return;
                    }
                }
            }

            foreach (ClientCard nonTuner in nonTunerList)
            {
                if (tuner.Level + nonTuner.Level == 8)
                {
                    materialList.Add(nonTuner);
                    AI.SelectMaterials(materialList);
                    return;
                }
            }
        }
    }

    public bool YaziEvilOfTheYangZingSpSummon()
    {
        if (Enemy.GetMonsterCount() + Enemy.GetSpellCount() == 0)
        {
            return false;
        }
        bool shouldSummon = GetProblematicEnemyCardList(true, true).Count() > 0;
        shouldSummon |= !activatedCardIdList.Contains(CardId.SwordsoulOfMoYe) && CheckCalledbytheGrave(CardId.SwordsoulOfMoYe) == 0
            && Bot.HasInDeck(CardId.SwordsoulOfMoYe) && SwordsoulOfMoYeEffectCheck();
        shouldSummon |= !activatedCardIdList.Contains(CardId.SwordsoulOfTaia) && CheckCalledbytheGrave(CardId.SwordsoulOfTaia) == 0
            && Bot.HasInDeck(CardId.SwordsoulOfTaia);

        if (shouldSummon)
        {
            List<ClientCard> materialList = GetSynchroMaterial(7);
            if (materialList.Count() > 1)
            {
                AI.SelectMaterials(materialList);
                return true;
            }
        }

        return false;
    }

    public List<ClientCard> GetSynchroMaterial(int level, bool needWyrmNonTuner = false)
    {
        List<ClientCard> tunerList = Bot.GetMonsters().Where(card =>
            card.IsFaceup() && card.IsTuner() && !card.HasType(CardType.Xyz | CardType.Link)).ToList();
        List<ClientCard> nonTunerList = Bot.GetMonsters().Where(card =>
            card.IsFaceup() && !card.IsTuner() && !card.HasType(CardType.Xyz | CardType.Link) && (!needWyrmNonTuner || card.HasRace(CardRace.Wyrm))).ToList();
        tunerList.Sort(CardContainer.CompareCardAttack);
        nonTunerList.Sort(CardContainer.CompareCardAttack);
        List<ClientCard> selectList = new List<ClientCard>();
        foreach (ClientCard tuner in tunerList)
        {
            selectList.Clear();
            selectList.Add(tuner);
            foreach (ClientCard nonTuner in nonTunerList)
            {
                if (tuner.Level + nonTuner.Level == level && (nonTuner.IsDisabled() || !nonTuner.HasType(CardType.Synchro)))
                {
                    selectList.Add(nonTuner);
                    return selectList;
                }
            }
        }
        selectList.Clear();
        return selectList;
    }
}
