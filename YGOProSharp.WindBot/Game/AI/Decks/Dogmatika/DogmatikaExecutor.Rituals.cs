namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    /// <summary>
    /// Get ritual monster/spell's ids that need to search, in order to perform ritual summon.
    /// </summary>
    public List<int> GetNeedSearchRitualCardIdList()
    {
        List<int> result = new List<int>();

        bool canSearchAlbaZoa = !Bot.HasInHand(CardId.DogmatikaAlbaZoa) && Bot.HasInDeck(CardId.DogmatikaAlbaZoa);
        int totalLevelInGY = Bot.Graveyard.Where(card => card != null && card.HasType(CardType.Fusion | CardType.Synchro)).Sum(c => (int?)c.Level ?? 0);

        bool needSearchAlbaZoa = Bot.HasInHandOrInSpellZone(CardId.DogmatikaLamity) && Bot.HasInExtra(CardId.DespianLuluwalilith) && canSearchAlbaZoa;
        if (Bot.HasInHandOrInGraveyard(CardId.DogmatikaMacabre))
        {
            needSearchAlbaZoa |= totalLevelInGY >= 12 && canSearchAlbaZoa;
        }
        if (needSearchAlbaZoa)
        {
            result.Add(CardId.DogmatikaAlbaZoa);
        }

        if (Bot.HasInHand(CardId.DogmatikaAlbaZoa) && Bot.HasInExtra(CardId.DespianLuluwalilith) && !Bot.HasInHandOrInSpellZone(CardId.DogmatikaLamity)
            && Bot.HasInDeck(CardId.DogmatikaLamity))
        {
            result.Add(CardId.DogmatikaLamity);
        }

        if (Bot.HasInHand(CardId.DogmatikaAlbaZoa) && !Bot.HasInHandOrInSpellZone(CardId.DogmatikaMacabre) && Bot.HasInDeck(CardId.DogmatikaMacabre)
            && totalLevelInGY >= 12)
        {
            result.Add(CardId.DogmatikaMacabre);
        }

        return result;
    }

    public bool NadirServantActivate()
    {
        if (CheckWhetherNegated() || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra)) return false;
        ClientCard discardExtra = null;
        int searchId = 0;

        // search ecclesia
        if (!activatedCardIdList.Contains(CardId.DogmatikaEcclesia) && CheckCalledbytheGrave(CardId.DogmatikaEcclesia) == 0 && !Bot.HasInHand(CardId.DogmatikaEcclesia))
        {
            if (CheckHasExtraOnField() || !summoned)
            {
                if (Bot.HasInGraveyard(CardId.DogmatikaEcclesia) || Bot.HasInDeck(CardId.DogmatikaEcclesia))
                {
                    searchId = CardId.DogmatikaEcclesia;
                    discardExtra = GetExtraToDiscard(1500, null);
                }
            }
        }

        // search maximus
        if (searchId == 0 || discardExtra == null)
        {
            if (!activatedCardIdList.Contains(CardId.DogmatikaMaximus) && CheckCalledbytheGrave(CardId.DogmatikaMaximus) == 0
                && Bot.HasInGraveyard(CardId.DogmatikaMaximus) || Bot.HasInDeck(CardId.DogmatikaMaximus))
            {
                searchId = CardId.DogmatikaMaximus;
                discardExtra = GetExtraToDiscard(1500, null);
            }
        }

        // search Fleurdelis
        if (searchId == 0 || discardExtra == null)
        {
            if (!Bot.HasInHand(CardId.DogmatikaFleurdelis) && Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeDogmatika))
                && Bot.HasInGraveyard(CardId.DogmatikaFleurdelis) || Bot.HasInDeck(CardId.DogmatikaFleurdelis))
            {
                searchId = CardId.DogmatikaFleurdelis;
                discardExtra = GetExtraToDiscard(2500, null);
            }
        }

        // search ecclesia for next turn
        if (searchId == 0 || discardExtra == null)
        {
            if (Bot.HasInGraveyard(CardId.DogmatikaEcclesia) || Bot.HasInDeck(CardId.DogmatikaEcclesia))
            {
                searchId = CardId.DogmatikaEcclesia;
                discardExtra = GetExtraToDiscard(1500, null);
            }
        }

        if (discardExtra != null && searchId > 0)
        {
            discardExtraThisTurn.Add(discardExtra?.Id ?? 0);
            AI.SelectCard(discardExtra);
            ClientCard targetInGY = Bot.Graveyard.FirstOrDefault(card => card != null && card.IsCode(searchId));
            if (targetInGY != null)
            {
                AI.SelectNextCard(targetInGY);
            }
            else
            {
                AI.SelectNextCard(searchId);
            }
            activatedCardIdList.Add(Card.Id);
            UpdateBanSpSummonFromExTurn(1);
            SelectSTPlace(null, true);
            return true;
        }

        return false;
    }

    public bool DogmatikaLamityActivate()
    {
        if (CheckWhetherNegated()) return false;
        // use lilith
        if (Bot.HasInExtra(CardId.DespianLuluwalilith))
        {
            AI.SelectYesNo(true);
            AI.SelectCard(CardId.DogmatikaAlbaZoa);
            AI.SelectNextCard(CardId.DespianLuluwalilith);
            discardExtraThisTurn.Add(CardId.DespianLuluwalilith);
            activatedCardIdList.Add(Card.Id);
            UpdateBanSpSummonFromExTurn(1);
            SelectSTPlace(null, true);
            return true;
        }

        return false;
    }

    public bool DogmatikaLamityDelayActivate()
    {
        if (CheckWhetherNegated() || Bot.HasInExtra(CardId.DespianLuluwalilith)) return false;
        if (Bot.HasInMonstersZone(CardId.DogmatikaAlbaZoa, false, false, true)) return false;
        List<ClientCard> materialList = new List<ClientCard>();
        int totalLevel = 0;
        List<ClientCard> faceDownMonsterList = Bot.GetMonsters().Where(card => !card.HasType(CardType.Xyz) && card.IsFacedown()).OrderByDescending(card => card.Level).ToList();
        foreach (ClientCard faceDownMonster in faceDownMonsterList)
        {
            materialList.Add(faceDownMonster);
            totalLevel += faceDownMonster.Level;
            if (totalLevel >= 12) break;
        }

        ClientCard handSummonTarget = Bot.Hand.FirstOrDefault(card => card.IsCode(CardId.DogmatikaAlbaZoa));
        if (handSummonTarget == null) return false;
        int extraUseCount = 0;
        List<ClientCard> extraMonsterList = Bot.GetMonsters().Where(card => !card.HasType(CardType.Xyz | CardType.Link) && card.IsFaceup())
            .OrderByDescending(card => card.Level).ToList();
        extraMonsterList.AddRange(Bot.Hand.Where(card => card.IsMonster() && card != handSummonTarget).OrderByDescending(card => card.Level).ToList());
        foreach (ClientCard faceUpMonster in extraMonsterList)
        {
            if (totalLevel >= 12 || extraUseCount >= 1) break;
            materialList.Add(faceUpMonster);
            totalLevel += faceUpMonster.Level;
            extraUseCount++;
        }

        if (totalLevel >= 12)
        {
            AI.SelectYesNo(false);
            AI.SelectCard(CardId.DogmatikaAlbaZoa);
            AI.SelectNextCard(materialList);
            activatedCardIdList.Add(Card.Id);
            UpdateBanSpSummonFromExTurn(1);
            SelectSTPlace(null, true);
            return true;
        }

        return false;
    }

    public bool DogmatikaMacabreActivate()
    {
        if (Bot.HasInMonstersZone(CardId.DogmatikaAlbaZoa)) return false;
        if (CheckWhetherNegated()) return false;
        List<ClientCard> gyMaterialList = Bot.Graveyard.Where(card => card != null && card.HasType(CardType.Fusion | CardType.Synchro))
            .OrderByDescending(card => card.Level).ToList();
        List<ClientCard> selectMaterialList = new List<ClientCard>();
        int totalLevel = 0;
        List<int> checkDiscardThisTurnIdList = new List<int> { CardId.DespianLuluwalilith, CardId.TitanikladTheAshDragon };
        foreach (ClientCard material in gyMaterialList)
        {
            if (material.IsCode(CardId.PSYFramelordOmega)) continue;
            if (CheckAtAdvantage())
            {
                foreach (int checkId in checkDiscardThisTurnIdList)
                {
                    if (material.IsCode(checkId) && discardExtraThisTurn.Contains(checkId)) continue;
                }
            }
            totalLevel += material.Level;
            selectMaterialList.Add(material);
            if (totalLevel >= 12) break;
        }
        if (totalLevel >= 12)
        {
            ClientCard graveAlbaZoa = Bot.Graveyard.FirstOrDefault(card => card.IsCode(CardId.DogmatikaAlbaZoa));
            if (graveAlbaZoa != null)
            {
                AI.SelectCard(graveAlbaZoa);
            }
            else
            {
                AI.SelectCard(CardId.DogmatikaAlbaZoa);
            }
            AI.SelectMaterials(selectMaterialList, HintMsg.Release);
            SelectSTPlace(null, true);
            return true;
        }

        return false;
    }
}
