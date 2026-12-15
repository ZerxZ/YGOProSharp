namespace WindBot.Game.AI.Decks;

internal partial class OrcustExecutor
{
    private bool NormalSummoned;
    private bool SheorcustDingirsuSummoned;
    private bool HarpHorrorUsed;
    private bool CymbalSkeletonUsed;
    private bool BorrelswordDragonUsed;
    private ClientCard RustyBardicheTarget = null;

    public override bool OnSelectHand()
    {
        // go first
        return true;
    }

    public override void OnNewTurn()
    {
        NormalSummoned = false;
        SheorcustDingirsuSummoned = false;
        HarpHorrorUsed = false;
        CymbalSkeletonUsed = false;
        BorrelswordDragonUsed = false;
        RustyBardicheTarget = null;
        base.OnNewTurn();
    }

    public override void OnChainEnd()
    {
        RustyBardicheTarget = null;
        base.OnChainEnd();
    }
}
