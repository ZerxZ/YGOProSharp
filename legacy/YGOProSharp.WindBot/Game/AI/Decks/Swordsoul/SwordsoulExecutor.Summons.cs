namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public bool TunerForSynchroSummon()
    {
        if (!Card.IsCode(_CardId.AshBlossom) && !Card.IsCode(CardId.TenyiSpirit_Adhara) && !Card.IsCode(_CardId.EffectVeiler))
        {
            return false;
        }
        // taia check
        if (Bot.HasInExtra(CardId.MonkOfTheTenyi) && Bot.HasInHand(CardId.SwordsoulOfTaia)
            && !activatedCardIdList.Contains(CardId.SwordsoulOfTaia) && CheckCalledbytheGrave(CardId.SwordsoulOfTaia) == 0)
        {
            return false;
        }

        // already has tuner, skip (maybe affected by Dimensional Barrier)
        if (Bot.GetMonsters().Any(card => card.IsFaceup() && card.IsTuner()))
        {
            return false;
        }

        // level10 check
        List<int> checkOnField = new List<int> { CardId.TenyiSpirit_Vishuda, CardId.TenyiSpirit_Ashuna };
        bool hasLevel7NonTuner = Bot.GetMonsters().Any(card => card.IsFaceup() && checkOnField.Contains(card.Id) && !card.IsTuner());
        if (hasLevel7NonTuner)
        {
            int totalLevel = Card.Level + 7;
            if (Bot.ExtraDeck.Any(card => card.HasType(CardType.Synchro) && card.Level == totalLevel && (!onlyWyrmSpSummon || card.HasRace(CardRace.Wyrm))))
            {
                summoned = true;
                return true;
            }
        }

        List<ClientCard> checkNonTuner = Bot.GetMonsters().Where(card => card.IsFaceup() && !card.IsTuner()).ToList();
        checkNonTuner.Sort(CardContainer.CompareCardAttack);
        // level7 check
        if (Bot.HasInExtra(CardId.YaziEvilOfTheYangZing) && GetProblematicEnemyCardList(true, true).Count() > 0)
        {
            foreach (ClientCard checkCard in checkNonTuner)
            {
                if (Card.Level + checkCard.Level == 7)
                {
                    summoned = true;
                    return true;
                }
            }
        }
        // level 11 check
        if (Bot.HasInExtra(CardId.PsychicEndPunisher))
        {
            foreach (ClientCard checkCard in checkNonTuner)
            {
                if ((checkCard.IsDisabled() || !checkCard.HasType(CardType.Synchro)) && (Card.Level + checkCard.Level == 11))
                {
                    summoned = true;
                    return true;
                }
            }
        }

        return false;
    }

    public bool WyrmForBlackoutSummon()
    {
        if (Card.Level > 4 || !Card.HasRace(CardRace.Wyrm))
        {
            return false;
        }
        if (Bot.HasInHandOrInSpellZone(CardId.SwordsoulBlackout) && !Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasRace(CardRace.Wyrm)))
        {
            summoned = true;
            return true;
        }
        return false;
    }
}
