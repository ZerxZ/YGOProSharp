namespace YGOProSharp.Tests;

public sealed class CliAndSandboxTests
{
    [Fact]
    public void CliNLuaRuntimeExecutesExampleScriptAndLua54Features()
    {
        string root = FindRepositoryRoot();
        string luaDecksDir = Path.Combine(root, "YGOProSharp.WindBot", "Decks", "Lua");

        // 1. 验证 CLI 默认自动装配 NLuaRuntime 并解析自定义 LuaDeckDir 与开关
        INamedCardRepository cardRepo = TestNamedRepository(
            TestNamedCard(1000, attack: 1000, defense: 1000),
            TestNamedCard(1001, attack: 500, defense: 500),
            TestNamedCard(1002, attack: 2500, defense: 2000));

        CliConfiguration cliConfig = CliConfiguration.Load([
            $"LuaDeckDir={luaDecksDir}",
            "PreferLuaDecks=true",
            "ThrowOnLuaScriptError=true"
        ]);
        WindBot.WindBotRuntimeOptions cliRuntimeOptions = CliOptionsFactory.CreateWindBotRuntimeOptions(cliConfig, cardRepo);
        AssertTrue(cliRuntimeOptions.LuaRuntime is NLuaRuntime);
        AssertTrue(cliRuntimeOptions.LuaScriptProvider is WindBot.Game.AI.Lua.FileSystemLuaDeckScriptProvider);
        AssertTrue(cliRuntimeOptions.PreferLuaDecks);
        AssertTrue(cliRuntimeOptions.ThrowOnLuaScriptError);

        CliConfiguration disabledConfig = CliConfiguration.Load(["EnableLuaDecks=false"]);
        WindBot.WindBotRuntimeOptions disabledOptions = CliOptionsFactory.CreateWindBotRuntimeOptions(disabledConfig, cardRepo);
        AssertTrue(disabledOptions.LuaRuntime is null);

        // 2. 使用真实 NLua 5.4 运行时加载并执行仓库自带的 ExampleOldSchool.lua
        WindBot.Game.Duel duel = new();
        duel.Fields[0].Init(40, 15, 0);
        duel.Fields[1].Init(40, 15, 1);
        WindBot.Game.GameClient client = new(new WindBot.WindBotInfo { Deck = "ExampleOldSchool" }, cardRepo);
        WindBot.Game.GameAI ai = new(client, duel);

        try
        {
            // 同一宿主连续切换配置时，另一类脚本不能因共享 NLua 而重新启用。
            foreach (var (decks, dialogs) in new[] { (true, false), (false, true), (false, false), (true, true) })
            {
                var config = CliConfiguration.Load([$"EnableLuaDecks={decks}", $"EnableLuaDialogs={dialogs}"]);
                WindBot.WindBotRuntime.Configure(CliOptionsFactory.CreateWindBotRuntimeOptions(config, cardRepo));
                Assert.Equal(decks, WindBot.Game.AI.DecksManager.HasLuaRuntime);
                Assert.Equal(dialogs, WindBot.Game.AI.DialogsManager.HasLuaRuntime);
            }
            WindBot.WindBotRuntime.Configure(cliRuntimeOptions);

            using WindBot.Game.AI.Lua.LuaDeckExecutor exec =
                (WindBot.Game.AI.Lua.LuaDeckExecutor)WindBot.Game.AI.DecksManager.Instantiate(ai, duel);

            AssertEqual("AI_OldSchool", exec.Deck);
            AssertEqual("ExampleOldSchool", exec.Dsl.DeclaredDeckName);
            AssertEqual("Easy", exec.Dsl.DeclaredLevel);
            AssertEqual("YGOProSharp", exec.Dsl.DeclaredAuthor);

            // 具名回调可以后置定义，但不能被随后声明的规则组越过。
            var original = new WindBot.Game.AI.Decks.OldSchoolExecutor(ai, duel);
            Assert.Equal(original.Executors.Select(rule => (rule.Type, rule.CardId)),
                exec.Executors.Select(rule => (rule.Type, rule.CardId)));
            AssertEqual(6, exec.Executors.Count(e => e.Type == WindBot.Game.AI.ExecutorType.SummonOrSet));

            // 触发自定义 Lua 规则 should_activate_swords（敌方存在里侧怪兽 -> true）
            WindBot.Game.AI.CardExecutor swordsExec = exec.Executors.First(e =>
                e.Type == WindBot.Game.AI.ExecutorType.Activate && e.CardId == 72302403);
            WindBot.Game.ClientCard facedownEnemy = new(1000, CardLocation.MonsterZone, 0, (int)CardPosition.FaceDownDefence);
            duel.Fields[1].MonsterZone[0] = facedownEnemy;
            AssertTrue(swordsExec.Func());

            // 敌方仅剩低攻表侧怪兽且己方有高攻怪兽 -> false
            WindBot.Game.ClientCard weakEnemy = new(1001, CardLocation.MonsterZone, 0, (int)CardPosition.FaceUpAttack);
            duel.Fields[1].MonsterZone[0] = weakEnemy;
            WindBot.Game.ClientCard strongBot = new(1002, CardLocation.MonsterZone, 0, (int)CardPosition.FaceUpAttack);
            duel.Fields[0].MonsterZone[0] = strongBot;
            AssertFalse(swordsExec.Func());

            // 3. 验证真实 NLua 5.4 位运算与 Lua table 返回卡牌列表（TryConvertList<ClientCard>）
            const string lua54Script = """
                deck("Lua54FeatureCheck")
                    on_select_disfield(function(ctx, hint, count, available)
                        return (1 << 2) & available
                    end)
                    on_select_card(function(ctx, cards, min, max, hint, cancelable)
                        return { cards[1], cards[0] }
                    end)
                    on_select_position(function(ctx, cardId, positions)
                        return CardPosition.FaceUpDefence
                    end)
                deck_end()
                """;

            using WindBot.Game.AI.Lua.LuaDeckExecutor featureExec = new(
                ai,
                duel,
                NLuaRuntime.Instance,
                lua54Script,
                "Lua54FeatureCheck.lua",
                throwOnScriptError: true,
                targetDeckName: "Lua54FeatureCheck");

            AssertEqual(0x04U, featureExec.OnSelectDisfield(0, 1, 0x1FU));
            AssertEqual((int)CardPosition.FaceUpDefence, (int)featureExec.OnSelectPosition(1, [CardPosition.FaceUpAttack, CardPosition.FaceUpDefence]));

            WindBot.Game.ClientCard first = new(2001, CardLocation.Hand, 0);
            WindBot.Game.ClientCard second = new(2002, CardLocation.Hand, 1);
            IList<WindBot.Game.ClientCard> selected = featureExec.OnSelectCard([first, second], 2, 2, 0, false);
            AssertEqual(2, selected.Count);
            AssertEqual(2002, selected[0].Id);
            AssertEqual(2001, selected[1].Id);

            // 4. 验证仓库自带的 ExampleBlueEyes.lua 可被真实 NLua 5.4 加载并执行青眼规则
            WindBot.Game.GameClient blueEyesClient = new(new WindBot.WindBotInfo { Deck = "ExampleBlueEyes", Chat = false }, cardRepo);
            WindBot.Game.GameAI blueEyesAi = new(blueEyesClient, duel);
            using WindBot.Game.AI.Lua.LuaDeckExecutor blueEyesExec =
                (WindBot.Game.AI.Lua.LuaDeckExecutor)WindBot.Game.AI.DecksManager.Instantiate(blueEyesAi, duel);
            AssertEqual("AI_BlueEyes", blueEyesExec.Deck);
            AssertEqual("ExampleBlueEyes", blueEyesExec.Dsl.DeclaredDeckName);
            AssertTrue(blueEyesExec.Executors.Any(e => e.CardId == 38517737 && e.Type == WindBot.Game.AI.ExecutorType.SpSummon));
            AssertTrue(blueEyesExec.Executors.Any(e => e.CardId == 41620959 && e.Type == WindBot.Game.AI.ExecutorType.Activate));
        }
        finally
        {
            WindBot.Game.AI.DecksManager.ResetLua();
            WindBot.Game.AI.DialogsManager.ResetLua();
        }
    }

