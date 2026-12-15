using WindBot;
using WindBot.Game;
using ClientCard = WindBot.Game.ClientCard;
using WindBot.Game.AI;
using Burn = WindBot.Game.AI.Decks.BurnExecutor.CardId;
using OldSchool = WindBot.Game.AI.Decks.OldSchoolExecutor.CardId;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotDeckRuleTests
{
    [Fact]
    public void EveryBuiltInDeckCanFallBackWhenOnlyEndPhaseIsLegal()
    {
        using var service = new WindBotService();
        var builtIns = service.GetAvailableDecks().Where(item => item.Kind == "csharp").ToList();
        Assert.NotEmpty(builtIns);
        Assert.All(builtIns, deck =>
        {
            using var match = new WindBotTestMatch(null, executor: deck.Name);
            match.Feed([(byte)GameMessage.NewTurn, 0]);
            match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
            var response = match.Ask([(byte)GameMessage.SelectIdleCmd, 0,
                0, 0, 0, 0, 0, 0, 0, 1, 0]);
            Assert.Equal((int)ClassicIdleCommand.EndPhase, BinaryPrimitives.ReadInt32LittleEndian(response));
        });
    }

    [Theory]
    [InlineData(2500, 6, ClassicIdleCommand.Activate)]
    [InlineData(2000, 6, ClassicIdleCommand.Summon)]
    [InlineData(2500, 8, ClassicIdleCommand.Summon)]
    public void OldSchoolNeedsASecondUsableSummon(int enemyLp, int level, ClassicIdleCommand expected)
    {
        int upper = level == 6 ? OldSchool.Frostosaurus : OldSchool.AncientGearGolem;
        int lower = OldSchool.AlexandriteDragon;
        int spell = OldSchool.DoubleSummon;
        using var match = new WindBotTestMatch(null, executor: "OldSchool",
            deck: new("test", [lower, upper, spell], [], [], []));
        StartMain(match, 8000, enemyLp);
        match.Feed([(byte)GameMessage.Draw, 0, 3, .. Code(lower), .. Code(upper), .. Code(spell)]);
        const byte hand = (byte)CardLocation.Hand;
        void Monster(byte slot, int stars, int attack) => match.Feed([(byte)GameMessage.UpdateCard, 0, hand, slot,
            .. Code(20), .. Code((int)(Query.Type | Query.Level | Query.Attack)),
            .. Code((int)CardType.Monster), .. Code(stars), .. Code(attack)]);
        Monster(0, 4, 2000);
        Monster(1, level, level == 6 ? 2600 : 3000);

        // 两条召唤手续共用同一手牌下标，不能当作两只可用的下级。
        Assert.Equal(Code((int)expected), match.Ask([(byte)GameMessage.SelectIdleCmd, 0, 2,
            .. Code(lower), 0, hand, 0, .. Code(lower), 0, hand, 0,
            0, 0, 0, 0, 1, .. Code(spell), 0, hand, 2, .. Code(0), 1, 1, 0]));
    }

    [Theory]
    [InlineData(500, false, false, false)]
    [InlineData(501, false, false, true)]
    [InlineData(1000, true, false, false)]
    [InlineData(1001, true, false, true)]
    [InlineData(1000, true, true, true)]
    public void BurnPreservesLifeWhenFireAndVisibleHandCostsWouldBeFatal(
        int life, bool chainEnergy, bool set, bool activate)
    {
        using var match = new WindBotTestMatch(null, executor: "Burn",
            deck: new("test", [Burn.TremendousFire, Burn.ChainEnergy], [], [], []));
        StartMain(match, life, 8000);
        if (chainEnergy)
            match.Feed([(byte)GameMessage.Move, .. Code(Burn.ChainEnergy), 0, 0, 0, 0, 1,
                (byte)CardLocation.SpellZone, 0, (byte)CardPosition.FaceUpAttack, .. Code(0)]);
        byte location = (byte)(set ? CardLocation.SpellZone : CardLocation.Hand);
        if (set)
            match.Feed([(byte)GameMessage.Move, .. Code(Burn.TremendousFire), 0, 0, 0, 0, 0, location, 0,
                (byte)CardPosition.FaceDownDefence, .. Code(0)]);
        else
            match.Feed([(byte)GameMessage.Draw, 0, 1, .. Code(Burn.TremendousFire)]);
        var reply = match.Ask([(byte)GameMessage.SelectIdleCmd, 0, 0, 0, 0, 0, 0, 1,
            .. Code(Burn.TremendousFire), 0, location, 0, .. Code(0), 0, 1, 0]);
        Assert.Equal(Code((int)(activate ? ClassicIdleCommand.Activate : ClassicIdleCommand.EndPhase)), reply);
    }

    [Theory]
    [InlineData(400, ClassicIdleCommand.Activate)]
    [InlineData(401, ClassicIdleCommand.EndPhase)]
    public void BurnCountsOneHiddenMonsterWithoutNeedingItsIdentity(int enemyLp, ClassicIdleCommand expected)
    {
        using var match = new WindBotTestMatch(null, executor: "Burn",
            deck: new("test", [Burn.TremendousFire, Burn.ThunderShort], [], [], []));
        StartMain(match, 400, enemyLp);
        match.Feed([(byte)GameMessage.Draw, 0, 2, .. Code(Burn.TremendousFire), .. Code(Burn.ThunderShort)]);
        match.Feed([(byte)GameMessage.Move, .. Code(0), 0, 0, 0, 0, 1,
            (byte)CardLocation.MonsterZone, 0, (byte)CardPosition.FaceDownDefence, .. Code(0)]);
        var reply = match.Ask([(byte)GameMessage.SelectIdleCmd, 0, 0, 0, 0, 0, 0, 2,
            .. Code(Burn.TremendousFire), 0, (byte)CardLocation.Hand, 0, .. Code(0),
            .. Code(Burn.ThunderShort), 0, (byte)CardLocation.Hand, 1, .. Code(0), 0, 1, 0]);
        int index = expected == ClassicIdleCommand.Activate ? 1 : 0;
        Assert.Equal(Code((index << 16) | (int)expected), reply);
    }

    private static void StartMain(WindBotTestMatch match, int life, int enemyLp)
    {
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
        match.Feed([(byte)GameMessage.LpUpdate, 0, .. Code(life)]);
        match.Feed([(byte)GameMessage.LpUpdate, 1, .. Code(enemyLp)]);
    }

    private sealed class Probe(GameAI ai) : Executor(ai, ai.Duel)
    {
        public List<(int Code, int Description, int Timing)> Checks { get; } = [];
        public bool Accept { get; set; } = true;
        public bool HasCard => Card != null;
        public int Description => ActivateDescription;

        public override bool OnPreActivate(ClientCard card)
        {
            Checks.Add((card.Id, ActivateDescription, CurrentTiming));
            return Accept;
        }

        public override bool OnSelectMonsterSummonOrSet(ClientCard card) => true;
    }

    private static GameAI CreateAI(WindBotTestMatch match)
    {
        var ai = new GameAI(match.Legacy.AI.Game, match.Legacy.Duel);
        ai.Executor = new Probe(ai);
        return ai;
    }

    [Fact]
    public void CardAndActionFilterPrecedeCallbacksAndDuplicateEffectsKeepWireIndex()
    {
        using var match = new WindBotTestMatch(null);
        using var ai = CreateAI(match);
        var probe = (Probe)ai.Executor;
        var card = new ClientCard(1001, CardLocation.Hand, 0);
        var other = new ClientCard(1002, CardLocation.Hand, 1);
        probe.AddExecutor(ExecutorType.Summon, card.Id);
        probe.AddExecutor(ExecutorType.Activate, 1003);
        probe.AddExecutor(ExecutorType.Activate, card.Id, () => probe.Description == 8);
        probe.AddExecutor(ExecutorType.Activate, other.Id);
        var main = new MainPhase
        {
            ActivableCards = { other, card, card }, ActivableDescs = { 0, 7, 8 },
            ActivableIndexes = { 1, 4, 6 }, CanEndPhase = true
        };
        var choice = ai.OnSelectIdleCmd(main);
        Assert.Equal(MainPhaseAction.MainAction.Activate, choice.Action);
        Assert.Equal(6, choice.Index);
        Assert.Equal([(1001, 7, -1), (1001, 8, -1)], probe.Checks);

        probe.Checks.Clear();
        var battle = ai.OnSelectBattleCmd(new BattlePhase
        {
            ActivableCards = { other, card }, ActivableDescs = { 1, 8 }, ActivableIndexes = { 2, 5 }
        });
        Assert.Equal(BattlePhaseAction.BattleAction.Activate, battle.Action);
        Assert.Equal(5, battle.Index);
        Assert.Equal([(1001, 8, -1)], probe.Checks);
    }

    [Fact]
    public void ChainAndOptionalEffectsShareTurnLimitButRejectedCallbacksAreFree()
    {
        using var match = new WindBotTestMatch(null);
        using var ai = CreateAI(match);
        var probe = (Probe)ai.Executor;
        var card = new ClientCard(1001, CardLocation.Hand, 0);
        probe.AddExecutor(ExecutorType.Activate, 1002);
        probe.AddExecutor(ExecutorType.Activate, card.Id, () => probe.Description == 7);
        probe.Accept = false;
        Assert.Equal(-1, ai.OnSelectChain([card], [7], [false], 123));
        Assert.Equal([(1001, 7, 123)], probe.Checks);
        probe.Accept = true;
        Assert.False(ai.OnSelectEffectYn(card, 6));
        for (int i = 0; i < 9; i++)
            Assert.True(ai.OnSelectEffectYn(card, 7));
        Assert.Equal(-1, ai.OnSelectChain([card], [7], [false]));
        Assert.Equal(0, ai.OnSelectChain([card], [7], [true]));
        Assert.Equal(11, probe.Checks.Count);
        ai.OnNewTurn();
        Assert.Equal(0, ai.OnSelectChain([card], [7], [false]));
    }

    [Fact]
    public void PhaseRulesHaveNoStaleCardAndSummonOrSetUsesSetIndex()
    {
        using var match = new WindBotTestMatch(null);
        using var ai = CreateAI(match);
        var probe = (Probe)ai.Executor;
        var card = new ClientCard(1001, CardLocation.Hand, 0);
        card.ActionIndex[(int)MainPhaseAction.MainAction.SetMonster] = 4;
        probe.AddExecutor(ExecutorType.SummonOrSet, card.Id);
        probe.AddExecutor(ExecutorType.GoToBattlePhase, () => !probe.HasCard);
        probe.AddExecutor(ExecutorType.GoToEndPhase);
        var main = new MainPhase { SummonableCards = { card }, MonsterSetableCards = { card }, CanBattlePhase = true, CanEndPhase = true };
        var action = ai.OnSelectIdleCmd(main);
        Assert.Equal(MainPhaseAction.MainAction.SetMonster, action.Action);
        Assert.Equal(4, action.Index);
        main.SummonableCards.Clear();
        Assert.Equal(MainPhaseAction.MainAction.ToBattlePhase, ai.OnSelectIdleCmd(main).Action);
        Assert.Equal(BattlePhaseAction.BattleAction.ToEndPhase, ai.OnSelectBattleCmd(new BattlePhase { CanEndPhase = true }).Action);
    }
}
