namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public bool DogmatikaMatrixCanActivate()
    {
        return Bot.HasInDeck(CardId.DogmatikaAlbaZoa, CardId.DogmatikaLamity, CardId.DogmatikaMacabre);
    }

    public bool DogmatikaMatrixActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (Card.Location == CardLocation.Hand || (Card.Location == CardLocation.SpellZone && Card.HasPosition(CardPosition.FaceDown)))
            return StartMatrixSearch();
        return StartMatrixDiscard();
    }

    private bool StartMatrixSearch()
    {
        var rituals = GetNeedSearchRitualCardIdList();
        bool secondSearch = Enemy.GetMonsterCount() > 0;
        if (!secondSearch && rituals.Count == 0 && !Bot.MonsterZone.Any(c => c != null && c.IsFaceup()
            && c.HasType(CardType.Ritual) && c.HasSetcode(SetcodeDogmatika))) return false;

        SelectSTPlace(null, true);
        AI.SelectYesNo(true);
        if (!secondSearch || rituals.Count > 0)
        {
            AI.SelectCard(rituals);
            if (secondSearch) DogmatikaMatrixNextSearch();
        }
        else if (Bot.HasInDeck(CardId.DogmatikaAlbaZoa) && Bot.HasInDeck(CardId.DogmatikaLamity, CardId.DogmatikaMacabre))
        {
            AI.SelectCard(CardId.DogmatikaAlbaZoa);
            AI.SelectNextCard(CardId.DogmatikaLamity, CardId.DogmatikaMacabre);
        }
        else
        {
            AI.SelectCard(CardId.DogmatikaAlbaZoa, CardId.DogmatikaLamity, CardId.DogmatikaMacabre);
            DogmatikaMatrixNextSearch();
        }
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    private bool StartMatrixDiscard()
    {
        int option = 0;
        if (DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra)) option = 1;
        if (!checkedEnemyExtra && Enemy.ExtraDeck.Count() > 0) option = 1;
        if (Enemy.HasInMonstersZone(CardId.KnightmareCorruptorIblee) && avoid2Monster) option = 1;
        if (!Bot.HasInExtra(CardId.ElderEntityNtss) || GetNormalEnemyTargetList(true, false, false).Count() <= 0)
        {
            List<int> checkActivatedIdList = new List<int>{ CardId.GaruraWingsOfResonantLife, CardId.DespianLuluwalilith,
                CardId.TitanikladTheAshDragon, CardId.GranguignolTheDuskDragon, CardId.PSYFramelordOmega };
            bool checkFlag = false;
            foreach (int checkId in checkActivatedIdList)
            {
                checkFlag |= !discardExtraThisTurn.Contains(checkId) && !activatedCardIdList.Contains(checkId) && Bot.HasInExtra(checkId);
            }
            if (!checkFlag)
            {
                option = 1;
            }
        }

        Logger.DebugWriteLine("===Matrix option: " + option.ToString());
        matrixActivating = true;
        AI.SelectOption(option);
        activatedMatrixList.Add(Card);
        return true;
    }

    public void DogmatikaMatrixNextSearch()
    {
        List<ClientCard> fieldMonsterList = Bot.GetMonsters();
        fieldMonsterList.AddRange(Enemy.GetMonsters());
        bool hasExtraOnField = fieldMonsterList.Any(card => card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link));

        // search ecclesia
        if (!activatedCardIdList.Contains(CardId.DogmatikaEcclesia) && CheckCalledbytheGrave(CardId.DogmatikaEcclesia) == 0)
        {
            if (hasExtraOnField || !summoned)
            {
                if (Bot.HasInDeck(CardId.DogmatikaEcclesia))
                {
                    AI.SelectNextCard(CardId.DogmatikaEcclesia);
                    return;
                }
            }
        }

        // seach Maximus
        if (Bot.HasInDeck(CardId.DogmatikaMaximus) && !activatedCardIdList.Contains(CardId.DogmatikaMaximus)
            && Bot.Graveyard.Where(card => card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)).Count() > 0)
        {
            AI.SelectNextCard(CardId.DogmatikaMaximus);
            return;
        }

        // search Fleurdelis
        if (Bot.HasInDeck(CardId.DogmatikaFleurdelis) && !Bot.HasInHand(CardId.DogmatikaFleurdelis) && hasExtraOnField
            && Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeDogmatika)))
        {
            AI.SelectNextCard(CardId.DogmatikaFleurdelis);
            return;
        }

        List<int> searchIdList = new List<int>{ CardId.DogmatikaPunishment, CardId.DogmatikaEcclesia, CardId.DogmatikaMatrix,
                CardId.DogmatikaMaximus, CardId.DogmatikaFleurdelis, CardId.DogmatikaAlbaZoa, CardId.DogmatikaLamity, CardId.DogmatikaMacabre };
        foreach (int searchId in searchIdList)
        {
            if (Bot.HasInDeck(searchId))
            {
                AI.SelectNextCard(searchId);
                return;
            }
        }
    }
}