    [Fact]
    public void NLuaSandboxBlocksDangerousGlobalsInfiniteLoopsAndSupportsDualBrainHooks()
    {
        NLuaRuntime tightRuntime = new(maxInstructionBatches: 10, maxCallDurationMs: 250);
        using (ILuaScriptContext ctx = tightRuntime.CreateContext("sandbox_check"))
        {
            object? checkRes = ctx.DoString(
                "return (os == nil) and (io == nil) and (package == nil) and (debug == nil) and (dofile == nil) and (loadfile == nil) and (require == nil) and (luanet == nil)",
                "check_globals.lua");
            AssertTrue(checkRes is true);

            bool loopAborted = false;
            try
            {
                ctx.DoString("while true do end", "infinite_loop.lua");
            }
            catch (Exception ex) when (ex is TimeoutException || ex.InnerException is TimeoutException || ex.Message.Contains("沙箱上限", StringComparison.Ordinal))
            {
                loopAborted = true;
            }
            AssertTrue(loopAborted);
        }

        WindBot.Game.Duel duel = new();
        WindBot.Game.GameClient client = new(new WindBot.WindBotInfo { Name = "DualBrainBot" }, EmptyNamedCardRepository.Instance);
        WindBot.Game.GameAI ai = new(client, duel);
        const string luaScript = """
            deck("DualBrainTest")
                set_deckfile("AI_Yubel")
                on_rock_paper_scissors(function(ctx)
                    emit_thought("准备猜拳策略")
                    local ext = ask_external_agent("猜拳选择", {"剪刀", "石头", "布"})
                    if ext ~= nil then
                        return ext
                    end
                    return 2
                end)
            deck_end()
            """;

        using WindBot.Game.AI.Lua.LuaDeckExecutor exec = new(ai, duel, NLuaRuntime.Instance, luaScript, "DualBrainTest.lua", throwOnScriptError: true);
        exec.ExternalAgentHandler = req =>
        {
            AssertEqual("猜拳选择", req.Reason);
            AssertEqual(3, req.Candidates.Count);
            return 3;
        };

        int rps = exec.OnRockPaperScissors();
        AssertEqual(3, rps);
        AssertEqual(1, exec.ThoughtHistory.Count);
        AssertEqual("准备猜拳策略", exec.ThoughtHistory[0].Summary);
    }

