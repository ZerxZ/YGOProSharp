namespace WindBot.Game.AI.Decks;

internal partial class BraveExecutor
{
    private bool BeastOLionUsed = false;
    private bool JetSynchronUsed = false;
    private bool FusionDestinyUsed = false;
    private bool BaronessDeFleurUsed = false;
    private ClientCard PhoenixTarget = null;

    public override bool OnSelectHand()
    {
        // go first
        return true;
    }

    public override void OnNewTurn()
    {
        BeastOLionUsed = false;
        JetSynchronUsed = false;
        FusionDestinyUsed = false;
        PhoenixTarget = null;
        base.OnNewTurn();
    }
}
