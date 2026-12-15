using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using ClientCard = WindBot.Game.ClientCard;
using L = WindBot.Game.AI.Decks.LabrynthExecutor.CardId;
using M = WindBot.Game.AI.Decks.MalissExecutor.CardId;
using R = WindBot.Game.AI.Decks.RyzealExecutor.CardId;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotDeckResolutionTests
{
    private const int Impermanence = 10045474;

    private sealed class Match : IDisposable
    {
        private readonly WindBotTestMatch _match = new(null);
        public GameAI AI => _match.Legacy.AI;
        public WindBot.Game.Duel Duel => _match.Legacy.Duel;
        public ClientField Bot => Duel.Fields[0];

        public Match()
        {
            Duel.Player = 0;
            Duel.Turn = 1;
            Duel.Phase = DuelPhase.Main1;
        }

        public DefaultExecutor Create(string deck) => deck switch
        {
            "Labrynth" => new LabrynthExecutor(AI, Duel),
            "Maliss" => new MalissExecutor(AI, Duel),
            "Ryzeal" => new RyzealExecutor(AI, Duel),
            _ => throw new ArgumentOutOfRangeException(nameof(deck))
        };

        public void Resolve(ClientCard card)
        {
            Duel.CurrentChain = [card];
            Duel.CurrentChainInfo = [new ChainInfo(card)];
            Duel.SolvingChainIndex = 1;
        }

        public void Dispose() => _match.Dispose();
    }

    private static bool IsBlocked(DefaultExecutor bot, ClientCard? target = null) => bot switch
    {
        LabrynthExecutor l => l.CheckSpellWillBeNegate(target: target),
        MalissExecutor m => m.CheckSpellWillBeNegate(target: target),
        RyzealExecutor r => r.CheckSpellWillBeNegate(target: target),
        _ => throw new ArgumentOutOfRangeException(nameof(bot))
    };

    private static ClientCard BackRow(Match match, int code, int sequence, CardType type = CardType.Spell)
    {
        var card = new ClientCard(code, CardLocation.SpellZone, sequence, (int)CardPosition.FaceUpAttack);
        using var reader = new BinaryReader(new MemoryStream([.. Code((int)Query.Type), .. Code((int)type)]));
        card.Update(reader, match.Duel);
        match.Bot.SpellZone[sequence] = card;
        return card;
    }

    [Theory]
    [InlineData("Labrynth", 0)]
    [InlineData("Labrynth", 1)]
    [InlineData("Maliss", 0)]
    [InlineData("Maliss", 1)]
    [InlineData("Ryzeal", 0)]
    [InlineData("Ryzeal", 1)]
    public void ImpermanenceUsesTheResolvedColumnAndTheRequestedCard(string deck, int player)
    {
        using var match = new Match();
        var bot = match.Create(deck);
        // 列是否生效由结算时的 HINT_ZONE 决定。对手侧的区域位要镜像一次。
        var trap = new ClientCard(Impermanence, CardLocation.SpellZone, 1) { Controller = player };
        match.Duel.Fields[player].SpellZone[1] = trap;
        var safe = BackRow(match, Source, 2);
        bot.SetCard(ExecutorType.Activate, safe, 0);
        bot.OnChaining(player, trap);
        match.Resolve(trap);
        bot.OnHintZone(player, 0x200);
        bot.OnChainSolved(1);
        bot.OnChainEnd();
        var affected = BackRow(match, Target, player == 0 ? 1 : 3);
        Assert.True(IsBlocked(bot, affected));
        Assert.False(IsBlocked(bot, safe));
        bot.SetCard(ExecutorType.Activate, affected, 0);
        Assert.False(IsBlocked(bot, safe));
        bot.OnNewTurn();
        Assert.False(IsBlocked(bot, affected));
    }

    [Theory]
    [InlineData("Labrynth", true)]
    [InlineData("Labrynth", false)]
    [InlineData("Maliss", true)]
    [InlineData("Maliss", false)]
    [InlineData("Ryzeal", true)]
    [InlineData("Ryzeal", false)]
    public void NegatedOrHandActivatedImpermanenceDoesNotBlockAColumn(string deck, bool negated)
    {
        using var match = new Match();
        var bot = match.Create(deck);
        var trap = new ClientCard(Impermanence, CardLocation.SpellZone, 1) { Controller = 1 };
        match.Duel.Fields[1].SpellZone[1] = trap;
        if (!negated)
            bot.OnMove(trap, 1, (int)CardLocation.Hand, 1, (int)CardLocation.SpellZone);
        bot.OnChaining(1, trap);
        match.Resolve(trap);
        if (negated) match.Duel.NegatedChainIndexList.Add(1);
        bot.OnChainSolved(1);
        bot.OnChainEnd();
        bot.SetCard(ExecutorType.Activate, BackRow(match, Source, 3), 0);
        Assert.False(IsBlocked(bot));
    }

    [Theory]
    [InlineData("Labrynth", CardType.Spell, 61740673)]
    [InlineData("Labrynth", CardType.Trap, 51452091)]
    [InlineData("Maliss", CardType.Spell, 61740673)]
    [InlineData("Maliss", CardType.Trap, 51452091)]
    [InlineData("Ryzeal", CardType.Spell, 61740673)]
    [InlineData("Ryzeal", CardType.Trap, 51452091)]
    public void ASetContinuousTrapDoesNotNegateOurCards(string deck, CardType type, int trapId)
    {
        using var match = new Match();
        var bot = match.Create(deck);
        var target = BackRow(match, Source, 2, type);
        var trap = BackRow(match, trapId, 1, CardType.Trap | CardType.Continuous);
        trap.Position = (int)CardPosition.FaceDownDefence;
        Assert.False(IsBlocked(bot, target));
        trap.Position = (int)CardPosition.FaceUpAttack;
        Assert.True(IsBlocked(bot, target));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LabrynthChecksTheMonsterBeingSummonedIndependentlyOfTheCurrentTrap(bool cachedTrap)
    {
        using var match = new Match();
        var bot = new LabrynthExecutor(match.AI, match.Duel);
        if (cachedTrap)
            bot.SetCard(ExecutorType.Activate, BackRow(match, L.WelcomeLabrynth, 0, CardType.Trap), 0);
        match.Duel.Fields[1].SpellZone[0] = new(L.SkillDrain, CardLocation.SpellZone, 0,
            (int)CardPosition.FaceUpAttack) { Controller = 1 };
        Assert.True(bot.CheckWhetherNegated(true, true, CardType.Monster));
        match.Duel.Fields[1].SpellZone[0].Position = (int)CardPosition.FaceDownDefence;
        Assert.False(bot.CheckWhetherNegated(true, true, CardType.Monster));
    }

    [Fact]
    public void BigWelcomeCanResolveWithoutACachedActionCard()
    {
        using var match = new Match();
        var bot = new LabrynthExecutor(match.AI, match.Duel);
        match.Bot.MonsterZone[2] = new(L.AriasTheLabrynthButler, CardLocation.MonsterZone, 2);
        match.Resolve(new ClientCard(L.BigWelcomeLabrynth, CardLocation.SpellZone, 1));
        var lovely = new ClientCard(L.LovelyLabrynthOfTheSilverCastle, CardLocation.Deck, 0);
        var arianna = new ClientCard(L.AriannaTheLabrynthServant, CardLocation.Deck, 1);
        Assert.Same(lovely, Assert.Single(bot.OnSelectCard([arianna, lovely], 1, 1, HintMsg.SpSummon, false)));
    }

    [Fact]
    public void LabrynthPrefersTheGraveCopyAndUsesTheOfferedBarrierIndex()
    {
        using var match = new Match();
        var bot = new LabrynthExecutor(match.AI, match.Duel);
        var grave = new ClientCard(L.AriannaTheLabrynthServant, CardLocation.Grave, 0);
        var deck = new ClientCard(grave.Id, CardLocation.Deck, 1);
        var hand = new ClientCard(grave.Id, CardLocation.Hand, 0);
        Assert.Same(grave, bot.GetWelcomeOrBigWelcomeTarget([hand, deck, grave], grave.Id));
        Assert.Same(deck, bot.GetWelcomeOrBigWelcomeTarget([hand, deck], grave.Id));
        Assert.Equal(2, bot.OnSelectOption([HintMsg.FUSION, HintMsg.RITUAL, HintMsg.XYZ]));
    }

    [Theory]
    [InlineData(M.CyberseWicckid, 96, 32)]
    [InlineData(M.CyberseWicckid, 64, 64)]
    [InlineData(M.TranscodeTalker, 97, 32)]
    [InlineData(M.MalissQ_WhiteBinder, 31, 4)]
    [InlineData(M.MalissQ_WhiteBinder, 17, 1)]
    public void MalissRespectsTheZoneMaskAndKeepsLinkedZonesOpen(int id, int available, int expected)
    {
        using var match = new Match();
        var bot = new MalissExecutor(match.AI, match.Duel);
        Assert.Equal(expected, bot.OnSelectPlace(id, 0, CardLocation.MonsterZone, available));
        Assert.Equal(0, bot.OnSelectPlace(id, 1, CardLocation.MonsterZone, available));
        Assert.Equal(0, bot.OnSelectPlace(id, 0, CardLocation.SpellZone, available));
    }

    [Fact]
    public void MalissWhiteBinderSetsTheDeckCopyOfGwc06()
    {
        using var match = new Match();
        var bot = new MalissExecutor(match.AI, match.Duel);
        match.Resolve(new ClientCard(M.MalissQ_WhiteBinder, CardLocation.MonsterZone, 5));
        var deck = new ClientCard(M.MalissC_GWC06, CardLocation.Deck, 0);
        var grave = new ClientCard(deck.Id, CardLocation.Grave, 0);
        var other = new ClientCard(M.MalissC_MTP07, CardLocation.Deck, 1);
        Assert.Same(deck, Assert.Single(bot.OnSelectCard([grave, other, deck], 1, 1, HintMsg.Set, false)));
    }

    [Theory]
    [InlineData(R.RyzealDuodrive, HintMsg.AddToHand, R.RyzealPlugIn, R.RyzealCross)]
    [InlineData(R.IceRyzeal, HintMsg.SpSummon, R.ExRyzeal, R.ThodeRyzeal)]
    [InlineData(R.ThodeRyzeal, HintMsg.AddToHand, R.ExRyzeal, R.IceRyzeal)]
    public void RyzealUsesTheResolvingMonsterAndHint(int code, int hint, int other, int preferred)
    {
        using var match = new Match();
        var bot = new RyzealExecutor(match.AI, match.Duel);
        bot.OnNewTurn();
        match.Resolve(new ClientCard(code, CardLocation.MonsterZone, 0));
        var first = new ClientCard(other, CardLocation.Deck, 0);
        var second = new ClientCard(preferred, CardLocation.Deck, 1);
        Assert.Same(second, Assert.Single(bot.OnSelectCard([first, second], 1, 1, hint, false)));
    }

    [Fact]
    public void RyzealUsesDuplicateHandCardsOnlyAfterItsPriorityCosts()
    {
        using var match = new Match();
        var bot = new RyzealExecutor(match.AI, match.Duel);
        match.Resolve(new ClientCard(Other, CardLocation.SpellZone, 0) { Controller = 1 });
        var first = new ClientCard(R.ExRyzeal, CardLocation.Hand, 0);
        var second = new ClientCard(R.ExRyzeal, CardLocation.Hand, 1);
        var tachyon = new ClientCard(R.SeventhTachyon, CardLocation.Hand, 2);
        match.Bot.Hand.Add(first);
        match.Bot.Hand.Add(second);
        match.Bot.Hand.Add(tachyon);
        var result = bot.OnSelectCard([first, second, tachyon], 2, 2, HintMsg.Discard, false);
        Assert.Equal(2, result.Count);
        Assert.Same(tachyon, result[0]);
        Assert.Contains(result[1], new[] { first, second });
    }

    [Theory]
    [InlineData(20508881)] // Vision
    [InlineData(67115133)] // Chant
    public void RadiantOptionsKeepTurnUsageAcrossChainsAndResetOnTheNextTurn(int code)
    {
        using var match = new WindBotTestMatch(null, executor: "RadiantTyphoon",
            deck: new("test", [code, Other], [], [], []));
        byte[] options = [(byte)GameMessage.SelectOption, 0, 2, .. Code(code * 16 + 3), .. Code(code * 16 + 2)];
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
        Assert.Equal(Code(1), match.Ask(options));
        match.Feed([(byte)GameMessage.ChainEnd]);
        Assert.Equal(Code(0), match.Ask(options));
        match.Feed([(byte)GameMessage.NewTurn, 1]);
        Assert.Equal(Code(1), match.Ask(options));
    }

    [Theory]
    [InlineData("Maliss", 99, 123456)]
    [InlineData("Ryzeal", 99, 123456)]
    [InlineData("Maliss", 123471, 123471)]
    [InlineData("Ryzeal", 123471, 123471)]
    public void CrossoutConvertsOnlyAlternateArtAliases(string deck, int alias, int expected)
    {
        using var match = new Match();
        var bot = match.Create(deck);
        const int original = 123456;
        var enemy = new ClientCard(original, CardLocation.MonsterZone, 0) { Controller = 1 };
        using var reader = new BinaryReader(new MemoryStream([.. Code((int)Query.Alias), .. Code(alias)]));
        enemy.Update(reader, match.Duel);
        match.Duel.CurrentChain = [enemy];
        match.Duel.CurrentChainInfo = [new ChainInfo(enemy)];
        match.Duel.LastChainPlayer = 1;
        match.Bot.SetInitialDeck([TestNamedCard(expected)]);
        bot.SetCard(ExecutorType.Activate, BackRow(match, 65681983, 2), 0);
        bool activated = bot switch
        {
            MalissExecutor m => m.CrossoutDesignatorActivate(),
            RyzealExecutor r => r.CrossoutDesignatorActivate(),
            _ => throw new InvalidOperationException()
        };
        Assert.True(activated);
        Assert.Equal(expected, match.AI.OnAnnounceCard([]));
    }

    [Theory]
    [InlineData(0x63, 0x20)]
    [InlineData(0x78, 0x40)]
    [InlineData(0x71, 0x20)]
    public void AlliedChoosesTheFreeSideOfACentralFirewall(int mask, int expected)
    {
        using var match = new Match();
        var bot = new MalissExecutor(match.AI, match.Duel);
        match.Bot.MonsterZone[2] = new(M.FirewallDragon, CardLocation.MonsterZone, 2, (int)CardPosition.FaceUpAttack);
        Assert.Equal(expected, bot.OnSelectPlace(M.AlliedCodeTalkerIgnister, 0, CardLocation.MonsterZone, mask));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    public void RadiantChantSearchFollowsTheChosenEffectAfterAnOpponentResponse(int offset, byte expected)
    {
        const int chant = 67115133, dachs = 54143349, typhoon = 5318639;
        using var match = new WindBotTestMatch(null, executor: "RadiantTyphoon",
            deck: new("test", [chant, dachs, typhoon], [], [], []));
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
        match.Feed([(byte)GameMessage.Draw, 0, 1, .. Code(chant)]);
        MoveFromHand(match, chant, 0, CardLocation.SpellZone, 0);
        Activate(match, chant, trigger: CardLocation.SpellZone);
        Activate(match, Other, side: 1, link: 2);
        match.Feed([(byte)GameMessage.ChainSolving, 2]);
        match.Feed([(byte)GameMessage.ChainSolved, 2]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        // 仅提供一个可用效果，检验偏好不可用时记录的是实际所选分支。
        Assert.Equal(Code(0), match.Ask([(byte)GameMessage.SelectOption, 0, 1, .. Code(chant * 16 + offset)]));
        Assert.Equal(expected, Search(match, dachs, typhoon));
        match.Feed([(byte)GameMessage.ChainSolved, 1]);
        match.Feed([(byte)GameMessage.ChainEnd]);
    }
}
