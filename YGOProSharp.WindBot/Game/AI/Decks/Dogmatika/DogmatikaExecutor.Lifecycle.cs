namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public void UpdateBanSpSummonFromExTurn(int newTurn)
    {
        if (Duel.Player == 1) newTurn -= 1;
        banSpSummonFromExTurn = Math.Max(banSpSummonFromExTurn, newTurn);
    }

    public override void OnNewTurn()
    {
        if (Duel.Turn <= 1)
        {
            banSpSummonFromExTurn = 0;
            checkedEnemyExtra = false;
            avoid2Monster = true;

            enemySpSummonFromExLastTurn = 0;
            enemySpSummonFromExThisTurn = 0;
        }
        omegaActivateCount = 0;
        enemySpSummonFromExLastTurn = enemySpSummonFromExThisTurn;
        enemySpSummonFromExThisTurn = 0;
        currentNegatingIdList.Clear();

        summoned = false;
        activatedCardIdList.Clear();
        discardExtraThisTurn.Clear();
        activatedMatrixList.Clear();
        if (Duel.Player == 1 && banSpSummonFromExTurn > 0)
        {
            banSpSummonFromExTurn -= 1;
        }
        base.OnNewTurn();
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
    {
        if (previousControler == 1 && currentLocation == (int)CardLocation.MonsterZone)
        {
            if (previousLocation == (int)CardLocation.Deck) enemySpSummonFromDeck = true;
            if (previousLocation == (int)CardLocation.Extra)
            {
                enemySpSummonFromExtra = true;
                enemySpSummonFromExThisTurn++;
            }
        }

        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }

    public override void OnChaining(int player, ClientCard card)
    {
        if (card != null) base.OnChaining(player, card);
    }

    public override void OnChainSolved(int chainIndex) =>
        base.OnChainSolved(chainIndex);

    public override void OnChainEnd()
    {
        currentNegateMonsterList.Clear();
        currentDestroyCardList.Clear();
        maximusDiscardExtraIdList.Clear();
        matrixActivating = false;
        base.OnChainEnd();
    }
}
