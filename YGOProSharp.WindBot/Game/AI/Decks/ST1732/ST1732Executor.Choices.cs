namespace WindBot.Game.AI.Decks;

public partial class ST1732Executor
{
    public override bool OnSelectHand()
    {
        // go second
        return false;
    }

    public override void OnNewTurn()
    {
        // reset
        BalancerLordUsed = false;
        base.OnNewTurn();
    }

    public override int OnSelectOption(IList<int> options)
    {
        // 仅在月镜盾回收时选择牌组底部。
        if (options.Count == 2 && Duel.GetCurrentSolvingChainInfo() is { ActivatePlayer: 0 } chain &&
            chain.IsActivateCode(CardId.MoonMirrorShield))
            return 1;
        return base.OnSelectOption(options);
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == 210) // Continue selecting? (Link Summoning)
            return false;
        return base.OnSelectYesNo(desc);
    }
}
