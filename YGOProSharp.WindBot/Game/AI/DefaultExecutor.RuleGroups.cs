using System;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot.Game.AI;

/// <summary>按原有顺序在当前位置插入一组可复用的规则。</summary>
public enum DeckRuleGroup
{
    StandardRemoval,
    SolemnTraps,
    OldSchoolOpening,
    OldSchoolMonsters,
    BattleTraps,
    BurnSpells,
    BurnTraps,
    OldSchoolSummonPlan
}

public abstract partial class DefaultExecutor
{
    public void AddRuleGroup(DeckRuleGroup group)
    {
        switch (group)
        {
            case DeckRuleGroup.StandardRemoval:
                AddExecutor(ExecutorType.Activate, _CardId.DarkHole, DefaultDarkHole);
                AddExecutor(ExecutorType.Activate, _CardId.CosmicCyclone, DefaultCosmicCyclone);
                break;
            case DeckRuleGroup.SolemnTraps:
                AddExecutor(ExecutorType.Activate, _CardId.SolemnJudgment, DefaultSolemnJudgment);
                AddExecutor(ExecutorType.Activate, _CardId.SolemnWarning, DefaultSolemnWarning);
                AddExecutor(ExecutorType.Activate, _CardId.SolemnStrike, DefaultSolemnStrike);
                break;
            case DeckRuleGroup.OldSchoolOpening:
                AddExecutor(ExecutorType.Activate, _CardId.HeavyStorm, DefaultHeavyStorm);
                AddExecutor(ExecutorType.SpellSet, DefaultSpellSet);
                AddExecutor(ExecutorType.Activate, _CardId.DarkHole, DefaultDarkHole);
                AddExecutor(ExecutorType.Activate, _CardId.Raigeki, DefaultRaigeki);
                AddExecutor(ExecutorType.Activate, _CardId.HammerShot, DefaultHammerShot);
                AddExecutor(ExecutorType.Activate, _CardId.Fissure);
                break;
            case DeckRuleGroup.OldSchoolSummonPlan:
                var plan = new Decks.OldSchoolSummonPlan(Duel);
                AddExecutor(ExecutorType.GoToBattlePhase, () => CanFinishDirectly());
                AddExecutor(ExecutorType.Summon, () => Card.Level is >= 1 and <= 4 && CanFinishDirectly(Card.Attack));
                AddExecutor(ExecutorType.Activate, _CardId.DoubleSummon, plan.DoubleSummon);
                break;
            case DeckRuleGroup.OldSchoolMonsters:
                AddExecutor(ExecutorType.Summon, _CardId.AncientGearGolem, DefaultMonsterSummon);
                AddExecutor(ExecutorType.Summon, _CardId.Frostosaurus, DefaultMonsterSummon);
                AddExecutor(ExecutorType.SummonOrSet, _CardId.AlexandriteDragon);
                AddExecutor(ExecutorType.SummonOrSet, _CardId.GeneWarpedWarwolf);
                AddExecutor(ExecutorType.MonsterSet, _CardId.GearGolemTheMovingFortress);
                AddExecutor(ExecutorType.SummonOrSet, _CardId.EvilswarmHeliotrope);
                AddExecutor(ExecutorType.SummonOrSet, _CardId.LusterDragon);
                AddExecutor(ExecutorType.SummonOrSet, _CardId.InsectKnight);
                AddExecutor(ExecutorType.SummonOrSet, _CardId.ArchfiendSoldier);

                AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
                break;
            case DeckRuleGroup.BattleTraps:
                AddExecutor(ExecutorType.Activate, _CardId.MirrorForce, DefaultTrap);
                AddExecutor(ExecutorType.Activate, _CardId.DimensionalPrison, DefaultTrap);
                break;
            case DeckRuleGroup.BurnSpells:
                AddExecutor(ExecutorType.Activate, _CardId.DarkRoomofNightmare);
                AddExecutor(ExecutorType.Activate, _CardId.Ookazi);
                AddExecutor(ExecutorType.Activate, _CardId.GoblinThief);
                AddExecutor(ExecutorType.Activate, _CardId.TremendousFire, CanSurviveTremendousFire);
                break;
            case DeckRuleGroup.BurnTraps:
                AddExecutor(ExecutorType.Activate, _CardId.OjamaTrio);
                AddExecutor(ExecutorType.Activate, _CardId.MinorGoblinOfficial);
                AddExecutor(ExecutorType.Activate, _CardId.ChainBurst);
                AddExecutor(ExecutorType.Activate, _CardId.SkullInvitation);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(group), group, null);
        }
    }

    private bool CanSurviveTremendousFire()
    {
        // 火炎地狱对自己造成 500。仅从手牌发动时扣除双方已公开且生效的魔力之枷费用。
        int cost = Card.Location == CardLocation.Hand ? ChainEnergyCost(Bot) + ChainEnergyCost(Enemy) : 0;
        return Bot.LifePoints > cost + 500;
    }

    private static int ChainEnergyCost(ClientField field)
    {
        int cost = 0;
        foreach (var spell in field.SpellZone)
            if (spell != null && spell.IsFaceup() && !spell.IsDisabled() && spell.IsCode(_CardId.ChainEnergy))
                cost += 500;
        return cost;
    }

    protected internal partial class _CardId
    {
        // 共享规则组与原卡组的公开常量沿用同一组卡号。
        public const int DoubleSummon = 43422537;
        public const int ChainEnergy = 79323590;
        public const int Fissure = 66788016;
        public const int AncientGearGolem = 83104731;
        public const int Frostosaurus = 6631034;
        public const int AlexandriteDragon = 43096270;
        public const int GeneWarpedWarwolf = 69247929;
        public const int GearGolemTheMovingFortress = 30190809;
        public const int EvilswarmHeliotrope = 77542832;
        public const int SwordsOfRevealingLight = 72302403;
        public const int LusterDragon = 11091375;
        public const int InsectKnight = 35052053;
        public const int ArchfiendSoldier = 49881766;
        public const int DarkRoomofNightmare = 85562745;
        public const int Ookazi = 19523799;
        public const int GoblinThief = 45311864;
        public const int TremendousFire = 46918794;
        public const int OjamaTrio = 29843091;
        public const int MinorGoblinOfficial = 1918087;
        public const int ChainBurst = 48276469;
        public const int SkullInvitation = 98139712;
    }
}
