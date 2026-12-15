using System.Collections.Immutable;
using WindBot;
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
                on_activate(1004, function()
                    return not Util:ChainContainsCard(1004, 1) and Util:GetBotAvailZonesForLink() ~= 0
                end)
            deck_end()
            """;
        if (name.EndsWith(".ers") && !NLuaRuntime.Instance.IsEraScriptAvailable)
        {
            Assert.Throws<NotSupportedException>(() => Load(name, script));
            return;
        }
        // 用 .ydk 别名启动合并脚本时，作用域取注册名，和别名及脚本文件名都无关。
        string bundle = "nested/bundle" + Path.GetExtension(name);
        using var service = new WindBotService(new WindBotRuntimeOptions
        {
            CardRepository = TestNamedRepository(Deck.Main.Select(code => TestNamedCard(code)).ToArray()),
            LuaRuntime = NLuaRuntime.Instance,
            LuaScriptProvider = new InMemoryLuaDeckScriptProvider().Add(bundle, script),
            LuaDecks = [new("Deck", "Alias", bundle)],
            ThrowOnLuaScriptError = true
        });
        using var bot = service.CreateDirectClient(new WindBotInfo { Deck = "Alias", DeckData = Deck, Chat = false });
        bot.Start();
        Assert.Equal(nameof(LuaDeckExecutor), bot.ExecutorName);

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

    [Fact]
    public void RootsDoNotLeakAcrossDeckScopesOrIntoRuntimeHooks()
    {
        Assert.Throws<InvalidOperationException>(() => Load("A.lua", "deck('B') on_summon(1001) deck_end()"));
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
