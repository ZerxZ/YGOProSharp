namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    public override bool OnSelectHand()
    {
        // go first
        return true;
    }

    public override void OnNewTurn()
    {
        handActivated = false;
        isSummoned = false;
        No_SpSummon = false;

        activate_ThunderDragonFusion = false;
        activate_ThunderDragondark = false;
        activate_ThunderDragonroar = false;
        activate_ThunderDragonhawk = false;
        activate_ThunderDragonmatrix = false;
        activate_TheBystialLubellion_hand = false;
        activate_BystialMagnamhut_hand = false;
        activate_BystialDruiswurm_hand = false;
        activate_ChaosSpace_grave = false;

        summon_WhiteDragonWyverburster = false;
        summon_BlackDragonCollapserpent = false;
        summon_TheBystialLubellion = false;
        summon_UnionCarrier = false;

        for (int i = 0; i < selectAtt.Count; i++)
            selectAtt[i] = false;

        base.OnNewTurn();
    }

    private void ResetFlag() =>
        pendingSelections.Clear();
}
