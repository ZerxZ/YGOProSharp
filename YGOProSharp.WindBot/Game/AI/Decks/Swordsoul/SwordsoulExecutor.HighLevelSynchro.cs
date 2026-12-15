namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public bool GeomathmechFinalSigmaSpSummon()
    {
        if (Bot.GetMonstersExtraZoneCount() > 0) return false;
        bool hasFloowandereeze = Enemy.GetMonsters().Any(card => card.HasSetcode(SetcodeFloowandereeze));
        hasFloowandereeze |= Enemy.GetSpells().Any(card => card.HasSetcode(SetcodeFloowandereeze));
        hasFloowandereeze |= Enemy.Graveyard.Any(card => card.HasSetcode(SetcodeFloowandereeze));
        hasFloowandereeze |= Enemy.Banished.Any(card => card.HasSetcode(SetcodeFloowandereeze));
        if (hasFloowandereeze)
        {
            AI.SelectMaterials(GetSynchroMaterial(12));
            AI.SelectPosition(CardPosition.FaceUpAttack);
            return true;
        }

        return false;
    }

    public bool PsychicEndPunisherSpSummon()
    {
        List<ClientCard> materialList = GetSynchroMaterial(11);
        if (materialList.Count() > 1)
        {
            AI.SelectMaterials(materialList);
            AI.SelectPosition(CardPosition.FaceUpAttack);
            return true;
        }

        return false;
    }

    /// <summary>
    /// remove level10 summon filter
    /// </summary>
    public bool Level10SpSummonCheckInit()
    {
        canSpSummonLevel10IdList.Clear();
        return false;
    }

    /// <summary>
    /// check which level10 monster can be summoned
    /// </summary>
    public bool Level10SpSummonCheckCount()
    {
        List<int> checkIdList = new List<int>{
            CardId.SwordsoulSupremeSovereign_Chengying, CardId.SwordsoulSinisterSovereign_QixingLongyuan, CardId.BaronneDeFleur
        };
        foreach (int checkId in checkIdList)
        {
            if (Card.IsCode(checkId))
            {
                canSpSummonLevel10IdList.Add(checkId);
            }
        }
        return false;
    }

    /// <summary>
    /// decide which level10 monster to summon
    /// </summary>
    public bool Level10SpSummonCheckDecide()
    {
        if (canSpSummonLevel10IdList.Count <= 1)
        {
            return false;
        }
        List<int> decideIdList = new List<int>();

        // BaronneDeFleur
        if (canSpSummonLevel10IdList.Contains(CardId.BaronneDeFleur))
        {
            // protect maxxc
            if (Bot.HasInHand(_CardId.MaxxC))
            {
                canSpSummonLevel10IdList.Clear();
                canSpSummonLevel10IdList.Add(CardId.BaronneDeFleur);
                return false;
            }

            // continue to use taia for synchro
            ClientCard taia = Bot.Graveyard.FirstOrDefault(card => card.IsCode(CardId.SwordsoulOfTaia));
            if (taia != null && SwordsoulOfTaiaEffectCheck(taia) && Bot.HasInHand(CardId.SwordsoulSacredSummit))
            {
                canSpSummonLevel10IdList.Clear();
                canSpSummonLevel10IdList.Add(CardId.BaronneDeFleur);
                return false;
            }

            decideIdList.Add(CardId.BaronneDeFleur);
        }

        // QixingLongyuan
        if (canSpSummonLevel10IdList.Contains(CardId.SwordsoulSinisterSovereign_QixingLongyuan))
        {
            if (CheckAtAdvantage())
            {
                decideIdList.Add(CardId.SwordsoulSinisterSovereign_QixingLongyuan);
            }
        }

        // Chengying
        if (canSpSummonLevel10IdList.Contains(CardId.SwordsoulSupremeSovereign_Chengying))
        {
            int banishCount = Bot.Banished.Count() + Enemy.Banished.Count();
            // use blackout or chixiao to trigger
            bool decideFlag = Bot.HasInHandOrInSpellZone(CardId.SwordsoulBlackout)
                || Bot.HasInMonstersZone(CardId.SwordsoulGrandmaster_Chixiao, true, false, true);
            if (CheckAtAdvantage())
            {
                // overkill
                if (3000 + banishCount * 100 >= Enemy.LifePoints)
                {
                    decideFlag = true;
                }
            }
            else
            {
                ClientCard enemyMonster = GetBestEnemyMonster(true);
                if (enemyMonster != null && decideIdList.Count() == 0)
                {
                    // for high-power monster
                    if (3000 + banishCount * 200 >= enemyMonster.GetDefensePower())
                    {
                        decideFlag = true;
                    }
                }
            }

            if (decideFlag)
            {
                decideIdList.Add(CardId.SwordsoulSupremeSovereign_Chengying);
            }
        }

        if (decideIdList.Count() > 0)
        {
            // if multi selections, select randomly
            canSpSummonLevel10IdList.Clear();
            int index = WindBotRuntime.Random.Next(decideIdList.Count());
            int lastDecide = decideIdList[index];
            canSpSummonLevel10IdList.Add(lastDecide);
        }
        return false;
    }

    /// <summary>
    /// perform level10 monster's synchro summon
    /// </summary>
    public bool Level10SpSummonCheckFinal()
    {
        if (canSpSummonLevel10IdList.Count() == 1)
        {
            int finalDecideId = canSpSummonLevel10IdList[0];
            if (Card.IsCode(finalDecideId))
            {
                List<ClientCard> materialList = GetSynchroMaterial(10, Card.IsCode(CardId.SwordsoulSinisterSovereign_QixingLongyuan));
                if (materialList.Count() > 1)
                {
                    AI.SelectMaterials(materialList);
                    return true;
                }
                return true;
            }
        }

        return false;
    }
}
