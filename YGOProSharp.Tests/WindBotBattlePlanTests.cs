using WindBot;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotBattlePlanTests
{
    private static readonly BotObservation Board = new(2, DuelPhase.BattleStep, 8000, 8000, [], 0, [], []) { IsMyTurn = true };
    private static readonly WindBotPlayer Bot = new WindBotPlayer().WithBattlePlan(new BotBattlePlan());
    private static BotMonster AttackMode(int atk, int slot = 0) => new(Other, atk, 0, CardPosition.FaceUpAttack) { Slot = slot };
    private static BotAction Attack(int atk, bool direct = false) => new(BotActionKind.Attack, Source, atk, CanDirectAttack: direct);
    private const byte Monster = (byte)CardLocation.MonsterZone;
    private const byte Up = (byte)CardPosition.FaceUpAttack;
    private const byte Down = (byte)CardPosition.FaceDownDefence;
    private static readonly YdkDeckData Deck = new("test", [Source, Target, Other, Source], [], [], []);

    [Fact]
    public void LeavesTheBiggestAttackerAvailableAfterClearingDefense()
    {
        var board = Board with { OpponentMonsters = [new(Other, 4000, 1500, CardPosition.FaceUpDefence) { Slot = 3 }] };
        var first = Bot.Decide(board, [Attack(3000), Attack(1600), new(BotActionKind.EndPhase)])!.Value;
        Assert.Equal(1, first.ActionIndex);
        Assert.Equal(new BotAttackIntent(0, 3, 0, 3000, 1), first.Attack);
        // 实际没有直攻许可时不能提交预测中的第二步。
        Assert.Null(Bot.Decide(Board, [Attack(3000)]));
        Assert.True(Bot.Decide(Board, [Attack(3000, true)])!.Value.Attack!.Value.Direct);
    }

    [Fact]
    public void FindsTwoFavorableTradesAndPrioritizesAnImmediateWin()
    {
        var board = Board with { OpponentMonsters = [AttackMode(2500, 4), AttackMode(1200, 2)] };
        BotAction[] menu = [Attack(3000), Attack(1900)];
        var attack = Bot.Decide(board, menu)!.Value.Attack!.Value;
        Assert.Equal(2, attack.MonstersDefeated);
        Assert.Equal(1200, attack.ProjectedDamage);
        Assert.Equal(2, attack.TargetSlot);
        var win = Bot.Decide(board with { OpponentLifePoints = 1600 }, menu)!.Value;
        Assert.Equal(0, win.ActionIndex);
        Assert.Equal(1800, win.Attack!.Value.Damage);
        Assert.True(Bot.Decide(board with { OpponentLifePoints = 2600 }, [Attack(3000, true)])!.Value.Attack!.Value.Direct);
    }

    [Fact]
    public void UnknownStatsSetMonstersAndOpponentCardsNeverCreateAnAdvantage()
    {
        var board = Board with
        {
            OpponentMonsters = [new(Other, 1, 1, CardPosition.FaceDownDefence),
                new(Target, null, 0, CardPosition.FaceUpAttack), AttackMode(2000)]
        };
        BotAction[] menu = [new(BotActionKind.EndPhase), Attack(2000), new(BotActionKind.MainPhaseTwo)];
        Assert.Equal(2, Bot.Decide(board, menu)!.Value.ActionIndex);
        Assert.Null(Bot.Decide(board, [Attack(2000)]));
        Assert.Null(Bot.Decide(Board, [Attack(3000, true) with { IsOpponent = true }]));
        Assert.Null(Bot.Decide(Board with { IsMyTurn = false }, menu));
        Assert.Null(Bot.Decide(Board with { Chain = new(1, true, 1, true) }, menu));
    }

    [Fact]
    public void HigherScoringSkillsAndExplicitBattleEntryShareTheUsualDecisionOrder()
    {
        var original = new WindBotPlayer((_, a) => a.Kind == BotActionKind.Activate ? 150 : null);
        var strategy = original.WithBattlePlan(new(120) { EnterBattleScore = 30 }).WithSummonPlans(new BotSummonPlan(Source, 60));
        Assert.Null(original.Decide(Board, [Attack(1800, true)]));
        Assert.Equal(1, strategy.Decide(Board, [Attack(1800, true), new(BotActionKind.Activate)])!.Value.ActionIndex);
        var main = Board with { Phase = DuelPhase.Main1, Monsters = [AttackMode(900)] };
        Assert.Equal(30, strategy.Decide(main, [new(BotActionKind.BattlePhase)])!.Value.Score);
        Assert.Null(strategy.Decide(main with { Monsters = [] }, [new(BotActionKind.BattlePhase)]));
    }

    [Fact]
    public void BattleSearchMatchesExhaustiveChoicesOnSmallPublicBoards()
    {
        var random = new Random(2471);
        for (int sample = 0; sample < 256; sample++)
        {
            var defenders = Enumerable.Range(0, random.Next(5)).Select(i => random.Next(4) switch
            {
                0 => new BotMonster(null, null, null, CardPosition.FaceDownDefence) { Slot = 6 - i },
                1 => new BotMonster(Other, 0, random.Next(5) * 500, CardPosition.FaceUpDefence) { Slot = 6 - i },
                _ => AttackMode(random.Next(5) * 500, 6 - i)
            }).ToArray();
            var board = Board with { OpponentLifePoints = random.Next(1, 10) * 500, OpponentMonsters = [.. defenders] };
            BotAction[] menu = [new(BotActionKind.EndPhase), .. Enumerable.Range(0, random.Next(1, 5))
                .Select(i => Attack(random.Next(1, 7) * 500, random.Next(3) == 0) with { MonsterSlot = i })];
            var expected = Enumerate(Enumerable.Range(1, menu.Length - 1).ToArray(),
                Enumerable.Range(0, defenders.Length).ToArray());
            Assert.Equal(expected, Bot.Decide(board, menu));

            // 独立枚举每个允许的动作，移除已用下标，不使用生产代码的位掩码、缓存或比较器。
            BotDecision Enumerate(int[] attackers, int[] targets)
            {
                var best = new BotDecision(0, 100);
                foreach (int i in attackers)
                {
                    int power = menu[i].Attack!.Value;
                    int[] rest = [.. attackers.Where(index => index != i)];
                    if (menu[i].CanDirectAttack || targets.Length == 0 && defenders.Length > 0)
                        Consider(null, power, targets);
                    foreach (int d in targets)
                    {
                        var target = defenders[d];
                        if (target.Position == CardPosition.FaceUpAttack && target.Attack < power)
                            Consider(d, power - target.Attack.Value, [.. targets.Where(index => index != d)]);
                        if (target.Position == CardPosition.FaceUpDefence && target.Defense < power)
                            Consider(d, 0, [.. targets.Where(index => index != d)]);
                    }

                    void Consider(int? target, int damage, int[] left)
                    {
                        var tail = Enumerate(rest, left).Attack.GetValueOrDefault();
                        var attack = new BotAttackIntent(target, target is int d ? defenders[d].Slot : null, damage,
                            damage + tail.ProjectedDamage, tail.MonstersDefeated + (target.HasValue ? 1 : 0));
                        if (Rank(attack).CompareTo(Rank(best.Attack.GetValueOrDefault())) > 0)
                            best = new BotDecision(i, 100) { Attack = attack };
                    }
                }
                return best;
            }

            (bool, bool, bool, int, long, int) Rank(BotAttackIntent intent) =>
                (intent.Damage >= board.OpponentLifePoints, intent.Direct && intent.Damage >= board.OpponentLifePoints,
                    intent.ProjectedDamage >= board.OpponentLifePoints, intent.MonstersDefeated, intent.ProjectedDamage, intent.Damage);
        }
    }

    [Fact]
    public void PooledSearchKeepsConcurrentBoardsIndependentAndTotalsWide()
    {
        BotAction[] menu = [.. Enumerable.Range(0, 7).Select(i => Attack(int.MaxValue) with { MonsterSlot = i })];
        Parallel.For(0, 64, sample =>
        {
            int defense = sample % 2 == 0 ? int.MaxValue : sample;
            var board = Board with { OpponentMonsters = [.. Enumerable.Range(0, 7).Select(i => AttackMode(defense, i))] };
            var decision = Bot.Decide(board, menu);
            if (defense == int.MaxValue)
                Assert.Null(decision);
            else
                Assert.Equal(new BotAttackIntent(0, 0, int.MaxValue - defense, 7L * (int.MaxValue - defense), 7),
                    decision!.Value.Attack);
        });
        Assert.Null(Bot.Decide(Board, [.. menu, Attack(2000, true)]));
        Assert.Null(Bot.Decide(Board, [menu[0], menu[0] with { CanDirectAttack = true }]));
    }

    private static void Start(WindBotTestMatch match)
    {
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, .. Code((int)DuelPhase.BattleStep)[..2]]);
    }

    private static void Put(WindBotTestMatch match, int code, byte side, byte slot, int attack, int defense = 0,
        byte position = Up)
    {
        match.Feed([(byte)GameMessage.Move, .. Code(code), 0, 0, 0, 0, side, Monster, slot, position, .. Code(0)]);
        Stats(match, side, slot, attack, defense);
    }

    private static void Stats(WindBotTestMatch match, byte side, byte slot, int attack, int defense = 0) =>
        match.Feed([(byte)GameMessage.UpdateCard, side, Monster, slot, .. Code(16),
            .. Code((int)(Query.Attack | Query.Defence)), .. Code(attack), .. Code(defense)]);

    private static byte[] Menu(bool direct = false, bool two = false) =>
        [(byte)GameMessage.SelectBattleCmd, 0, 0, (byte)(two ? 2 : 1),
            .. Code(Source), 0, Monster, 0, (byte)(direct ? 1 : 0),
            .. (two ? (byte[])[.. Code(Target), 0, Monster, 2, 0] : Array.Empty<byte>()), 1, 1];

    private static int Ask(WindBotTestMatch match, byte[] prompt) =>
        BinaryPrimitives.ReadInt32LittleEndian(match.Ask(prompt));

    private static byte[] Targets(WindBotTestMatch match, bool cancel, params (int Code, byte Slot, byte Position)[] pool)
    {
        match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(HintMsg.AttackTarget)]);
        var packet = new List<byte> { (byte)GameMessage.SelectCard, 0, (byte)(cancel ? 1 : 0), 1, 1, (byte)pool.Length };
        foreach (var item in pool)
            packet.AddRange([.. Code(item.Code), 1, Monster, item.Slot, item.Position]);
        return match.Ask([.. packet]);
    }

    private static int Question(WindBotTestMatch match, int number) =>
        Ask(match, [(byte)GameMessage.SelectYesNo, 0, .. Code(number)]);

    [Fact]
    public void DuplicateMonsterCodesAndOutOfOrderTargetGroupsUseTheCorrectWireIndex()
    {
        using var match = new WindBotTestMatch(Bot, deck: Deck);
        Start(match);
        Put(match, Source, 0, 0, 3000);
        Put(match, Target, 0, 2, 1900);
        Put(match, Other, 1, 1, 2500);
        Put(match, Other, 1, 3, 1200);
        Assert.Equal((1 << 16) | 1, Ask(match, Menu(two: true)));
        Assert.Equal([1, 1], Targets(match, false, (Other, 1, Up), (Other, 3, Up)));
        Assert.Equal(0, match.Legacy.Selections);
    }

    [Fact]
    public void UpdatedPowerAndActualCandidatesOverrideTheProposedTarget()
    {
        using var match = new WindBotTestMatch(Bot, deck: Deck);
        Start(match);
        Put(match, Source, 0, 0, 2100);
        Put(match, Other, 1, 1, 1300);
        Put(match, Target, 1, 4, 1600);
        Assert.Equal(1, Ask(match, Menu()));
        Stats(match, 1, 1, 3000);
        Assert.Equal([1, 1], Targets(match, false, (Other, 1, Up), (Target, 4, Up)));
        Assert.Equal(0, match.Legacy.Selections);
    }

    [Fact]
    public void CancelWhenOnlyHiddenTargetsRemainAndAvoidRepeatingTheSameAttack()
    {
        using var match = new WindBotTestMatch(Bot, deck: Deck);
        Start(match);
        Put(match, Source, 0, 0, 1800);
        Put(match, Other, 1, 1, 1300);
        Put(match, Target, 1, 3, 0, 0, Down);
        Assert.Equal(1, Ask(match, Menu()));
        Assert.Equal(-1, BinaryPrimitives.ReadInt32LittleEndian(Targets(match, true, (Target, 3, Down))));
        Assert.Equal(2, Ask(match, Menu()));
        // 场面改变后，同一只怪兽可以改攻新目标。
        Put(match, Target, 1, 4, 800);
        Assert.Equal(1, Ask(match, Menu()));
        Assert.Equal([1, 1], Targets(match, true, (Target, 3, Down), (Target, 4, Up)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DirectQuestionCanPreferBoardControlOrLethal(bool lethal)
    {
        using var match = new WindBotTestMatch(Bot, deck: Deck);
        Start(match);
        Put(match, Source, 0, 0, 2100);
        Put(match, Other, 1, 1, 1300);
        if (lethal)
            match.Feed([(byte)GameMessage.Damage, 1, .. Code(6000)]);
        Assert.Equal(1, Ask(match, Menu(direct: true)));
        Assert.Equal(lethal ? 1 : 0, Question(match, 31));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReplayRechecksTheAnnouncedAttackerAgainstTheNewBoard(bool safe)
    {
        using var match = new WindBotTestMatch(Bot, deck: Deck);
        Start(match);
        Put(match, Source, 0, 0, 2100);
        Put(match, Other, 1, 1, 1300);
        Assert.Equal(1, Ask(match, Menu()));
        match.Feed([(byte)GameMessage.Attack, 0, Monster, 0, Up, 1, Monster, 1, Up]);
        Stats(match, 1, 1, 3000);
        Put(match, Target, 1, 2, safe ? 1600 : 2800);
        Assert.Equal(safe ? 1 : 0, Question(match, 30));
        if (safe)
        {
            Assert.Equal([1, 1], Targets(match, false, (Other, 1, Up), (Target, 2, Up)));
            Stats(match, 1, 2, 2800);
            Assert.Equal(0, Question(match, 30));
        }
    }

    [Theory]
    [InlineData("retry")]
    [InlineData("already answered")]
    [InlineData("phase")]
    [InlineData("attacker left")]
    [InlineData("disabled")]
    public void AttackTargetHintAloneCannotReuseAnOldPlan(string reason)
    {
        var strategy = new WindBotPlayer(BotSkills.PreferCard(Other, HintMsg.AttackTarget)).WithBattlePlan(new());
        using var match = new WindBotTestMatch(strategy, deck: Deck);
        Start(match);
        Put(match, Source, 0, 0, 2100);
        Put(match, Other, 1, 1, 1900);
        Put(match, Target, 1, 3, 1000);
        Assert.Equal(1, Ask(match, Menu()));
        switch (reason)
        {
            case "retry": match.Ask([(byte)GameMessage.Retry]); break;
            case "already answered": Assert.Equal([1, 1], Targets(match, false, (Other, 1, Up), (Target, 3, Up))); break;
            case "phase": match.Feed([(byte)GameMessage.NewPhase, .. Code((int)DuelPhase.Main2)[..2]]); break;
            case "attacker left":
                match.Feed([(byte)GameMessage.Move, .. Code(Source), 0, Monster, 0, Up,
                    0, (byte)CardLocation.Grave, 0, Up, .. Code(0)]);
                break;
            case "disabled": match.Feed([(byte)GameMessage.AttackDisabled]); break;
        }
        Assert.Equal([1, 0], Targets(match, false, (Other, 1, Up), (Target, 3, Up)));
    }

    [Fact]
    public void PreviewContainsNoHiddenValuesAndDoesNotBindAnAttack()
    {
        var previews = new List<BotSuggestion>();
        using var match = new WindBotTestMatch(Bot, previews.Add, deck: Deck);
        Start(match);
        Put(match, Source, 0, 0, 2100);
        Put(match, Other, 1, 1, 1300);
        Put(match, Target, 1, 4, 100, 100, Down);
        match.Ask(Menu());
        var preview = Assert.Single(previews);
        Assert.Equal(1, preview.Attack!.Value.TargetSlot);
        Assert.Equal(new BotMonster(null, null, null, CardPosition.FaceDownDefence), preview.Board.OpponentMonsters[1]);
    }

    [Fact]
    public void SharedBattleReaderRejectsTruncationAndKeepsGroupOffsets()
    {
        byte[] raw = [0, 1, .. Code(unchecked((int)0x800003e9)), 0, Monster, 0, .. Code(123), .. Menu(true, true)[3..]];
        for (int i = 0; i < raw.Length; i++)
        {
            using var partial = new BinaryReader(new MemoryStream(raw, 0, i));
            Assert.False(ClassicBattlePrompt.TryRead(partial, out _));
        }
        byte[] bytes = [.. raw, 0xab];
        var summary = new CoreMessageReader(bytes);
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        var analyser = new GameAnalyser(new Game(new CoreServer()));
        Assert.Equal(0, analyser.WriteBattlePrompt(summary, writer));
        Assert.Equal(raw, buffer.ToArray());
        Assert.Equal(0xab, summary.ReadByte());
        using var packet = new BinaryReader(new MemoryStream(bytes));
        Assert.True(ClassicBattlePrompt.TryRead(packet, out var prompt));
        Assert.Equal(0xab, packet.ReadByte());
        var effect = Assert.Single(prompt.Effects);
        Assert.Equal(Source, effect.Code);
        Assert.True(effect.FieldOnly);
        Assert.True(prompt.Attackers[0].CanDirectAttack);
        Assert.False(prompt.Attackers[1].CanDirectAttack);
        Assert.True(prompt.Allows((1 << 16) | 1));
        Assert.False(prompt.Allows(1 << 16));
        Assert.False(prompt.Allows((1 << 16) | 2));
        Assert.False(prompt.Allows(4));
    }

    [Fact]
    public void HiddenBattleEffectsLoseCodesDescriptionsAndDeckSequencesButKeepIndices()
    {
        byte[] raw = [0, 3,
            .. Code(Target | int.MinValue), 1, Monster, 1, .. Code(Target << 4),
            .. Code(Other), 1, (byte)CardLocation.Deck, 35, .. Code(Other << 4),
            .. Code(Source | int.MinValue), 0, (byte)CardLocation.Deck, 16, .. Code(123),
            0, 0, 1];
        var analyser = new GameAnalyser(new Game(new CoreServer()));
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        analyser.WriteBattlePrompt(new CoreMessageReader(raw), writer);
        buffer.Position = 0;
        using var reader = new BinaryReader(buffer);
        Assert.True(ClassicBattlePrompt.TryRead(reader, out var prompt));
        Assert.Equal(3, prompt.Effects.Length);
        Assert.All(prompt.Effects.Take(2), e =>
        {
            Assert.Equal(0, e.Code);
            Assert.Equal(0, e.Description);
            Assert.False(e.FieldOnly);
        });
        Assert.Equal(0, prompt.Effects[1].Sequence);
        Assert.Equal(0, prompt.Effects[2].Sequence);
        Assert.Equal(Source, prompt.Effects[2].Code);
        Assert.True(prompt.Effects[2].FieldOnly);
        Assert.True(prompt.Allows(2 << 16));
    }

    [Fact]
    public void IncompleteBattleMenuInvalidatesAgentChoices()
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using AgentDuelSession session = new("id", Guid.NewGuid(), "test", "room", "room", client,
            () => EmptyNamedCardRepository.Instance);
        server.BeginSend([(byte)StocMessage.JoinGame, 0, 0, 0, 0, 0, 0, 5]);
        server.BeginSend([(byte)StocMessage.GameMsg, .. Menu(true, true)]);
        var current = session.GetObservation().PendingPrompt!;
        Assert.Equal(2, current.Choices.Count(c => c.Kind == "attack"));
        server.BeginSend([(byte)StocMessage.GameMsg, .. Menu()[..^1]]);
        Assert.Null(session.GetObservation().PendingPrompt);
        Assert.False(session.SubmitAction(1, expectedPromptId: current.PromptId).Success);
    }

    [Fact]
    public void IncompleteMenusCannotStartAnAttackOrInventAnEndCommand()
    {
        using var match = new WindBotTestMatch(Bot, deck: Deck);
        Start(match);
        Put(match, Source, 0, 0, 2100);
        match.Feed(Menu(true)[..^1]);
        match.Feed([(byte)GameMessage.SelectBattleCmd, 0, 0, 0, 0, 0]);
        Assert.Empty(match.Bot.DrainCtosPackets());
        Assert.Equal(1, Ask(match, Menu(true)));
    }
}
