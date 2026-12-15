namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    private void ClearFusionSelection()
    {
        fusionTarget = null;
        selectedFusionMaterial.Clear();
        sanctifireSelectPositionCount = 0;
    }

    private void ClearChainSelections()
    {
        ClearFusionSelection();
        cartesiaSummonGoal = 0;
        cartesiaMaterialList.Clear();
        brandedInRedMaterialList.Clear();
        currentNegateCardList.Clear();
        currentDestroyCardList.Clear();
        enemyActivateInfiniteImpermanenceFromHand = false;
        theBystialLubellionSelecting = false;
        albionTheShroudedDragonSelecting = false;
        spSummoningAlbaz = false;
    }

    public override void OnNewTurn()
    {
        ClearChainSelections();
        summoned = false;
        nadirActivated = false;
        fusionToGYFlag = false;
        quemSummonFlag = 0;
        infiniteImpermanenceList.Clear();
        sendToGYThisTurn.Clear();
        activatedCardIdList.Clear();
        enemyPlaceThisTurn.Clear();
        base.OnNewTurn();
    }

    public override void OnChaining(int player, ClientCard card)
    {
        Duel.LastChainTargets.Clear();
        if (card == null) return;

        if (player == 1)
        {
            if (card.IsCode(_CardId.InfiniteImpermanence))
            {
                if (enemyActivateInfiniteImpermanenceFromHand)
                {
                    enemyActivateInfiniteImpermanenceFromHand = false;
                }
                else
                {
                    for (int i = 0; i < 5; ++i)
                    {
                        if (Enemy.SpellZone[i] == card)
                        {
                            infiniteImpermanenceList.Add(4 - i);
                            break;
                        }
                    }
                }
            }
        }
        base.OnChaining(player, card);
    }

    public override void OnChainSolved(int chainIndex)
    {
        ChainInfo currentChain = Duel.GetCurrentSolvingChainInfo();
        if (currentChain != null)
        {
            // if activation is negated, it can activate again.
            if (currentChain.ActivatePlayer == 0)
            {
                List<int> activateCheck = new List<int> { CardId.NadirServant, CardId.FusionDeployment, CardId.BrandedFusion, CardId.BrandedInRed };
                if (currentChain.IsActivateCode(activateCheck))
                {
                    activatedCardIdList.Add(currentChain.ActivateId);
                }
            }
            if (!Duel.IsCurrentSolvingChainNegated())
            {
                if (currentChain.ActivatePlayer == 0 && currentChain.IsActivateCode(CardId.NadirServant))
                {
                    nadirActivated = true;
                }
            }
        }
        ClearFusionSelection();
        base.OnChainSolved(chainIndex);
    }

    public override void OnChainEnd()
    {
        ClearChainSelections();
        enemyPlaceThisTurn.RemoveAll(c => c == null || c.Location is not (CardLocation.SpellZone or CardLocation.MonsterZone));
        if (quemSummonFlag > 0) quemSummonFlag--;
        base.OnChainEnd();
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
    {
        if (previousControler == 1)
        {
            if (card != null)
            {
                if (card.IsCode(_CardId.InfiniteImpermanence) && previousLocation == (int)CardLocation.Hand && currentLocation == (int)CardLocation.SpellZone)
                    enemyActivateInfiniteImpermanenceFromHand = true;
            }
        }
        if (card != null)
        {
            if (currentControler == 1 && (currentLocation == (int)CardLocation.MonsterZone || currentLocation == (int)CardLocation.SpellZone))
            {
                enemyPlaceThisTurn.Add(card);
            }
            if (currentControler == 0)
            {
                if (previousLocation == (int)CardLocation.Grave && currentLocation != (int)CardLocation.Grave)
                {
                    sendToGYThisTurn.Remove(card);
                }
                if (currentLocation == (int)CardLocation.Grave)
                {
                    if (card.HasType(CardType.Fusion)) fusionToGYFlag = true;
                    sendToGYThisTurn.Add(card);
                }
                if (currentLocation == (int)CardLocation.MonsterZone && card != null && card.IsCode(CardId.GuidingQuemTheVirtuous))
                {
                    quemSummonFlag = 2;
                }
            }
        }

        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }
}
