namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    public override void OnNewTurn()
    {
        if (Duel.Turn <= 1)
        {
            songsOfTheDominatorsResolvedCount = 0;
            // for doom bot
            maxSummonCount = 1;
        }

        summonCount = maxSummonCount;
        enemyActivateMonsterEffectFromHandGrave = false;
        anubisTheLastJudgeSpSummoningStep = 0;
        SPLittleKnightRemoveStep = 0;
        activatingLodeSpSummonEffect = false;
        lodeSpSummonEffectResolved = false;
        songsOfTheDominatorsActivatedFromHand = false;
        if (songsOfTheDominatorsResolvedCount > 0) songsOfTheDominatorsResolvedCount--;
        currentNegateCardList.Clear();
        activatedCardIdList.Clear();
        enemyPlaceThisTurn.Clear();
        summonThisTurn.Clear();
        placedThisTurn.Clear();
        activatedDivineSerpent1stList.Clear();
        activatedDivineSerpent2ndList.Clear();
        currentSummoningCount = 0;

        base.OnNewTurn();
    }

    public override void OnChaining(int player, ClientCard card)
    {
        if (player == 1 && card != null && card.IsMonster() && (card.Location == CardLocation.Hand || card.Location == CardLocation.Grave))
        {
            enemyActivateMonsterEffectFromHandGrave = true;
        }

        base.OnChaining(player, card);
    }

    public override void OnChainSolved(int chainIndex)
    {
        ChainInfo currentChain = Duel.GetCurrentSolvingChainInfo();
        if (currentChain != null)
        {
            if (currentChain.ActivateController == 0)
            {
                switch (currentChain.ActivateId)
                {
                    case CardId.DominusSpark:
                    case CardId.DominusImpulse:
                    case CardId.DominusPurge:
                    case CardId.SongsOfTheDominators:
                        activatedCardIdList.Add(currentChain.ActivateId);
                        break;
                    case CardId.TreasuresOfTheKings:
                        if (currentChain.ActivateDescription != Util.GetStringId(CardId.TreasuresOfTheKings, 0))
                        {
                            activatedCardIdList.Add(currentChain.ActivateId);
                        }
                        break;
                }
            }
            if (!Duel.IsCurrentSolvingChainNegated())
            {
                if (currentChain.ActivateController == 0)
                {
                    switch (currentChain.ActivateId)
                    {
                        case CardId.PrimiteLordlyLode:
                            {
                                if (activatingLodeSpSummonEffect)
                                {
                                    lodeSpSummonEffectResolved = true;
                                }
                                break;
                            }
                        case CardId.SongsOfTheDominators:
                            {
                                if (songsOfTheDominatorsActivatedFromHand)
                                {
                                    songsOfTheDominatorsResolvedCount = 2;
                                }
                                break;
                            }
                        default:
                            break;
                    }
                }
            }
        }

        base.OnChainSolved(chainIndex);
    }

    public override void OnChainEnd()
    {
        currentSummoningCount = 0;
        SPLittleKnightRemoveStep = 0;
        anubisTheLastJudgeSpSummoningStep = 0;
        currentNegateCardList.Clear();
        activatingLodeSpSummonEffect = false;
        songsOfTheDominatorsActivatedFromHand = false;
        for (int idx = enemyPlaceThisTurn.Count - 1; idx >= 0; idx--)
        {
            ClientCard checkTarget = enemyPlaceThisTurn[idx];
            if (checkTarget == null || !checkTarget.IsOnField())
            {
                enemyPlaceThisTurn.RemoveAt(idx);
            }
        }
        base.OnChainEnd();
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
    {
        if (card != null)
        {
            if (currentControler == 1 && (currentLocation == (int)CardLocation.MonsterZone || currentLocation == (int)CardLocation.SpellZone))
            {
                enemyPlaceThisTurn.Add(card);
            }

            if (previousControler == 0 && previousLocation == (int)CardLocation.MonsterZone && currentLocation != (int)CardLocation.MonsterZone)
            {
                if (summonThisTurn.Contains(card))
                    summonThisTurn.Remove(card);
                if (activatedDivineSerpent1stList.Contains(card))
                    activatedDivineSerpent1stList.Remove(card);
                if (activatedDivineSerpent2ndList.Contains(card))
                    activatedDivineSerpent2ndList.Remove(card);
            }
            if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone)
            {
                summonThisTurn.Add(card);
            }
            if (currentControler == 0 && previousLocation == (int)CardLocation.SpellZone && currentLocation != (int)CardLocation.SpellZone && placedThisTurn.Contains(card))
            {
                placedThisTurn.Remove(card);
            }
            if (currentControler == 0 && currentLocation == (int)CardLocation.SpellZone)
            {
                ChainInfo currentChain = Duel.GetCurrentSolvingChainInfo();
                if (currentChain != null && currentChain.ActivateController == 0 && currentChain.ActivateId == CardId.ApophisTheSerpent && card.IsCode(CardId.ApophisTheSwampDeity))
                {
                    placedThisTurn.Remove(card);
                }
                else
                {
                    placedThisTurn.Add(card);
                }
            }
        }

        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }
}
