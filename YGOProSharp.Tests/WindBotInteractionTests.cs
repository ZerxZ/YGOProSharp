using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using A = WindBot.Game.AI.Decks.ArchfiendExecutor.CardId;
using P = WindBot.Game.AI.Decks.ApophisExecutor.CardId;
using D = WindBot.Game.AI.Decks.DragunityExecutor.CardId;
using T = WindBot.Game.AI.Decks.ToadallyAwesomeExecutor.CardId;
using ClientCard = WindBot.Game.ClientCard;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotInteractionTests
{
    private const int Impermanence = 10045474;
    private const int CalledBy = 24224830;

    private static ClientCard Monster(WindBotRuleMatch match, int id, CardLocation zone, int slot,
        int side = 0, CardAttribute attribute = CardAttribute.Earth, int attack = 1500)
    {
        var card = new ClientCard(id, zone, slot, (int)CardPosition.FaceUpAttack) { Controller = side };
        using var packet = new BinaryReader(new MemoryStream([
            .. Code((int)(Query.Type | Query.Attribute | Query.Attack)),
            .. Code((int)CardType.Monster), .. Code((int)attribute), .. Code(attack)]));
        card.Update(packet, match.Duel);
        return card;
    }

    private static void Resolve(WindBotRuleMatch match, ClientCard source)
    {
        match.Duel.CurrentChain = [source];
        match.Duel.CurrentChainInfo = [new ChainInfo(source)];
        match.Duel.SolvingChainIndex = 1;
    }

    [Theory]
    [InlineData("Swordsoul", false)]
    [InlineData("Swordsoul", true)]
    [InlineData("Dogmatika", false)]
    [InlineData("Dogmatika", true)]
    [InlineData("Altergeist", false)]
    [InlineData("Altergeist", true)]
    [InlineData("Archfiend", false)]
    [InlineData("Archfiend", true)]
    [InlineData("BE2025", false)]
    [InlineData("BE2025", true)]
    [InlineData("SacredBeast", false)]
    [InlineData("SacredBeast", true)]
    public void SetImpermanenceNeedsAVisibleTargetEvenWhenThreatened(string deck, bool faceup)
    {
        using var match = new WindBotRuleMatch(deck);
        var trap = new ClientCard(Impermanence, CardLocation.SpellZone, 3, (int)CardPosition.FaceDownDefence);
        var enemy = match.Duel.Fields[1];
        var spell = new ClientCard(Other, CardLocation.SpellZone, 1, (int)CardPosition.FaceUpAttack) { Controller = 1 };
        var monster = Monster(match, Target, CardLocation.MonsterZone, 0, 1);
        if (!faceup) monster.Position = (int)CardPosition.FaceDownDefence;
        using var packet = new BinaryReader(new MemoryStream([.. Code((int)Query.Type), .. Code((int)CardType.Trap)]));
        trap.Update(packet, match.Duel);
        match.Bot.SpellZone[3] = trap;
        enemy.SpellZone[1] = spell;
        enemy.MonsterZone[0] = monster;
        match.Duel.CurrentChain = [spell];
        match.Duel.LastChainPlayer = 1;

        Assert.Equal(faceup, match.Activate(trap));
        if (faceup)
        {
            var other = Monster(match, Other, CardLocation.MonsterZone, 2, 1);
            Assert.Same(monster, Assert.Single(match.AI.OnSelectCard([other, monster], 1, 1, HintMsg.Target, false)));
        }
    }

    [Theory]
    [InlineData("Trickstar", false)]
    [InlineData("Trickstar", true)]
    [InlineData("Altergeist", false)]
    [InlineData("Altergeist", true)]
    public void LastOpenColumnIsReservedOnlyAfterImpermanenceResolves(string deck, bool resolved)
    {
        using var match = new WindBotRuleMatch(deck);
        var trap = new ClientCard(Impermanence, CardLocation.SpellZone, 1) { Controller = 1 };
        match.Duel.Fields[1].SpellZone[1] = trap;
        for (int i = 0; i < 5; i++)
            if (i != 3) match.Bot.SpellZone[i] = new ClientCard(Other, CardLocation.SpellZone, i);

        var hand = new ClientCard(Target, CardLocation.Hand, 0);
        int Place() => match.Rules is TrickstarExecutor trickstar
            ? trickstar.SelectSTPlace(hand, true) : ((AltergeistExecutor)match.Rules).SelectSTPlace(hand, true);
        match.Rules.OnChaining(1, trap);
        Resolve(match, trap);
        Assert.Equal(1 << 3, Place());
        if (resolved) match.Rules.OnHintZone(1, 0x200);
        else match.Duel.NegatedChainIndexList.Add(1);
        match.Rules.OnChainSolved(1);
        match.Rules.OnChainEnd();
        Assert.Equal(resolved ? 0 : 1 << 3, Place());
        match.Rules.OnNewTurn();
        Assert.Equal(1 << 3, Place());
    }

    [Theory]
    [InlineData("BE2025")]
    [InlineData("SacredBeast")]
    public void CalledByMatchesTheChainSourceInTheOpposingGrave(string deck)
    {
        using var match = new WindBotRuleMatch(deck);
        var source = Monster(match, 14558127, CardLocation.Hand, 0, 1);
        var grave = match.Duel.Fields[1].Graveyard;
        grave.Add(Monster(match, Other, CardLocation.Grave, 0, 1, attack: 3000));
        match.Duel.CurrentChain = [source];
        match.Duel.LastChainPlayer = 1;
        var calledBy = new ClientCard(CalledBy, CardLocation.SpellZone, 0);
        Assert.False(match.Activate(calledBy));
        grave.Add(Monster(match, source.Id, CardLocation.Grave, 1, 1));
        Assert.True(match.Activate(calledBy));
        Assert.Same(grave[1], Assert.Single(match.AI.OnSelectCard(grave, 1, 1, HintMsg.Remove, false)));
    }

    [Theory]
    [InlineData("Apophis", false)]
    [InlineData("Apophis", true)]
    [InlineData("Archfiend", false)]
    [InlineData("Archfiend", true)]
    public void BerylSetsDrillbeamOnlyWhenLodeIsAlreadyPresent(string deck, bool hasLode)
    {
        using var match = new WindBotRuleMatch(deck);
        Resolve(match, new ClientCard(A.PMBeryl, CardLocation.MonsterZone, 0));
        if (hasLode) match.Bot.SpellZone[0] = new ClientCard(A.PMLL, CardLocation.SpellZone, 0);
        var lode = new ClientCard(A.PMLL, CardLocation.Deck, 0);
        var beam = new ClientCard(A.PMDR, CardLocation.Deck, 1);
        Assert.Same(hasLode ? beam : lode, match.Pick(HintMsg.Set, beam, lode));
    }

    [Fact]
    public void AFailedDrillbeamDoesNotReserveItsTargetUntilNextTurn()
    {
        using var match = new WindBotRuleMatch("Archfiend");
        var rules = Assert.IsType<ArchfiendExecutor>(match.Rules);
        var source = new ClientCard(A.PMDR, CardLocation.Hand, 0);
        var target = Monster(match, Target, CardLocation.MonsterZone, 0, 1);
        match.Duel.Fields[1].MonsterZone[0] = target;
        match.Duel.CurrentChain = [target, source];
        match.Duel.CurrentChainInfo = [new ChainInfo(target), new ChainInfo(source)];
        Assert.Same(target, match.Pick(HintMsg.Target, target));
        Assert.False(rules.CheckShouldNotIgnore(target));

        match.Duel.NegatedChainIndexList.Add(2);
        rules.OnChainEnd();
        Assert.True(rules.CheckShouldNotIgnore(target));
    }

    [Fact]
    public void SwampDeityNegatesLatestVisibleChainCardFirst()
    {
        using var match = new WindBotRuleMatch("Apophis");
        var first = Monster(match, Other, CardLocation.MonsterZone, 0, 1);
        var last = Monster(match, Target, CardLocation.MonsterZone, 1, 1);
        var trap = new ClientCard(P.ApophisTheSwampDeity, CardLocation.SpellZone, 1);
        Resolve(match, trap);
        match.Duel.CurrentChain = [first, last, trap];
        match.Duel.CurrentChainInfo = [new ChainInfo(first), new ChainInfo(last), new ChainInfo(trap)];
        match.Duel.SolvingChainIndex = 3;
        Assert.Same(last, match.Pick(HintMsg.Target, first, last));
    }

    [Fact]
    public void UnleashingSearchesThreeAndProtectsThemAtDiscard()
    {
        const int unleash = 38776201, raviel = 96345184, martyr = 59138498, hamon = 50251045;
        using var match = new WindBotRuleMatch("SacredBeast");
        Resolve(match, new ClientCard(unleash, CardLocation.SpellZone, 0));
        int[] priorities = [raviel, martyr, hamon];
        var deck = new[] { Other, hamon, raviel, martyr }.Select((id, i) => new ClientCard(id, CardLocation.Deck, i)).ToList();
        var selected = match.Rules.OnSelectCard(deck, 3, 3, HintMsg.AddToHand, false);
        Assert.Equal(priorities, selected.Select(c => c.Id));
        var hand = priorities.Concat([Source, Other]).Select((id, i) => new ClientCard(id, CardLocation.Hand, i)).ToList();
        var discard = match.Rules.OnSelectCard(hand, 2, 2, HintMsg.Discard, false);
        Assert.Equal(new[] { Source, Other }, discard.Select(c => c.Id));
    }

    [Theory]
    [InlineData(D.DragunityPhalanx, 1, D.DragunityDux)]
    [InlineData(D.Terraforming, 2, D.DragunityPhalanx)]
    public void DragonRavineChoosesTheEffectAfterAccountingForTheDiscard(int cost, int option, int target)
    {
        using var match = new WindBotRuleMatch("Dragunity");
        var ravine = new ClientCard(D.DragonRavine, CardLocation.SpellZone, 0);
        match.Bot.Hand.Add(new ClientCard(Other, CardLocation.Hand, 0));
        match.Bot.Hand.Add(new ClientCard(cost, CardLocation.Hand, 1));
        int description = D.DragonRavine * 16;
        Assert.False(match.Activate(ravine, description + 3 - option));
        Assert.True(match.Activate(ravine, description + option));
        Assert.Equal(cost, match.Preselected(HintMsg.Discard, CardLocation.Hand, Other, cost));
        Assert.Equal(target, match.Preselected(HintMsg.AddToHand, CardLocation.Deck, Other, target));
    }

    [Theory]
    [InlineData(false, T.DupeFrog)]
    [InlineData(true, T.SwapFrog)]
    public void ToadallyAwesomeSpendsASpareFrogBeforeDupeFrog(bool spare, int expected)
    {
        using var match = new WindBotRuleMatch("Toadally Awesome");
        var toad = Monster(match, T.ToadallyAwesome, CardLocation.MonsterZone, 0);
        var dupe = Monster(match, T.DupeFrog, CardLocation.MonsterZone, 1);
        var swap = Monster(match, T.SwapFrog, CardLocation.MonsterZone, 2);
        match.Bot.MonsterZone[0] = toad;
        match.Bot.MonsterZone[1] = dupe;
        if (spare) match.Bot.MonsterZone[2] = swap;
        match.Duel.CurrentChain = [Monster(match, Source, CardLocation.MonsterZone, 0, 1)];
        match.Duel.LastChainPlayer = 1;
        Assert.True(match.Activate(toad));
        var costs = match.Bot.GetMonsters();
        Assert.Equal(expected, Assert.Single(match.AI.OnSelectCard(costs, 1, 1, HintMsg.ToGrave, false)).Id);
    }

    [Theory]
    [InlineData(0, 22061412)]
    [InlineData(2, 3642509)]
    public void MiracleFusionNeedsTwoDistinctMaterialsAndAdaptsToTheBoard(int opposing, int expected)
    {
        const int hero = 40044918, shining = 22061412, tornado = 3642509, miracle = 45906428;
        using var match = new WindBotRuleMatch("HeroBeat1103");
        var original = CardDatabase.Repository;
        try
        {
            CardDatabase.Initialize(TestNamedRepository(TestNamedCard(hero, setcode: 0x3008)));
            match.Bot.Graveyard.Add(Monster(match, hero, CardLocation.Grave, 0, attribute: CardAttribute.Light));
        }
        finally
        {
            CardDatabase.Initialize(original);
        }
        match.Bot.ExtraDeck.Add(new ClientCard(shining, CardLocation.Extra, 0));
        match.Bot.ExtraDeck.Add(new ClientCard(tornado, CardLocation.Extra, 1));
        var spell = new ClientCard(miracle, CardLocation.Hand, 0);
        Assert.False(match.Activate(spell));
        match.Bot.Graveyard.Add(Monster(match, Other, CardLocation.Grave, 1, attribute: CardAttribute.Wind));
        match.Bot.Graveyard.Add(Monster(match, Target, CardLocation.Grave, 2, attribute: CardAttribute.Light));
        for (int i = 0; i < opposing; i++)
            match.Duel.Fields[1].MonsterZone[i] = Monster(match, Source, CardLocation.MonsterZone, i, 1);
        Assert.True(match.Activate(spell));
        Assert.Equal(expected, match.Preselected(HintMsg.SpSummon, CardLocation.Extra, tornado, shining));
        var materials = match.AI.OnSelectCard(match.Bot.Graveyard, 2, 2, HintMsg.FusionMaterial, false);
        Assert.Equal(new[] { hero, expected == shining ? Target : Other }, materials.Select(c => c.Id));
    }
}
