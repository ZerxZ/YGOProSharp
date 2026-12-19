namespace WindBot.Game.AI.Decks;

internal partial class Level8Executor
{
    private bool BeastOLionUsed;
    private bool JetSynchronUsed;
    private bool ScrapWyvernUsed;
    private bool MaskedChameleonUsed;

    public override void OnNewTurn()
    {
        BeastOLionUsed = false;
        JetSynchronUsed = false;
        ScrapWyvernUsed = false;
        MaskedChameleonUsed = false;
        base.OnNewTurn();
    }

    public override void OnChainEnd()
    {
        base.OnChainEnd();
    }
}
