namespace WindBot.Game.AI.Decks;

/// <summary>白色十星同调的多次选卡。风和小鸡的后续效果会另开连锁。</summary>
internal sealed class ElfnoteWhite10Plan
{
    public bool ReviveWhite7 { get; set; }
    public bool TwoZoneLine { get; set; }
    public bool PickedChickenFromGrave { get; set; }
    public List<int> OpponentTurnPicks { get; } = [];

    // 这两项由前一条连锁决定，不能随当前连锁的候选一起清空。
    public int MissingWindTarget { get; set; }
    public bool FillMissingZone { get; set; }

    public void EndChain()
    {
        ReviveWhite7 = false;
        TwoZoneLine = false;
        PickedChickenFromGrave = false;
        OpponentTurnPicks.Clear();
    }

    public void NewTurn()
    {
        EndChain();
        MissingWindTarget = 0;
        FillMissingZone = false;
    }
}
