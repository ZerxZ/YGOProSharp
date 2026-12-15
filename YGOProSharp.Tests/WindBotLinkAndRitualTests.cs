using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using B = WindBot.Game.AI.Decks.BlueEyesMaxDragonExecutor.CardId;
using C = WindBot.Game.AI.Decks.CyberDragonExecutor.CardId;
using F = WindBot.Game.AI.Decks.FamiliarPossessedExecutor.CardId;
using G = WindBot.Game.AI.Decks.GrenMajuThunderBoarderExecutor.CardId;
using P = WindBot.Game.AI.Decks.PhantasmExecutor.CardId;
using ClientCard = WindBot.Game.ClientCard;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotLinkAndRitualTests
{
    private static ClientCard Place(WindBotRuleMatch match, int slot, int id, int side = 0,
        CardType type = CardType.Effect, int level = 1, int attack = 1000, CardAttribute attribute = CardAttribute.Earth)
    {
        var card = new ClientCard(id, CardLocation.MonsterZone, slot, (int)CardPosition.FaceUpAttack) { Controller = side };
        using var packet = new BinaryReader(new MemoryStream([
            .. Code((int)(Query.Type | Query.Level | Query.Attribute | Query.Attack)),
            .. Code((int)(CardType.Monster | type)), .. Code(level), .. Code((int)attribute), .. Code(attack)]));
        card.Update(packet, match.Duel);
        match.Duel.Fields[side].MonsterZone[slot] = card;
        return card;
    }

    [Theory]
    [InlineData("FamiliarPossessed", F.AussaP, true)]
    [InlineData("Phantasm", P.MissusRadiant, false)]
    public void CharmerAcceptsOneMatchingAttributeWhileRadiantNeedsBoth(string deck, int id, bool expected)
    {
        using var match = new WindBotRuleMatch(deck);
        var earth = Place(match, 1, Source);
        var fire = Place(match, 2, Target, attribute: CardAttribute.Fire);
        var summon = new ClientCard(id, CardLocation.Extra, 0);
        Assert.Equal(expected, match.TryRule(ExecutorType.SpSummon, summon));
        Assert.Equal(expected, match.AI.HaveSelectedCards());
        if (expected)
        {
            var protectedMonster = Place(match, 3, F.InspectBoarder);
            var pair = match.AI.OnSelectCard([protectedMonster, fire, earth], 2, 2, HintMsg.LinkMaterial, false);
            Assert.Contains(earth, pair);
            Assert.Contains(fire, pair);
        }
    }

    [Theory]
    [InlineData("FamiliarPossessed", F.AussaP)]
    [InlineData("BlueEyesMaxDragon", B.MissusRadiant)]
    public void BorrelswordReservesTheLinkTwoAndSkipsNormalTokens(string deck, int linkTwo)
    {
        using var match = new WindBotRuleMatch(deck);
        var sword = new ClientCard(B.BirrelswordDragon, CardLocation.Extra, 0);
        var token = Place(match, 0, Other, type: CardType.Token);
        var first = Place(match, 1, Source);
        var second = Place(match, 2, Target);
        Assert.False(match.TryRule(ExecutorType.SpSummon, sword));
        Assert.False(match.AI.HaveSelectedCards());

        var link = Place(match, 5, linkTwo, type: CardType.Link | CardType.Effect, level: 0);
        Assert.True(match.TryRule(ExecutorType.SpSummon, sword));
        var materials = match.AI.OnSelectCard([token, second, first, link], 3, 3, HintMsg.LinkMaterial, false);
        Assert.Equal(3, materials.Distinct().Count());
        Assert.Contains(link, materials);
        Assert.DoesNotContain(token, materials);
    }

    [Theory]
    [InlineData("Phantasm")]
    [InlineData("FamiliarPossessed")]
    [InlineData("BlueEyesMaxDragon")]
    public void BorrelswordCannotSwitchALinkMonsterToDefense(string deck)
    {
        using var match = new WindBotRuleMatch(deck);
        match.Duel.Phase = DuelPhase.BattleStart;
        var sword = Place(match, 5, P.BorrelswordDragon, type: CardType.Effect | CardType.Link, level: 0);
        var link = Place(match, 0, P.LinkSpider, 1, CardType.Link);
        int description = P.BorrelswordDragon * 16;
        Assert.False(match.Activate(sword, description));
        Assert.False(match.AI.HaveSelectedCards());
        var valid = Place(match, 1, Target, 1);
        Assert.True(match.Activate(sword, description));
        Assert.Same(valid, Assert.Single(match.AI.OnSelectCard([link, valid], 1, 1, HintMsg.Target, false)));
    }

    [Theory]
    [InlineData("GrenMajuThunderBoarder")]
    [InlineData("FamiliarPossessed")]
    public void KnightmareRequiresTwoDifferentNames(string deck)
    {
        using var match = new WindBotRuleMatch(deck);
        var phoenix = new ClientCard(F.KnightmarePhoenix, CardLocation.Extra, 0);
        var first = Place(match, 0, Source);
        var copy = Place(match, 1, Source);
        Assert.False(match.TryRule(ExecutorType.SpSummon, phoenix));
        Assert.False(match.AI.HaveSelectedCards());
        var partner = Place(match, 2, Target);
        Assert.True(match.TryRule(ExecutorType.SpSummon, phoenix));
        var result = match.AI.OnSelectCard([copy, first, partner], 2, 2, HintMsg.LinkMaterial, false);
        Assert.Contains(partner, result);
        Assert.Single(result, c => c.Id == Source);
    }

    [Theory]
    [InlineData("Phantasm")]
    [InlineData("GrenMajuThunderBoarder")]
    public void LinkuribohLeavesEaterOfMillionsOnTheField(string deck)
    {
        using var match = new WindBotRuleMatch(deck);
        var summon = new ClientCard(P.Linkuriboh, CardLocation.Extra, 0);
        var eater = Place(match, 0, G.EaterOfMillions);
        var material = Place(match, 1, Target);
        Assert.True(match.TryRule(ExecutorType.SpSummon, summon));
        Assert.Same(material, Assert.Single(match.AI.OnSelectCard([eater, material], 1, 1, HintMsg.LinkMaterial, false)));
    }

    [Theory]
    [InlineData("FamiliarPossessed", 800, true)]
    [InlineData("Yosenju", 801, false)]
    [InlineData("Yosenju", 800, true)]
    public void CowboyChecksLethalBeforeChoosingDefense(string deck, int life, bool expected)
    {
        using var match = new WindBotRuleMatch(deck);
        match.Duel.Fields[1].LifePoints = life;
        var cowboy = new ClientCard(F.GagagaCowboy, CardLocation.Extra, 0);
        Assert.Equal(expected, match.TryRule(ExecutorType.SpSummon, cowboy));
        Assert.Equal(expected, match.AI.HaveSelectedPosition());
    }

    [Fact]
    public void ManjuQueuesOneSearchWhenBothRitualSpellsAreAvailable()
    {
        using var match = new WindBotRuleMatch("BlueEyesMaxDragon");
        match.Bot.SetInitialDeck([TestNamedCard(B.BlueEyesWhiteDragon), TestNamedCard(B.AdvancedRitualArt),
            TestNamedCard(B.ChaosForm)]);
        match.Bot.Graveyard.Add(new ClientCard(B.BlueEyesWhiteDragon, CardLocation.Grave, 0));
        Assert.True(match.Activate(new ClientCard(B.ManguOfTheTenTousandHands, CardLocation.MonsterZone, 0)));
        Assert.Equal(B.AdvancedRitualArt, match.Preselected(HintMsg.AddToHand, CardLocation.Deck,
            B.ChaosForm, B.AdvancedRitualArt));
        Assert.False(match.AI.HaveSelectedCards());
    }

    [Fact]
    public void MelodyDiscardsOneSpareRitualSpellAndLeavesNoExtraSelection()
    {
        using var match = new WindBotRuleMatch("BlueEyesMaxDragon");
        match.Bot.SetInitialDeck([TestNamedCard(B.BlueEyesWhiteDragon), TestNamedCard(B.BlueEyesChaosMaxDragon)]);
        var spell = new ClientCard(B.TheMelodyOfAwakeningDragon, CardLocation.Hand, 0);
        match.Bot.Hand.Add(spell);
        match.Bot.Hand.Add(new ClientCard(B.AdvancedRitualArt, CardLocation.Hand, 1));
        match.Bot.Hand.Add(new ClientCard(B.AdvancedRitualArt, CardLocation.Hand, 2));
        match.Bot.Hand.Add(new ClientCard(Other, CardLocation.Hand, 3));
        Assert.True(match.Activate(spell));
        var cost = Assert.Single(match.AI.OnSelectCard(match.Bot.Hand, 1, 1, HintMsg.Discard, false));
        Assert.Equal(B.AdvancedRitualArt, cost.Id);
        Assert.Equal(B.BlueEyesChaosMaxDragon, match.Preselected(HintMsg.AddToHand, CardLocation.Deck,
            Other, B.BlueEyesChaosMaxDragon));
        Assert.False(match.AI.HaveSelectedCards());
    }

    [Theory]
    [InlineData(C.Polymerization)]
    [InlineData(C.PowerBond)]
    public void CyberFusionDoesNotCountAnOrdinaryGraveyardCardAsAThirdMaterial(int spell)
    {
        using var match = new WindBotRuleMatch("CyberDragon");
        match.Bot.Hand.Add(new ClientCard(C.CyberDragon, CardLocation.Hand, 0));
        Place(match, 0, C.ProtoCyberDragon);
        match.Bot.Graveyard.Add(new ClientCard(C.CyberDragon, CardLocation.Grave, 0));
        match.Bot.ExtraDeck.Add(new ClientCard(C.CyberEndDragon, CardLocation.Extra, 0));
        match.Bot.ExtraDeck.Add(new ClientCard(C.CyberTwinDragon, CardLocation.Extra, 1));
        Assert.True(match.Activate(new ClientCard(spell, CardLocation.Hand, 1)));
        Assert.Equal(C.CyberTwinDragon, match.Preselected(HintMsg.SpSummon, CardLocation.Extra,
            C.CyberEndDragon, C.CyberTwinDragon));
        var kirin = new ClientCard(C.CyberKirin, CardLocation.Hand, 1);
        Assert.False(match.TryRule(ExecutorType.Summon, kirin));
        match.Duel.CurrentChainInfo = [new ChainInfo(new ClientCard(spell, CardLocation.SpellZone, 0))];
        match.Duel.SolvingChainIndex = 1;
        match.Rules.OnChainSolved(1);
        Assert.Equal(spell == C.PowerBond, match.TryRule(ExecutorType.Summon, kirin));
        match.Rules.OnNewTurn();
        Assert.False(match.TryRule(ExecutorType.Summon, kirin));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void KirinIgnoresNegatedAndOpposingPowerBonds(int side, bool negated)
    {
        using var match = new WindBotRuleMatch("CyberDragon");
        var bond = new ClientCard(C.PowerBond, CardLocation.SpellZone, 0) { Controller = side };
        if (side == 0) Assert.True(match.Activate(bond));
        match.Duel.CurrentChainInfo = [new ChainInfo(bond)];
        match.Duel.SolvingChainIndex = 1;
        if (negated) match.Duel.NegatedChainIndexList.Add(1);
        match.Rules.OnChainSolved(1);
        Assert.False(match.TryRule(ExecutorType.Summon, new ClientCard(C.CyberKirin, CardLocation.Hand, 0)));
    }

    [Fact]
    public void LavaGolemRequiresTwoOpposingMonsters()
    {
        using var match = new WindBotRuleMatch("Burn");
        var lava = new ClientCard(BurnExecutor.CardId.LavaGolem, CardLocation.Hand, 0);
        Place(match, 0, Target, side: 1, attack: 2500);
        Assert.False(match.TryRule(ExecutorType.SpSummon, lava));
        Place(match, 1, Other, side: 1);
        Assert.True(match.TryRule(ExecutorType.SpSummon, lava));
    }

    [Theory]
    [InlineData(CardPosition.FaceUpAttack)]
    [InlineData(CardPosition.FaceUpDefence)]
    public void GaleWorksInEitherFaceUpPosition(CardPosition position)
    {
        using var match = new WindBotRuleMatch("Blackwing");
        var gale = Place(match, 0, BlackwingExecutor.CardId.GaleTheWhirlwind);
        gale.Position = (int)position;
        Assert.False(match.Activate(gale));
        var original = CardDatabase.Repository;
        try
        {
            CardDatabase.Initialize(TestNamedRepository(TestNamedCard(Target)));
            Place(match, 0, Target, 1);
        }
        finally
        {
            CardDatabase.Initialize(original);
        }
        Assert.True(match.Activate(gale));
        var enemy = match.Duel.Fields[1].MonsterZone[0];
        var decoy = Place(match, 1, Other, 1);
        Assert.Same(enemy, Assert.Single(match.AI.OnSelectCard([decoy, enemy], 1, 1, HintMsg.Target, false)));
    }
}
