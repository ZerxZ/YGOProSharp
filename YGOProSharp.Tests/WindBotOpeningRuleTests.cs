using WindBot.Game;
using WindBot.Game.AI;
using B = WindBot.Game.AI.Decks.BlackwingExecutor.CardId;
using C = WindBot.Game.AI.Decks.CyberDragonExecutor.CardId;
using E = WindBot.Game.AI.Decks.EvilswarmExecutor.CardId;
using Gray = WindBot.Game.AI.Decks.GraydleExecutor.CardId;
using G = WindBot.Game.AI.Decks.GravekeeperExecutor.CardId;
using N = WindBot.Game.AI.Decks.NekrozExecutor.CardId;
using V = WindBot.Game.AI.Decks.VoicelessExecutor.CardId;
using ClientCard = WindBot.Game.ClientCard;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotOpeningRuleTests
{
    private static ClientCard Monster(WindBotRuleMatch match, int slot, int id, int attack, int side = 0)
    {
        var card = new ClientCard(id, CardLocation.MonsterZone, slot, (int)CardPosition.FaceUpAttack) { Controller = side };
        using var packet = new BinaryReader(new MemoryStream([.. Code((int)Query.Attack), .. Code(attack)]));
        card.Update(packet, match.Duel);
        match.Duel.Fields[side].MonsterZone[slot] = card;
        return card;
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void RabbitNeedsTwoKnownCopiesInTheActiveDeck(bool active, bool pair, bool expected)
    {
        using var match = new WindBotRuleMatch("Evilswarm");
        match.Bot.SetInitialDeck([TestNamedCard(E.Heliotrope), TestNamedCard(pair ? E.Heliotrope : E.Castor)]);
        match.Bot.DeckTrackingActive = active;
        var rabbit = new ClientCard(E.RescueRabbit, CardLocation.Hand, 0);
        Assert.Equal(expected, match.TryRule(ExecutorType.Summon, rabbit));
        for (int i = 0; i < 4; i++) Monster(match, i, Target, 1000);
        Assert.False(match.TryRule(ExecutorType.Summon, rabbit));
    }

    [Fact]
    public void OphionSearchDoesNotSpendTheLastMaterialOrHijackDetachment()
    {
        using var match = new WindBotRuleMatch("Evilswarm");
        var ophion = Monster(match, 0, E.Ophion, 2550);
        ophion.Overlays.Add(E.Heliotrope);
        Assert.False(match.Activate(ophion));
        ophion.Overlays.Add(E.Castor);
        Assert.True(match.Activate(ophion));
        Assert.False(match.AI.HaveSelectedCards());
        match.Duel.CurrentChainInfo = [new ChainInfo(ophion, 0, 0)];
        match.Duel.SolvingChainIndex = 1;
        var trap = new ClientCard(E.InfestationInfection, CardLocation.Deck, 0);
        var spell = new ClientCard(E.InfestationPandemic, CardLocation.Deck, 1);
        Assert.Null(match.Rules.OnSelectCard([trap, spell], 1, 1, HintMsg.RemoveXyz, false));
        Assert.Same(spell, match.Pick(HintMsg.AddToHand, trap, spell));
        match.Bot.Hand.Add(new(E.InfestationPandemic, CardLocation.Hand, 0));
        Assert.Same(trap, match.Pick(HintMsg.AddToHand, spell, trap));
    }

    [Fact]
    public void PandemicRespondsToEnemyRemovalButNotAnUnrelatedSpellOrMonsterEffect()
    {
        using var match = new WindBotRuleMatch("Evilswarm");
        var ophion = Monster(match, 0, E.Ophion, 2550);
        var pandemic = new ClientCard(E.InfestationPandemic, CardLocation.SpellZone, 0);
        var threat = new ClientCard(Target, CardLocation.SpellZone, 0) { Controller = 1 };
        using var packet = new BinaryReader(new MemoryStream([.. Code((int)Query.Type), .. Code((int)CardType.Spell)]));
        threat.Update(packet, match.Duel);
        Assert.False(match.Activate(pandemic));
        match.Duel.LastChainPlayer = 1;
        match.Duel.CurrentChain = [threat];
        Assert.False(match.Activate(pandemic));
        match.Duel.LastChainTargets.Add(ophion);
        Assert.True(match.Activate(pandemic));
        match.Duel.LastChainTargets.Clear();
        var wipe = new ClientCard(E.DarkHole, CardLocation.SpellZone, 1) { Controller = 1 };
        packet.BaseStream.Position = 0;
        wipe.Update(packet, match.Duel);
        match.Duel.CurrentChain = [wipe];
        Assert.True(match.Activate(pandemic));
        match.Duel.CurrentChain = [pandemic, wipe];
        Assert.False(match.Activate(pandemic));
        match.Duel.CurrentChain = [Monster(match, 0, Other, 2000, 1)];
        match.Duel.LastChainTargets.Add(ophion);
        Assert.False(match.Activate(pandemic));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SlimeOrdersCostsForBothSingleAndSplitPrompts(bool full)
    {
        using var match = new WindBotRuleMatch("Graydle");
        var eagle = Monster(match, 0, Gray.Eagle, 1500);
        var slime = new ClientCard(Gray.Slime, CardLocation.Hand, 0);
        Assert.False(match.Activate(slime));
        Assert.False(match.AI.HaveSelectedCards());
        var cobra = Monster(match, 1, Gray.Cobra, 1000);
        if (full)
            for (int i = 2; i < 5; i++) Monster(match, i, Target, 500);
        var impact = new ClientCard(Gray.Impact, CardLocation.SpellZone, 0, (int)CardPosition.FaceUpAttack);
        match.Bot.SpellZone[0] = impact;
        Assert.True(match.Activate(slime));
        if (full)
        {
            Assert.Same(eagle, Assert.Single(match.AI.OnSelectCard([cobra, eagle], 1, 1, HintMsg.Destroy, false)));
            Assert.Same(impact, Assert.Single(match.AI.OnSelectCard([cobra, impact], 1, 1, HintMsg.Destroy, false)));
        }
        else
            Assert.Equal([eagle, impact], match.AI.OnSelectCard([cobra, impact, eagle], 2, 2, HintMsg.Destroy, false));
        Assert.False(match.AI.HaveSelectedCards());
    }

    [Fact]
    public void ImpactLeavesTheBestMonsterForAlligatorToTake()
    {
        using var match = new WindBotRuleMatch("Graydle");
        var alligator = Monster(match, 0, Gray.Alligator, 500);
        var eagle = Monster(match, 1, Gray.Eagle, 1500);
        var strong = Monster(match, 0, Target, 3000, 1);
        var impact = new ClientCard(Gray.Impact, CardLocation.SpellZone, 0, (int)CardPosition.FaceUpAttack);
        Assert.False(match.Activate(impact));
        var weak = Monster(match, 1, Other, 500, 1);
        Assert.True(match.Activate(impact));
        Assert.Same(alligator, Assert.Single(match.AI.OnSelectCard([eagle, alligator], 1, 1, HintMsg.Destroy, false)));
        Assert.Same(weak, Assert.Single(match.AI.OnSelectCard([strong, weak], 1, 1, HintMsg.Destroy, false)));
        Assert.True(match.Activate(new(Gray.Alligator, CardLocation.Grave, 0)));
        Assert.Same(strong, Assert.Single(match.AI.OnSelectCard([weak, strong], 1, 1, HintMsg.Equip, false)));
    }

    [Fact]
    public void InfinityNeverAbsorbsOwnMonsterAndOnlyNegatesAnOpponentChain()
    {
        using var match = new WindBotRuleMatch("CyberDragon");
        var infinity = Monster(match, 0, C.CyberDragonInfinity, 2700);
        var own = Monster(match, 1, C.CyberDragon, 2100);
        Monster(match, 0, Target, 3000, 1).Position = (int)CardPosition.FaceUpDefence;
        Assert.False(match.Activate(infinity));
        var attacker = Monster(match, 1, Other, 1800, 1);
        Assert.True(match.Activate(infinity));
        Assert.Same(attacker, Assert.Single(match.AI.OnSelectCard([own, attacker], 1, 1, HintMsg.XyzMaterial, false)));
        match.Duel.CurrentChain = [attacker];
        match.Duel.LastChainPlayer = 1;
        Assert.False(match.Activate(infinity));
        infinity.Overlays.Add(C.CyberDragonNova);
        Assert.True(match.Activate(infinity));
        match.Duel.LastChainPlayer = 0;
        match.Duel.CurrentChain = [own];
        Assert.False(match.Activate(infinity));
        Assert.False(match.AI.HaveSelectedCards());
    }

    [Fact]
    public void DescendantReleasesRecruiterBeforeChoosingAnEnemy()
    {
        using var match = new WindBotRuleMatch("Gravekeeper");
        var source = Monster(match, 0, G.GravekeepersDescendant, 1500);
        var spy = Monster(match, 1, G.GravekeepersSpy, 1200);
        var recruiter = Monster(match, 2, G.GravekeepersRecruiter, 1200);
        var weak = Monster(match, 0, Target, 900, 1);
        var threat = Monster(match, 1, Other, 3000, 1);
        Assert.True(match.Activate(source));
        Assert.Same(recruiter, Assert.Single(match.AI.OnSelectCard([spy, recruiter], 1, 1, HintMsg.Release, false)));
        Assert.Same(threat, Assert.Single(match.AI.OnSelectCard([weak, threat], 1, 1, HintMsg.Destroy, false)));
        Assert.False(match.AI.HaveSelectedCards());
    }

    [Fact]
    public void DescendantCannotOfferItselfOrAFacedownRecruiter()
    {
        using var match = new WindBotRuleMatch("Gravekeeper");
        var source = Monster(match, 0, G.GravekeepersDescendant, 1500);
        Monster(match, 1, G.GravekeepersRecruiter, 1200).Position = (int)CardPosition.FaceDownDefence;
        Monster(match, 0, Target, 3000, 1);
        Assert.False(match.Activate(source));
        Assert.False(match.AI.HaveSelectedCards());
    }

    [Theory]
    [InlineData(CardLocation.Hand, 1, false)]
    [InlineData(CardLocation.Hand, 3, true)]
    [InlineData(CardLocation.SpellZone, 1, true)]
    public void DeltaCrowOnlyNeedsThreeBlackwingsFromHand(CardLocation location, int count, bool expected)
    {
        using var match = new WindBotRuleMatch("Blackwing");
        for (int i = 0; i < count; ++i)
            Monster(match, i, B.ShuraTheBlueFlame, 1800);
        match.Duel.Fields[1].SpellZone[0] = new(0, CardLocation.SpellZone, 0, (int)CardPosition.FaceDownDefence);
        Assert.Equal(expected, match.Activate(new(B.DeltaCrowAntiReverse, location, 0)));
    }

    [Fact]
    public void BlackWhirlwindOnlySearchesOnTriggerAndDoesNotDuplicateGale()
    {
        using var match = new WindBotRuleMatch("Blackwing");
        match.Bot.Hand.Add(new(B.GaleTheWhirlwind, CardLocation.Hand, 0));
        Assert.True(match.Activate(new(B.BlackWhirlwind, CardLocation.Hand, 1), -1));
        Assert.False(match.AI.HaveSelectedCards());
        var spell = new ClientCard(B.BlackWhirlwind, CardLocation.SpellZone, 0, (int)CardPosition.FaceUpAttack);
        match.Bot.SpellZone[0] = spell;
        Assert.True(match.Activate(spell, B.BlackWhirlwind * 16));
        Assert.Equal(B.BoraTheSpear, match.Preselected(HintMsg.AddToHand, CardLocation.Deck, B.GaleTheWhirlwind, B.BoraTheSpear));
    }

    [Theory]
    [InlineData(N.TenThousandHands)]
    [InlineData(N.Clausolas)]
    public void UnicoreSeeksKaleidoscopeBeforeMirror(int source)
    {
        using var match = new WindBotRuleMatch("Nekroz");
        match.Bot.Hand.Add(new(N.Unicore, CardLocation.Hand, 0));
        Assert.True(match.Activate(new(source, source == N.Clausolas ? CardLocation.Hand : CardLocation.MonsterZone, 1)));
        Assert.Equal(N.Kaleidoscope, match.Preselected(HintMsg.AddToHand, CardLocation.Deck, N.Mirror, N.Kaleidoscope));
    }

    [Fact]
    public void KaleidoscopeUsesHeraldOnlyWhenItIsAnOfferedMaterial()
    {
        using var match = new WindBotRuleMatch("Nekroz");
        match.Bot.Hand.Add(new(N.Unicore, CardLocation.Hand, 0));
        var spell = new ClientCard(N.Kaleidoscope, CardLocation.SpellZone, 0);
        var manju = new ClientCard(N.TenThousandHands, CardLocation.MonsterZone, 0);
        var herald = new ClientCard(N.HeraldOfTheArcLight, CardLocation.Extra, 1);
        match.Duel.CurrentChainInfo = [new ChainInfo(spell, 1, 0), new ChainInfo(spell, 0, 0)];
        match.Duel.SolvingChainIndex = 1;
        Assert.Null(match.Rules.OnSelectCard([manju, herald], 1, 1, HintMsg.Release, false));
        match.Duel.SolvingChainIndex = 2;
        Assert.Null(match.Rules.OnSelectCard([manju], 1, 1, HintMsg.Release, false));
        Assert.Same(herald, match.Pick(HintMsg.Release, manju, herald));
        Assert.Null(match.Rules.OnSelectCard([manju, herald], 1, 1, HintMsg.Remove, false));
    }

    [Fact]
    public void LoCanStartFromAnEmptyFieldAndReviveWithoutPreselectingASpell()
    {
        using var match = new WindBotRuleMatch("Voiceless");
        var lo = new ClientCard(V.Lo, CardLocation.Hand, 0);
        Assert.True(match.TryRule(ExecutorType.Summon, lo));
        var fieldLo = Monster(match, 0, V.Lo, 50);
        Assert.False(match.TryRule(ExecutorType.Summon, lo));
        Assert.True(match.Activate(fieldLo));
        Assert.Equal(V.VVBarrier, match.Preselected(HintMsg.ToField, CardLocation.Deck, V.VVRadiance, V.VVBarrier));
        Assert.True(match.Activate(new(V.Lo, CardLocation.Grave, 0)));
        Assert.False(match.AI.HaveSelectedCards());
    }

    [Fact]
    public void BarrierSearchIsSeparateFromCardActivation()
    {
        using var match = new WindBotRuleMatch("Voiceless");
        Assert.True(match.Activate(new(V.VVBarrier, CardLocation.Hand, 0)));
        Assert.False(match.AI.HaveSelectedCards());
        Monster(match, 0, V.Lo, 50);
        var barrier = new ClientCard(V.VVBarrier, CardLocation.SpellZone, 0, (int)CardPosition.FaceUpAttack);
        match.Bot.SpellZone[0] = barrier;
        Assert.False(match.Activate(new(V.VVBarrier, CardLocation.Hand, 0)));
        Assert.True(match.Activate(barrier, V.VVBarrier * 16));
        Assert.Equal(V.Saffira, match.Preselected(HintMsg.AddToHand, CardLocation.Deck, V.Lo, V.Saffira));
    }

    [Fact]
    public void GuardianCounterDoesNotEnqueueASearch()
    {
        using var match = new WindBotRuleMatch("Voiceless");
        match.Duel.LastChainPlayer = 1;
        Assert.True(match.Activate(Monster(match, 0, V.VVSkullGuard, 4100), V.VVSkullGuard * 16 + 1));
        Assert.False(match.AI.HaveSelectedCards());
        Assert.True(match.Rules.OnSelectYesNo(V.Saffira * 16 + 1));
    }

    [Fact]
    public void SplitPreservesDragonAndSelectsDistinctMonstersForCobra()
    {
        using var match = new WindBotRuleMatch("Graydle");
        var dragon = Monster(match, 0, Gray.Dragon, 3000);
        var cobra = Monster(match, 1, Gray.Cobra, 1000);
        var split = new ClientCard(Gray.Split, CardLocation.SpellZone, 0, (int)CardPosition.FaceUpAttack)
        {
            EquipTarget = dragon
        };
        Assert.False(match.Activate(split));
        Assert.False(match.AI.HaveSelectedCards());
        split.EquipTarget = cobra;
        Assert.True(match.Activate(split));
        Assert.Equal(Gray.Slime, match.Preselected(HintMsg.SpSummon, CardLocation.Deck, Gray.Eagle, Gray.Slime));
        Assert.Equal(Gray.Eagle, match.Preselected(HintMsg.SpSummon, CardLocation.Deck, Gray.Cobra, Gray.Eagle));
    }

    [Fact]
    public void DynaMondoSelectsFieldThenGraveAndRevivesOnlyOnItsOwnLink()
    {
        using var match = new WindBotRuleMatch("Voiceless");
        var dyna = Monster(match, 0, V.DynaMondo, 2200);
        Assert.False(match.Activate(dyna, V.DynaMondo * 16));
        var target = Monster(match, 0, Target, 3200, 1);
        Assert.True(match.Activate(dyna, V.DynaMondo * 16));
        Assert.Same(target, Assert.Single(match.AI.OnSelectCard([dyna, target], 1, 1, HintMsg.ToDeck, false)));
        Assert.Equal(V.Sauravis, match.Preselected(HintMsg.ToDeck, CardLocation.Grave, V.VVSkullGuard, V.Sauravis));
        Assert.False(match.Activate(dyna, V.DynaMondo * 16 + 1));
        match.Duel.Player = 1;
        Assert.True(match.Activate(dyna, V.DynaMondo * 16 + 1));
        Assert.Equal(V.VVSkullGuard, match.Preselected(HintMsg.Target, CardLocation.Grave, V.Sauravis, V.VVSkullGuard));
        match.Duel.CurrentChainInfo = [new ChainInfo(dyna, 1, 0), new ChainInfo(dyna, 0, V.DynaMondo * 16 + 1)];
        match.Duel.SolvingChainIndex = 1;
        Assert.Equal(-1, match.Rules.OnSelectOption([1190, 1152]));
        match.Duel.SolvingChainIndex = 2;
        Assert.Equal(1, match.Rules.OnSelectOption([1190, 1152]));
        Assert.Equal(-1, match.Rules.OnSelectOption([1190, 0]));
    }

    [Fact]
    public void PrePreparationSearchesSpellThenTheListedMonster()
    {
        using var match = new WindBotRuleMatch("Voiceless");
        Assert.True(match.Activate(new(V.PrePrep, CardLocation.Hand, 0)));
        Assert.Equal(V.VVPrayer, match.Preselected(HintMsg.AddToHand, CardLocation.Deck, V.Lo, V.VVPrayer));
        Assert.Equal(V.VVSkullGuard, match.Preselected(HintMsg.AddToHand, CardLocation.Deck, V.Sauravis, V.VVSkullGuard));
        Assert.False(match.AI.HaveSelectedCards());
    }
}
