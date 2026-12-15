using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using ClientCard = WindBot.Game.ClientCard;
using S = WindBot.Game.AI.Decks.SwordsoulExecutor.CardId;
using D = WindBot.Game.AI.Decks.DogmatikaExecutor.CardId;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotSwordsoulRuleTests
{
    [Theory]
    [InlineData(true, S.SwordsoulOfTaia)]
    [InlineData(false, S.TenyiSpirit_Vishuda)]
    public void LongyuanDiscardsTaiaOnlyWithSummitAvailable(bool hasSummit, int expected)
    {
        using var match = new WindBotTestMatch(null);
        var duel = match.Legacy.Duel;
        var ai = match.Legacy.AI;
        var bot = new SwordsoulExecutor(ai, duel);
        duel.Turn = 1;
        duel.Player = 0;
        var hand = duel.Fields[0].Hand;
        var longyuan = new ClientCard(S.SwordsoulStrategistLongyuan, CardLocation.Hand, 0);
        hand.Add(longyuan);
        hand.Add(new ClientCard(S.TenyiSpirit_Ashuna, CardLocation.Hand, 1));
        hand.Add(new ClientCard(S.SwordsoulOfTaia, CardLocation.Hand, 2));
        hand.Add(new ClientCard(S.TenyiSpirit_Vishuda, CardLocation.Hand, 3));
        if (hasSummit) hand.Add(new ClientCard(S.SwordsoulSacredSummit, CardLocation.Hand, 4));
        bot.SetCard(ExecutorType.Activate, longyuan, 0);
        Assert.True(bot.SwordsoulStrategistLongyuanActivate());
        Assert.Equal(expected, Assert.Single(ai.OnSelectCard(hand.Skip(1).ToList(), 1, 1, HintMsg.Discard, false)).Id);
    }

    [Fact]
    public void ChixiaoBanishesBlackoutToProvideLongyuansMissingToken()
    {
        using var match = new WindBotTestMatch(null);
        var duel = match.Legacy.Duel;
        var ai = match.Legacy.AI;
        var bot = new SwordsoulExecutor(ai, duel);
        duel.Fields[0].SetInitialDeck([TestNamedCard(S.SwordsoulOfMoYe), TestNamedCard(S.SwordsoulBlackout)]);
        duel.Fields[0].MonsterZone[0] = new(S.SwordsoulStrategistLongyuan, CardLocation.MonsterZone, 0);
        bot.SetCard(ExecutorType.Activate, new(S.SwordsoulGrandmaster_Chixiao, CardLocation.MonsterZone, 1), 0);
        Assert.True(bot.SwordsoulGrandmaster_ChixiaoActivate());
        var blackout = new ClientCard(S.SwordsoulBlackout, CardLocation.Deck, 1);
        Assert.Same(blackout, Assert.Single(ai.OnSelectCard(
            [new(S.SwordsoulOfMoYe, CardLocation.Deck, 0), blackout], 1, 1, HintMsg.AddToHand, false)));
        Assert.Equal(1, ai.OnSelectOption([123, 456]));
    }

    [Theory]
    [InlineData(99, 123456)]
    [InlineData(123471, 123471)]
    public void CrossoutKeepsThePrintedCodeExceptForAlternateArt(int alias, int expected)
    {
        using var match = new WindBotTestMatch(null);
        var duel = match.Legacy.Duel;
        var ai = match.Legacy.AI;
        var bot = new SwordsoulExecutor(ai, duel);
        var enemy = new ClientCard(123456, CardLocation.MonsterZone, 0) { Controller = 1 };
        using var reader = new BinaryReader(new MemoryStream([.. Code((int)Query.Alias), .. Code(alias)]));
        enemy.Update(reader, duel);
        duel.CurrentChain = [enemy];
        duel.CurrentChainInfo = [new ChainInfo(enemy)];
        duel.LastChainPlayer = 1;
        duel.Fields[0].SetInitialDeck([TestNamedCard(expected)]);
        bot.SetCard(ExecutorType.Activate, new(S.CrossoutDesignator, CardLocation.SpellZone, 0), 0);
        Assert.True(bot.CrossoutDesignatorActivate());
        Assert.Equal(expected, ai.OnAnnounceCard([]));
        Assert.Equal(1, bot.CheckCalledbytheGrave(expected));
        bot.OnChainEnd();
        Assert.Equal(0, bot.CheckCalledbytheGrave(expected));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ImpermanenceRequiresAConfirmedColumnAndChecksTheRequestedSpell(bool dogmatika, bool resolved)
    {
        using var match = new WindBotTestMatch(null);
        var duel = match.Legacy.Duel;
        var ai = match.Legacy.AI;
        DefaultExecutor bot = dogmatika ? new DogmatikaExecutor(ai, duel) : new SwordsoulExecutor(ai, duel);
        var trap = new ClientCard(10045474, CardLocation.SpellZone, 1) { Controller = 1 };
        duel.Fields[1].SpellZone[1] = trap;
        var spell = new ClientCard(Source, CardLocation.SpellZone, 3);
        using var reader = new BinaryReader(new MemoryStream([.. Code((int)Query.Type), .. Code((int)CardType.Spell)]));
        spell.Update(reader, duel);
        duel.Fields[0].SpellZone[3] = spell;
        bot.SetCard(ExecutorType.Activate, new(Target, CardLocation.SpellZone, 0), 0);
        bool Blocked() => bot is DogmatikaExecutor d ? d.CheckSpellWillBeNegate(target: spell)
            : ((SwordsoulExecutor)bot).CheckSpellWillBeNegate(target: spell);

        bot.OnChaining(1, trap);
        duel.CurrentChain = [trap];
        duel.CurrentChainInfo = [new ChainInfo(trap)];
        duel.SolvingChainIndex = 1;
        Assert.False(Blocked());
        if (resolved) bot.OnHintZone(1, 0x200);
        else duel.NegatedChainIndexList.Add(1);
        bot.OnChainSolved(1);
        bot.OnChainEnd();
        Assert.Equal(resolved, Blocked());
        bot.OnNewTurn();
        Assert.False(Blocked());
    }

    [Theory]
    [InlineData(false, D.DogmatikaPunishment)]
    [InlineData(true, D.DogmatikaMatrix)]
    public void EcclesiaPrioritizesMatrixWhenItCanSearchTwice(bool opposingMonster, int expected)
    {
        using var match = new WindBotTestMatch(null);
        var duel = match.Legacy.Duel;
        var ai = match.Legacy.AI;
        var bot = new DogmatikaExecutor(ai, duel);
        duel.Player = 0;
        duel.Phase = DuelPhase.Main1;
        duel.Fields[0].SetInitialDeck([TestNamedCard(D.DogmatikaMatrix), TestNamedCard(D.DogmatikaPunishment),
            TestNamedCard(D.DogmatikaAlbaZoa)]);
        if (opposingMonster)
            duel.Fields[1].MonsterZone[0] = new(Other, CardLocation.MonsterZone, 0) { Controller = 1 };
        bot.SetCard(ExecutorType.Activate, new(D.DogmatikaEcclesia, CardLocation.MonsterZone, 0), 0);
        Assert.True(bot.DogmatikaEcclesiaActivate());
        Assert.Equal(expected, Assert.Single(ai.OnSelectCard(
            [new(D.DogmatikaMatrix, CardLocation.Deck, 0), new(D.DogmatikaPunishment, CardLocation.Deck, 1)],
            1, 1, HintMsg.AddToHand, false)).Id);
    }

    [Fact]
    public void MatrixDiscardsFromTheOfferedExtraDeckOnlyDuringTheCurrentChain()
    {
        using var match = new WindBotTestMatch(null);
        var duel = match.Legacy.Duel;
        var bot = new DogmatikaExecutor(match.Legacy.AI, duel);
        bot.SetCard(ExecutorType.Activate, new(D.DogmatikaMatrix, CardLocation.SpellZone, 0, (int)CardPosition.FaceUpAttack), 0);
        var dusk = new ClientCard(D.GranguignolTheDuskDragon, CardLocation.Extra, 0);
        var omega = new ClientCard(D.PSYFramelordOmega, CardLocation.Extra, 1);
        Assert.True(bot.DogmatikaMatrixActivate());
        Assert.Same(omega, Assert.Single(bot.OnSelectCard([dusk, omega], 1, 1, HintMsg.ToGrave, false)));
        bot.OnChainEnd();
        Assert.Null(bot.OnSelectCard([dusk, omega], 1, 1, HintMsg.ToGrave, false));
    }

    [Fact]
    public void ExosisterPaxSearchesMarthaWithElisStillInDeck()
    {
        const int pax = 77913594, martha = 37343995, elis = 16474916;
        using var match = new WindBotTestMatch(null, executor: "Exosister", deck: new("test", [pax, elis, martha], [], [], []));
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match, pax));
        MoveFromHand(match, pax, 0, CardLocation.SpellZone, 0);
        Activate(match, pax);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Search(match, elis, martha));
        Assert.Equal(Code(0), match.Ask([(byte)GameMessage.SelectYesNo, 0, .. Code(pax * 16 + 1)]));
    }

    [Theory]
    [InlineData(9, 0)]
    [InlineData(10, 1)]
    public void ExosisterPotKeepsTheLastSixExtraDeckCards(int extraCount, int expected)
    {
        const int pot = 84211599;
        using var match = new WindBotTestMatch(null, executor: "Exosister",
            deck: new("test", [pot], [.. Enumerable.Range(93000, extraCount)], [], []));
        Assert.Equal(Code(expected), match.Ask([(byte)GameMessage.SelectOption, 0, 2, .. Code(pot * 16), .. Code(pot * 16 + 1)]));
    }

    [Fact]
    public void WitchcraftConfirmsUpToTheOfferedMaximumInReverseOrder()
    {
        using var match = new WindBotTestMatch(null, executor: "Witchcraft",
            deck: new("test", [Source, Target, Other], [], [], []));
        match.Feed([(byte)GameMessage.Draw, 0, 3, .. Code(Source), .. Code(Target), .. Code(Other)]);
        match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(HintMsg.Confirm)]);
        byte[] response = match.Ask([(byte)GameMessage.SelectCard, 0, 0, 1, 2, 3,
            .. Code(Source), 0, (byte)CardLocation.Hand, 0, 0,
            .. Code(Target), 0, (byte)CardLocation.Hand, 1, 0,
            .. Code(Other), 0, (byte)CardLocation.Hand, 2, 0]);
        Assert.Equal(new byte[] { 2, 2, 1 }, response);
    }

    [Fact]
    public void ThunderDragonChaosSpaceSeparatesTheDiscardFromTheSearch()
    {
        const int chaos = 99266988, roar = 29596581, dark = 56713174, white = 99234526, lord = 5206415;
        using var match = new WindBotTestMatch(null, executor: "ThunderDragon",
            deck: new("test", [chaos, dark, roar, lord, white], [], [], []));
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match, chaos, dark, roar));
        MoveFromHand(match, chaos, 0, CardLocation.SpellZone, 0);
        Assert.Equal(1, Select(match, CardLocation.Hand, HintMsg.ToGrave, dark, roar));
        Activate(match, chaos);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Search(match, lord, white));
    }

    [Fact]
    public void KashtiraPlanetPrioritizesUnicornOverFenrir()
    {
        const int planet = 71832012, unicorn = 68304193, fenrir = 32909498;
        using var match = new WindBotTestMatch(null, executor: "Kashtira",
            deck: new("test", [planet, fenrir, unicorn], [], [], []));
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match, planet));
        MoveFromHand(match, planet, 0, CardLocation.SpellZone, 0);
        Activate(match, planet);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        match.Ask([(byte)GameMessage.SelectYesNo, 0, .. Code(planet * 16)]);
        Assert.Equal(1, Search(match, fenrir, unicorn));
    }

    [Fact]
    public void KashtiraAuroradonReturnsTheLastOptionIndexWithoutAPreselection()
    {
        const int auroradon = 44097050;
        using var match = new WindBotTestMatch(null, executor: "Kashtira");
        Assert.Equal(Code(1), match.Ask([(byte)GameMessage.SelectOption, 0, 2,
            .. Code(auroradon * 16 + 1), .. Code(auroradon * 16 + 3)]));
    }
}
