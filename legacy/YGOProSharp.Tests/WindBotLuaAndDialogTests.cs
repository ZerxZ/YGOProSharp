namespace YGOProSharp.Tests;

public sealed partial class WindBotLuaAndDialogTests
{
    [Fact]
    public void WindBotLuaXmakeStyleDslSupportsScopesRulesAndHooks()
    {
        WindBot.Game.Duel duel = new();
        using WindBot.Game.GameClient client = new(new WindBot.WindBotInfo { Deck = "DeckBeta" }, TestNamedRepository());
        using WindBot.Game.GameAI ai = new(client, duel);

        int initCalls = 0;
        int newTurnCalls = 0;
        int disposeCalls = 0;
        bool betaDeferredRuleCalled = false;

        FakeLuaRuntime runtime = new(context =>
        {
            // 模拟类似 xmake.lua 的声明式脚本：
            // 顶层公共规则 + deck("DeckAlpha") ... deck_end() + deck("DeckBeta") ... deck_end()
            var deckFn = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["deck"]!;
            var deckEndFn = (WindBot.Game.AI.Lua.LuaDslAction0)context.Globals["deck_end"]!;
            var setDeckFile = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["set_deckfile"]!;
            var setLevel = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["set_level"]!;
            var setDescription = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["set_description"]!;
            var setAuthor = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["set_author"]!;
            var addDefault = (WindBot.Game.AI.Lua.LuaDslAction3)context.Globals["add_default"]!;
            var addExecutors = (WindBot.Game.AI.Lua.LuaDslAction3)context.Globals["add_executors"]!;
            var onActivate = (WindBot.Game.AI.Lua.LuaDslAction2)context.Globals["on_activate"]!;
            var onSummon = (WindBot.Game.AI.Lua.LuaDslAction2)context.Globals["on_summon"]!;
            var onInit = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["on_init"]!;
            var onNewTurn = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["on_new_turn"]!;
            var onSelectYesNo = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["on_select_yesno"]!;
            var onDispose = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["on_dispose"]!;

            // 顶层全局规则（对所有 deck 生效，仿照 xmake 顶层作用域）
            addDefault("Repos", "DefaultMonsterRepos", null);

            deckFn("DeckAlpha");
                setDeckFile("AI_Alpha");
                onActivate(1111, new FakeRawLuaClosure(_ => true));
            deckEndFn();

            deckFn("DeckBeta");
                setDeckFile("AI_Beta_Custom");
                setLevel("Hard");
                setDescription("xmake-style Lua deck");
                setAuthor("tester");
                // 先声明规则，引用脚本底部才定义的函数名
                onSummon(2222, "can_summon_beta");
                addExecutors("SummonOrSet", new object[] { 3333.0, 4444L }, null);
                onInit(new FakeRawLuaClosure(_ => { initCalls++; return null; }));
                onNewTurn((Action<WindBot.Game.AI.Lua.LuaDeckExecutor>)(_ => newTurnCalls++));
                onSelectYesNo(new FakeRawLuaClosure(args => (int)args[1]! == 7 ? false : null));
                onDispose(new FakeRawLuaClosure(_ => { disposeCalls++; return null; }));
            deckEndFn();

            // 在脚本尾部才定义函数，验证延迟解析
            context.Functions["can_summon_beta"] = new FakeLuaFunction(args =>
            {
                WindBot.Game.AI.Lua.LuaDeckExecutor exec = (WindBot.Game.AI.Lua.LuaDeckExecutor)args[0]!;
                betaDeferredRuleCalled = exec.CurrentCard != null && exec.CurrentCard.Id == 2222;
                return true;
            });
        });

        WindBot.Game.AI.Lua.InMemoryLuaDeckScriptProvider provider = new();
        provider.Add("DeckBeta", "-- xmake style multi-deck");

        try
        {
            WindBot.Game.AI.DecksManager.ResetLua();
            WindBot.Game.AI.DecksManager.ConfigureLua(runtime, provider);

            WindBot.Game.AI.Lua.LuaDeckExecutor exec = (WindBot.Game.AI.Lua.LuaDeckExecutor)WindBot.Game.AI.DecksManager.Instantiate(ai, duel);

            // 验证仅激活 DeckBeta，且 DecksManager 尊重脚本内的 set_deckfile("AI_Beta_Custom")
            AssertEqual("AI_Beta_Custom", exec.Deck);
            AssertEqual("DeckBeta", exec.Dsl.DeclaredDeckName);
            AssertEqual("Hard", exec.Dsl.DeclaredLevel);
            AssertEqual("xmake-style Lua deck", exec.Dsl.DeclaredDescription);
            AssertEqual("tester", exec.Dsl.DeclaredAuthor);
            AssertEqual(1, initCalls);

            // DeckAlpha 的 1111 规则不应生效，顶层 Repos + DeckBeta 的 2222/3333/4444 应按顺序生效
            AssertFalse(exec.Executors.Any(e => e.CardId == 1111));
            int reposIndex = exec.Executors.ToList().FindIndex(e => e.Type == WindBot.Game.AI.ExecutorType.Repos && e.CardId == -1);
            int summon2222Index = exec.Executors.ToList().FindIndex(e => e.Type == WindBot.Game.AI.ExecutorType.Summon && e.CardId == 2222);
            int sos3333Index = exec.Executors.ToList().FindIndex(e => e.Type == WindBot.Game.AI.ExecutorType.SummonOrSet && e.CardId == 3333);
            int sos4444Index = exec.Executors.ToList().FindIndex(e => e.Type == WindBot.Game.AI.ExecutorType.SummonOrSet && e.CardId == 4444);
            AssertTrue(reposIndex >= 0 && summon2222Index > reposIndex && sos3333Index > summon2222Index && sos4444Index > sos3333Index);

            exec.SetCard(WindBot.Game.AI.ExecutorType.Summon, new WindBot.Game.ClientCard(2222, CardLocation.Hand, 0), 0);
            AssertTrue(exec.Executors[summon2222Index].Func());
            AssertTrue(betaDeferredRuleCalled);

            exec.OnNewTurn();
            AssertEqual(1, newTurnCalls);
            AssertFalse(exec.OnSelectYesNo(7));
            AssertTrue(exec.OnSelectYesNo(8)); // nil 回退默认 true

            exec.Dispose();
            AssertEqual(1, disposeCalls);
            AssertTrue(runtime.CreatedContexts[0].Disposed);
            AssertTrue(runtime.CreatedContexts[0].TrackedFunctions.All(f => f.Disposed));
            VerifyRuleBindings(ai);
            VerifyDeckRegistrations();
        }
        finally
        {
            WindBot.Game.AI.DecksManager.ResetLua();
        }
    }

