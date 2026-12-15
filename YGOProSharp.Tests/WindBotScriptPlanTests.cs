using System.Collections.Immutable;
using WindBot;
using WindBot.Game.AI;
using WindBot.Game.AI.Lua;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotScriptPlanTests
{
    private static readonly YdkDeckData Deck = new("test", [Source, Other, Target, 1004], [], [], []);
    private static readonly BotObservation Board = new(1, DuelPhase.Main1, 8000, 8000, [Source], 0, [], [])
    {
        IsMyTurn = true,
        RemainingDeck = new[] { Other, Target, 1004 }.ToImmutableDictionary(code => code, _ => 1)
    };

    private static BotAction Play(int code, BotActionKind kind = BotActionKind.Activate) =>
        new(kind, code, Description: 123) { Location = CardLocation.Hand, IsOpponent = false };

    private static LuaDeckExecutor Load(string name, string script)
    {
        var client = new WindBot.Game.GameClient(new WindBotInfo { Deck = name }, TestNamedRepository());
        var duel = new WindBot.Game.Duel();
        return new(new WindBot.Game.GameAI(client, duel), duel, NLuaRuntime.Instance, script, name,
            throwOnScriptError: true, targetDeckName: name);
    }

    [Theory]
    [InlineData("Deck.lua")]
    [InlineData("Deck.ers")]
    public void ScriptDeckPlansOnlyOwnTheirChainLinkAndOneBackupWindow(string name)
    {
        const string script = """
            deck("Unused")
                add_rule_group("Unknown")
                plan_search(1003, 900, 1002)
            deck_end()
            deck("Deck")
                plan_search(1001, 100, 1002)
                then_summon(1002, 95)
                interrupted_search(1003, 90, 1004)
                add_rule_group("SolemnTraps")
                on_activate(1004)
            deck_end()
            """;
        if (name.EndsWith(".ers") && !NLuaRuntime.Instance.IsEraScriptAvailable)
        {
            Assert.Throws<NotSupportedException>(() => Load(name, script));
            return;
        }
        using var match = new WindBotTestMatch(null, deck: Deck, executor: name, script: script);
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match, Source, Other));
        MoveFromHand(match, Source, 0, CardLocation.SpellZone, 0);
        Activate(match, trigger: CardLocation.SpellZone);
        match.Feed([(byte)GameMessage.Chained, 1]);
        match.Feed([(byte)GameMessage.ChainNegated, 1]);
        match.Feed([(byte)GameMessage.ChainSolved, 1]);
        match.Feed([(byte)GameMessage.ChainEnd]);
        Assert.Equal((int)ClassicIdleCommand.Activate, Idle(match, Other, CardLocation.Hand));
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Idle(match, Other, CardLocation.Hand));

        using var fallback = new WindBotTestMatch(null, deck: Deck, executor: name, script: script);
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(fallback, 1004));
    }

    [Fact]
    public void ExplicitStrategyWinsAndTagKeepsLegacyRules()
    {
        const string script = "plan_search(1001, 99, 1002) on_activate(1003)";
        using var host = new WindBotTestMatch(new WindBotPlayer(), deck: Deck, executor: "Host.lua", script: script);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Open(host));
        using var tag = new WindBotTestMatch(null, tag: true, deck: Deck, executor: "Tag.lua", script: script);
        Assert.Equal((int)ClassicIdleCommand.EndPhase, Open(tag));
        using var legacy = new WindBotTestMatch(null, tag: true, deck: Deck, executor: "Tag.lua", script: script);
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(legacy, Other));
    }

    [Theory]
    [InlineData("ExampleYubelPlans.lua")]
    [InlineData("ExampleYubelPlans.ers")]
    public void BundledDeckExamplesSelectThroneAndPlanTheNormalSummon(string name)
    {
        var source = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "YGOProSharp.WindBot", "Decks", "Lua", name));
        if (name.EndsWith(".ers") && !NLuaRuntime.Instance.IsEraScriptAvailable)
        {
            Assert.Throws<NotSupportedException>(() => Load(name, source));
            return;
        }
        using var deck = Load(name, source);
        Assert.Equal("AI_Yubel", deck.Deck);
        var board = Board with { Hand = [73628505, 80312545, 27439792],
            RemainingDeck = ImmutableDictionary<int, int>.Empty.Add(93729896, 1).Add(81034083, 1) };
        var strategy = deck.DeclaredStrategy;
        var field = strategy.Decide(board, [Play(80312545), Play(73628505)])!.Value;
        Assert.Equal(1, field.ActionIndex);
        Assert.Equal([93729896], field.Search.Targets);
        var gates = strategy.Decide(board, [Play(80312545)])!.Value;
        var pick = new BotAction(BotActionKind.SelectCard, 81034083) { Location = CardLocation.Deck, IsOpponent = false };
        var selection = board with { Selection = new(HintMsg.AddToHand, 1, 1), Hand = [27439792] };
        Assert.Equal([0], gates.Effect.PickResolution(selection, [pick], out var next)!.Value);
        var after = board with { Hand = [81034083, 27439792] };
        BotAction[] menu = [Play(27439792, BotActionKind.Summon), Play(81034083, BotActionKind.Summon)];
        Assert.Null(strategy.Decide(after, menu));
        Assert.Equal(1, strategy.Decide(after, menu, next)!.Value.ActionIndex);
        Assert.Equal(0, strategy.Decide(after, menu, gates.Effect.Interrupted)!.Value.ActionIndex);
    }

    [Fact]
    public void StandalonePlansCombineWithScoresWithoutExposingTheDeckOrHost()
    {
        using var skill = new LuaBotSkill(NLuaRuntime.Instance, """
            assert(type(plan_search) == "function" and Duel == nil and Self == nil and Dsl == nil and AI == nil)
            plan_search(1001, 80, {1003,1002})
            then_summon(1002, 100)
            plan_summon(1001, 30)
            plan_battle(90, 20)
            plan_chain(1001, 70, 42)
            plan_card(1002, 506, 55)
            return { score = function(kind) if kind == "EndPhase" then return 10 end end }
            """);
        var player = skill.Player;
        var result = player.Decide(Board, [new(BotActionKind.EndPhase), Play(Source)])!.Value;
        var selection = Board with { Hand = [], Selection = new(HintMsg.AddToHand, 1, 1) };
        var first = new BotAction(BotActionKind.SelectCard, Other) { Location = CardLocation.Deck, IsOpponent = false };
        var second = first with { CardCode = Target };
        Assert.Equal(1, result.Search.Pick(selection, [first, second]));
        Assert.Equal(55, player.Decide(selection, [second])!.Value.Score);
        Assert.Equal(30, player.Decide(Board, [Play(Source, BotActionKind.Summon)])!.Value.Score);
        Assert.Equal(10, player.Decide(Board, [new(BotActionKind.EndPhase)])!.Value.Score);
        Assert.Equal(70, player.Decide(Board, [new(BotActionKind.Chain, Source, Description: 42)])!.Value.Score);
        Assert.Null(player.Decide(Board, [new(BotActionKind.Chain, Source, Description: 43)]));
        var battle = Board with { Phase = DuelPhase.BattleStep };
        Assert.True(player.Decide(battle, [new(BotActionKind.Attack, Source, 2000, CanDirectAttack: true)])!.Value.Attack!.Value.Direct);
    }

    [Theory]
    [InlineData("trigger.lua")]
    [InlineData("trigger.ers")]
    public void ScriptSummonsKeepTheirLocationTriggerAndMaterials(string name)
    {
        const string source = """
            plan_summon_search(1001, 120, 55, 1002)
            plan_special(1002, 90, "Grave")
            plan_material_summon(1004, 150, "Link", {1003, 1002})
            plan_battle(80)
            plan_chain(1003, 30)
            """;
        if (name.EndsWith(".ers") && !NLuaRuntime.Instance.IsEraScriptAvailable)
        {
            Assert.Throws<NotSupportedException>(() => new LuaBotSkill(NLuaRuntime.Instance, source, name));
            return;
        }
        using var skill = new LuaBotSkill(NLuaRuntime.Instance, source, name);
        var player = skill.Player;
        var normal = player.Decide(Board, [Play(Source, BotActionKind.Summon)])!.Value.Summon;
        Assert.Equal(55, normal.Trigger.Description);
        Assert.Equal([Target], normal.Trigger.Steps[0].Targets);
        var special = Play(Target, BotActionKind.SpecialSummon) with { Location = CardLocation.Grave };
        Assert.Null(player.Decide(Board, [special]));
        Assert.Equal(90, player.Decide(Board with { Graveyard = [Target] }, [special])!.Value.Score);
        var link = special with { CardCode = 1004, Location = CardLocation.Extra };
        var materials = player.Decide(Board, [link])!.Value.Summon.Materials;
        Assert.Equal(BotMaterialKind.Link, materials.Kind);
        Assert.Equal([Other, Target], materials.Priorities);
        Assert.Equal(30, player.Decide(Board, [new(BotActionKind.Chain, Other)])!.Value.Score);
    }

    [Theory]
    [InlineData("then_summon(1002, 10)")]
    [InlineData("plan_search(1001, 10, {})")]
    [InlineData("plan_search(1001, 10, {1002, -1})")]
    [InlineData("plan_chain(1001.1, 5)")]
    [InlineData("plan_card(1001, 506, 2147483648)")]
    [InlineData("plan_special(1002, 5, 'Deck')")]
    [InlineData("plan_material_summon(1001, 5, '2', 1002)")]
    [InlineData("plan_battle(1) plan_battle(2)")]
    [InlineData("for i=1,257 do plan_summon(i, 1) end")]
    public void InvalidPlansFailAtLoad(string source)
    {
        // 即使前面已经有合法计划，错误也不能被忽略。
        Assert.ThrowsAny<Exception>(() => new LuaBotSkill(NLuaRuntime.Instance, "plan_summon(1001, 1)\n" + source));
    }

    [Fact]
    public void RootsDoNotLeakAcrossDeckScopesOrIntoRuntimeHooks()
    {
        Assert.ThrowsAny<Exception>(() => Load("A.lua", "add_rule_group('1')"));
        Assert.ThrowsAny<Exception>(() => Load("A.lua", "add_rule_group('Unknown')"));
        Assert.ThrowsAny<Exception>(() => Load("A.lua", """
            deck("A") plan_search(1001, 80, 1002) deck_end()
            deck("A") then_summon(1002, 50) deck_end()
            """));
        using var script = new LuaBotSkill(NLuaRuntime.Instance, """
            function score() plan_summon(1001, 1) end
            """);
        Assert.ThrowsAny<Exception>(() => script.Score(Board, Play(Source)));
    }
}
