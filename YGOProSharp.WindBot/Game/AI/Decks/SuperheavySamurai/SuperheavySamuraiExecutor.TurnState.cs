namespace WindBot.Game.AI.Decks;

public partial class SuperheavySamuraiExecutor
{
    private sealed class TurnState
    {
        public bool NormalSummoned;
        public bool PendulumSummoned;
        public bool MotorbikeUsed;
        public bool WakaushiUsed;
        public bool ScalesUsed;
        public bool WagonUsed;
        public bool BoosterUsed;
        public bool SoulpeacemakerUsed;
        public bool BenkeiUsed;

        public bool NeedGearGigant;
        public bool ScarecrowUsed;
        public bool ScarecrowSummoned;
        public bool NeedSecondScarecrow;
        public bool SarutobiUsed;
        public bool GeniusUsed;
        public bool RaiseMotorbikeLevel;
        public bool ElfSummoned;
        public bool UnicornPending;

        public bool MaxxCUsed;
        public bool OmegaUsed;
        public bool LockBirdUsed;
    }

    private TurnState turn = new();

    public override void OnNewTurn()
    {
        turn = new();
        base.OnNewTurn();
    }
}
