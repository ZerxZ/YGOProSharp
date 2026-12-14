using WindBot;
using WindBot.Game;
using WindBot.Game.AI.Lua;

namespace YGOProSharp.Tests;

public sealed class WindBotPlayerTests
{
    private static readonly BotObservation Board = new(1, DuelPhase.Main1, 8000, 8000, [1001], 5, [], []);

    [Fact]
    public void ScoringUsesCandidateIndexWithStableTiesAndCanAbstain()
    {
        var player = new WindBotPlayer(BotSkills.SummonStrongest, BotSkills.DirectAttack);
        BotAction[] actions = [
            new(BotActionKind.EndPhase),
            new(BotActionKind.Summon, 1002, 1000),
            new(BotActionKind.Summon, 1001, 2000),
            new(BotActionKind.Summon, 1001, 2000)
        ];
        Assert.Equal(new BotDecision(2, 2000), player.Decide(Board, actions));
        Assert.Null(player.Decide(Board, [new(BotActionKind.Activate)]));
        Assert.Null(player.Decide(Board, []));
        var blocked = Board with { OpponentMonsters = [new(null, null, null, CardPosition.FaceDownDefence)] };
        Assert.Null(player.Decide(blocked, [new(BotActionKind.Attack, 1001, 2000, CanDirectAttack: true)]));
    }

    private static WindBotService Service(string name, int attack) => new(new WindBotRuntimeOptions
    {
        CardRepository = TestNamedRepository(TestNamedCard(1001, attack: attack, name: name)),
        LocalizedCardRepositories = new Dictionary<string, INamedCardRepository>
        {
            ["zh-CN"] = TestNamedRepository(TestNamedCard(1001, name: name + "-中文"))
        },
        Locale = "zh-CN",
        LuaDecks = [new LuaDeckDescriptor(name)]
    });

    private static WindBotDirectClient Client(WindBotService service, BotSkill skill)
    {
        var bot = service.CreateDirectClient(new WindBotInfo
        {
            Name = "Local", Deck = "AI_Yubel", DeckData = new("memory", [1001], [], [], []),
            Strategy = new WindBotPlayer(skill)
        });
        bot.Start();
        bot.DrainCtosPackets();
        bot.FeedStocPacket(StocMessage.GameMsg, [(byte)GameMessage.Start, 0, 5,
            0x40, 0x1f, 0, 0, 0x40, 0x1f, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0]);
        bot.FeedStocPacket(StocMessage.GameMsg, [(byte)GameMessage.Draw, 0, 1, 0xe9, 3, 0, 0]);
        return bot;
    }

    private static int Ask(WindBotDirectClient bot)
    {
        bot.FeedStocPacket(StocMessage.GameMsg, [(byte)GameMessage.SelectIdleCmd, 0, 1,
            0xe9, 3, 0, 0, 0, (byte)CardLocation.Hand, 0, 0, 0, 0, 0, 0, 0, 1, 0]);
        var response = Assert.Single(bot.DrainCtosPackets(), p => p[0] == (byte)CtosMessage.Response);
        return BinaryPrimitives.ReadInt32LittleEndian(response.AsSpan(1));
    }

    [Fact]
    public void NestedClientsRestoreCardLookupAndKeepCatalogsAndLocalesSeparate()
    {
        var originalRepository = CardDatabase.Repository;
        using var a = Service("deck-A", 1200);
        using var b = Service("deck-B", 2000);
        Assert.Contains("deck-A", a.GetAvailableDeckNames());
        Assert.DoesNotContain("deck-B", a.GetAvailableDeckNames());
        Assert.Contains("deck-B", b.GetAvailableDeckNames());
        Assert.DoesNotContain("deck-A", b.GetAvailableDeckNames());

        var calls = new List<string>();
        using var second = Client(b, (_, action) =>
        {
            if (action.Kind != BotActionKind.Summon) return null;
            calls.Add($"{CardDatabase.Get(1001).Name} {action.Attack}");
            return 10;
        });
        using var first = Client(a, (_, action) =>
        {
            if (action.Kind != BotActionKind.Summon) return null;
            calls.Add($"{CardDatabase.Get(1001).Name} {action.Attack}");
            calls.Add($"nested={Ask(second)}");
            calls.Add(CardDatabase.Get(1001).Name);
            return 10;
        });
        Assert.Equal("deck-A-中文", first.Client.ResolveCardName(1001));
        Assert.Equal("deck-B-中文", second.Client.ResolveCardName(1001));
        Assert.Equal(0, Ask(first));
        Assert.Equal(["deck-A 1200", "deck-B 2000", "nested=0", "deck-A"], calls);
        Assert.Same(originalRepository, CardDatabase.Repository);
    }

