using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using ClientCard = WindBot.Game.ClientCard;
using A = WindBot.Game.AI.Decks.AlbazExecutor.CardId;
using E = WindBot.Game.AI.Decks.ElfnoteExecutor.CardId;
using P = WindBot.Game.AI.Decks.PumpkingExecutor.CardId;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotDeckSelectionTests
{
    // 直接使用协议客户端持有的决斗视角。每个用例创建独立的执行器与对局。
    private sealed class Match : IDisposable
    {
        private readonly WindBotTestMatch _match = new(null);
        public GameAI AI => _match.Legacy.AI;
        public WindBot.Game.Duel Duel => _match.Legacy.Duel;
        public ClientField Field => Duel.Fields[0];

        public Match()
        {
            Duel.Player = 0;
            Duel.Turn = 1;
            Duel.Phase = DuelPhase.Main1;
        }

        public void Resolve(int code, int player = 0)
        {
            var card = new ClientCard(code, CardLocation.SpellZone, 0) { Controller = player };
            Duel.CurrentChain = [card];
            Duel.CurrentChainInfo = [new ChainInfo(card)];
            Duel.SolvingChainIndex = 1;
        }

        public void End(Executor bot)
        {
            bot.OnChainEnd();
            Duel.CurrentChain.Clear();
            Duel.CurrentChainInfo.Clear();
            Duel.SolvingChainIndex = 0;
        }

        public void Dispose() => _match.Dispose();
    }

    private static ClientCard? Pick(Executor bot, int hint, params ClientCard[] cards)
    {
        var result = bot.OnSelectCard(cards, 1, 1, hint, false);
        return result == null ? null : Assert.Single(result);
    }

    [Theory]
    [InlineData(CardLocation.Hand, 1)]
    [InlineData(CardLocation.MonsterZone, 4)]
    [InlineData(CardLocation.Overlay, -1)]
    public void CardWithoutPositionKeepsTheSuppliedSequence(CardLocation location, int sequence)
    {
        var card = new ClientCard(Other, location, sequence);
        Assert.Equal(sequence, card.Sequence);
        Assert.Equal(0, card.Position);
    }

    [Theory]
    [InlineData(0, HintMsg.Discard, false)]
    [InlineData(HintMsg.ToGrave, HintMsg.Discard, false)]
    [InlineData(HintMsg.Target, 0, false)]
    [InlineData(0, 0, true)]
    public void PumpkingSetsCallBeforeDiscardingTheExactHandCopy(int interveningHint, int discardHint, bool refreshed)
    {
        using var match = new Match();
        var bot = new PumpkingExecutor(match.AI, match.Duel);
        var first = new ClientCard(P.PumpkingTheKingOfGraveGhosts, CardLocation.Hand, 0);
        var source = new ClientCard(first.Id, CardLocation.Hand, 1);
        match.Field.Hand.Add(first);
        match.Field.Hand.Add(source);
        match.Field.SetInitialDeck([TestNamedCard(P.CallOfTheHaunted), TestNamedCard(P.Hublot)]);
        bot.SetCard(ExecutorType.Activate, source, 0);
        Assert.Contains(bot.Executors, r => r.Type == ExecutorType.Activate && r.CardId == source.Id && r.Func());
        var call = new ClientCard(P.CallOfTheHaunted, CardLocation.Deck, 1);
        Assert.Same(call, Pick(bot, HintMsg.Set, new ClientCard(P.Hublot, CardLocation.Deck, 0), call));
        // 其他效果的送墓或手牌取对象询问不能提前消耗弃牌计划。
        if (interveningHint == HintMsg.ToGrave)
            _ = Pick(bot, interveningHint, new ClientCard(P.Hublot, CardLocation.Deck, 0));
        if (interveningHint == HintMsg.Target)
            _ = Pick(bot, interveningHint, first, source);
        // 卡片脚本在盖放后不一定再发弃牌提示。刷新候选后也要认出原来的那一张。
        var copy = refreshed ? new ClientCard(source.Id, CardLocation.Hand, source.Sequence) : source;
        Assert.Same(copy, Pick(bot, discardHint, first, copy));
    }

    [Fact]
    public void PumpkingPrioritizesHublotNoTributeOptionAtItsActualIndex()
    {
        using var match = new Match();
        var bot = new PumpkingExecutor(match.AI, match.Duel);
        match.Field.Hand.Add(new ClientCard(P.Hublot, CardLocation.Hand, 0));
        Assert.Equal(1, bot.OnSelectOption([123, bot.Util.GetStringId(P.Hublot, 0)]));
    }

    [Fact]
    public void PumpkingPrefersAnEnemyForAnUnrecognizedDestructionEffect()
    {
        using var match = new Match();
        var bot = new PumpkingExecutor(match.AI, match.Duel);
        match.Resolve(1001);
        var own = new ClientCard(P.Hublot, CardLocation.MonsterZone, 0);
        var enemy = new ClientCard(1002, CardLocation.MonsterZone, 1) { Controller = 1 };
        Assert.Same(enemy, Pick(bot, HintMsg.Destroy, own, enemy));
    }

    [Theory]
    [InlineData(false, 0x11, 1)]
    [InlineData(true, 0x11, 16)]
    [InlineData(true, 1, 1)]
    public void ElfnotePlacesPendulumAwayFromOpposingSetCard(bool faceDown, int available, int expected)
    {
        using var match = new Match();
        var bot = new ElfnoteExecutor(match.AI, match.Duel);
        if (faceDown)
            match.Duel.Fields[1].SpellZone[4] = new(0, CardLocation.SpellZone, 4, (int)CardPosition.FaceDownDefence);
        Assert.Equal(expected, bot.OnSelectPlace(E.WhitePendulum, 0, CardLocation.SpellZone, available));
    }

    [Fact]
    public void ElfnoteDistinguishesCopiesAndFieldSnapshots()
    {
        using var match = new Match();
        var bot = new ElfnoteExecutor(match.AI, match.Duel);
        var card = new ClientCard(E.ElvenotesRed, CardLocation.MonsterZone, 2, (int)CardPosition.FaceUpAttack);
        var snapshot = new ClientCard(card.Id, card.Location, 2, card.Position);
        Assert.True(bot.SameFieldCard(card, snapshot));
        snapshot.Controller = 1;
        Assert.False(bot.SameFieldCard(card, snapshot));
        Assert.False(bot.SameFieldCard(card, new ClientCard(card.Id, card.Location, 3, card.Position)));
        Assert.False(bot.SameFieldCard(null, null));
    }

    [Fact]
    public void ElfnoteYellowPlacesRedFieldAndHonorsQueuedSelections()
    {
        using var match = new Match();
        var bot = new ElfnoteExecutor(match.AI, match.Duel);
        match.Resolve(E.ElvenotesYellow);
        var green = new ClientCard(E.GreenField, CardLocation.Deck, 0);
        var red = new ClientCard(E.RedField, CardLocation.Deck, 1);
        Assert.Same(red, Pick(bot, HintMsg.ToField, green, red));
        match.AI.SelectCard(green);
        Assert.Null(Pick(bot, HintMsg.ToField, green, red));
    }

    [Fact]
    public void ElfnoteKeepsOnlyTheMissingColorForWindAcrossChains()
    {
        using var match = new Match();
        match.Duel.Player = 1;
        var bot = new ElfnoteExecutor(match.AI, match.Duel);
        match.Field.SetInitialDeck([TestNamedCard(E.ElvenotesYellow), TestNamedCard(E.ElvenotesWind)]);
        var wind = new ClientCard(E.ElvenotesWind, CardLocation.Deck, 0);
        var red = new ClientCard(E.ElvenotesRed, CardLocation.Grave, 0);
        var blue = new ClientCard(E.ElvenotesBlue, CardLocation.Hand, 0);
        var yellow = new ClientCard(E.ElvenotesYellow, CardLocation.Deck, 1);
        var other = new ClientCard(Other, CardLocation.Deck, 0);
        match.Resolve(E.White10);
        Assert.Equal([wind, red, blue], bot.SelectWhite10SpSummon([blue, red, wind], 1, 3));
        Assert.Equal(E.ElvenotesWind, bot.White10EnemyTurnCenterCardId());
        match.End(bot);

        // 十星的站位计划已经结束，风的新连锁仍要补齐缺少的黄色。
        Assert.Equal(0, bot.White10EnemyTurnCenterCardId());
        match.Resolve(E.ElvenotesWind);
        Assert.Same(yellow, Assert.Single(bot.SelectWindDeckSpSummon([other, yellow], 1, 1)));
        match.End(bot);
        bot.OnNewTurn();
        Assert.Same(other, Assert.Single(bot.SelectWindDeckSpSummon([other, yellow], 1, 1)));
    }

    [Theory]
    [InlineData("Albaz", A.BrandedFusion, CardLocation.SpellZone, HintMsg.FusionMaterial, A.BystialSaronir, A.FallenOfAlbaz)]
    [InlineData("Elfnote", E.ElvenotesYellow, CardLocation.MonsterZone, HintMsg.ToField, E.GreenField, E.RedField)]
    [InlineData("Pumpking", P.PumpkingTheKingOfGraveGhosts, CardLocation.Hand, HintMsg.Set, P.Hublot, P.CallOfTheHaunted)]
    public void DeckRulesAnswerTheResolvingLinkAfterAChainResponse(
        string executor, int source, CardLocation location, int hint, int other, int preferred)
    {
        using var match = new WindBotTestMatch(null, executor: executor,
            deck: new("test", [source, other, preferred], [], [], []));
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
        match.Feed([(byte)GameMessage.Draw, 0, 1, .. Code(source)]);
        if (location != CardLocation.Hand)
            MoveFromHand(match, source, 0, location, 0);
        Activate(match, source, trigger: location, location: location);
        Activate(match, Other, side: 1, link: 2);
        match.Feed([(byte)GameMessage.ChainSolving, 2]);
        match.Feed([(byte)GameMessage.ChainSolved, 2]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Search(match, other, preferred, hint));
        match.Feed([(byte)GameMessage.ChainSolved, 1]);
        match.Feed([(byte)GameMessage.ChainEnd]);
    }

    [Fact]
    public void AlbazPrefersMirrorjadeThenTakesTheStrongestEnemyMaterial()
    {
        using var match = new Match();
        var bot = new AlbazExecutor(match.AI, match.Duel);
        match.Resolve(A.FallenOfAlbaz);
        var mirrorjade = new ClientCard(A.MirrorjadeTheIcebladeDragon, CardLocation.Extra, 1);
        Assert.Same(mirrorjade, Pick(bot, HintMsg.SpSummon, new ClientCard(A.AlbaLenatusTheAbyssDragon, CardLocation.Extra, 0), mirrorjade));
        var weak = new ClientCard(1001, CardLocation.MonsterZone, 0) { Controller = 1 };
        var strong = new ClientCard(1002, CardLocation.MonsterZone, 1, (int)CardPosition.FaceUpAttack) { Controller = 1 };
        using var reader = new BinaryReader(new MemoryStream([.. Code((int)Query.Attack), .. Code(2500)]));
        strong.Update(reader, match.Duel);
        Assert.Same(strong, Pick(bot, HintMsg.FusionMaterial, weak, strong));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlbazStartsNewFusionWithFreshMaterialsEvenIfThePreviousChainWasInterrupted(bool newTurn)
    {
        using var match = new Match();
        var bot = new AlbazExecutor(match.AI, match.Duel);
        var deck = new ClientCard(A.FallenOfAlbaz, CardLocation.Deck, 0);
        var hand = new ClientCard(A.FallenOfAlbaz, CardLocation.Hand, 0);
        match.Resolve(A.BrandedFusion);
        Assert.Same(deck, Pick(bot, HintMsg.FusionMaterial, hand, deck));
        if (newTurn) bot.OnNewTurn();
        else match.End(bot);
        match.Resolve(A.BrandedFusion);
        Assert.Same(deck, Pick(bot, HintMsg.FusionMaterial, hand, deck));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CartesiaReturnsBothMaterialsWithoutChangingTheNextSelection(bool requireAlbaz)
    {
        using var match = new Match();
        var bot = new AlbazExecutor(match.AI, match.Duel);
        var albaz = new ClientCard(A.FallenOfAlbaz, CardLocation.Hand, 0);
        var other = new ClientCard(A.AlbionTheBrandedDragon, CardLocation.MonsterZone, 0);
        using var reader = new BinaryReader(new MemoryStream([.. Code((int)Query.Type), .. Code((int)(CardType.Monster | CardType.Fusion))]));
        other.Update(reader, match.Duel);
        var mirrorjade = new ClientCard(A.MirrorjadeTheIcebladeDragon, CardLocation.Extra, 0);
        bot.BlazingCartesiaTheVirtuousFusionCheck([mirrorjade], mirrorjade.Id, [other, albaz],
            requireAlbaz ? [albaz] : [], out var target, out var materials);
        Assert.Same(mirrorjade, target);
        Assert.Equal(2, materials.Count);
        Assert.Contains(albaz, materials);
        Assert.Contains(other, materials);
        match.Resolve(A.BrandedFusion);
        Assert.Same(albaz, Pick(bot, HintMsg.FusionMaterial, other, albaz));
    }

    [Fact]
    public void BrandedInRedTriesBothOrdersAndDoesNotReuseAPreviousPair()
    {
        using var match = new Match();
        var bot = new AlbazExecutor(match.AI, match.Duel);
        var albaz = new ClientCard(A.FallenOfAlbaz, CardLocation.Hand, 0);
        var other = new ClientCard(A.BystialSaronir, CardLocation.MonsterZone, 0);
        List<Func<ClientCard, bool>> checks = [c => c.Id == albaz.Id, c => c.Id == other.Id];
        var pair = bot.BrandedInRedUsing2SubFunc([other, albaz], [], checks, null);
        Assert.Equal([other, albaz], pair);
        Assert.Empty(bot.BrandedInRedUsing2SubFunc([albaz], [], checks, null));
        Assert.Empty(bot.BrandedInRedUsing2SubFunc([albaz, other], [], checks, _ => false));
        Assert.Equal([albaz, other], bot.BrandedInRedUsing2SubFunc([other], [albaz], checks, null));
        Assert.Empty(bot.BrandedInRedUsing2SubFunc([albaz, albaz], [], [_ => true, _ => true], null));
    }

    [Fact]
    public void LubellionInterruptedCostDoesNotTakeOverAnUnrelatedPromptNextTurn()
    {
        using var match = new Match();
        var bot = new AlbazExecutor(match.AI, match.Duel);
        match.Field.MonsterZone[0] = new(A.AlbionTheBrandedDragon, CardLocation.MonsterZone, 0);
        bot.SetCard(ExecutorType.SpSummon, new ClientCard(A.TheBystialLubellion, CardLocation.Grave, 0), 0);
        Assert.True(bot.TheBystialLubellionSpSummon());
        bot.OnNewTurn();
        Assert.Null(Pick(bot, HintMsg.Target, match.Field.MonsterZone[0]));
    }
}
