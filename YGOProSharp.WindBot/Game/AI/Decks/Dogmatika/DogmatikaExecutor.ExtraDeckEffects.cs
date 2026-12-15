namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public bool GranguignolTheDuskDragonActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            AI.SelectCard(CardId.DespianLuluwalilith, CardId.DogmatikaEcclesia, CardId.DogmatikaMaximus, CardId.DogmatikaFleurdelis);
            return true;
        }
        return false;
    }

    public bool TitanikladTheAshDragonActivate()
    {
        if (!activatedCardIdList.Contains(CardId.DogmatikaEcclesia) && Bot.HasInDeck(CardId.DogmatikaEcclesia) && CheckCalledbytheGrave(CardId.DogmatikaEcclesia) == 0)
        {
            AI.SelectOption(1);
            AI.SelectCard(CardId.DogmatikaEcclesia);
            return true;
        }
        if (Bot.HasInDeck(CardId.DogmatikaFleurdelis))
        {
            if (!Bot.HasInHand(CardId.DogmatikaFleurdelis) && DefaultCheckWhetherBotCanSearch())
            {
                if (Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeDogmatika)))
                {
                    AI.SelectOption(0);
                    AI.SelectCard(CardId.DogmatikaFleurdelis);
                    return true;
                }
            }
            if (Duel.Player == 1 && Enemy.GetMonsterCount() == 0)
            {
                AI.SelectOption(1);
                AI.SelectCard(CardId.DogmatikaFleurdelis);
                return true;
            }
        }
        if (Bot.HasInDeck(CardId.DogmatikaMaximus))
        {
            AI.SelectOption(1);
            AI.SelectCard(CardId.DogmatikaMaximus);
            return true;
        }

        return false;
    }

    public bool GaruraWingsOfResonantLifeActivate()
    {
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    public bool ElderEntityNtssActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            List<ClientCard> destroyList = GetNormalEnemyTargetList(true, true, true);
            if (destroyList.Count() > 0)
            {
                currentDestroyCardList.Add(destroyList[0]);
                AI.SelectCard(destroyList);
                return true;
            }
        }

        return false;
    }

    public bool DespianLuluwalilithActivate()
    {
        // spsummon
        if (Card.Location == CardLocation.Grave)
        {
            if (!activatedCardIdList.Contains(CardId.DogmatikaEcclesia) && Bot.HasInDeck(CardId.DogmatikaEcclesia)
                && CheckCalledbytheGrave(CardId.DogmatikaEcclesia) == 0 && DefaultCheckWhetherBotCanSearch())
            {
                AI.SelectCard(CardId.DogmatikaEcclesia);
                return true;
            }
            if (Bot.HasInDeck(CardId.ThesIrisSwordsoul))
            {
                AI.SelectCard(CardId.ThesIrisSwordsoul);
                return true;
            }
            if (Duel.Turn > 1 && Enemy.GetMonsterCount() == 0 && Bot.HasInDeck(CardId.DogmatikaFleurdelis))
            {
                AI.SelectCard(CardId.DogmatikaFleurdelis);
                return true;
            }
            if (Bot.HasInHand(CardId.DogmatikaFleurdelis) && !Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeDogmatika)))
            {
                List<int> checkIdList = new List<int> { CardId.DogmatikaMaximus, CardId.DogmatikaEcclesia, CardId.DogmatikaFleurdelis };
                foreach (int checkId in checkIdList)
                {
                    if (Bot.HasInDeck(checkId))
                    {
                        AI.SelectCard(checkId);
                        return true;
                    }
                }
            }
        }
        // increase atk & negate
        if (Card.Location == CardLocation.MonsterZone)
        {
            List<ClientCard> currentChainEnemyCard = Duel.CurrentChain.Where(card => card.Controller == 1 && !currentNegateMonsterList.Contains(card)
                && (card.Location == CardLocation.MonsterZone || card.Location == CardLocation.SpellZone)).ToList();
            currentChainEnemyCard.AddRange(GetProblematicEnemyCardList(false, false));
            currentChainEnemyCard.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card => card.IsFaceup()).ToList()));
            currentChainEnemyCard.AddRange(Util.ShuffleList(Enemy.GetMonsters().Where(card => card.IsFaceup()).ToList()));
            if (currentChainEnemyCard.Count() > 0)
            {
                currentNegateMonsterList.Add(currentChainEnemyCard[0]);
                AI.SelectYesNo(true);
                AI.SelectCard(currentChainEnemyCard);
            }
            else AI.SelectYesNo(false);
            return true;
        }
        return false;
    }

    public bool PSYFramelordOmegaActivate()
    {
        if (Card.Location == CardLocation.Grave && omegaActivateCount <= 5)
        {
            if (CheckWhetherNegated()) return false;
            List<ClientCard> targets = GetDangerousCardinEnemyGrave(true);
            if (targets.Count() > 0)
            {
                AI.SelectCard(targets);
                omegaActivateCount++;
                return true;
            }

            List<int> recycleExtraIdList = new List<int> { CardId.GaruraWingsOfResonantLife, CardId.ElderEntityNtss };
            foreach (int checkId in recycleExtraIdList)
            {
                if (!Bot.HasInExtra(checkId) && Bot.HasInGraveyard(checkId))
                {
                    AI.SelectCard(checkId);
                    omegaActivateCount++;
                    return true;
                }
            }

            List<int> recycleMainIdList = new List<int>{ CardId.DogmatikaMacabre, CardId.DogmatikaLamity, CardId.DogmatikaAlbaZoa, CardId.DogmatikaPunishment,
                CardId.DogmatikaEcclesia, CardId.DogmatikaFleurdelis, CardId.DogmatikaMatrix };
            foreach (int checkId in recycleMainIdList)
            {
                if (!Bot.HasInDeck(checkId) && Bot.HasInGraveyard(checkId))
                {
                    AI.SelectCard(checkId);
                    omegaActivateCount++;
                    return true;
                }
            }

            recycleExtraIdList.AddRange(new List<int> {
                CardId.SuperStarslayerTYPHON, CardId.TitanikladTheAshDragon, CardId.HeraldOfTheArcLight, CardId.DespianLuluwalilith, CardId.Linguriboh,
                CardId.SalamangreatAlmiraj, CardId.SecureGardna
            });
            foreach (int checkId in recycleExtraIdList)
            {
                if (!Bot.HasInExtra(checkId) && Bot.HasInGraveyard(checkId))
                {
                    AI.SelectCard(checkId);
                    omegaActivateCount++;
                    return true;
                }
            }
        }

        return false;
    }

    public bool HeraldOfTheArcLightActivate()
    {
        AI.SelectCard(GetNeedSearchRitualCardIdList());
        return true;
    }
}
