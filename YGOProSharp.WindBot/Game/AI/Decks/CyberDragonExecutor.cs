using YGOProSharp.Abstractions.Ocg.Enums;
using System.Collections.Generic;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;

namespace WindBot.Game.AI.Decks
{
    // NOT FINISHED YET
    [Deck("CyberDragon", "AI_CyberDragon", "NotFinished")]
    public class CyberDragonExecutor : DefaultExecutor
    {
        private bool PowerBondUsed;

        public override void OnNewTurn()
        {
            PowerBondUsed = false;
            base.OnNewTurn();
        }

        public override void OnChainSolved(int chainIndex)
        {
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link is { ActivatePlayer: 0 } && link.IsActivateCode(CardId.PowerBond)
                && !Duel.IsCurrentSolvingChainNegated())
                PowerBondUsed = true;
            base.OnChainSolved(chainIndex);
        }

        public class CardId
        {
            public const int CyberLaserDragon = 4162088;
            public const int CyberBarrierDragon = 68774379;
            public const int CyberDragon = 70095154;
            public const int CyberDragonDrei = 59281922;
            public const int CyberPhoenix = 3370104;
            public const int ArmoredCybern = 67159705;
            public const int ProtoCyberDragon = 26439287;
            public const int CyberKirin = 76986005;
            public const int CyberDragonCore = 23893227;
            public const int CyberValley = 3657444;
            public const int Raigeki = 12580477;
            public const int DarkHole = 53129443;
            public const int DifferentDimensionCapsule = 11961740;
            public const int Polymerization = 24094653;
            public const int PowerBond = 37630732;
            public const int EvolutionBurst = 52875873;
            public const int PhotonGeneratorUnit = 66607691;
            public const int DeFusion = 95286165;
            public const int BottomlessTrapHole = 29401950;
            public const int MirrorForce = 44095762;
            public const int AttackReflectorUnit = 91989718;
            public const int CyberneticHiddenTechnology = 92773018;
            public const int CallOfTheHaunted = 97077563;
            public const int SevenToolsOfTheBandit = 3819470;
            public const int CyberTwinDragon = 74157028;
            public const int CyberEndDragon = 1546123;
            public const int CyberDragonNova = 58069384;
            public const int CyberDragonInfinity = 10443957;
        }

