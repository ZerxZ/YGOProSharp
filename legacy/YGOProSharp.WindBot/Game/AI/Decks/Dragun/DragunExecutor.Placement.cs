namespace WindBot.Game.AI.Decks;

internal partial class DragunExecutor
{
    private bool BeastOLionUsed;
    private bool RedEyesFusionUsed;

    public override bool OnSelectHand()
    {
        // go first
        return true;
    }

    public override void OnNewTurn()
    {
        BeastOLionUsed = false;
        RedEyesFusionUsed = false;
        base.OnNewTurn();
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions) =>
        SummonPlacement.DefendLowAttack(cardId, positions);

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (location == CardLocation.MonsterZone)
        {
            return available & ~Bot.GetLinkedZones();
        }
        return 0;
    }

    private bool TrapSet()
    {
        if (Bot.HasInMonstersZone(new[] { CardId.DragunofRedEyes, CardId.RedEyesBDragon }) && Bot.GetHandCount() == 1)
            return false;
        AI.SelectPlace(Zones.z0 + Zones.z1 + Zones.z3 + Zones.z4);
        return true;
    }

    private bool MonsterRepos()
    {
        if (Card.IsFacedown())
            return true;
        return DefaultMonsterRepos();
    }
}
