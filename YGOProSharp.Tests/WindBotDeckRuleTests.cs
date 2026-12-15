using WindBot;
using WindBot.Game;
using ClientCard = WindBot.Game.ClientCard;
using WindBot.Game.AI;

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

    private sealed class Probe(GameAI ai) : DefaultExecutor(ai, ai.Duel)
    {
        public List<(int Code, int Description, int Timing)> Checks { get; } = [];
        public int CalledByTurns(int code) => GetCalledbytheGraveIdCount(code);
        public bool IsNegated(int code) => DefaultCheckWhetherCardIdIsNegated(code);
        public int Description => ActivateDescription;
        public ClientCard? PreferredAttacker { get; set; }
        public override ClientCard? OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders) =>
            PreferredAttacker;

        public override bool OnPreActivate(ClientCard card)
        {
            Checks.Add((card.Id, ActivateDescription, CurrentTiming));
            if (!IsNegated(card.Id))
                return true;
            AI.SelectMaterials(card);
            return false;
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
        ai.SelectCard(other);
        ai.SelectPosition(CardPosition.FaceUpDefence);
        probe.AddExecutor(ExecutorType.Activate, card.Id, () =>
        {
            if (probe.Description == 7)
            {
                // 不命中的效果既消费了旧预选，也登记了新预选。
                ai.GetSelectedCards();
                ai.GetSelectedPosition();
                ai.SelectCard(card);
                ai.SelectMaterials(other);
                ai.SelectOption(1);
                return false;
            }
            ai.SelectCard(card);
            ai.SelectNextCard(other.Id);
            ai.SelectThirdCard(CardLocation.Hand);
            return true;
        });
        probe.AddExecutor(ExecutorType.Activate, other.Id);

        // 有原罪之迪亚贝尔泽时，先试算同一张魔法是否值得盖放。
        ai.Duel.Fields[1].MonsterZone[0] = new ClientCard(53765052, CardLocation.MonsterZone, 0, (int)CardPosition.FaceUpAttack);
        using var query = new BinaryReader(new MemoryStream([
            .. WindBotEffectFrames.Code((int)Query.Type), .. WindBotEffectFrames.Code((int)CardType.Spell)]));
        card.Update(query, ai.Duel);
        ai.Duel.MainPhase = new MainPhase { SpellSetableCards = { card }, CanEndPhase = true };
        Assert.Equal(MainPhaseAction.MainAction.SetSpell, ai.OnSelectIdleCmd(ai.Duel.MainPhase).Action);
        Assert.Empty(probe.Checks);

        var main = new MainPhase
        {
            ActivableCards = { other, card, card }, ActivableDescs = { 0, 7, 8 },
            ActivableIndexes = { 1, 4, 6 }, CanEndPhase = true
        };
        var choice = ai.OnSelectIdleCmd(main);
        Assert.Equal(MainPhaseAction.MainAction.Activate, choice.Action);
        Assert.Equal(6, choice.Index);
        Assert.Equal([(1001, 7, -1), (1001, 8, -1)], probe.Checks);
        Assert.Equal(CardPosition.FaceUpDefence, ai.GetSelectedPosition());
        Assert.Equal(0, ai.OnSelectOption([123, 456]));
        Assert.Same(card, Assert.Single(ai.GetSelectedCards().Select([other, card], 0, 1)));
        Assert.Same(other, Assert.Single(ai.GetSelectedCards().Select([card, other], 0, 1)));
        Assert.Equal([card, other], ai.GetSelectedCards().Select([card, other], 0, 2));
        Assert.Same(other, Assert.Single(ai.GetSelectedCards().Select([card, other], 0, 1)));
        Assert.False(ai.HaveSelectedCards());

        // 偏好不强制补选。补足张数时跳过重复引用和已离开候选的卡，保留同名的另一张卡。
        var copy = new ClientCard(card.Id, CardLocation.Hand, 2);
        ClientCard[] pool = [card, copy, other];
        var preferred = probe.Util.SelectPreferredCards([card, card], pool, 2, 3);
        Assert.Equal([card], preferred);
        Assert.Equal([card, copy, other], probe.Util.CheckSelectCount(preferred, pool, 2, 3));
        Assert.Equal([other, card], new CardSelector(new[] { other.Id, card.Id }).Select(pool, 1, 2));
        Assert.Null(probe.Util.CheckSelectCount([card, copy], [card, card], 2, 2));
        VerifySelectionPreferences(ai, pool);

        probe.Checks.Clear();
        var battle = ai.OnSelectBattleCmd(new BattlePhase
        {
            ActivableCards = { other, card }, ActivableDescs = { 1, 8 }, ActivableIndexes = { 2, 5 }
        });
        Assert.Equal(BattlePhaseAction.BattleAction.Activate, battle.Action);
        Assert.Equal(5, battle.Index);
        Assert.Equal([(1001, 8, -1)], probe.Checks);

        CheckSummonOrSetAndAttackPriority(card.Id, other.Id);
    }

    private static void VerifySelectionPreferences(GameAI ai, ClientCard[] pool)
    {
        List<ClientCard> cards = [pool[1], pool[0]];
        List<int> ids = [pool[2].Id, pool[0].Id];
        ai.SelectCard(cards);
        ai.SelectNextCard(ids);
        cards.Clear();
        ids.Reverse();
        Assert.Equal([pool[1], pool[0]], ai.GetSelectedCards().Select(pool, 0, 2));
        Assert.Equal([pool[2], pool[0]], ai.GetSelectedCards().Select(pool, 0, 2));

        // 限定提示的预选不能抢走其他召唤步骤，匹配的分步询问可以反复使用。
        ai.SelectMaterials(pool[2], HintMsg.LinkMaterial);
        Assert.Same(pool[0], Assert.Single(ai.OnSelectCard(pool, 1, 1, HintMsg.FusionMaterial, false)));
        Assert.Same(pool[2], Assert.Single(ai.OnSelectCard(pool, 1, 1, HintMsg.LinkMaterial, false)));
        Assert.Same(pool[2], Assert.Single(ai.OnSelectCard(pool, 1, 1, HintMsg.LinkMaterial, false)));
        ai.CleanSelectMaterials();
    }

    private static void CheckSummonOrSetAndAttackPriority(int sourceId, int otherId)
    {
        // 召唤和盖放是不同的指令组。旧卡片上的兼容索引即使被改写也不能改变菜单本身。
        using var local = new WindBotTestMatch(null);
        using var manual = CreateAI(local);
        var deck = (Probe)manual.Executor;
        deck.AddExecutor(ExecutorType.SummonOrSet, sourceId);
        local.Feed([(byte)GameMessage.Draw, 0, 2, .. WindBotEffectFrames.Code(sourceId), .. WindBotEffectFrames.Code(otherId)]);
        byte[] source = [.. WindBotEffectFrames.Code(sourceId), 0, (byte)CardLocation.Hand, 0];
        byte[] second = [.. WindBotEffectFrames.Code(otherId), 0, (byte)CardLocation.Hand, 1];
        _ = local.Ask([(byte)GameMessage.SelectIdleCmd, 0, 1, .. source, 0, 0,
            3, .. second, .. source, .. source, 0, 0, 0, 1, 0]);
        var menu = manual.Duel.MainPhase;
        menu.SummonableCards[0].ActionIndex[(int)ClassicIdleCommand.SetMonster] = 77;
        var set = manual.OnSelectIdleCmd(menu);
        Assert.Equal(MainPhaseAction.MainAction.SetMonster, set.Action);
        Assert.Equal(1, set.Index);
        Assert.Equal(WindBotEffectFrames.Code((int)ClassicIdleCommand.ShuffleHand),
            local.Ask([(byte)GameMessage.SelectIdleCmd, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1]));

        // 空场直攻仍由卡组选择首攻怪兽。手工组装的本地菜单保留旧索引入口。
        var preferred = new ClientCard(1001, CardLocation.MonsterZone, 0) { CanDirectAttack = true };
        preferred.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = 4;
        deck.PreferredAttacker = preferred;
        var attacks = new BattlePhase
        {
            AttackableCards = { preferred, new ClientCard(1002, CardLocation.MonsterZone, 1) { CanDirectAttack = true } },
            CanMainPhaseTwo = true
        };
        Assert.Equal(4, manual.OnSelectBattleCmd(attacks).Index);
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
        const int calledBy = 24224830, crossout = 65681983;

        void StartTurn(int turn)
        {
            ai.Duel.Turn = turn;
            ai.OnNewTurn();
        }

        void Banish(int source, ClientCard target)
        {
            ai.Duel.CurrentChainInfo.Add(new ChainInfo(new ClientCard(source, CardLocation.SpellZone, 0), 1, 0));
            ai.Duel.SolvingChainIndex = 1;
            ai.OnMove(target, 0, (int)target.Location, 0, (int)CardLocation.Removed);
            ai.Duel.SolvingChainIndex = 0;
            ai.Duel.CurrentChainInfo.Clear();
        }

        var copy = new ClientCard(card.Id, CardLocation.Grave, 0);
        StartTurn(1);
        Banish(calledBy, copy);
        Banish(crossout, new ClientCard(1002, CardLocation.Deck, 0));
        Assert.True(probe.IsNegated(1002));
        Assert.Equal(2, probe.CalledByTurns(card.Id));
        StartTurn(2);
        Assert.False(probe.IsNegated(1002));
        Assert.Equal(1, probe.CalledByTurns(card.Id));
        Assert.Equal(-1, ai.OnSelectChain([card], [7], [false], 123));
        Assert.Equal([(1001, 7, 123)], probe.Checks);
        Assert.False(ai.HaveSelectedCards());
        Banish(calledBy, copy);
        StartTurn(3);
        Assert.Equal(1, probe.CalledByTurns(card.Id));
        StartTurn(4);
        Assert.Equal(0, probe.CalledByTurns(card.Id));
        Assert.False(ai.OnSelectEffectYn(card, 6));
        for (int i = 0; i < 9; i++)
            Assert.True(ai.OnSelectEffectYn(card, 7));
        Assert.Equal(-1, ai.OnSelectChain([card], [7], [false]));
        Assert.Equal(0, ai.OnSelectChain([card], [7], [true]));
        Assert.Equal(11, probe.Checks.Count);
        StartTurn(5);
        Assert.Equal(0, ai.OnSelectChain([card], [7], [false]));

        probe.AddExecutor(ExecutorType.Activate, card.Id, () =>
        {
            ai.SelectYesNo(false);
            ai.SelectPosition(CardPosition.FaceDownDefence);
            throw new InvalidOperationException("rule");
        });
        ai.SelectYesNo(true);
        Assert.Throws<InvalidOperationException>(() => ai.OnSelectEffectYn(card, 6));
        Assert.False(ai.HaveSelectedPosition());
        Assert.True(ai.OnSelectYesNo(123));

        Banish(calledBy, copy);
        StartTurn(1);
        Assert.False(probe.IsNegated(card.Id));
    }
}
