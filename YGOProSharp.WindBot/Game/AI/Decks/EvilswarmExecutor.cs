using YGOProSharp.Abstractions.Ocg.Enums;
using System.Collections.Generic;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;

namespace WindBot.Game.AI.Decks
{
    // NOT FINISHED YET
    [Deck("Evilswarm", "AI_Evilswarm", "NotFinished")]
    public class EvilswarmExecutor : DefaultExecutor
    {
        public class CardId
        {
            public const int DarkHole = _CardId.DarkHole;
            public const int CosmicCyclone = _CardId.CosmicCyclone;
            public const int InfestationPandemic = 27541267;
            public const int SolemnJudgment = _CardId.SolemnJudgment;
            public const int SolemnWarning = _CardId.SolemnWarning;
            public const int SolemnStrike = _CardId.SolemnStrike;
        }

        public EvilswarmExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddRuleGroup(DeckRuleGroup.StandardRemoval);
            AddRuleGroup(DeckRuleGroup.SolemnTraps);
            AddExecutor(ExecutorType.SpellSet, CardId.InfestationPandemic);
            AddExecutor(ExecutorType.Activate, DefaultDontChainMyself);
            AddExecutor(ExecutorType.Summon);
            AddExecutor(ExecutorType.SpSummon);
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
            AddExecutor(ExecutorType.SpellSet);
        }

        // will be added soon...?
    }
}