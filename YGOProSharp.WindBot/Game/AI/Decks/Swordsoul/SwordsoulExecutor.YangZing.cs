namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public bool BaxiaBrightnessOfTheYangZingActivate()
    {
        Logger.DebugWriteLine("Baxia desc: " + ActivateDescription.ToString());

        if (ActivateDescription == -1
            || ActivateDescription == Util.GetStringId(CardId.BaxiaBrightnessOfTheYangZing, 0))
        {
            List<ClientCard> enemyTargetList = GetNormalEnemyTargetList(true);
            if (enemyTargetList.Count() > 0)
            {
                AI.SelectCard(enemyTargetList);
                activatedCardIdList.Add(Card.Id + 1);
                return true;
            }
        }
        else
        {
            List<ClientCard> destroyTarget = Bot.GetSpells();
            destroyTarget.AddRange(Bot.GetMonsters().Where(card => card.IsFacedown() || card.Attack <= 1000).ToList());
            if (destroyTarget.Count() == 0)
            {
                return false;
            }

            bool canUseMoye = !activatedCardIdList.Contains(CardId.SwordsoulOfMoYe)
                && CheckCalledbytheGrave(CardId.SwordsoulOfMoYe) == 0 && SwordsoulOfMoYeEffectCheck();
            bool canUseTaia = !activatedCardIdList.Contains(CardId.SwordsoulOfTaia)
                && CheckCalledbytheGrave(CardId.SwordsoulOfTaia) == 0 && SwordsoulOfTaiaEffectCheck();

            if (canUseMoye && Bot.HasInGraveyard(CardId.SwordsoulOfMoYe))
            {
                AI.SelectCard(destroyTarget);
                AI.SelectNextCard(CardId.SwordsoulOfMoYe);
                activatedCardIdList.Add(Card.Id + 2);
                return true;
            }
            if (canUseTaia && Bot.HasInGraveyard(CardId.SwordsoulOfTaia))
            {
                AI.SelectCard(destroyTarget);
                AI.SelectNextCard(CardId.SwordsoulOfTaia);
                activatedCardIdList.Add(Card.Id + 2);
                return true;
            }
            if (Bot.HasInGraveyard(CardId.IncredibleEcclesiaTheVirtuous))
            {
                // sp summon ecclesia for moye/taia
                if (!activatedCardIdList.Contains(CardId.IncredibleEcclesiaTheVirtuous))
                {
                    if ((canUseMoye && Bot.HasInDeck(CardId.SwordsoulOfMoYe))
                    || (canUseTaia && Bot.HasInDeck(CardId.SwordsoulOfTaia)))
                    {
                        AI.SelectCard(destroyTarget);
                        AI.SelectNextCard(CardId.IncredibleEcclesiaTheVirtuous);
                        activatedCardIdList.Add(Card.Id + 2);
                        return true;
                    }
                }
                // sp summon ecclesia as tuner
                if (Bot.GetMonsters().Any(card => card.IsFaceup() && !card.IsTuner() && card.Level == 4))
                {
                    AI.SelectCard(destroyTarget);
                    AI.SelectNextCard(CardId.IncredibleEcclesiaTheVirtuous);
                    activatedCardIdList.Add(Card.Id + 2);
                    return true;
                }
            }
        }

        return false;
    }

    public bool YaziEvilOfTheYangZingActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            // special summon
            if (!activatedCardIdList.Contains(CardId.SwordsoulOfMoYe) && Bot.HasInDeck(CardId.SwordsoulOfMoYe)
                && CheckCalledbytheGrave(CardId.SwordsoulOfMoYe) == 0 && SwordsoulOfMoYeEffectCheck())
            {
                AI.SelectCard(CardId.SwordsoulOfMoYe);
                return true;
            }
            if (!activatedCardIdList.Contains(CardId.SwordsoulOfTaia) && Bot.HasInDeck(CardId.SwordsoulOfTaia)
                && CheckCalledbytheGrave(CardId.SwordsoulOfTaia) == 0)
            {
                AI.SelectCard(CardId.SwordsoulOfTaia);
                return true;
            }
            if (Bot.HasInMonstersZone(CardId.SwordsoulToken))
            {
                List<int> specialSummonIdListForSynchro = new List<int> { CardId.SwordsoulStrategistLongyuan, CardId.SwordsoulOfMoYe, CardId.SwordsoulOfTaia };
                foreach (int checkId in specialSummonIdListForSynchro)
                {
                    if (Bot.HasInDeck(checkId))
                    {
                        AI.SelectCard(checkId);
                        return true;
                    }
                }
            }
            List<int> specialSummonIdList = new List<int>{
                CardId.TenyiSpirit_Ashuna, CardId.TenyiSpirit_Vishuda, CardId.TenyiSpirit_Adhara,
                CardId.SwordsoulStrategistLongyuan, CardId.SwordsoulOfMoYe, CardId.SwordsoulOfTaia
            };
            foreach (int checkId in specialSummonIdList)
            {
                if (Bot.HasInDeck(checkId))
                {
                    AI.SelectCard(checkId);
                    return true;
                }
            }
        }
        else
        {
            // destroy
            if (CheckWhetherNegated())
            {
                return false;
            }
            bool selfDestroy = false;
            if (!activatedCardIdList.Contains(CardId.SwordsoulOfMoYe) && Bot.HasInDeck(CardId.SwordsoulOfMoYe)
                && CheckCalledbytheGrave(CardId.SwordsoulOfMoYe) == 0 && SwordsoulOfMoYeEffectCheck())
            {
                selfDestroy = true;
            }
            if (!activatedCardIdList.Contains(CardId.SwordsoulOfTaia) && Bot.HasInDeck(CardId.SwordsoulOfTaia)
                && CheckCalledbytheGrave(CardId.SwordsoulOfTaia) == 0)
            {
                selfDestroy = true;
            }
            if (selfDestroy)
            {
                AI.SelectCard(Card);
            }
            else
            {
                List<ClientCard> YangZingList = Bot.GetMonsters().Where(card => card.IsFaceup() && card.HasSetcode(SetcodeYangZing)).ToList();
                YangZingList.Sort(CardContainer.CompareCardAttack);
                AI.SelectCard(YangZingList);
            }
            AI.SelectNextCard(GetNormalEnemyTargetList(true));
            return true;
        }

        return false;
    }
}
