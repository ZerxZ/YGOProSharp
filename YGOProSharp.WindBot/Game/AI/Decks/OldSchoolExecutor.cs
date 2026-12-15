using YGOProSharp.Abstractions.Ocg.Enums;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;

namespace WindBot.Game.AI.Decks
{
    [Deck("OldSchool", "AI_OldSchool", "Easy")]
    public class OldSchoolExecutor : DefaultExecutor
    {
        public class CardId
        {
            public const int AncientGearGolem = _CardId.AncientGearGolem;
            public const int Frostosaurus = _CardId.Frostosaurus;
            public const int AlexandriteDragon = _CardId.AlexandriteDragon;
            public const int GeneWarpedWarwolf = _CardId.GeneWarpedWarwolf;
            public const int GearGolemTheMovingFortress = _CardId.GearGolemTheMovingFortress;
            public const int EvilswarmHeliotrope = _CardId.EvilswarmHeliotrope;
            public const int LusterDragon = _CardId.LusterDragon;
            public const int InsectKnight = _CardId.InsectKnight;
            public const int ArchfiendSoldier = _CardId.ArchfiendSoldier;

            public const int HeavyStorm = _CardId.HeavyStorm;
            public const int DarkHole = _CardId.DarkHole;
            public const int Raigeki = _CardId.Raigeki;
            public const int HammerShot = _CardId.HammerShot;
            public const int Fissure = _CardId.Fissure;
            public const int SwordsOfRevealingLight = 72302403;
            public const int DoubleSummon = _CardId.DoubleSummon;

            public const int MirrorForce = _CardId.MirrorForce;
            public const int DimensionalPrison = _CardId.DimensionalPrison;

        }

        public OldSchoolExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddRuleGroup(DeckRuleGroup.OldSchoolOpening);
            AddExecutor(ExecutorType.Activate, CardId.SwordsOfRevealingLight, SwordsOfRevealingLight);
            AddRuleGroup(DeckRuleGroup.OldSchoolSummonPlan);
            AddRuleGroup(DeckRuleGroup.OldSchoolMonsters);
            AddRuleGroup(DeckRuleGroup.BattleTraps);
        }

        private bool SwordsOfRevealingLight()
        {
            foreach (ClientCard handCard in Enemy.GetMonsters())
            {
                if (handCard.IsFacedown())
                    return true;
            }
            return Util.IsOneEnemyBetter(true);
        }
    }
}