    [Fact]
    public void SkillHidesKnownSetCardAndRespondsWithOriginalActivationIndex()
    {
        using var service = Service("effects", 1500);
        var actions = new List<BotAction>();
        BotObservation? observed = null;
        using var bot = Client(service, (board, action) =>
        {
            observed = board;
            actions.Add(action);
            return action.Description == 456 ? 1 : null;
        });
        // 模拟客户端已见过卡号，随后该卡在对手场上盖放。
        bot.FeedStocPacket(StocMessage.GameMsg, [(byte)GameMessage.Move, 0xe9, 3, 0, 0,
            1, (byte)CardLocation.Deck, 0, 0, 1, (byte)CardLocation.MonsterZone, 0,
            (byte)CardPosition.FaceDownDefence, 0, 0, 0, 0]);
        byte[] hidden = [0xe9, 3, 0, 0, 1, (byte)CardLocation.MonsterZone, 0, 88, 0, 0, 0];
        byte[] own = [0xe9, 3, 0, 0, 0, (byte)CardLocation.Hand, 0];
        bot.FeedStocPacket(StocMessage.GameMsg, [(byte)GameMessage.SelectIdleCmd, 0,
            0, 0, 0, 0, 0, 3, .. hidden, .. own, 123, 0, 0, 0, .. own, 0xc8, 1, 0, 0, 0, 1, 0]);

        var setCard = Assert.Single(observed!.OpponentMonsters);
        Assert.Equal(new BotMonster(null, null, null, CardPosition.FaceDownDefence), setCard);
        Assert.Equal(new BotAction(BotActionKind.Activate), actions[0]);
        Assert.Equal(123, actions[1].Description);
        Assert.Equal(456, actions[2].Description);
        var response = Assert.Single(bot.DrainCtosPackets(), p => p[0] == (byte)CtosMessage.Response);
        Assert.Equal((2 << 16) | (int)ClassicIdleCommand.Activate,
            BinaryPrimitives.ReadInt32LittleEndian(response.AsSpan(1)));
    }

    [Fact]
    public void BrokenSkillFallsBackToTheSameReplyAsAbstention()
    {
        using var service = Service("backup", 500);
        using var baseline = Client(service, (_, _) => null);
        int calls = 0;
        using var faulted = Client(service, (_, _) =>
        {
            calls++;
            throw new InvalidOperationException("test");
        });
        Assert.Equal(Ask(baseline), Ask(faulted));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void LuaSkillCanShareAPolicyWithoutDeckOrNetworkAccess()
    {
        using var skill = new LuaBotSkill(NLuaRuntime.Instance, """
            assert(Duel == nil and AI == nil and os == nil and io == nil and luanet == nil)
            return { score = function(kind, code, attack)
                if kind == "Summon" and code == 1001 then return attack + 5 end
            end }
            """);
        var bot = new WindBotPlayer(BotSkills.SummonStrongest, skill.Score);
        Assert.Equal(new BotDecision(1, 2005), bot.Decide(Board, [
            new(BotActionKind.Summon, 1002, 2000), new(BotActionKind.Summon, 1001, 2000)]));
        Assert.Null(bot.Decide(Board, [new(BotActionKind.EndPhase)]));
        Assert.Throws<InvalidDataException>(() => new LuaBotSkill(NLuaRuntime.Instance, "return {}"));
    }

    [Fact]
    public void EraSkillUsesTheSameScoreContract()
    {
        const string script = """
            export function score(kind: string) { return 45 }
            export function score_chain(kind: string) { return 46 }
            export function score_card(kind: string) { return 47 }
            """;
        if (!NLuaRuntime.Instance.IsEraScriptAvailable)
        {
            Assert.Throws<NotSupportedException>(() => new LuaBotSkill(NLuaRuntime.Instance, script, "rank.ers"));
            return;
        }
        using var skill = new LuaBotSkill(NLuaRuntime.Instance, script, "rank.ers");
        Assert.Equal(45, skill.Score(Board, new(BotActionKind.Summon)));
        Assert.Equal(46, skill.Score(Board with { Chain = new(0, true, 0, null) }, new(BotActionKind.Chain)));
        Assert.Equal(47, skill.Score(Board with { Selection = new(0, 1, 1) }, new(BotActionKind.SelectCard)));
    }
}
