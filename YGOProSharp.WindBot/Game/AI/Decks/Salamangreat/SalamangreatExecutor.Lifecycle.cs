namespace WindBot.Game.AI.Decks;

internal partial class SalamangreatExecutor
{
    private bool foxyPopEnemySpell;
    private bool wasGazelleSummonedThisTurn;
    private bool wasFieldspellUsedThisTurn;
    private bool wasWolfSummonedUsingItself;
    private int sunlightPosition;
    private bool wasVeilynxSummonedThisTurn;
    private bool falcoHitGY;
    private bool falcoUsedReturnST;
    private bool wasStallioActivated;
    private bool wasWolfActivatedThisTurn;
    private bool jackJaguarActivatedThisTurn;
    private bool foxyActivatedThisTurn;

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.Sanctuary, 0))
        {
            wasFieldspellUsedThisTurn = true;
        }
        if (desc == Util.GetStringId(CardId.Foxy, 3))
        {
            return foxyPopEnemySpell;
        }
        return base.OnSelectYesNo(desc);
    }

    public override void OnNewTurn()
    {
        foxyActivatedThisTurn = false;
        jackJaguarActivatedThisTurn = false;
        wasWolfActivatedThisTurn = false;
        wasStallioActivated = false;
        falcoUsedReturnST = false;
        wasVeilynxSummonedThisTurn = false;
        foxyPopEnemySpell = false;
        wasFieldspellUsedThisTurn = false;
        wasGazelleSummonedThisTurn = false;
        base.OnNewTurn();
    }

    public override bool OnSelectHand()
    {
        return true;
    }

    public override void OnChainEnd()
    {
        if (!falcoHitGY && !falcoUsedReturnST && Bot.HasInGraveyard(CardId.Falco))
        {
            falcoHitGY = true;
        }
        else if (!Bot.HasInGraveyard(CardId.Falco))
        {
            falcoHitGY = false;
        }
        base.OnChainEnd();
    }
}
