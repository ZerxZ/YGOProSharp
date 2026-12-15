namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public bool TenyiSpirit_AshunaActivate()
    {
        if (ActivateDescription == Util.GetStringId(CardId.TenyiSpirit_Ashuna, 0))
        {
            // special summon
            if (TenyiSpSummonForTaiaCheck() || Level7TenyiSpSummonCheck())
            {
                return true;
            }

        }
        else if (ActivateDescription == Util.GetStringId(CardId.TenyiSpirit_Ashuna, 1) && Card.Location == CardLocation.Grave && CheckCalledbytheGrave(Card.Id) == 0)
        {
            // deck summon

            // trigger blackout
            if (Bot.HasInHandOrInSpellZone(CardId.SwordsoulBlackout))
            {
                List<ClientCard> blackoutTarget = Bot.GetMonsters().Where(card => card.IsFaceup()
                   && !card.HasType(CardType.Synchro) && card.HasRace(CardRace.Wyrm)).ToList();
                if (blackoutTarget.Count() == 0)
                {
                    AI.SelectCard(CardId.TenyiSpirit_Adhara, CardId.TenyiSpirit_Vishuda);
                    onlyWyrmSpSummon = true;
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
            }

            // for level8/10 synchro
            List<int> tunerIdList = new List<int> { _CardId.AshBlossom, _CardId.EffectVeiler, CardId.TenyiSpirit_Adhara };
            bool hasTuner = Bot.GetMonsters().Any(card => card.IsFaceup() && card.IsCode(tunerIdList));
            hasTuner |= !summoned && Bot.HasInHand(tunerIdList);
            if (hasTuner && Bot.HasInDeck(CardId.TenyiSpirit_Vishuda))
            {
                AI.SelectCard(CardId.TenyiSpirit_Ashuna);
                onlyWyrmSpSummon = true;
                activatedCardIdList.Add(Card.Id);
                return true;
            }
            if (Bot.HasInMonstersZone(CardId.TenyiSpirit_Ashuna, false, false, true) && Bot.HasInDeck(CardId.TenyiSpirit_Adhara))
            {
                AI.SelectCard(CardId.TenyiSpirit_Adhara);
                onlyWyrmSpSummon = true;
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }
        return false;
    }

    public bool TenyiSpirit_VishudaActivate()
    {
        if (ActivateDescription == Util.GetStringId(CardId.TenyiSpirit_Vishuda, 0))
        {
            // special summon
            if (TenyiSpSummonForTaiaCheck() || Level7TenyiSpSummonCheck())
            {
                return true;
            }

        }
        else if (ActivateDescription == Util.GetStringId(CardId.TenyiSpirit_Vishuda, 1) && Card.Location == CardLocation.Grave && CheckCalledbytheGrave(Card.Id) == 0)
        {
            // bounce
            List<ClientCard> dangerList = GetProblematicEnemyCardList(true, true);
            if (dangerList.Count() > 0)
            {
                AI.SelectCard(dangerList);
                return true;
            }
        }
        return false;
    }

    public bool Level7TenyiSpSummonCheck()
    {
        List<int> advanceSummonCheckList = new List<int> { CardId.SwordsoulOfMoYe, CardId.SwordsoulOfTaia, CardId.IncredibleEcclesiaTheVirtuous };
        List<int> tunerList = new List<int> { CardId.TenyiSpirit_Adhara, _CardId.EffectVeiler, _CardId.AshBlossom };
        if (!summoned && !Bot.HasInHand(advanceSummonCheckList) && Bot.HasInHand(tunerList))
        {
            return true;
        }
        if (Bot.HasInExtra(CardId.PsychicEndPunisher) && Bot.HasInMonstersZone(CardId.SwordsoulToken) && !onlyWyrmSpSummon)
        {
            return true;
        }

        return false;
    }

    public bool TenyiSpirit_AdharaActivate()
    {
        if (ActivateDescription == Util.GetStringId(CardId.TenyiSpirit_Adhara, 0))
        {
            // special summon
            if (TenyiSpSummonForTaiaCheck())
            {
                return true;
            }

        }
        else if (ActivateDescription == Util.GetStringId(CardId.TenyiSpirit_Adhara, 1) && Card.Location == CardLocation.Grave && CheckCalledbytheGrave(Card.Id) == 0)
        {
            // recycle
            if (!activatedCardIdList.Contains(CardId.SwordsoulStrategistLongyuan) && SwordsoulOfMoYeEffectCheck()
                && Bot.HasInBanished(CardId.SwordsoulStrategistLongyuan))
            {
                AI.SelectCard(CardId.SwordsoulStrategistLongyuan);
                return true;
            }
            if (!summoned)
            {
                if (!activatedCardIdList.Contains(CardId.SwordsoulOfMoYe) && SwordsoulOfMoYeEffectCheck()
                    && Bot.HasInBanished(CardId.SwordsoulOfMoYe))
                {
                    AI.SelectCard(CardId.SwordsoulOfMoYe);
                    return true;
                }
                if (!activatedCardIdList.Contains(CardId.SwordsoulOfTaia) && SwordsoulOfTaiaEffectCheck()
                    && Bot.HasInBanished(CardId.SwordsoulOfTaia))
                {
                    AI.SelectCard(CardId.SwordsoulOfTaia);
                    return true;
                }
            }
            List<int> recycleList = new List<int> { CardId.TenyiSpirit_Vishuda, CardId.TenyiSpirit_Ashuna };
            foreach (int recycle in recycleList)
            {
                if (Bot.HasInBanished(recycle))
                {
                    AI.SelectCard(recycle);
                    return true;
                }
            }
        }

        return false;
    }

    public bool TenyiSpSummonForTaiaCheck()
    {
        if (!activatedCardIdList.Contains(CardId.SwordsoulOfTaia) && CheckCalledbytheGrave(CardId.SwordsoulOfTaia) == 0)
        {
            bool hasTaia = (!summoned && Bot.HasInHand(CardId.SwordsoulOfTaia)) || Bot.HasInMonstersZone(CardId.SwordsoulOfTaia);
            bool noTargetInGrave = !Bot.Graveyard.Any(card => card.HasRace(CardRace.Wyrm) || card.HasSetcode(SetcodeSwordsoul));
            bool hasInExtra = Bot.HasInExtra(CardId.MonkOfTheTenyi);
            bool notLongyuan = activatedCardIdList.Contains(CardId.SwordsoulStrategistLongyuan) || !Bot.HasInHand(CardId.SwordsoulStrategistLongyuan);

            if (hasTaia && noTargetInGrave && hasInExtra && notLongyuan)
            {
                return true;
            }
        }
        return false;
    }

    public bool TenyiForShamanSpSummon()
    {
        List<int> checkEffectDesc = new List<int>{
            Util.GetStringId(CardId.TenyiSpirit_Adhara, 0), Util.GetStringId(CardId.TenyiSpirit_Vishuda, 0),
            Util.GetStringId(CardId.TenyiSpirit_Ashuna, 0)
        };
        if (!checkEffectDesc.Contains(ActivateDescription) || summoned || !Bot.HasInExtra(CardId.ShamanOfTheTenyi)
        || CheckShouldNoMoreSpSummon(CardLocation.Extra | CardLocation.Grave))
        {
            return false;
        }
        ClientCard toSummonMoye = Bot.Hand.FirstOrDefault(card => card.IsCode(CardId.SwordsoulOfMoYe));
        if (toSummonMoye == null)
        {
            return false;
        }
        List<ClientCard> notRevealCheckList = new List<ClientCard> { Card, toSummonMoye };
        if (!SwordsoulOfMoYeEffectCheck(notRevealCheckList) || activatedCardIdList.Contains(CardId.SwordsoulOfMoYe))
        {
            return false;
        }
        if (activatedCardIdList.Contains(CardId.SwordsoulOfTaia) || !Bot.HasInHandOrInGraveyard(CardId.SwordsoulOfTaia))
        {
            return false;
        }

        return true;
    }

    public bool TenyiForBlackoutSpSummon()
    {
        List<int> checkEffectDesc = new List<int>{
            Util.GetStringId(CardId.TenyiSpirit_Adhara, 0), Util.GetStringId(CardId.TenyiSpirit_Vishuda, 0),
            Util.GetStringId(CardId.TenyiSpirit_Ashuna, 0)
        };
        if (!checkEffectDesc.Contains(ActivateDescription))
        {
            return false;
        }
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand))
        {
            return false;
        }
        if (Bot.HasInHandOrInSpellZone(CardId.SwordsoulBlackout) && !Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasRace(CardRace.Wyrm)))
        {
            return true;
        }
        return false;
    }
}
