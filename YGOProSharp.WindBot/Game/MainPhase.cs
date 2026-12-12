using System.Collections.Generic;

namespace WindBot.Game
{
    public class MainPhase
    {
        public IList<ClientCard> SummonableCards { get; private set; }
        public IList<ClientCard> SpecialSummonableCards { get; private set; }
        public IList<ClientCard> ReposableCards { get; private set; }
        public IList<ClientCard> MonsterSetableCards { get; private set; }
        public IList<ClientCard> SpellSetableCards { get; private set; }
        public IList<ClientCard> ActivableCards { get; private set; }
        public IList<int> ActivableDescs { get; private set; }
        // 同卡同描述也可能对应不同效果。跳过无法定位的卡片后仍保留原始包索引。
        public IList<int> ActivableIndexes { get; } = new List<int>();
        public int ActivationIndex(int choice) => choice < ActivableIndexes.Count ? ActivableIndexes[choice] : choice;
        public bool CanBattlePhase { get; set; }
        public bool CanEndPhase { get; set; }

        public MainPhase()
        {
            SummonableCards = new List<ClientCard>();
            SpecialSummonableCards = new List<ClientCard>();
            ReposableCards = new List<ClientCard>();
            MonsterSetableCards = new List<ClientCard>();
            SpellSetableCards = new List<ClientCard>();
            ActivableCards = new List<ClientCard>();
            ActivableDescs = new List<int>();
        }
    }
}