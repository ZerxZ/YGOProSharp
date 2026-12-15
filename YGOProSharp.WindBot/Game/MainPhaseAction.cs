using YGOProSharp.Core;

namespace WindBot.Game
{
    public class MainPhaseAction
    {
        public enum MainAction
        {
            Summon = (int)ClassicIdleCommand.Summon,
            SpSummon = (int)ClassicIdleCommand.SpecialSummon,
            Repos = (int)ClassicIdleCommand.Reposition,
            SetMonster = (int)ClassicIdleCommand.SetMonster,
            SetSpell = (int)ClassicIdleCommand.SetSpell,
            Activate = (int)ClassicIdleCommand.Activate,
            ToBattlePhase = (int)ClassicIdleCommand.BattlePhase,
            ToEndPhase = (int)ClassicIdleCommand.EndPhase,
            ShuffleHand = (int)ClassicIdleCommand.ShuffleHand
        }

        public MainAction Action { get; private set; }
        public int Index { get; private set; }

        public MainPhaseAction(MainAction action)
        {
            Action = action;
            Index = 0;
        }

        public MainPhaseAction(MainAction action, int index)
        {
            Action = action;
            Index = index;
        }

        public MainPhaseAction(MainAction action, int[] indexes)
        {
            Action = action;
            Index = indexes[(int)action];
        }

        public int ToValue()
        {
            return (Index << 16) + (int)Action;
        }
    }
}
