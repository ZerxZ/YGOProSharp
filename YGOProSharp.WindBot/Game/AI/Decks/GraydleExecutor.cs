using YGOProSharp.Abstractions.Ocg.Enums;
using System.Collections.Generic;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;

namespace WindBot.Game.AI.Decks
{
    // NOT FINISHED YET
    [Deck("Graydle", "AI_Graydle", "NotFinished")]
    public class GraydleExecutor : DefaultExecutor
    {
        public class CardId
        {
            public const int DarkHole = _CardId.DarkHole;
            public const int CosmicCyclone = _CardId.CosmicCyclone;
            public const int SolemnJudgment = _CardId.SolemnJudgment;
            public const int SolemnWarning = _CardId.SolemnWarning;
            public const int SolemnStrike = _CardId.SolemnStrike;
        }

        public GraydleExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddRuleGroup(DeckRuleGroup.StandardRemoval);
            AddRuleGroup(DeckRuleGroup.SolemnTraps);
            AddExecutor(ExecutorType.Activate, DefaultDontChainMyself);
            AddExecutor(ExecutorType.MonsterSet);
            AddExecutor(ExecutorType.SpSummon);
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
            AddExecutor(ExecutorType.SpellSet);
        }

        // will be added soon...?
    }
}