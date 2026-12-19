namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    public bool ExosisterMikailisSpSummonCheck()
    {
        return ExosisterMikailisSpSummonCheckInner(true);
    }

    public bool ExosisterMikailisAdvancedSpSummonCheck()
    {
        if (!CheckLessOperation() || !DefaultCheckWhetherBotCanSearch())
        {
            return false;
        }

        return ExosisterMikailisSpSummonCheckInner(false);
    }

    public bool ExosisterMikailisSpSummonCheckInner(bool shouldCheckLessOperation = true)
    {
        if (Bot.HasInMonstersZone(CardId.ExosisterMikailis) || mikailisEffect3Activated || (CheckLessOperation(CardLocation.Extra) && shouldCheckLessOperation))
        {
            return false;
        }

        // check searched spell/trap
        if (DefaultCheckWhetherBotCanSearch())
        {
            foreach (int cardId in ExosisterSpellTrapList)
            {
                if (!Bot.HasInHandOrInSpellZone(cardId))
                {
                    SelectXyzMaterial(2);
                    return true;
                }
            }
        }

        // clear enemy card
        if (!mikailisEffect1Activated && !Bot.HasInMonstersZone(CardId.ExosisterMikailis))
        {
            ClientCard target = GetProblematicEnemyCard(true);
            if (target != null)
            {
                List<ClientCard> exosisterMaterialList = Bot.GetMonsters().Where(card => CheckAbleForXyz(card) && card.HasSetcode(SetcodeExosister)).ToList();
                if (exosisterMaterialList?.Count() > 0)
                {
                    SelectXyzMaterial(2, true);
                    return true;
                }
            }
        }

        return false;
    }

    public bool ExosisterKaspitellSpSummonCheck()
    {
        return ExosisterKaspitellSpSummonCheckInner(true);
    }

    public bool ExosisterKaspitellAdvancedSpSummonCheck()
    {
        if (!CheckLessOperation() || !DefaultCheckWhetherBotCanSearch())
        {
            return false;
        }
        return ExosisterKaspitellSpSummonCheckInner(false);
    }

    public bool ExosisterKaspitellSpSummonCheckInner(bool shouldCheckLessOperation = true)
    {
        if (Bot.HasInMonstersZone(CardId.ExosisterKaspitell) || kaspitellEffect3Activated || (shouldCheckLessOperation && CheckLessOperation(CardLocation.Extra)))
        {
            return false;
        }

        bool searchMartha = true;
        bool searchStella = true;
        bool forMagnifica = false;
        if (marthaEffect1Activated || CheckCalledbytheGrave(CardId.ExosisterMartha) > 0
            || !Bot.HasInDeck(CardId.ExosisterMartha) || !Bot.HasInDeck(CardId.ExosisterElis))
        {
            searchMartha = false;
        }
        if (Bot.GetMonsters().Any(card => card.HasType(CardType.Link) || card.HasType(CardType.Token)))
        {
            searchMartha = false;
        }
        if (stellaEffect1Activated || CheckCalledbytheGrave(CardId.ExosisterStella) > 0 || !Bot.HasInDeck(CardId.ExosisterStella)
            || !Bot.Hand.Any(card => card?.Data != null && card.IsMonster() && card.HasSetcode(SetcodeExosister)))
        {
            searchStella = false;
        }
        if (Bot.GetMonsters().Count(card => card?.Data != null
            && card.HasType(CardType.Xyz) && card.HasType(CardType.Xyz) && !card.IsCode(CardId.ExosistersMagnifica)) == 1)
        {
            forMagnifica = true;
        }
        if (!DefaultCheckWhetherBotCanSearch())
        {
            searchMartha = false;
            searchStella = false;
        }

        if (!searchMartha && !searchStella && !forMagnifica)
        {
            return false;
        }

        List<ClientCard> materialCheckList = Bot.GetMonsters().Where(card =>
            !card.HasType(CardType.Xyz) && !card.HasType(CardType.Token) && !card.HasType(CardType.Link)).ToList();
        if (materialCheckList.Count() == 2 && materialCheckList.All(card => card.Level == 4))
        {
            SelectXyzMaterial(2);
            return true;
        }

        return false;
    }

    public bool ExosistersMagnificaSpSummonCheck()
    {
        if (CheckLessOperation(CardLocation.Extra))
        {
            return false;
        }

        List<ClientCard> materialList = Bot.GetMonsters().Where(card => card.IsFaceup() && card.HasType(CardType.Xyz)
            && card.Rank == 4 && card.HasSetcode(SetcodeExosister)).ToList();
        materialList.Sort(CardContainer.CompareCardAttack);

        AI.SelectMaterials(materialList);
        return true;
    }

    public bool CheckCaduceusInner(ClientCard card)
    {
        if (card?.Data == null)
        {
            return false;
        }
        foreach (int setcode in SetcodeForDiamond)
        {
            if (card.HasSetcode(setcode))
            {
                return true;
            }
        }
        return false;
    }

    public bool TellarknightConstellarCaduceusSpSummonCheck()
    {
        if (Duel.Turn == 1 || !Bot.HasInExtra(CardId.StellarknightConstellarDiamond))
        {
            return false;
        }

        // check whether need to call Diamond
        if (Enemy.Graveyard.Any(card => CheckCaduceusInner(card)))
        {
            SelectXyzMaterial(2);
            return true;
        }

        return false;
    }
}
