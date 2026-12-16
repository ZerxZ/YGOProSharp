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
            // 同格的另一条宣言可能额外允许直攻，选中任何一项都会用掉这只怪兽。
            if (sample % 2 == 0)
                menu = [.. menu, menu[1] with { CanDirectAttack = !menu[1].CanDirectAttack }];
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
                    int[] rest = [.. attackers.Where(index => menu[index].MonsterSlot != menu[i].MonsterSlot)];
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
        VerifyDefaultBattle(tag: false);
        VerifyDefaultBattle(tag: true);
    }

    private static void VerifyDefaultBattle(bool tag)
    {
        using var match = new WindBotTestMatch(null, tag: tag, deck: Deck, seat: tag ? (byte)1 : (byte)0);
        Start(match);
        Put(match, Source, 0, 0, 2500);
        if (tag)
            match.Feed([(byte)GameMessage.TagSwap, 0, 2, 0, 0, 0, .. Code(0)]);
        Put(match, Other, 1, 1, 2500);
        // 单打允许最后一次等攻交换，双打默认保留队友留下的怪兽。不能离开战阶时仍要响应。
        Assert.Equal(tag ? 2 : 1, Ask(match, Menu()));
        Assert.Equal(1, Ask(match, [.. Menu()[..^2], 0, 0]));
        Put(match, Other, 1, 3, 500);
        Assert.Equal(1, Ask(match, Menu()));
        Assert.Equal([1, 1], Targets(match, false, (Other, 1, Up), (Other, 3, Up)));

        // 有机会直接取胜时不先解高攻怪。允许直攻时优先直攻，询问 31 也应答是。
        Stats(match, 1, 1, 2300);
        match.Feed([(byte)GameMessage.LpUpdate, 1, .. Code(2000)]);
        Assert.Equal(1, Ask(match, Menu()));
        Assert.Equal([1, 1], Targets(match, false, (Other, 1, Up), (Other, 3, Up)));
        Assert.Equal(1, Ask(match, Menu(direct: true)));
        Assert.Equal(1, Ask(match, [(byte)GameMessage.SelectYesNo, 0, .. Code(31)]));

        using var open = new WindBotTestMatch(null, tag: tag, deck: Deck);
        Start(open);
        Put(open, Source, 0, 0, 2500);
        Put(open, Target, 0, 2, 1000);
        open.Feed([(byte)GameMessage.LpUpdate, 1, .. Code(2000)]);
        Assert.Equal(1, Ask(open, [.. Menu(true, true)[..^3], 1, 1, 1]));
        Stats(open, 0, 0, 0);
        Assert.Equal(2, Ask(open, Menu(direct: true)));
        open.Feed([(byte)GameMessage.UpdateCard, 0, Monster, 0, .. Code(12), .. Code((int)Query.Type),
            .. Code((int)(CardType.Monster | CardType.Effect))]);
        Assert.Equal(1, Ask(open, Menu(direct: true)));

        // 低攻怪能独自击破唯一的守备怪，就把高攻怪留给下一次直攻。数值变化后重新选。
        Stats(open, 0, 0, 2500);
        Put(open, Other, 1, 3, 1500, 900, (byte)CardPosition.FaceUpDefence);
        Assert.Equal(1 << 16 | 1, Ask(open, Menu(two: true)));
        Stats(open, 1, 3, 1500, 1000);
        Assert.Equal(1, Ask(open, Menu(two: true)));
        VerifyRetargeting(tag);
    }

    private static void VerifyRetargeting(bool tag)
    {
        using var match = new WindBotTestMatch(null, tag: tag, deck: Deck, seat: tag ? (byte)1 : (byte)0);
        Start(match);
        Put(match, Source, 0, 0, 2500);
        if (tag)
            match.Feed([(byte)GameMessage.TagSwap, 0, 2, 0, 0, 0, .. Code(0)]);
        Put(match, Other, 1, 1, 2200);
        Put(match, Other, 1, 3, 1100);
        Put(match, Target, 1, 2, 3300);
        const int lily = 79575620;
        Put(match, lily, 1, 0, 400);

        // 原来选中 2200，实际只能攻击其他怪兽。注射天使莉莉能升到 3400，改打同名的 1100。
        foreach (bool cancelable in new[] { true, false })
        {
            Assert.Equal(1, Ask(match, Menu()));
            Assert.Equal([1, 2], Targets(match, cancelable, (Target, 2, Up), (lily, 0, Up), (Other, 3, Up)));
        }

        // 询问前攻守变化。默认攻击不再有利时改选，卡组有意指定的攻击仍然保留。
        Assert.Equal(1, Ask(match, Menu()));
        Stats(match, 1, 1, 3000);
        Assert.Equal([1, 1], Targets(match, true, (Other, 1, Up), (Other, 3, Up)));
        var ai = match.Legacy.AI;
        ai.Attack(ai.Duel.Fields[0].MonsterZone[0], ai.Duel.Fields[1].MonsterZone[1]);
        Assert.Equal([1, 0], Targets(match, true, (Other, 1, Up), (Other, 3, Up)));

        // 里侧、数值未同步和表示形式不匹配的卡都不能用旧数值判断。取消后不重复宣言。
        Stats(match, 1, 1, 2200);
        Put(match, Target, 1, 4, 0, 0, Down);
        Assert.Equal(1, Ask(match, Menu()));
        Assert.Equal(Code(-1), Targets(match, true, (Target, 4, Down), (Other, 5, Up),
            (Other, 3, (byte)CardPosition.FaceUpDefence)));
        Assert.Equal(2, Ask(match, Menu()));
        Put(match, Target, 1, 5, 800);
        Put(match, Target, 0, 2, 1900);
        Assert.Equal(1, Ask(match, Menu()));
        Assert.Equal([1, 0], Targets(match, true, (Target, 5, Up)));
        Assert.Equal(Code(-1), match.Ask([(byte)GameMessage.Retry]));
        Assert.Equal(1 << 16 | 1, Ask(match, Menu(two: true)));
        Assert.Equal(2, Ask(match, Menu()));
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
        Put(match, Target, 0, 2, 1900);
        Assert.Equal(1, Ask(match, Menu()));
        Assert.Equal([1, 1], Targets(match, true, (Target, 3, Down), (Target, 4, Up)));
        Assert.Equal(Code(-1), match.Ask([(byte)GameMessage.Retry]));
        Assert.Equal(1 << 16 | 1, Ask(match, Menu(two: true)));
        Assert.Equal(2, Ask(match, Menu()));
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

        using var match = new WindBotTestMatch(null);
        var duel = match.Legacy.Duel;
        Put(match, Target, 1, 1, 2200, position: Down);
        _ = Ask(match, [(byte)GameMessage.SelectBattleCmd, .. buffer.ToArray()]);
        Assert.Equal(0, duel.BattlePhase.ActivableCards[0].Id);
        Assert.NotSame(duel.Fields[1].MonsterZone[1], duel.BattlePhase.ActivableCards[0]);

        // 主要阶段与效果确认都可能给出牌堆候选。询问序号不代表牌序。
        const byte deck = (byte)CardLocation.Deck;
        _ = Ask(match, [(byte)GameMessage.SelectIdleCmd, 0, 0, 0, 0, 0, 0, 3,
            .. Code(Target), 0, deck, 0, .. Code(123),
            .. Code(Source), 0, deck, 0, .. Code(456),
            .. Code(0), 1, Monster, 1, .. Code(0), 0, 1, 0]);
        Assert.Equal([Target, Source, 0], duel.MainPhase.ActivableCards.Select(card => card.Id));
        Assert.NotSame(duel.MainPhase.ActivableCards[0], duel.MainPhase.ActivableCards[1]);
        _ = Ask(match, [(byte)GameMessage.SelectEffectYn, 0, .. Code(Source), 0, deck, 1, 0, .. Code(123)]);
        Assert.All(duel.Fields[0].Deck, card => Assert.Equal(0, card.Id));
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

        // 同一攻击者的直接攻击许可属于候选项，不能被最后一条覆盖。
        var direct = new List<bool>();
        using var choices = new WindBotTestMatch(new WindBotPlayer((_, action) =>
        {
            if (action.Kind != BotActionKind.Attack)
                return 0;
            direct.Add(action.CanDirectAttack);
            return action.CanDirectAttack ? 100 : -1;
        }));
        Start(choices);
        Put(choices, Source, 0, 0, 2100);
        byte[] attack = [.. Code(Source), 0, Monster, 0];
        Assert.Equal(1, Ask(choices, [(byte)GameMessage.SelectBattleCmd, 0, 0, 2,
            .. attack, 1, .. attack, 0, 1, 1]));
        Assert.Equal([true, false], direct);
        var attacker = choices.Legacy.Duel.Fields[0].MonsterZone[0];
        Assert.True(attacker.CanDirectAttack);
        Assert.Equal(2, Ask(choices, [(byte)GameMessage.SelectBattleCmd, 0, 0, 0, 1, 0]));
        Assert.False(attacker.CanDirectAttack);
        Assert.True(attacker.Attacked);

        // 规划器和旧执行器都应返回获准直攻的原始序号。
        using var planned = new WindBotTestMatch(Bot);
        Start(planned);
        Put(planned, Source, 0, 0, 2100);
        Assert.Equal(1 << 16 | 1, Ask(planned, [(byte)GameMessage.SelectBattleCmd, 0, 0, 2,
            .. attack, 0, .. attack, 1, 1, 1]));
        using var legacy = new WindBotTestMatch(null);
        Start(legacy);
        Put(legacy, Source, 0, 0, 2100);
        Assert.Equal(2, Ask(legacy, Menu(direct: false)));
        Assert.Equal(1, Ask(legacy, [(byte)GameMessage.SelectBattleCmd, 0, 0, 2,
            .. attack, 1, .. attack, 0, 1, 1]));
    }
}