        public CyberDragonExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.SpellSet, CardId.DeFusion);

            AddExecutor(ExecutorType.Activate, CardId.DifferentDimensionCapsule, Capsule);
            AddExecutor(ExecutorType.Activate, CardId.Raigeki, DefaultRaigeki);
            AddExecutor(ExecutorType.Activate, CardId.Polymerization, PolymerizationEffect);
            AddExecutor(ExecutorType.Activate, CardId.PowerBond, PowerBondEffect);
            AddExecutor(ExecutorType.Activate, CardId.EvolutionBurst, EvolutionBurstEffect);
            AddExecutor(ExecutorType.Activate, CardId.DarkHole, DefaultDarkHole);
            AddExecutor(ExecutorType.Activate, CardId.PhotonGeneratorUnit);
            AddExecutor(ExecutorType.Activate, CardId.DeFusion, DeFusionEffect);

            AddExecutor(ExecutorType.Activate, CardId.BottomlessTrapHole, DefaultBottomlessTrapHole);
            AddExecutor(ExecutorType.Activate, CardId.MirrorForce, DefaultUniqueTrap);
            AddExecutor(ExecutorType.Activate, CardId.AttackReflectorUnit);
            AddExecutor(ExecutorType.Activate, CardId.SevenToolsOfTheBandit, DefaultTrap);
            AddExecutor(ExecutorType.Activate, CardId.CallOfTheHaunted, DefaultCallOfTheHaunted);

            AddExecutor(ExecutorType.SummonOrSet, CardId.CyberDragonDrei, NoCyberDragonSpsummon);
            AddExecutor(ExecutorType.SummonOrSet, CardId.CyberPhoenix, NoCyberDragonSpsummon);
            AddExecutor(ExecutorType.Summon, CardId.CyberValley, NoCyberDragonSpsummon);
            AddExecutor(ExecutorType.MonsterSet, CardId.CyberDragonCore, NoCyberDragonSpsummon);
            AddExecutor(ExecutorType.MonsterSet, CardId.ArmoredCybern, ArmoredCybernSet);
            AddExecutor(ExecutorType.SummonOrSet, CardId.ProtoCyberDragon, ProtoCyberDragonSummon);
            AddExecutor(ExecutorType.Summon, CardId.CyberKirin, CyberKirinSummon);

            AddExecutor(ExecutorType.GoToBattlePhase, () => CanFinishDirectly());
            AddExecutor(ExecutorType.SpSummon, CardId.CyberDragonInfinity);
            AddExecutor(ExecutorType.SpSummon, CardId.CyberDragonNova);
            AddExecutor(ExecutorType.SpSummon, CardId.CyberDragon);
            AddExecutor(ExecutorType.SpSummon, CardId.CyberEndDragon);
            AddExecutor(ExecutorType.SpSummon, CardId.CyberTwinDragon);
            AddExecutor(ExecutorType.SpSummon, CardId.CyberBarrierDragon);
            AddExecutor(ExecutorType.SpSummon, CardId.CyberLaserDragon);

            AddExecutor(ExecutorType.Activate, CardId.CyberDragonInfinity, InfinityEffect);
            AddExecutor(ExecutorType.Activate, CardId.CyberDragonNova, NovaEffect);
            AddExecutor(ExecutorType.Activate, CardId.CyberBarrierDragon);
            AddExecutor(ExecutorType.Activate, CardId.CyberLaserDragon);
            AddExecutor(ExecutorType.Activate, CardId.CyberDragonDrei);
            AddExecutor(ExecutorType.Activate, CardId.CyberPhoenix);
            AddExecutor(ExecutorType.Activate, CardId.CyberKirin);
            AddExecutor(ExecutorType.Activate, CardId.ArmoredCybern, ArmoredCybernEffect);
            AddExecutor(ExecutorType.Activate, CardId.CyberValley);

            AddExecutor(ExecutorType.SpellSet, DefaultSpellSet);
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        }

        private bool InfinityEffect()
        {
            // 两个效果都没有描述编号。连锁中只能发动无效，空连锁才是吸收素材。
            if (Duel.CurrentChain.Count != 0)
                return Duel.LastChainPlayer == 1 && Card.HasXyzMaterial();

            var target = Enemy.GetFaceupMonsters()
                .Where(c => c.IsAttack() && !c.HasType(CardType.Token)
                    && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())
                .MaxBy(c => c.Attack);
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool NovaEffect()
        {
            if (ActivateDescription == Util.GetStringId(CardId.CyberDragonNova, 2))
            {
                AI.SelectCard(CardId.CyberEndDragon, CardId.CyberTwinDragon);
                return true;
            }
            return ActivateDescription == Util.GetStringId(CardId.CyberDragonNova, 0);
        }

        private bool CyberDragonInHand() { return Bot.HasInHand(CardId.CyberDragon); }

        private bool Capsule()
        {
            AI.SelectCard(CardId.PowerBond, CardId.DarkHole, CardId.Raigeki);
            return true;
        }

        // 两种融合都先按手牌与场上的有效卡名选目标，不把普通墓地卡当作手牌素材。
        private int CyberDragonMaterials() =>
            Bot.Hand.Count(c => c.IsCode(CardId.CyberDragon))
            + Bot.GetMonsters().Count(c => c.IsCode(CardId.CyberDragon) || c.IsFaceup() && !c.IsDisabled()
                && c.IsCode(CardId.ProtoCyberDragon, CardId.CyberDragonDrei, CardId.CyberDragonCore));

        private bool PolymerizationEffect()
        {
            if (CyberDragonMaterials() >= 3 && Bot.HasInExtra(CardId.CyberEndDragon))
                AI.SelectCard(CardId.CyberEndDragon);
            else if (Bot.HasInExtra(CardId.CyberTwinDragon))
                AI.SelectCard(CardId.CyberTwinDragon);
            return true;
        }

        private bool PowerBondEffect() =>
            PolymerizationEffect();

        private bool EvolutionBurstEffect()
        {
            var best = Bot.GetMonsters().GetHighestAttackMonster();
            if (best == null || !Util.IsOneEnemyBetterThanValue(best.Attack, false)) return false;
            var target = Enemy.MonsterZone.GetHighestAttackMonster();
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool NoCyberDragonSpsummon() =>
            !CyberDragonInHand() || Bot.GetMonsterCount() != 0 || Enemy.GetMonsterCount() == 0;

        private bool ArmoredCybernSet() =>
            NoCyberDragonSpsummon() && (!Bot.HasInHand([CardId.CyberDragonDrei, CardId.CyberPhoenix])
                || Util.IsOneEnemyBetterThanValue(1800, true));

        private bool ProtoCyberDragonSummon() =>
            (CyberDragonMaterials() > 0 && Bot.HasInHand([CardId.Polymerization, CardId.PowerBond])) || ArmoredCybernSet();

        private bool CyberKirinSummon()
        {
            return PowerBondUsed;
        }

        private bool ArmoredCybernEffect() =>
            Card.Location == CardLocation.Hand
                || Card.Location == CardLocation.SpellZone && ActivateDescription == Util.GetStringId(CardId.ArmoredCybern, 2)
                && Bot.GetMonsters().GetHighestAttackMonster() is { } own && Util.IsOneEnemyBetterThanValue(own.Attack, true);

        private bool DeFusionEffect() =>
            Duel.Phase == DuelPhase.Battle && !Bot.HasAttackingMonster();
    }
}
