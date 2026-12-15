namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    /// <summary>
    /// Check hand like exosister + elis + martha
    /// </summary>
    public bool ExosisterAvoidMaxxCSummonCheck()
    {
        if (!Bot.HasInHand(CardId.ExosisterMartha) || !Bot.HasInHand(CardId.ExosisterElis) || elisEffect1Activated || marthaEffect1Activated)
        {
            return false;
        }
        if (!DefaultCheckWhetherBotCanSearch() && CheckAtAdvantage())
        {
            return false;
        }
        // normal summon non-elis exosister
        if (Card.Id != CardId.ExosisterElis && Card.Id != CardId.ExosisterMartha)
        {
            summoned = true;
            return true;
        }
        // normal summon elis
        if (Card.IsCode(CardId.ExosisterElis))
        {
            int otherExosisterCount = Bot.Hand.Count(card => card?.Data != null && !card.IsCode(CardId.ExosisterElis) && !card.IsCode(CardId.ExosisterMartha)
                && card.IsMonster() && card.HasSetcode(SetcodeExosister));
            if (otherExosisterCount > 0)
            {
                return false;
            }
            if (Bot.Hand.Count(card => card?.Data != null && card.IsCode(CardId.ExosisterElis)) > 1)
            {
                summoned = true;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Check hand like exosister + stella
    /// </summary>
    public bool ExosisterStellaSummonCheck()
    {
        if (stellaEffect1Activated || Bot.HasInMonstersZone(CardId.ExosisterStella, true) || CheckWhetherNegated(true) || CheckLessOperation(CardLocation.Hand))
        {
            return false;
        }
        if (!DefaultCheckWhetherBotCanSearch() && CheckAtAdvantage())
        {
            return false;
        }

        int summonableCount = Bot.Hand.Count(card => card != Card && card?.Data != null && card.IsMonster()
            && card.HasSetcode(SetcodeExosister));

        if (summonableCount > 0)
        {
            summoned = true;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Check whether need Irene's redraw effect to search elis for xyz
    /// </summary>
    public bool ExosisterIreneSummonCheck()
    {
        if (irenaEffect1Activated || CheckLessOperation(CardLocation.Hand)
            || CheckWhetherNegated(true) || CheckCalledbytheGrave(CardId.ExosisterElis) > 0 || CheckCalledbytheGrave(CardId.ExosisterIrene) > 0)
        {
            return false;
        }
        if (!DefaultCheckWhetherBotCanDraw() && CheckAtAdvantage())
        {
            return false;
        }

        if (Bot.HasInDeck(CardId.ExosisterElis))
        {
            summoned = true;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Check hand like exosister + elis
    /// </summary>
    public bool ExosisterForElisSummonCheck()
    {
        if (elisEffect1Activated || CheckCalledbytheGrave(CardId.ExosisterElis) > 0 || CheckLessOperation(CardLocation.Hand))
        {
            return false;
        }
        if (Card?.Data == null)
        {
            return false;
        }
        if (!Card.HasSetcode(SetcodeExosister) || (Card.IsCode(CardId.ExosisterMartha) && Bot.HasInDeck(CardId.ExosisterElis)))
        {
            return false;
        }
        if (!DefaultCheckWhetherBotCanSearch() && CheckAtAdvantage())
        {
            return false;
        }

        if (Bot.Hand.Count(card => card != Card && card?.Data != null && card.IsCode(CardId.ExosisterElis)) > 0)
        {
            summoned = true;
            return true;
        }

        return false;
    }

    public bool Level4SummonCheck()
    {
        if (Card.Id == CardId.ExosisterMartha)
        {
            return false;
        }
        if (Bot.GetMonsters().Count(card => CheckAbleForXyz(card)) == 1)
        {
            summoned = true;
            return true;
        }
        return false;
    }

    public bool ForDonnerSummonCheck()
    {
        if (!Bot.HasInExtra(CardId.DonnerDaggerFurHire) || (!Bot.HasInHand(CardId.ExosisterMartha) && !Bot.HasInHandOrInSpellZone(CardId.ExosisterReturnia)))
        {
            return false;
        }
        if (CheckLessOperation(CardLocation.Extra))
        {
            return false;
        }

        List<ClientCard> illegalList = Bot.GetMonsters().Where(card => card.IsFaceup() && !card.HasType(CardType.Xyz) && card.Level != 4
            && (card.Data == null || !card.HasSetcode(SetcodeExosister))).ToList();
        if (illegalList.Count() == 0)
        {
            return false;
        }

        if (illegalList.Count() == 1)
        {
            List<ClientCard> otherMaterialList = Bot.GetMonsters().Where(card => card.IsFaceup() && !card.HasType(CardType.Xyz)).ToList();
            otherMaterialList.Sort(CardContainer.CompareCardAttack);
            illegalList.AddRange(otherMaterialList);
        }
        if (illegalList.Count() == 1)
        {
            List<ClientCard> hands = Bot.Hand.Where(card => card?.Data != null && card.IsMonster()).ToList();
            if (hands.Count() > 0)
            {
                hands.Sort(CardContainer.CompareCardAttack);
                if (Card != hands[0])
                {
                    return false;
                }
            }
            Logger.DebugWriteLine("===Exosister: summon for donner");
            summoned = true;
            return true;
        }

        return false;
    }

    public bool ExosisterForArmentSummonCheck()
    {
        if (!Bot.HasInHandOrInSpellZone(CardId.ExosisterArment))
        {
            return false;
        }
        if (Card?.Data == null)
        {
            return false;
        }
        if (!Card.HasSetcode(SetcodeExosister))
        {
            return false;
        }

        if (!Bot.GetMonsters().Any(card => card?.Data != null && card.IsFaceup() && card.HasSetcode(SetcodeExosister)))
        {
            summoned = true;
            return true;
        }

        return false;
    }
}
