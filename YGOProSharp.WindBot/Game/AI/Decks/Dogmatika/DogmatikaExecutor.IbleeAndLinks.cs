namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public bool KnightmareCorruptorIbleeSummon()
    {
        if (banSpSummonFromExTurn > 0) return false;
        if (DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone)) return false;
        if (activatedCardIdList.Contains(CardId.KnightmareCorruptorIblee)) return false;
        if (Bot.HasInExtra(CardId.SalamangreatAlmiraj) || Bot.HasInExtra(CardId.Linguriboh))
        {
            summoned = true;
            return true;
        }

        if (Bot.HasInExtra(CardId.SPLittleKnight))
        {
            // TODO
        }

        return false;
    }

    public bool KnightmareCorruptorIbleeActivate()
    {
        if (Util.IsTurn1OrMain2()) return true;
        if (Duel.Turn > 1)
        {
            if (Bot.HasInHand(CardId.DogmatikaMatrix) && DogmatikaMatrixCanActivate())
            {
                return true;
            }
            if (Enemy.GetMonsterCount() > 0)
            {
                return true;
            }
        }
        return false;
    }

    public bool SuperStarslayerTYPHONSpSummon()
    {
        ClientCard material = Bot.GetMonsters().Where(card => card.IsFaceup()).OrderByDescending(card => card.Attack).FirstOrDefault();
        if (material == null || material.Attack >= 3000) return false;

        bool checkFlag = GetProblematicEnemyMonster(material.Attack) != null;
        checkFlag |= material.HasType(CardType.Link);
        checkFlag |= material.Level <= 4;
        if (checkFlag)
        {
            AI.SelectMaterials(material);
            return true;
        }

        return false;
    }

    public bool SuperStarslayerTYPHONActivate()
    {
        if (CheckWhetherNegated()) return false;
        List<ClientCard> targetList = new List<ClientCard>();
        targetList.AddRange(Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c) &&
            c.IsFloodgate() && c.IsFaceup()).OrderByDescending(card => card.Attack));
        targetList.AddRange(Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c) &&
            c.IsMonsterDangerous() && c.IsFaceup()).OrderByDescending(card => card.Attack));
        targetList.AddRange(Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c) &&
            c.IsMonsterInvincible() && c.IsFaceup()).OrderByDescending(card => card.Attack));
        targetList.AddRange(Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c) &&
            c.GetDefensePower() >= Util.GetBestAttack(Bot) && c.IsAttack()).OrderByDescending(card => card.Attack));
        if (Duel.Phase >= DuelPhase.Main2)
            targetList.AddRange(Enemy.GetMonsters().Where(c => !currentDestroyCardList.Contains(c) &&
            c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link | CardType.SpSummon)).OrderByDescending(card => card.Attack));

        if (targetList.Count() > 0)
        {
            targetList.AddRange(Enemy.GetMonsters().Where(card => card.IsFaceup() && !targetList.Contains(card)).OrderByDescending(card => card.Attack));
            targetList.AddRange(Util.ShuffleList(Enemy.GetMonsters().Where(card => card.IsFacedown() && !targetList.Contains(card)).ToList()));
            targetList.AddRange(Util.ShuffleList(Bot.GetMonsters().Where(card => card.IsFacedown() && !targetList.Contains(card)).ToList()));
            targetList.AddRange(Bot.GetMonsters().Where(card => card.IsFaceup() && !targetList.Contains(card)).OrderBy(card => card.Attack));
            AI.SelectCard(Card.Overlays);
            AI.SelectNextCard(targetList);
            return true;
        }

        return false;
    }

    public bool SPLittleKnightActivate()
    {
        // TODO
        return false;
    }

    public bool SecureGardnaSpSummon()
    {
        if (Bot.HasInHand(CardId.DogmatikaMaximus))
        {
            if (!Bot.Graveyard.Any(card => card.IsMonster() && card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)))
            {
                return true;
            }
        }
        return false;
    }

    public bool LinguribohSpSummon()
    {
        if (Enemy.GetSpells().Any(card => card.IsFacedown())) return true;
        if (!Bot.HasInExtra(CardId.SalamangreatAlmiraj)) return true;
        return false;
    }

    public bool LinguribohActivate()
    {
        if (CheckLastChainShouldNegated()) return true;
        return false;
    }

    public bool SalamangreatAlmirajSpSummon()
    {
        if (Bot.HasInMonstersZone(CardId.KnightmareCorruptorIblee, faceUp: true))
        {
            AI.SelectMaterials(CardId.KnightmareCorruptorIblee);
            return true;
        }
        if (Bot.HasInHand(new List<int> { CardId.DogmatikaEcclesia, CardId.DogmatikaMaximus, CardId.NadirServant }))
        {
            List<ClientCard> materialList = Bot.MonsterZone.Where(card => card != null && card.IsFaceup() && card.Attack <= 1000
                && !card.HasType(CardType.Ritual | CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)).ToList();
            if (materialList.Count() > 0)
            {
                materialList.Sort(CardContainer.CompareCardAttack);
                AI.SelectMaterials(materialList);
                return true;
            }
        }

        return false;
    }

    public bool SalamangreatAlmirajActivate()
    {
        if (Card.Location == CardLocation.Grave) return true;
        bool checkFlag = Duel.Player == 1 && (!Bot.HasInHand(CardId.DogmatikaFleurdelis) || activatedCardIdList.Contains(CardId.DogmatikaFleurdelis));
        checkFlag |= DefaultOnBecomeTarget();
        checkFlag |= Bot.UnderAttack && Bot.BattlingMonster == Card;
        if (checkFlag)
        {
            AI.SelectCard(Util.GetBestBotMonster());
            return true;
        }
        if (!Util.ChainContainsCard(CardId.SinfulSpoilsOfDoom_Rciela))
        {
            List<ClientCard> checkList = Bot.GetMonsters().Where(card => card.IsFaceup() && card != Card).OrderByDescending(card => card.Attack).ToList();
            checkList.AddRange(Bot.GetMonsters().GetMatchingCards(card => card.IsFacedown()));
            foreach (ClientCard card in checkList)
            {
                if (Util.IsChainTarget(card))
                {
                    AI.SelectCard(card);
                    return true;
                }
            }
        }

        return false;
    }

    public bool SummonForTYPHONCheck()
    {
        if (!Bot.HasInExtra(CardId.SuperStarslayerTYPHON) || Bot.GetMonsters().Any(card => card.IsFaceup()) || banSpSummonFromExTurn > 0) return false;
        if (enemySpSummonFromExLastTurn < 2 && enemySpSummonFromExThisTurn < 2) return false;
        if (Card.IsCode(CardId.KnightmareCorruptorIblee) && !CheckWhetherNegated()) return false;
        if (Card.Level > 4) return false;

        int currentAttack = 0;
        NamedCard cardData = CardDatabase.Get(Card.Id);
        if (cardData != null) currentAttack = cardData.Attack;
        List<ClientCard> summonList = Bot.Hand.Where(card => card.IsMonster() && card.Level <= 4).ToList();
        foreach (ClientCard checkCard in summonList)
        {
            cardData = CardDatabase.Get(checkCard.Id);
            if (cardData != null && cardData.Attack < currentAttack) return false;
        }

        return true;
    }
}
