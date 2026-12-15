using WindBot.Game;
using WindBot.Game.AI;
using A = WindBot.Game.AI.Decks.AltergeistExecutor.CardId;
using D = WindBot.Game.AI.Decks.DarkMagicianExecutor.CardId;
using L = WindBot.Game.AI.Decks.LightswornShaddoldinosour.CardId;
using C = WindBot.Game.AI.Decks.ChainBurnExecutor.CardId;
using T = WindBot.Game.AI.Decks.TrickstarExecutor.CardId;
using ClientCard = WindBot.Game.ClientCard;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotTearlamentsRuleTests
{
    private const int Scheiren = 572850;
    private const int Reinoheart = 73956664;
    private const int Merrli = 74078255;
    private const int Kitkallos = 92731385;
    private const int KaleidoHeart = 28226490;
    private const int Agido = 62320425;
    private const int Kelbek = 25926710;

    [Fact]
    public void TearlamentsReservesTheExactFusionCopyAndConsumesOneMaterialPromptAtATime()
    {
        using var match = new WindBotRuleMatch("Tearlaments");
        var source = new ClientCard(Scheiren, CardLocation.Grave, 0);
        var partner = new ClientCard(Merrli, CardLocation.Grave, 1);
        using var packet = new BinaryReader(new MemoryStream([.. Code((int)Query.Race), .. Code((int)CardRace.Aqua)]));
        partner.Update(packet, match.Duel);
        match.Bot.Graveyard.Add(source);
        match.Bot.Graveyard.Add(partner);
        var target = new ClientCard(Kitkallos, CardLocation.Extra, 0);
        var copy = new ClientCard(Kitkallos, CardLocation.Extra, 1);
        match.Bot.ExtraDeck.Add(target);
        match.Bot.ExtraDeck.Add(copy);
        Assert.True(match.Activate(source));
        Assert.Null(match.Rules.OnSelectCard([copy], 1, 1, HintMsg.SpSummon, false));
        Assert.Same(target, match.Pick(HintMsg.SpSummon, copy, target));
        var reino = new ClientCard(Reinoheart, CardLocation.Hand, 0);
        Assert.Same(reino, Assert.Single(match.Rules.OnSelectFusionMaterial([partner, reino], 1, 1)));
        Assert.Same(partner, Assert.Single(match.Rules.OnSelectFusionMaterial([partner, reino], 1, 1)));
        Assert.Null(match.Rules.OnSelectFusionMaterial([partner, reino], 1, 1));
    }

    [Fact]
    public void TearlamentsClearsAnInterruptedThreeMaterialFusionAtChainEnd()
    {
        using var match = new WindBotRuleMatch("Tearlaments");
        var source = new ClientCard(Scheiren, CardLocation.Grave, 0);
        using var packet = new BinaryReader(new MemoryStream([.. Code((int)Query.Race), .. Code((int)CardRace.Aqua)]));
        source.Update(packet, match.Duel);
        var reino = new ClientCard(Reinoheart, CardLocation.Hand, 0);
        var target = new ClientCard(KaleidoHeart, CardLocation.Extra, 0);
        match.Bot.Graveyard.Add(source);
        match.Bot.Hand.Add(reino);
        match.Bot.ExtraDeck.Add(target);
        match.Rules.OnSelectChain([source, new ClientCard(Agido, CardLocation.Grave, 1)]);
        Assert.True(match.Activate(source));
        Assert.Same(target, match.Pick(HintMsg.SpSummon, target));
        match.Rules.OnChainEnd();
        Assert.Null(match.Rules.OnSelectFusionMaterial([source, reino], 1, 1));
    }

    [Theory]
    [InlineData(HintMsg.AddToHand, CardLocation.Deck, 21074344, 17266660)]
    [InlineData(HintMsg.ToGrave, CardLocation.Hand, Kelbek, Agido)]
    [InlineData(HintMsg.ToGrave, CardLocation.Deck, 63542003, 99937011)]
    public void TearlamentsDistinguishesSearchHandCostAndMill(int hint, CardLocation zone, int other, int preferred)
    {
        using var match = new WindBotRuleMatch("Tearlaments");
        var target = new ClientCard(preferred, zone, 1);
        Assert.Same(target, match.Pick(hint, new ClientCard(other, zone, 0), target));
    }

    [Fact]
    public void TearlamentsRefillsAnEmptyDeckBeforeShaddollBeastDraws()
    {
        using var match = new WindBotRuleMatch("Tearlaments");
        var ours = new ClientCard(Scheiren, CardLocation.Grave, 0);
        var enemy = new ClientCard(Merrli, CardLocation.Grave, 0) { Controller = 1 };
        match.Duel.ChainTargets = [enemy];
        match.Duel.CurrentChain = [new ClientCard(3717252, CardLocation.Grave, 1)];
        Assert.Same(enemy, match.Pick(HintMsg.ToDeck, ours, enemy));
        match.Bot.Deck.Clear();
        Assert.Same(ours, match.Pick(HintMsg.ToDeck, enemy, ours));
    }

    [Fact]
    public void AltergeistDiscardsDuplicatesBeforeSpendingAUniqueTrap()
    {
        using var match = new WindBotRuleMatch("Altergeist");
        var first = new ClientCard(A.Multifaker, CardLocation.Hand, 0);
        var trap = new ClientCard(A.WakingtheDragon, CardLocation.Hand, 1);
        var copy = new ClientCard(A.Multifaker, CardLocation.Hand, 2);
        var result = match.Rules.OnSelectCard([first, trap, copy], 2, 2, HintMsg.Discard, false);
        Assert.Collection(result, card => Assert.Same(copy, card), card => Assert.Same(trap, card));
        match.Duel.LastChainPlayer = 0;
        match.Duel.CurrentChain = [new ClientCard(A.OneForOne, CardLocation.SpellZone, 0)];
        Assert.Null(match.Rules.OnSelectCard([first, trap, copy], 1, 1, HintMsg.ToGrave, false));
    }

    [Theory]
    [InlineData(true, A.Manifestation)]
    [InlineData(false, A.Protocol)]
    public void AltergeistMarionetterPrefersTheMissingTrap(bool hasProtocol, int preferred)
    {
        using var match = new WindBotRuleMatch("Altergeist");
        match.Bot.SetInitialDeck([TestNamedCard(A.Manifestation), TestNamedCard(A.Protocol)]);
        if (hasProtocol) match.Bot.Hand.Add(new ClientCard(A.Protocol, CardLocation.Hand, 0));
        Assert.True(match.Activate(new ClientCard(A.Marionetter, CardLocation.MonsterZone, 0), -1));
        Assert.Equal(preferred, match.Preselected(HintMsg.Set, CardLocation.Deck, A.Manifestation, A.Protocol));
    }

    [Theory]
    [InlineData(false, 1000, T.Yellow)]
    [InlineData(true, 1000, T.Pink)]
    [InlineData(true, 1001, T.Red)]
    public void TrickstarLightStageWeighsTheStarterBeforeTheDamageThreshold(bool hasYellow, int life, int preferred)
    {
        using var match = new WindBotRuleMatch("Trickstar");
        match.Duel.Fields[1].LifePoints = life;
        if (hasYellow) match.Bot.Hand.Add(new ClientCard(T.Yellow, CardLocation.Hand, 0));
        match.Bot.SetInitialDeck([TestNamedCard(T.Pink), TestNamedCard(T.Red)]);
        var stage = new ClientCard(T.Stage, CardLocation.Hand, 0);
        using var packet = new BinaryReader(new MemoryStream([.. Code((int)Query.Type), .. Code((int)CardType.Spell)]));
        stage.Update(packet, match.Duel);
        Assert.True(match.Activate(stage));
        Assert.Equal(preferred, match.Preselected(HintMsg.AddToHand, CardLocation.Deck, T.Red, T.Pink, T.Yellow));
    }

    [Theory]
    [InlineData(true, D.MagicianNavigation)]
    [InlineData(false, D.DarkMagicalCircle)]
    public void DarkMagicianRodSearchUsesTheCurrentHand(bool hasMagician, int expected)
    {
        using var match = new WindBotRuleMatch("DarkMagician");
        match.Bot.SetInitialDeck([TestNamedCard(D.MagicianNavigation), TestNamedCard(D.DarkMagicalCircle)]);
        if (hasMagician) match.Bot.Hand.Add(new ClientCard(D.DarkMagician, CardLocation.Hand, 0));
        Assert.True(match.Activate(new ClientCard(D.MagiciansRod, CardLocation.MonsterZone, 0)));
        Assert.Equal(expected, match.Preselected(HintMsg.AddToHand, CardLocation.Deck, D.DarkMagicalCircle, D.MagicianNavigation));
    }

    [Theory]
    [InlineData(2000, false)]
    [InlineData(2001, true)]
    public void DarkMagicianRefusesRodRecoveryAtLethalDamage(int life, bool canRecover)
    {
        using var match = new WindBotRuleMatch("DarkMagician");
        match.Bot.LifePoints = life;
        match.Bot.MonsterZone[0] = new(D.WindwitchGlassBell, CardLocation.MonsterZone, 0, (int)CardPosition.FaceUpAttack);
        match.Bot.MonsterZone[1] = new(D.WindwitchIceBell, CardLocation.MonsterZone, 1, (int)CardPosition.FaceUpAttack);
        var attacker = new ClientCard(Other, CardLocation.MonsterZone, 0, (int)CardPosition.FaceUpAttack) { Controller = 1 };
        using var packet = new BinaryReader(new MemoryStream([.. Code((int)Query.Attack), .. Code(2000)]));
        attacker.Update(packet, match.Duel);
        match.Duel.Fields[1].MonsterZone[0] = attacker;
        Assert.Equal(canRecover, match.Activate(new ClientCard(D.MagiciansRod, CardLocation.Grave, 0)));
    }

    [Fact]
    public void Monarch506RaizaUsesAnEnemyFallbackOnlyDuringActivation()
    {
        using var match = new WindBotRuleMatch("Monarch506");
        var raiza = new ClientCard(73125233, CardLocation.MonsterZone, 0);
        var enemy = new ClientCard(Other, CardLocation.SpellZone, 0, (int)CardPosition.FaceDownDefence) { Controller = 1 };
        match.Duel.CurrentChain = [raiza];
        match.Duel.CurrentChainInfo = [new ChainInfo(raiza)];
        Assert.Same(enemy, match.Pick(HintMsg.ToDeck, raiza, enemy));
        match.Duel.SolvingChainIndex = 1;
        Assert.Null(match.Rules.OnSelectCard([raiza, enemy], 1, 1, HintMsg.ToDeck, false));
    }

    [Fact]
    public void Monarch506SpySummonsAnotherCopyOnlyOnResolution()
    {
        using var match = new WindBotRuleMatch("Monarch506");
        var spy = new ClientCard(24317029, CardLocation.MonsterZone, 0);
        var other = new ClientCard(Other, CardLocation.Deck, 0);
        var copy = new ClientCard(spy.Id, CardLocation.Deck, 1);
        match.Duel.CurrentChain = [spy];
        match.Duel.CurrentChainInfo = [new ChainInfo(spy)];
        Assert.Null(match.Rules.OnSelectCard([other, copy], 1, 1, HintMsg.SpSummon, false));
        match.Duel.SolvingChainIndex = 1;
        Assert.Same(copy, match.Pick(HintMsg.SpSummon, other, copy));
    }

    [Fact]
    public void LightswornDecliningPillLeavesTheCostsAndActivationAvailable()
    {
        using var match = new WindBotRuleMatch("LightswornShaddoldinosour");
        var pill = new ClientCard(L.DoubleEvolutionPill, CardLocation.Hand, 0);
        Assert.False(match.Activate(pill));
        Assert.False(match.AI.HaveSelectedCards());
        match.Duel.Fields[1].MonsterZone[0] = new(Other, CardLocation.MonsterZone, 0) { Controller = 1 };
        match.Bot.Graveyard.Add(new ClientCard(L.OvertexCoatls, CardLocation.Grave, 0));
        Assert.True(match.Activate(pill));
        Assert.Equal(L.OvertexCoatls, match.Preselected(HintMsg.Remove, CardLocation.Grave, L.GamecieltheSeaTurtleKaiju, L.OvertexCoatls));
        Assert.Equal(L.ShaddollBeast, match.Preselected(HintMsg.Remove, CardLocation.Grave, L.ShaddollFalco, L.ShaddollBeast));
        Assert.Equal(L.UltimateConductorTytanno, match.Preselected(HintMsg.SpSummon, CardLocation.Deck, Other, L.UltimateConductorTytanno));
        Assert.False(match.Activate(pill));
        match.Rules.OnNewTurn();
        Assert.True(match.Activate(pill));
    }

    [Theory]
    [InlineData(true, L.ShaddollHedgehog)]
    [InlineData(false, L.ShaddollBeast)]
    public void LightswornDeckFusionPrefersUnusedGraveyardEffects(bool spent, int preferred)
    {
        using var match = new WindBotRuleMatch("LightswornShaddoldinosour");
        var enemy = new ClientCard(Other, CardLocation.MonsterZone, 0) { Controller = 1 };
        using var packet = new BinaryReader(new MemoryStream([.. Code((int)Query.Type), .. Code((int)CardType.Link)]));
        enemy.Update(packet, match.Duel);
        match.Duel.Fields[1].MonsterZone[0] = enemy;
        if (spent) Assert.True(match.Activate(new ClientCard(L.ShaddollBeast, CardLocation.Grave, 0)));
        Assert.True(match.Activate(new ClientCard(L.ShaddollFusion, CardLocation.Hand, 0)));
        Assert.Equal(L.ElShaddollConstruct, match.Preselected(HintMsg.SpSummon, CardLocation.Extra, L.ElShaddollWinda, L.ElShaddollConstruct));
        Assert.Equal(preferred, match.Preselected(HintMsg.FusionMaterial, CardLocation.Deck, L.ShaddollHedgehog, L.ShaddollBeast));
    }

    [Theory]
    [InlineData(1300, true)]
    [InlineData(1301, false)]
    public void ChainBurnCombinesDessertsAndChainStrikeAtTheLethalBoundary(int life, bool lethal)
    {
        using var match = new WindBotRuleMatch("ChainBurn");
        match.Duel.Player = 1;
        match.Duel.Fields[1].LifePoints = life;
        match.Duel.Fields[1].MonsterZone[0] = new(Other, CardLocation.MonsterZone, 0) { Controller = 1 };
        var strike = new ClientCard(C.ChainStrike, CardLocation.SpellZone, 0);
        match.Bot.SpellZone[0] = strike;
        match.Bot.SpellZone[1] = new(C.JustDesserts, CardLocation.SpellZone, 1);
        match.Rules.OnNewPhase();
        Assert.Equal(lethal, match.Activate(strike));
    }

    [Fact]
    public void ChainBurnReevaluatesOjamaTokensWhenAChainStarts()
    {
        using var match = new WindBotRuleMatch("ChainBurn");
        match.Duel.Player = 1;
        match.Duel.Fields[1].LifePoints = 2800;
        var enemy = new ClientCard(Other, CardLocation.MonsterZone, 0) { Controller = 1 };
        match.Duel.Fields[1].MonsterZone[0] = enemy;
        var strike = new ClientCard(C.ChainStrike, CardLocation.SpellZone, 0);
        match.Bot.SpellZone[0] = strike;
        match.Bot.SpellZone[1] = new(C.JustDesserts, CardLocation.SpellZone, 1);
        match.Bot.SpellZone[2] = new(C.OjamaTrio, CardLocation.SpellZone, 2);
        match.Rules.OnNewPhase();
        Assert.False(match.Activate(strike));
        match.Duel.CurrentChain = [enemy];
        match.Rules.OnChaining(1, enemy);
        Assert.True(match.Activate(strike));
    }
}
