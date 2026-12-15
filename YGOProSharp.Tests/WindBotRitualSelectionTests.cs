using ClientCard = WindBot.Game.ClientCard;
using M = WindBot.Game.AI.Decks.MalissOCGExecutor.CardId;
using N = WindBot.Game.AI.Decks.NekoExecutor.CardId;
using T = WindBot.Game.AI.Decks.TimeThiefExecutor;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotRitualSelectionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FallenPaysTheSameExtraDeckCostDuringActivationAndResolution(bool resolving)
    {
        const int fallen = 30271097, titaniklad = 41373230, albion = 87746184;
        using var match = new WindBotTestMatch(null, executor: "ChaosRitual",
            deck: new("test", [fallen], [titaniklad, albion], [], []));
        Activate(match, fallen);
        if (resolving) match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Select(match, CardLocation.Extra, HintMsg.ToGrave, titaniklad, albion));
    }

    [Fact]
    public void RitualSelectsTheSingleGraveSubstituteBeforeOtherMaterials()
    {
        const int ritual = 33599853, griffoh = 97462632, celticMystic = 50073633;
        using var match = new WindBotTestMatch(null, executor: "ChaosRitual",
            deck: new("test", [ritual, celticMystic, griffoh], [], [], []));
        Activate(match, ritual);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Select(match, CardLocation.Grave, HintMsg.Release, celticMystic, griffoh));
    }

    [Fact]
    public void TritoTargetsTheOpposingBackRowDuringFlipResolution()
    {
        const int trito = 44716748;
        using var match = new WindBotTestMatch(null, executor: "Enneacraft",
            deck: new("test", [trito, Source, Target], [], [], []));
        Activate(match, trito, trigger: CardLocation.MonsterZone, location: CardLocation.MonsterZone);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(HintMsg.Target)]);
        var choice = match.Ask([(byte)GameMessage.SelectCard, 0, 0, 1, 1, 2,
            .. Code(Source), 0, (byte)CardLocation.SpellZone, 0, 0,
            .. Code(Target), 1, (byte)CardLocation.SpellZone, 0, 0]);
        Assert.Equal(new byte[] { 1, 1 }, choice);
    }

    [Fact]
    public void ZefraOpensWithDarkwurmButSummonsDeskbotWithAnEmptyBoard()
    {
        const int darkwurm = 69610326, deskbot = 94693857, jet = 9742784;
        using var match = new WindBotTestMatch(null, executor: "Zefra",
            deck: new("test", [darkwurm, deskbot, jet], [], [], []));
        Assert.Equal(1, Search(match, jet, darkwurm, HintMsg.ToGrave));
        Assert.Equal(1, Search(match, jet, deskbot, HintMsg.SpSummon));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Chaos408SanganAdaptsToTheTurnPlayer(byte player, int expected)
    {
        const int sangan = 26202165, warrior = 7572887, marshmallon = 31305911;
        using var match = new WindBotTestMatch(null, executor: "Chaos408",
            deck: new("test", [sangan, warrior, marshmallon], [], [], []));
        match.Feed([(byte)GameMessage.NewTurn, player]);
        Activate(match, sangan, trigger: CardLocation.Grave, location: CardLocation.Grave);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(expected, Search(match, warrior, marshmallon));
    }

    [Fact]
    public void WhiteRabbitSkipsATrapAlreadyActivatedThisTurn()
    {
        using var match = new WindBotTestMatch(null);
        var duel = match.Legacy.Duel;
        var bot = new MalissOCGExecutor(match.Legacy.AI, duel);
        var rabbit = new ClientCard(M.Maliss_White_Rabbit, CardLocation.MonsterZone, 0);
        duel.CurrentChain = [rabbit];
        duel.CurrentChainInfo = [new WindBot.Game.ChainInfo(rabbit)];
        duel.SolvingChainIndex = 1;
        var tb = new ClientCard(M.Maliss_TB_11, CardLocation.Deck, 0);
        var gwc = new ClientCard(M.Maliss_GWC_06, CardLocation.Deck, 1);
        var mtp = new ClientCard(M.Maliss_MTP_07, CardLocation.Deck, 2);

        ClientCard Choose() => Assert.Single(bot.OnSelectCard([mtp, gwc, tb], 1, 1, HintMsg.Set, false));
        Assert.Same(tb, Choose());
        bot.Count.AddCard(tb.Id);
        Assert.Same(gwc, Choose());
        bot.Count.AddCard(gwc.Id);
        Assert.Same(mtp, Choose());
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void NekoCakePrefersTheQuickPlayOnlyWhenMissing(bool alreadyInHand, int expected)
    {
        using var match = new WindBotTestMatch(null, executor: "Neko",
            deck: new("test", [N.Neko_Cake, N.Neko_Quick, N.Neko_Quick, N.Neko_Field_II], [], [], []));
        if (alreadyInHand)
            match.Feed([(byte)GameMessage.Draw, 0, 1, .. Code(N.Neko_Quick)]);
        Activate(match, N.Neko_Cake, trigger: CardLocation.MonsterZone, location: CardLocation.MonsterZone);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(expected, Search(match, N.Neko_Field_II, N.Neko_Quick));
    }

    [Fact]
    public void RegulatorSummonsTwoDifferentNamesAndKeepsTheFirstCopy()
    {
        const int regulator = T.Monsters.TimeThiefRegulator, winder = T.Monsters.TimeThiefWinder;
        const int ship = T.Monsters.TimeThiefBezelShip, chrono = T.Monsters.TimeThiefCronocorder;
        using var match = new WindBotTestMatch(null, executor: "TimeThief",
            deck: new("test", [regulator, chrono, winder, winder, ship], [], [], []));
        Activate(match, regulator, trigger: CardLocation.MonsterZone, location: CardLocation.MonsterZone);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(HintMsg.SpSummon)]);
        var choice = match.Ask([(byte)GameMessage.SelectCard, 0, 0, 2, 2, 4,
            .. Code(chrono), 0, (byte)CardLocation.Deck, 0, 0,
            .. Code(winder), 0, (byte)CardLocation.Deck, 1, 0,
            .. Code(winder), 0, (byte)CardLocation.Deck, 2, 0,
            .. Code(ship), 0, (byte)CardLocation.Deck, 3, 0]);
        Assert.Equal(new byte[] { 2, 1, 3 }, choice);
    }

    [Fact]
    public void TimeThiefChecksOnlyActiveImperialOrder()
    {
        using var match = new WindBotTestMatch(null);
        var duel = match.Legacy.Duel;
        var bot = new TimeThiefExecutor(match.Legacy.AI, duel);
        var spell = new ClientCard(T.Spells.PotofExtravagance, CardLocation.Hand, 0);
        using var reader = new BinaryReader(new MemoryStream([.. Code((int)Query.Type), .. Code((int)CardType.Spell)]));
        spell.Update(reader, duel);
        var order = new ClientCard(T.CardId.ImperialOrder, CardLocation.SpellZone, 1,
            (int)CardPosition.FaceDownDefence)
        { Controller = 1 };
        duel.Fields[1].SpellZone[1] = order;
        Assert.False(bot.SpellNegatable(target: spell));
        order.Position = (int)CardPosition.FaceUpAttack;
        Assert.True(bot.SpellNegatable(target: spell));
    }
}