    [Fact]
    public void CliMapsDockerEnvironmentVariables()
    {
        // 验证容器纯环境变量启动映射
        (string Key, string Value)[] testEnv =
        [
            ("YGOPRO_ROOT_PATH", "/app/data"),
            ("YGOPRO_GAME_PORT", "7921"),
            ("YGOPRO_MULTI_ROOM", "true"),
            ("YGOPRO_ENABLE_WEB", "true"),
            ("YGOPRO_ADMIN_HOST", "0.0.0.0"),
            ("YGOPRO_ADMIN_PORT", "7922"),
            ("YGOPRO_PORTAL_HOST", "0.0.0.0"),
            ("YGOPRO_PORTAL_PORT", "7923"),
            ("YGOPRO_PUBLIC_GAME_HOST", "duel.example.org"),
            ("YGOPRO_REQUIRE_HTTPS_COOKIE", "true"),
            ("YGOPRO_DB_PROVIDER", "Postgres"),
            ("YGOPRO_DB_CONNECTION_STRING", "Host=postgres;Database=ygoprosharp"),
            ("YGOPRO_REDIS_URL", "redis:6379"),
            ("YGOPRO_REPLAY_DIR", "/app/data/replays"),
            ("YGOPRO_BOOTSTRAP_ADMIN_USER", "docker_admin"),
            ("YGOPRO_BOOTSTRAP_ADMIN_PASSWORD", "DockerPass123"),
            ("YGOPRO_SESSION_TTL_HOURS", "36")
        ];

        Dictionary<string, string?> prevEnv = new(StringComparer.Ordinal);
        try
        {
            foreach ((string k, string v) in testEnv)
            {
                prevEnv[k] = Environment.GetEnvironmentVariable(k);
                Environment.SetEnvironmentVariable(k, v);
            }

            CliConfiguration emptyArgs = CliConfiguration.Load([]);
            AssertTrue(CliOptionsFactory.ShouldEnableWeb(emptyArgs));
            AssertTrue(CliOptionsFactory.ShouldEnableAdminPanel(emptyArgs));
            AssertTrue(CliOptionsFactory.ShouldEnableUserPortal(emptyArgs));
            AssertTrue(CliOptionsFactory.ShouldEnablePersistence(emptyArgs));

            ServerOptions srv = CliOptionsFactory.CreateServerOptions(emptyArgs);
            PersistenceOptions per = CliOptionsFactory.CreatePersistenceOptions(emptyArgs, srv);
            WebControlOptions web = CliOptionsFactory.CreateWebControlOptions(emptyArgs);
            UserPortalOptions portal = CliOptionsFactory.CreateUserPortalOptions(emptyArgs);

            AssertEqual("/app/data", srv.RootPath);
            AssertEqual(7921, srv.Port);
            AssertTrue(srv.EnableMultiRoom);

            AssertEqual((int)OperationalDbProvider.Postgres, (int)per.DbProvider);
            AssertEqual("Host=postgres;Database=ygoprosharp", per.ConnectionString);
            AssertEqual("redis:6379", per.RedisUrl!);
            AssertEqual("/app/data/replays", per.ReplayDirectory);
            AssertEqual("docker_admin", per.BootstrapAdminUser!);
            AssertEqual("DockerPass123", per.BootstrapAdminPassword!);
            AssertEqual(36, per.SessionTtlHours);

            AssertEqual("0.0.0.0", web.Host);
            AssertEqual(7922, web.Port);
            AssertEqual(7923, web.PortalPort!.Value);
            AssertTrue(web.RequireHttpsCookie);

            AssertEqual("0.0.0.0", portal.Host);
            AssertEqual(7923, portal.Port);
            AssertEqual(7922, portal.McpPortHint!.Value);
            AssertEqual("duel.example.org", portal.PublicGameHost!);
            AssertTrue(portal.RequireHttpsCookie);
        }
        finally
        {
            foreach ((string k, string? oldVal) in prevEnv)
                Environment.SetEnvironmentVariable(k, oldVal);
        }
    }
}