    [Fact]
    public void WindBotGameBehaviorDisposesLuaExecutorOnFailure()
    {
        FakeLuaRuntime runtime = new(context =>
        {
            context.Functions["OnDispose"] = new FakeLuaFunction(_ => throw new IOException("dispose failed"));
        });
        WindBot.Game.AI.Lua.InMemoryLuaDeckScriptProvider memoryProvider = new();
        memoryProvider.Add("LeakCheckDeck", "-- leak check");

        try
        {
            WindBot.Game.AI.DecksManager.ResetLua();
            WindBot.Game.AI.DecksManager.ConfigureLua(runtime, memoryProvider, throwOnScriptError: true);

            using WindBot.Game.GameClient client = new(new WindBot.WindBotInfo
            {
                Deck = "LeakCheckDeck",
                DeckFile = "missing_ydk_" + Guid.NewGuid().ToString("N")
            }, TestNamedRepository());

            var error = Assert.Throws<InvalidOperationException>(() => new WindBot.Game.GameBehavior(client, TestNamedRepository()));
            Assert.Contains(client.DeckFile, error.Message);
            AssertEqual(1, runtime.CreatedContexts.Count);
            AssertTrue(runtime.CreatedContexts[0].Disposed);
            VerifyLoadFailures(aiClient: client);
            VerifyLuaResourceOwnership(client);
        }
        finally
        {
            WindBot.Game.AI.DecksManager.ResetLua();
        }
    }

