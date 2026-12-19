namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public override bool OnSelectHand()
    {
        // go first
        return true;
    }

    public override void OnNewTurn()
    {
        NormalSummoned = false;
        stage_locked = null;
        pink_ss = false;
        snake_four_s = false;
        crystal_eff_used = false;
        white_eff_used = false;
        lockbird_useful = false;
        lockbird_used = false;
        currentNegatingIdList.Clear();
        base.OnNewTurn();
    }

    public override void OnChaining(int player, ClientCard card)
    {
        if (card != null) base.OnChaining(player, card);
    }

    public override void OnChainEnd()
    {
        currentNegatingIdList.Clear();
        base.OnChainEnd();
    }

    public bool CheckWhetherNegated(int cardId)
    {
        return DefaultCheckWhetherCardIdIsNegated(cardId) || currentNegatingIdList.Contains(cardId);
    }
}
