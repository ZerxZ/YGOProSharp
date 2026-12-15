namespace WindBot.Game.AI.Decks;

internal partial class PureWindsExecutor
{
    private bool glassBellUsed;
    private bool normalSummonUsed;
    private bool pilicaUsed;
    private bool crystalWingSummonedWithSnowBell;

    public override void OnNewTurn()
    {
        glassBellUsed = false;
        normalSummonUsed = false;
        pilicaUsed = false;
        crystalWingSummonedWithSnowBell = false;
        base.OnNewTurn();
    }

    public override bool OnSelectHand()
    {
        // go first
        return true;
    }
}