    [Fact]
    public void WindBotLuaDialogXmakeStyleDslSupportsScopesFallbackAndDynamicHooks()
    {
        string previousDirectory = Environment.CurrentDirectory;
        string tempDir = Path.Combine(Path.GetTempPath(), "YGOProSharpLuaDialogDsl_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(tempDir, "Dialogs"));
        File.WriteAllText(
            Path.Combine(tempDir, "Dialogs", "base-fallback.json"),
            """
            {
              "welcome": ["FALLBACK_WELCOME"],
              "deckerror": ["FALLBACK_DECK_ERROR:{0}"],
              "endturn": ["FALLBACK_END_TURN"],
              "surrender": ["FALLBACK_SURRENDER"],
              "facedownmonstername": "默认里侧怪兽"
            }
            """);

        int initCalls = 0;
        int disposeCalls = 0;
        bool initSawMergedFallback = false;

        FakeLuaRuntime runtime = new(context =>
        {
            var dialogFn = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["dialog"]!;
            var dialogEndFn = (WindBot.Game.AI.Lua.LuaDslAction0)context.Globals["dialog_end"]!;
            var setLocale = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["set_locale"]!;
            var setDescription = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["set_description"]!;
            var setAuthor = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["set_author"]!;
            var setFallback = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["set_fallback"]!;
            var setFacedown = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["set_facedown_monster_name"]!;
            var addWelcome = (WindBot.Game.AI.Lua.LuaDslAction3)context.Globals["add_welcome"]!;
            var setSummon = (WindBot.Game.AI.Lua.LuaDslAction3)context.Globals["set_summon"]!;
            var addAttack = (WindBot.Game.AI.Lua.LuaDslAction3)context.Globals["add_attack"]!;
            var clearLines = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["clear_lines"]!;
            var onInit = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["on_init"]!;
            var onSummon = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["on_summon"]!;
            var onDirectAttack = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["on_directattack"]!;
            var onCustom = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["on_custom"]!;
            var onMessage = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["on_message"]!;
            var onDispose = (WindBot.Game.AI.Lua.LuaDslAction1)context.Globals["on_dispose"]!;

            // 顶层共享设置
            setFacedown("顶层里侧怪兽");

            dialogFn("PersonaAlpha");
                addWelcome("ALPHA_ONLY", null, null);
            dialogEndFn();

            dialogFn("PersonaBeta");
                setLocale("zh-CN");
                setDescription("xmake-style persona");
                setAuthor("tester");
                setFallback("base-fallback");
                addWelcome("BETA_WELCOME", null, null);
                setSummon("STATIC_SUMMON:{0}", null, null);
                addAttack("{0}->ATK->{1}", null, null);
                // 清空 endturn，验证显式 clear_lines 阻止回退继承
                clearLines("endturn");
                // 延迟解析函数名
                onSummon("format_beta_summon");
                onDirectAttack(new FakeRawLuaClosure(args =>
                {
                    string attacker = (string)args[1]!;
                    return attacker == "Silent" ? "" : null;
                }));
                onCustom(new FakeRawLuaClosure(args => $"CUSTOM#{args[1]}:{args[2]}"));
                onMessage(new FakeRawLuaClosure(args =>
                {
                    string eventName = (string)args[1]!;
                    string text = (string)args[2]!;
                    return eventName == "welcome" ? "[PREFIX]" + text : null;
                }));
                onInit(new FakeRawLuaClosure(args =>
                {
                    initCalls++;
                    var ctx = (WindBot.Game.AI.Lua.LuaDialogContext)args[0]!;
                    initSawMergedFallback = ctx.GetLines("surrender").Contains("FALLBACK_SURRENDER");
                    return null;
                }));
                onDispose(new FakeRawLuaClosure(_ =>
                {
                    disposeCalls++;
                    return null;
                }));
            dialogEndFn();

            // 在脚本尾部定义具名回调
            context.Functions["format_beta_summon"] = new FakeLuaFunction(args =>
            {
                string monster = (string)args[1]!;
                return monster == "BlueEyes" ? "SPECIAL_BLUE_EYES" : null;
            });
        });

        WindBot.Game.AI.Lua.InMemoryLuaDialogScriptProvider provider = new();
        provider.Add("PersonaBeta", "-- xmake dialog dsl");

        try
        {
            Environment.CurrentDirectory = tempDir;
            WindBot.Game.AI.DialogsManager.ResetLua();
            WindBot.Game.AI.DialogsManager.ConfigureLua(runtime, provider);

            (InMemoryNetworkTransport clientTransport, InMemoryNetworkTransport serverTransport) =
                InMemoryNetworkTransport.CreatePair();
            using WindBot.Game.GameClient client = new(
                new WindBot.WindBotInfo { Name = "BetaBot", Deck = "AI_OldSchool", Dialog = "PersonaBeta", Chat = true, ChatIntervalMilliseconds = 0, DuelStartChatDelayMilliseconds = 0 },
                TestNamedRepository(),
                clientTransport);

            WindBot.Game.AI.Dialogs? dialogs = null;
            List<string> chats = CaptureDialogChatMessages(client, clientTransport, serverTransport, c =>
            {
                WindBot.Game.Duel duel = new();
                duel.Turn = 3;
                dialogs = new WindBot.Game.AI.Dialogs(c, duel);

                AssertTrue(dialogs.LuaScript != null);
                AssertEqual("PersonaBeta", dialogs.LuaScript!.Dsl.DeclaredDialogName);
                AssertEqual("zh-CN", dialogs.LuaScript.Dsl.DeclaredLocale);
                AssertEqual("xmake-style persona", dialogs.LuaScript.Dsl.DeclaredDescription);
                AssertEqual("tester", dialogs.LuaScript.Dsl.DeclaredAuthor);
                AssertEqual("顶层里侧怪兽", dialogs.FacedownMonsterName);
                AssertEqual(2, initCalls); // 1 次来自 GameBehavior 内 GameAI，1 次来自显式 dialogs
                AssertTrue(initSawMergedFallback);

                dialogs.SendWelcome();
                dialogs.SendDeckSorry("BadCard");
                dialogs.SendEndTurn();
                dialogs.SendSummon("BlueEyes");
                dialogs.SendSummon("OtherMonster");
                dialogs.SendAttack("Dragon", "monster");
                dialogs.SendDirectAttack("Silent");
                dialogs.SendCustomChat(2, "OK");
            });

            AssertEqual(6, chats.Count);
            AssertEqual("[PREFIX]BETA_WELCOME", chats[0]);
            AssertEqual("FALLBACK_DECK_ERROR:BadCard", chats[1]);
            AssertEqual("SPECIAL_BLUE_EYES", chats[2]);
            AssertEqual("STATIC_SUMMON:OtherMonster", chats[3]);
            AssertEqual("Dragon->ATK->顶层里侧怪兽", chats[4]);
            AssertEqual("CUSTOM#2:OK", chats[5]);

            dialogs!.Dispose();
            client.Dispose();
            AssertEqual(2, disposeCalls);
            AssertTrue(dialogs.LuaScript == null);
            // 确认 XLua 释放安全：全部上下文与 ILuaFunction 均已释放
            AssertTrue(runtime.CreatedContexts.All(c => c.Disposed));
            AssertTrue(runtime.CreatedContexts.All(c => c.TrackedFunctions.All(f => f.Disposed)));
            VerifyDialogFallbacks(tempDir);
            VerifyDialogLifecycle();
            VerifyDialogHookSelection();
        }
        finally
        {
            WindBot.Game.AI.DialogsManager.ResetLua();
            Environment.CurrentDirectory = previousDirectory;
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void WindBotBundledDecksAndDialogsAssetsLoadFromOutputDirectory()
    {
        string decksDir = Path.Combine(AppContext.BaseDirectory, "Decks");
        string dialogsDir = Path.Combine(AppContext.BaseDirectory, "Dialogs");

        AssertTrue(Directory.Exists(decksDir));
        AssertTrue(Directory.Exists(dialogsDir));

        string[] deckFiles = Directory.GetFiles(decksDir, "*.ydk");
        string[] dialogFiles = Directory.GetFiles(dialogsDir, "*.json");
        AssertTrue(deckFiles.Length >= 71);
        AssertTrue(dialogFiles.Length >= 20);

        // 验证通过 WindBotRuntime.ReadFile 直接解析内置 .ydk 文件
        using (FileStream oldSchool = WindBot.WindBotRuntime.ReadFile("Decks", "AI_OldSchool", "ydk"))
        {
            AssertTrue(oldSchool.Length > 0);
        }

        // 验证全部内置 Dialogs JSON 均可正常反序列化
        foreach (string dialogFile in dialogFiles)
        {
            string dialogName = Path.GetFileNameWithoutExtension(dialogFile);
            using WindBot.Game.GameClient client = new(new WindBot.WindBotInfo
            {
                Dialog = dialogName,
                Chat = false
            }, TestNamedRepository());

            using WindBot.Game.AI.Dialogs dialogs = new(client);
            using var json = JsonDocument.Parse(File.ReadAllText(dialogFile));
            foreach (var field in json.RootElement.EnumerateObject())
            {
                if (field.Value.ValueKind == JsonValueKind.Array)
                    Assert.Equal(field.Value.EnumerateArray().Select(line => line.GetString()), dialogs.GetLines(field.Name));
            }
            dialogs.SendWelcome();
        }

        VerifyBundledDialogScripts(dialogsDir);
    }
}
