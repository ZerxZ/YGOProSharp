namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    public bool ExosisterElisActivate()
    {
        if (ActivateDescription != Util.GetStringId(CardId.ExosisterElis, 0))
        {
            return false;
        }

        if (Bot.GetMonsters().Count(card => CheckAbleForXyz(card)) == 1)
        {
            elisEffect1Activated = true;
            return true;
        }

        return false;
    }

    public bool ExosisterStellaActivate()
    {
        return ExosisterStellaActivateInner(true);
    }

    public bool ExosisterStellaSecondActivate()
    {
        return ExosisterStellaActivateInner(false);
    }

    public bool ExosisterStellaActivateInner(bool checkMartha = false)
    {
        if (ActivateDescription != Util.GetStringId(CardId.ExosisterStella, 0) || CheckWhetherNegated(true))
        {
            return false;
        }

        bool ableToXyz = Bot.GetMonsters().Count(card => CheckAbleForXyz(card)) >= 2;

        if (CheckLessOperation(CardLocation.Hand) && ableToXyz)
        {
            return false;
        }
        if (checkMartha && Bot.HasInHand(CardId.ExosisterMartha) && ableToXyz
               && Bot.Hand.Count(card => card.IsMonster() && card.HasSetcode(CardId.ExosisterMartha)) == 1)
        {
            return false;
        }

        AI.SelectCard(CardId.ExosisterSophia, CardId.ExosisterIrene, CardId.ExosisterStella, CardId.ExosisterElis);
        stellaEffect1Activated = true;
        return true;
    }

    public bool ExosisterIreneActivate()
    {
        if (ActivateDescription != Util.GetStringId(CardId.ExosisterIrene, 0) || CheckWhetherNegated(true))
        {
            return false;
        }

        List<int> shuffleList = new List<int>();
        foreach (int cardId in new List<int> { CardId.ExosisterIrene, CardId.ExosisterSophia, CardId.ExosisterArment })
        {
            if (Bot.HasInHand(cardId))
            {
                shuffleList.Add(cardId);
            }
        }
        if (elisEffect1Activated || Bot.Hand.Count(card => card.IsCode(CardId.ExosisterElis)) > 1)
        {
            shuffleList.Add(CardId.ExosisterElis);
        }
        foreach (int cardId in new List<int> { CardId.ExosisterPax, CardId.ExosisterReturnia, CardId.ExosisterVadis })
        {
            if ((oncePerTurnEffectActivatedList.Contains(cardId) && Bot.HasInHand(cardId)) || Bot.Hand.Count(card => card.IsCode(cardId)) > 1)
            {
                shuffleList.Add(cardId);
            }
        }

        if (shuffleList.Count() > 0)
        {
            Logger.DebugWriteLine("===Exosister: irene return " + shuffleList[0]);
            AI.SelectCard(shuffleList);
            return true;
        }
        return false;
    }

    public bool ExosisterSophiaActivate()
    {
        if (ActivateDescription == Util.GetStringId(CardId.ExosisterSophia, 0) && !CheckWhetherNegated(true))
        {
            sophiaEffect1Activated = true;
            return true;
        }
        return false;
    }

    public bool ExosisterMarthaActivate()
    {
        if (ActivateDescription != Util.GetStringId(CardId.ExosisterMartha, 0))
        {
            return false;
        }
        if (CheckLessOperation(CardLocation.Hand | CardLocation.Deck) && Bot.GetMonsterCount() > 0)
        {
            return false;
        }

        marthaEffect1Activated = true;
        return true;
    }
}
