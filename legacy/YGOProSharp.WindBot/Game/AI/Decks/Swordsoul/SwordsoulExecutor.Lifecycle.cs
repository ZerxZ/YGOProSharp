namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public override void OnNewTurn()
    {

        summoned = false;
        onlyWyrmSpSummon = false;

        activatedCardIdList.Clear();
        currentNegateMonsterList.Clear();
        currentNegatingIdList.Clear();
        base.OnNewTurn();
    }

    public override void OnChainSolved(int chainIndex) =>
        base.OnChainSolved(chainIndex);

    public override void OnChainEnd()
    {
        currentNegateMonsterList.Clear();
        currentNegatingIdList.Clear();
        for (int idx = effectUsedBaronneDeFleurList.Count() - 1; idx >= 0; --idx)
        {
            ClientCard checkTarget = effectUsedBaronneDeFleurList[idx];
            if (checkTarget == null || checkTarget.IsFacedown() || checkTarget.Location != CardLocation.MonsterZone)
            {
                effectUsedBaronneDeFleurList.RemoveAt(idx);
            }
        }

        base.OnChainEnd();
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation) =>
        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
}
