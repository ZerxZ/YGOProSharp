using WindBot.Game.AI;
using WindBot.Game.AI.Lua;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Formats;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class ScriptDslTests
{
    private const uint Code = 99004101;
    private static string Example(string file) =>
        File.ReadAllText(Path.Combine(FindRepositoryRoot(), "examples", "scripts", file));

    private static LuaDeckExecutor CreateBot(string source, string name)
    {
        WindBot.Game.GameClient client = new(new WindBot.WindBotInfo { Deck = name }, TestNamedRepository());
        WindBot.Game.Duel duel = new();
        return new(new WindBot.Game.GameAI(client, duel), duel, NLuaRuntime.Instance, source, name,
            throwOnScriptError: true, targetDeckName: name);
    }

    [Fact]
    public void BotComponentsAreScopedAndReusable()
    {
        using var executor = CreateBot("""
            component("monster", function(opts)
                on_summon(opts.id, function() return opts.allowed end)
            end)
            deck("Ignored")
                add_component("missing", 3)
            deck_end()
            deck("Custom")
                add_component("monster", {id=123, allowed=true})
                add_component("monster", {id=456, allowed=false})
            deck_end()
            """, "Custom.lua");
        Assert.True(executor.Executors.Single(r => r.CardId == 123).Func());
        Assert.False(executor.Executors.Single(r => r.CardId == 456).Func());
        Assert.ThrowsAny<Exception>(() => CreateBot("add_component('monster', 1)", "Other.lua"));
    }

    [Fact]
    public void BotEraDeckCompilesAndRunsInItsOwnSandbox()
    {
        const string name = "ExampleComponents.ers";
        var scripts = new FileSystemLuaDeckScriptProvider(Path.Combine(FindRepositoryRoot(), "YGOProSharp.WindBot", "Decks", "Lua"));
        Assert.True(scripts.TryGetScriptSource("ExampleComponents", out var source, out var chunk));
        Assert.Equal(name, chunk);
        if (!NLuaRuntime.Instance.IsEraScriptAvailable)
        {
            Assert.Throws<NotSupportedException>(() => CreateBot(source, name));
            return;
        }
        using var executor = CreateBot(source, name);
        Assert.Equal("AI_OldSchool", executor.Deck);
        Assert.Equal([43096270, 69247929], executor.Executors.Where(r => r.Type == ExecutorType.Summon).Select(r => r.CardId));
        using var decisions = CreateBot("""
            function decide(ctx: LuaDeckExecutor, desc: int): bool {
                return desc == 42 && ctx.ScriptChunkName == "Hooks.ers"
            }
            deck("Hooks")
                on_select_yesno(decide)
            deck_end()
            """, "Hooks.ers");
        Assert.True(decisions.OnSelectYesNo(42));
        Assert.False(decisions.OnSelectYesNo(43));
        Assert.Contains("Broken.ers:", Assert.Throws<InvalidDataException>(
            () => CreateBot("function broken( {", "Broken.ers")).Message);
    }

    [Fact]
    public void DeckProvidersResolveExplicitExtensionsAndPreferLuaByDefault()
    {
        var mem = new InMemoryLuaDeckScriptProvider().Add("A.ers", "era").Add("A", "lua").Add("B.ers", "era");
        var dir = Directory.CreateTempSubdirectory("ygp-deck-dsl-");
        try
        {
            File.WriteAllText(Path.Combine(dir.FullName, "A.ers"), "era");
            File.WriteAllText(Path.Combine(dir.FullName, "A.lua"), "lua");
            File.WriteAllText(Path.Combine(dir.FullName, "B.ers"), "era");
            File.WriteAllText(Path.Combine(dir.FullName, "Other.deck.json"), "{}");
            File.WriteAllText(Path.Combine(dir.FullName, "Other.py"), "");
            var fs = new FileSystemLuaDeckScriptProvider(dir.FullName);
            foreach (ILuaScriptSourceProvider provider in new ILuaScriptSourceProvider[] { mem, fs })
            {
                Assert.True(provider.TryGetScriptSource("A", out var lua, out var a));
                Assert.Equal(("lua", "A.lua"), (lua, a));
                Assert.True(provider.TryGetScriptSource("A.ers", out var era, out var chunk));
                Assert.Equal(("era", "A.ers"), (era, chunk));
                Assert.True(provider.TryGetScriptSource("B", out _, out var b));
                Assert.Equal("B.ers", b);
                Assert.False(provider.TryGetScriptSource("B.lua", out _, out _));
            }
            Assert.False(fs.TryGetScriptSource("../A.ers", out _, out _));
            Assert.True(mem.Remove("B"));
            Assert.False(mem.TryGetScriptSource("B", out _, out _));
            Assert.False(fs.TryGetScriptSource("Other.deck.json", out _, out _));
            Assert.False(fs.TryGetScriptSource("Other.py", out _, out _));
            using var service = new WindBot.WindBotService(new WindBot.WindBotRuntimeOptions
            {
                LuaRuntime = NLuaRuntime.Instance,
                LuaScriptProvider = fs,
                LuaDecks = fs.DiscoverDecks()
            });
            var scripts = service.GetAvailableDecks().Where(d => d.ScriptName != null);
            Assert.Equal(["A.lua", "B.ers"], scripts.Select(d => Path.GetFileName(d.ScriptName)).Order());
            Assert.DoesNotContain("Other", service.GetAvailableDeckNames());
        }
        finally
        {
            dir.Delete(true);
        }
    }

    [Fact]
    public void SharedComponentsCommitOnlyAfterSuccessfulLoadAndCheckCostsBeforeOffering()
    {
        using var duel = new EgoDuel(new EgoDuelOptions
        {
            Team0StartLp = 400, Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
            CardReader = id => EgoCardData.CreateSimpleMonster(id, 1000, 1000, 4, isEffect: true),
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate()
        });
        Assert.False(duel.LoadScriptSource("failed.lua", """
            component("drain") add_component("damage", 12) component_end()
            error("do not publish")
            """u8));
        const string script = """
            card("A")
                effect("ignition")
                    set_range("monster")
                    set_cost_lp(500)
                    add_component("drain")
                effect_end()
            card_end()
            """;
        Assert.False(duel.LoadScriptSource("c99004101.lua", Encoding.UTF8.GetBytes(script)));
        Assert.True(duel.LoadScriptSource("library.lua", """
            component("drain") add_component("damage", 150) component_end()
            """u8));
        foreach (uint code in new[] { Code, Code + 1 })
        {
            Assert.True(duel.LoadScriptSource($"c{code}.lua", Encoding.UTF8.GetBytes(script)));
            var card = duel.AddCard(code, 0, 0, CardLocation.MonsterZone, (byte)(code - Code), CardPosition.FaceUpAttack);
            Assert.Single(card.Effects);
        }
        duel.Step();
        Assert.Empty(Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt).Activatable);
    }

    [Fact]
    public void ExportCommandPreservesExistingFilesOnConflictOrConversionFailure()
    {
        var dir = Directory.CreateTempSubdirectory("ygp-ocg-export-");
        try
        {
            var input = Path.Combine(dir.FullName, $"c{Code}.ers");
            var output = Path.ChangeExtension(input, ".lua");
            File.WriteAllText(input, Example($"c{Code}.ers"));
            File.WriteAllText(output, "previous");
            int Run(bool overwrite) => OcgExportCommand.Run(CliConfiguration.Load(
                [$"Input={input}", "Target=ygo", $"Overwrite={overwrite}"]));
            Assert.NotEqual(0, Run(false));
            Assert.Equal("previous", File.ReadAllText(output));
            if (EraScriptEgoRuntimeFactory.IsAvailable)
            {
                Assert.Equal(0, Run(true));
                Assert.Contains($"function c{Code}.initial_effect", File.ReadAllText(output));
                string library = Path.Combine(dir.FullName, "library.ers");
                File.WriteAllText(library, "component(\"bonus\") add_component(\"recover\", 125) component_end()");
                File.WriteAllText(input, "card() effect(\"activate\") add_component(\"bonus\") effect_end() card_end()");
                Assert.Equal(0, OcgExportCommand.Run(CliConfiguration.Load(
                    [$"Input={input}", $"Components={library}", "Overwrite=true"])));
                Assert.Contains("Duel.Recover(tp,125,REASON_EFFECT)", File.ReadAllText(output));
            }
            string expected = File.ReadAllText(output);
            File.WriteAllText(input, "card(");
            Assert.NotEqual(0, Run(true));
            Assert.Equal(expected, File.ReadAllText(output));
            Assert.Empty(dir.GetFiles("*.tmp"));
        }
        finally
        {
            dir.Delete(true);
        }
    }

    [Fact]
    public void CardComponentsRunInLuaAndEraScript()
    {
        string source = Example($"c{Code}.ers");
        CheckCard(source, era: false, boost: true);
        if (EraScriptEgoRuntimeFactory.IsAvailable)
            CheckCard(source, era: true, boost: true);
    }

    [Theory]
    [InlineData(EgoLuaApiTarget.YgoCompat)]
    [InlineData(EgoLuaApiTarget.EdoCompat)]
    [InlineData(EgoLuaApiTarget.KcgCompat)]
    public void PureLuaExportRoundTripsWithoutHostMethods(EgoLuaApiTarget target)
    {
        string[] scripts = [
            Example($"c{Code}.ers"),
            """
            @Ignition(once: true, cost_lp: 500, range: "monster")
            function echo(ctx: EffectContext) {
                ctx.opponent.damage(600)
                ctx.self.recover(200)
                ctx.self.draw(1)
                ctx.boost_atk(ctx.card, 300)
            }
            """,
            """
            export function setup(card: EgoCardDef) {
                card.on_ignition({
                    once: true, cost_lp: 500, range: "monster",
                    when: (ctx) => ctx.self.lp >= 1000,
                    resolve: (ctx) => {
                        ctx.opponent.damage(600)
                        ctx.self.recover(200)
                        ctx.self.draw(1)
                    }
                })
            }
            """,
            EgoCardLuaGenerator.GenerateEraScriptFromBlueprint(EgoCardBlueprint.Create(Code)
                .AddEffect(new EgoEffectBlueprint
                {
                    Type = EgoEffectType.Ignition, Range = CardLocation.MonsterZone, CountLimit = 1
                }.Cost(new PayLpCostAction(500)).Do(new DamageAction(EgoTargetPlayer.Opponent, 600))
                 .Do(new RecoverAction(EgoTargetPlayer.Self, 200)).Do(new DrawAction(EgoTargetPlayer.Self, 1))))
        ];
        foreach (string source in scripts)
        {
            var report = EgoScriptMigrator.MigrateEraScriptToLua(source, target, new() { TargetCardCode = Code });
            if (!EraScriptEgoRuntimeFactory.IsAvailable)
            {
                Assert.False(report.Success);
                Assert.Empty(report.OutputCode);
                return;
            }
            Assert.True(report.Success, string.Join("\n", report.Diagnostics) + "\n" + source);
            string lua = report.OutputCode;
            Assert.DoesNotContain("__era_", lua);
            Assert.DoesNotContain("__ego_", lua);
            Assert.DoesNotContain("add_component", lua);
            Assert.DoesNotContain("return {", lua);
            Assert.DoesNotContain("ctx.", lua);
            Assert.Contains(target == EgoLuaApiTarget.YgoCompat ? $"function c{Code}.initial_effect" : "local s,id=GetID()", lua);
            Assert.Contains(":RegisterEffect(", lua);
            Assert.Contains(":SetType(", lua);
            if (target == EgoLuaApiTarget.EdoCompat)
                CheckCard(source, era: true, boost: source.Contains("boost_atk", StringComparison.Ordinal));
            CheckCard(lua, era: false, boost: source.Contains("boost_atk", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void PureExportFailsClosedOnUnsupportedActions()
    {
        foreach (string source in new[]
        {
            "card() effect(\"activate\") add_component(\"oops\") effect_end() card_end()",
            "@Activate() function activate(ctx: EffectContext) { ctx.load_script(\"cards/helper.ers\") }",
            "export function initial_effect(c: Card) { const a = [1,2,3] a.push(4) }",
            "export function initial_effect(c: Card) { Duel.LoadScript(\"helper.ers\") }",
            "card() effect(\"trigger\") add_component(\"draw\", 1) effect_end() card_end()"
        })
        {
            var report = EgoScriptMigrator.ExportPureLua(source, EgoLuaApiTarget.EdoCompat);
            Assert.False(report.Success, report.OutputCode);
            Assert.NotEmpty(report.Diagnostics);
            Assert.Empty(report.OutputCode);
        }
    }

    private static void CheckCard(string source, bool era, bool boost)
    {
        List<string> errors = [];
        EgoScriptRegistry scripts = new();
        if (era)
            scripts.RegisterCardEraSource(EgoCardKey.FromLegacyCode(Code), source, $"cards/c{Code}.ers");
        else
            scripts.RegisterLegacyLuaCardSource(Code, source);
        using var duel = new EgoDuel(new EgoDuelOptions
        {
            Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
            PromptEmptyChains = false, CardReader = id => EgoCardData.CreateSimpleMonster(id, 1000, 1000, 4, isEffect: true),
            ScriptRegistry = scripts, LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (msg, type) => { if (type == EgoLogType.Error) errors.Add(msg); }
        });
        duel.AddCard(42, 0, 0, CardLocation.Deck);
        var card = duel.AddCard(Code, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        duel.Step();
        Assert.Empty(errors);
        var idle = Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        Assert.Single(idle.Activatable);
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        duel.Step();
        Assert.Empty(errors);
        Assert.Equal(7700, duel.Players[0].LifePoints);
        Assert.Equal(7400, duel.Players[1].LifePoints);
        Assert.Single(duel.Players[0].Hand);
        Assert.Equal(boost ? 1300 : 1000, card.GetAttack());
        Assert.Empty(Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt).Activatable);
    }
}
