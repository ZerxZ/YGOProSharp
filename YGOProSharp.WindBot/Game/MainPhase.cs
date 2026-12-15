using System.Collections.Generic;
using YGOProSharp.Core;

namespace WindBot.Game
{
    public class MainPhase
    {
        public IList<ClientCard> SummonableCards { get; private set; }
        public IList<ClientCard> SpecialSummonableCards { get; private set; }
        // 同一张卡可有多个召唤手续。索引属于菜单项，不能从卡片上读取最后一次写入的值。
        private readonly List<int> _summonIndexes = [];
        private readonly List<int> _specialSummonIndexes = [];

        internal MainPhaseAction SummonAction(int choice) => new(MainPhaseAction.MainAction.Summon,
            choice < _summonIndexes.Count ? _summonIndexes[choice]
                : SummonableCards[choice].ActionIndex[(int)ClassicIdleCommand.Summon]);

        internal MainPhaseAction SpecialSummonAction(int choice) => new(MainPhaseAction.MainAction.SpSummon,
            choice < _specialSummonIndexes.Count ? _specialSummonIndexes[choice]
                : SpecialSummonableCards[choice].ActionIndex[(int)ClassicIdleCommand.SpecialSummon]);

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

        // 旧执行器依赖可变的 ClientCard 和并行列表，仅在这里把只读询问投影到旧模型。
        internal static MainPhase FromPrompt(Duel duel, ClassicIdleOptions options, ReadOnlySpan<ClassicIdleCard> cards)
        {
            var main = new MainPhase { CanBattlePhase = options.CanBattle, CanEndPhase = options.CanEnd };
            foreach (var choice in cards)
            {
                var card = duel.GetCard(duel.GetLocalPlayer(choice.Controller), choice.Location, choice.Sequence);
                if (card == null)
                    continue;
                if (card.Id == 0 && choice.Code > 0)
                    card.SetId(choice.Code);
                card.ActionIndex[(int)choice.Command] = choice.Index;
                switch (choice.Command)
                {
                    case ClassicIdleCommand.Summon:
                        main.SummonableCards.Add(card);
                        main._summonIndexes.Add(choice.Index);
                        break;
                    case ClassicIdleCommand.SpecialSummon:
                        main.SpecialSummonableCards.Add(card);
                        main._specialSummonIndexes.Add(choice.Index);
                        break;
                    case ClassicIdleCommand.Reposition: main.ReposableCards.Add(card); break;
                    case ClassicIdleCommand.SetMonster: main.MonsterSetableCards.Add(card); break;
                    case ClassicIdleCommand.SetSpell: main.SpellSetableCards.Add(card); break;
                    case ClassicIdleCommand.Activate:
                        card.ActionActivateIndex[choice.Description] = choice.Index;
                        main.ActivableCards.Add(card);
                        main.ActivableDescs.Add(choice.Description);
                        main.ActivableIndexes.Add(choice.Index);
                        break;
                }
            }
            return main;
        }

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
