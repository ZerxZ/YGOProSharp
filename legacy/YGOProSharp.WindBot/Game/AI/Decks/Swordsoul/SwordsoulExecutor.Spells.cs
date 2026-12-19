namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public bool PotOfDesiresActivate()
    {
        if (CheckWhetherNegated())
        {
            return false;
        }
        if (CheckAtAdvantage())
        {
            bool result = Bot.Deck.Count() >= 15;
            if (result)
            {
                SelectSTPlace(null, true);
            }
            return result;
        }
        SelectSTPlace(null, true);
        return true;
    }

    public bool SwordsoulEmergenceActivate()
    {
        if (Card.Location == CardLocation.Removed)
        {
            return SwordsoulSpellBanishedEffect();
        }

        // Mo Ye
        if (!Bot.HasInHand(CardId.SwordsoulOfMoYe) && !activatedCardIdList.Contains(CardId.SwordsoulOfMoYe)
            && Bot.HasInDeck(CardId.SwordsoulOfMoYe) && SwordsoulOfMoYeEffectCheck())
        {
            AI.SelectCard(CardId.SwordsoulOfMoYe);
            activatedCardIdList.Add(Card.Id);
            SelectSTPlace(null, true);
            return true;
        }

        // Taia
        if (!Bot.HasInHand(CardId.SwordsoulOfTaia) && !activatedCardIdList.Contains(CardId.SwordsoulOfTaia)
            && Bot.HasInDeck(CardId.SwordsoulOfTaia) && SwordsoulOfTaiaEffectCheck())
        {
            AI.SelectCard(CardId.SwordsoulOfTaia);
            activatedCardIdList.Add(Card.Id);
            SelectSTPlace(null, true);
            return true;
        }

        // Longyuan
        if (!Bot.HasInHand(CardId.SwordsoulStrategistLongyuan) && !activatedCardIdList.Contains(CardId.SwordsoulStrategistLongyuan)
            && Bot.HasInDeck(CardId.SwordsoulStrategistLongyuan) && SwordsoulOfMoYeEffectCheck())
        {
            AI.SelectCard(CardId.SwordsoulStrategistLongyuan);
            activatedCardIdList.Add(Card.Id);
            SelectSTPlace(null, true);
            return true;
        }

        // dump check
        if (!Bot.HasInHand(CardId.SwordsoulOfMoYe) && Bot.HasInDeck(CardId.SwordsoulOfMoYe) && SwordsoulOfMoYeEffectCheck())
        {
            AI.SelectCard(CardId.SwordsoulOfMoYe);
            activatedCardIdList.Add(Card.Id);
            SelectSTPlace(null, true);
            return true;
        }
        List<int> checkIdList = new List<int> { CardId.SwordsoulOfTaia, CardId.SwordsoulOfMoYe, CardId.SwordsoulStrategistLongyuan };
        foreach (int checkId in checkIdList)
        {
            if (Bot.HasInDeck(checkId))
            {
                AI.SelectCard(checkId);
                activatedCardIdList.Add(Card.Id);
                SelectSTPlace(null, true);
                return true;
            }
        }

        return false;
    }

    public bool SwordsoulSacredSummitActivate()
    {
        if (Card.Location == CardLocation.Removed)
        {
            return SwordsoulSpellBanishedEffect();
        }
        if (CheckAtAdvantage())
        {
            if (CheckShouldNoMoreSpSummon(CardLocation.Grave | CardLocation.Extra))
            {
                return false;
            }
            if (!activatedCardIdList.Contains(CardId.SwordsoulOfMoYe) && Bot.HasInGraveyard(CardId.SwordsoulOfMoYe)
                && CheckCalledbytheGrave(CardId.SwordsoulOfMoYe) == 0 && SwordsoulOfMoYeEffectCheck())
            {
                AI.SelectCard(CardId.SwordsoulOfMoYe);
                activatedCardIdList.Add(Card.Id);
                SelectSTPlace(null, true);
                return true;
            }
            if (!activatedCardIdList.Contains(CardId.SwordsoulOfTaia) && CheckCalledbytheGrave(CardId.SwordsoulOfTaia) == 0)
            {
                ClientCard taia = Bot.Graveyard.FirstOrDefault(card => card.IsCode(CardId.SwordsoulOfTaia));
                if (taia != null && SwordsoulOfTaiaEffectCheck(taia))
                {
                    AI.SelectCard(CardId.SwordsoulOfTaia);
                    activatedCardIdList.Add(Card.Id);
                    SelectSTPlace(null, true);
                    return true;
                }
            }
        }
        bool controlSynchro = Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasType(CardType.Synchro));

        List<ClientCard> rebornTargetList = Bot.Graveyard.Where(card =>
            card.IsMonster() && (card.HasSetcode(SetcodeSwordsoul) || (controlSynchro && card.HasRace(CardRace.Wyrm)))).ToList();
        rebornTargetList.Sort(CardContainer.CompareCardAttack);
        rebornTargetList.Reverse();

        if (rebornTargetList.Count() > 0)
        {
            ClientCard rebornTarget = rebornTargetList[0];
            if (rebornTarget.IsCode(CardId.SwordsoulOfMoYe) && (activatedCardIdList.Contains(CardId.SwordsoulOfMoYe) || !SwordsoulOfMoYeEffectCheck()))
            {
                return false;
            }
            if (rebornTarget.IsCode(CardId.SwordsoulOfTaia) && activatedCardIdList.Contains(CardId.SwordsoulOfTaia))
            {
                return false;
            }
            AI.SelectCard(rebornTargetList);
            activatedCardIdList.Add(Card.Id);
            SelectSTPlace(null, true);
            return true;
        }

        return false;
    }

    public bool SwordsoulSpellBanishedEffect()
    {
        // TODO
        return false;
    }
}
