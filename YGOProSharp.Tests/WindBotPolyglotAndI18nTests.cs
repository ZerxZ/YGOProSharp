using System.Text.Json.Nodes;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Lua;
using WindBot.Game.AI.Polyglot;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;
using WindBotClientCard = WindBot.Game.ClientCard;

namespace YGOProSharp.Tests;

public sealed class WindBotPolyglotAndI18nTests
{
    [Fact]
    public void PolyglotJsonRpcExecutorSupportsHybridRulesHooksSideChannelsFogOfWarAndFallback()
    {
        INamedCardRepository zhCards = new InMemoryNamedCardRepository(
        [
            new NamedCard(89631139, 3, 0, 0xdd, (int)(CardType.Monster | CardType.Normal), 8, 0, 0, (int)CardRace.Dragon, (int)CardAttribute.Light, 3000, 2500, 0, "青眼白龙", "以高攻击力著称的传说之龙。"),
            new NamedCard(48800175, 3, 0, 0, (int)CardType.Spell, 0, 0, 0, 0, 0, 0, 0, 0, "龙觉醒旋律", "丢弃1张手卡发动。"),
            new NamedCard(5318639, 3, 0, 0, (int)(CardType.Spell | CardType.QuickPlay), 0, 0, 0, 0, 0, 0, 0, 0, "旋风", "破坏场上1张魔陷。")
        ]);

        CardDatabase.ClearLocaleRepositories();
        CardDatabase.Initialize(zhCards);
        DecksManager.ClearExecutorProviders();

        string tempDeckFile = Path.Combine(Path.GetTempPath(), $"PyHybrid_{Guid.NewGuid():N}.ydk");
        File.WriteAllText(tempDeckFile, "#main\n89631139\n48800175\n5318639\n#extra\n!side\n");

        try
        {
            bool transportDisposed = false;
            JsonObject? lastCardRuleState = null;
            List<LuaThoughtEntry> capturedThoughts = new();
            void OnThought(LuaThoughtEntry t) => capturedThoughts.Add(t);
            LuaDeckExecutor.GlobalThoughtEmitted += OnThought;

            try
            {
                JsonRpcDeckExecutorProvider rpcProvider = new("python");
                rpcProvider.Register(new JsonRpcDeckDefinition
                {
                    Name = "PyHybridBlueEyes",
                    DeckFile = tempDeckFile,
                    Language = "python",
                    Level = "Hard",
                    EndpointDescription = "inmemory://py-blue-eyes",
                    TimeoutMilliseconds = 500,
                    AllowOverride = false,
                    TransportFactory = () => new InMemoryJsonRpcBotTransport(
                        req =>
                        {
                            long id = req["id"]!.GetValue<long>();
                            string method = req["method"]!.GetValue<string>();
                            JsonObject @params = req["params"] as JsonObject ?? new JsonObject();

                            if (method == "windbot/initialize")
                            {
                                return new JsonObject
                                {
                                    ["jsonrpc"] = "2.0",
                                    ["id"] = id,
                                    ["result"] = new JsonObject
                                    {
                                        ["deckFile"] = tempDeckFile,
                                        ["hooks"] = new JsonArray("OnRockPaperScissors", "OnSelectHand", "OnSelectCard", "OnSelectYesNo", "OnDispose"),
                                        ["rules"] = new JsonArray(
                                            new JsonObject { ["type"] = "Activate", ["cardId"] = 48800175, ["ruleId"] = "melody_rule" },
                                            new JsonObject { ["type"] = "Summon", ["cardId"] = 5318639, ["defaultRule"] = "DefaultMonsterSummon" })
                                    }
                                };
                            }

                            if (method == "windbot/card_rule")
                            {
                                lastCardRuleState = @params["state"] as JsonObject;
                                return new JsonObject
                                {
                                    ["jsonrpc"] = "2.0",
                                    ["id"] = id,
                                    ["result"] = new JsonObject
                                    {
                                        ["execute"] = true,
                                        ["thought"] = "Python 策略触发龙觉醒旋律",
                                        ["chat"] = "粉碎！玉碎！大喝彩！"
                                    }
                                };
                            }

                            if (method == "windbot/hook")
                            {
                                string hook = @params["hook"]!.GetValue<string>();
                                JsonObject hookResult = hook switch
                                {
                                    "OnRockPaperScissors" => new JsonObject { ["choice"] = 3 },
                                    "OnSelectHand" => new JsonObject { ["goFirst"] = false },
                                    "OnSelectYesNo" => @params["description"]!.GetValue<int>() == 777
                                        ? new JsonObject { ["yes"] = false }
                                        : new JsonObject { ["handled"] = false }, // 验证未处理时平滑回退 DefaultExecutor
                                    "OnSelectCard" => new JsonObject
                                    {
                                        ["selectedIndices"] = new JsonArray(1),
                                        ["thought"] = $"提示语: {@params["hintText"]!.GetValue<string>()}"
                                    },
                                    _ => new JsonObject { ["handled"] = false }
                                };

                                return new JsonObject
                                {
                                    ["jsonrpc"] = "2.0",
                                    ["id"] = id,
                                    ["result"] = hookResult
                                };
                            }

                            return new JsonObject
                            {
                                ["jsonrpc"] = "2.0",
                                ["id"] = id,
                                ["result"] = new JsonObject()
                            };
                        },
                        onDispose: () => transportDisposed = true)
                });

                DecksManager.RegisterExecutorProvider(rpcProvider);

                // 1. 验证多语言卡组进入统一目录与名称列表
                IReadOnlyList<DecksManager.DeckCatalogItem> catalog = DecksManager.GetRegisteredDecks();
                AssertTrue(catalog.Any(d => d.Name == "PyHybridBlueEyes" && d.Kind == "python" && d.Level == "Hard"));
                AssertTrue(DecksManager.GetRegisteredDeckNames().Contains("PyHybridBlueEyes"));

                using WindBotDirectClient direct = new(new WindBotInfo
                {
                    Name = "KaibaPy",
                    Deck = "PyHybridBlueEyes",
                    Locale = "zh_cn",
                    Chat = true
                }, zhCards);
                direct.Start(pumpInitialHandshake: true);
                _ = direct.DrainCtosPackets();
                GameClient client = direct.Client;

                Duel duel = new();
                duel.Fields[0].Init(0, 40, 15);
                duel.Fields[1].Init(1, 40, 15);
                // 对手场上放置一张里侧未知怪兽 (Id == 0)，验证战争迷雾不会向外部跨语言进程泄露任何暗牌信息
                duel.Fields[1].MonsterZone[0] = new WindBotClientCard(0, CardLocation.MonsterZone, 0, (int)CardPosition.FaceDownDefence)
                {
                    Controller = 1
                };
                // 己方手牌放置青眼白龙，验证多语种卡名正常序列化
                duel.Fields[0].Hand.Add(new WindBotClientCard(89631139, CardLocation.Hand, 0) { Controller = 0 });

                using GameAI ai = new(client, duel);
                Executor instantiated = DecksManager.Instantiate(ai, duel);
                ai.Executor = instantiated;

                JsonRpcDeckExecutor rpcExec = (JsonRpcDeckExecutor)instantiated;
                AssertEqual(tempDeckFile, rpcExec.Deck);
                AssertEqual("zh-CN", rpcExec.ActiveLocale);

                // 2. 验证钩子调用与 handled=false 兜底回退
                AssertEqual(3, rpcExec.OnRockPaperScissors());
                AssertFalse(rpcExec.OnSelectHand());
                AssertFalse(rpcExec.OnSelectYesNo(777));
                AssertTrue(rpcExec.OnSelectYesNo(888)); // 回退基类 true

                // 3. 验证单卡规则回调、中文卡名/战争迷雾序列化及 thought/chat 侧信道
                WindBotClientCard melody = new(48800175, CardLocation.Hand, 1) { Controller = 0 };
                rpcExec.SetCard(ExecutorType.Activate, melody, 0);
                CardExecutor melodyRule = rpcExec.Executors.First(e => e.CardId == 48800175 && e.Type == ExecutorType.Activate);
                AssertTrue(melodyRule.Func());
                IReadOnlyList<byte[]> ctosPackets = direct.DrainCtosPackets();
                AssertTrue(ctosPackets.Any(p => p.Length > 1 && p[0] == (byte)YGOProSharp.Protocol.Enums.CtosMessage.Chat));

                AssertTrue(lastCardRuleState is not null);
                AssertEqual("zh-CN", lastCardRuleState!["locale"]!.GetValue<string>());
                AssertEqual("青眼白龙", lastCardRuleState["bot"]!["hand"]![0]!["name"]!.GetValue<string>());
                JsonObject enemyFacedown = (JsonObject)lastCardRuleState["enemy"]!["monsterZone"]![0]!;
                AssertEqual(0, enemyFacedown["id"]!.GetValue<int>());
                AssertTrue(enemyFacedown["isFaceDown"]!.GetValue<bool>());
                AssertEqual("里侧表示怪兽", enemyFacedown["name"]!.GetValue<string>());

                // 4. 验证内置 DefaultExecutor 零 RPC 规则委托 (DefaultMonsterSummon)
                WindBotClientCard lowLevelMonster = new(5318639, CardLocation.Hand, 2) { Controller = 0 };
                rpcExec.SetCard(ExecutorType.Summon, lowLevelMonster, 0);
                CardExecutor summonRule = rpcExec.Executors.First(e => e.CardId == 5318639 && e.Type == ExecutorType.Summon);
                AssertTrue(summonRule.Func());

                // 5. 验证选卡钩子携带本地化 HintMsg 提示文本
                WindBotClientCard c0 = new(89631139, CardLocation.Hand, 0);
                WindBotClientCard c1 = new(48800175, CardLocation.Hand, 1);
                IList<WindBotClientCard> selected = rpcExec.OnSelectCard([c0, c1], 1, 1, HintMsg.AddToHand, cancelable: false);
                AssertEqual(1, selected.Count);
                AssertEqual(48800175, selected[0].Id);
                AssertTrue(capturedThoughts.Any(t => t.Summary.Contains("选择加入手牌的卡片", StringComparison.Ordinal)));
            }
            finally
            {
                LuaDeckExecutor.GlobalThoughtEmitted -= OnThought;
            }

            AssertTrue(transportDisposed);
        }
        finally
        {
            DecksManager.ClearExecutorProviders();
            CardDatabase.ClearLocaleRepositories();
            if (File.Exists(tempDeckFile))
                File.Delete(tempDeckFile);
        }
    }

    [Fact]
    public void PolyglotManifestDiscoveryBlocksProcessTransportByDefaultForSecurity()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "WindBotPolyglotManifest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            File.WriteAllText(Path.Combine(tempDir, "HttpTsDeck.deck.json"), """
                {
                  "name": "TsSkyStriker",
                  "deck": "SkyStriker",
                  "language": "typescript",
                  "transport": "http",
                  "endpoint": "http://127.0.0.1:18765/windbot"
                }
                """);

            File.WriteAllText(Path.Combine(tempDir, "BlockedStdio.deck.json"), """
                {
                  "name": "UnsafeStdioBot",
                  "deck": "Blue-Eyes",
                  "language": "python",
                  "transport": "stdio",
                  "command": "python",
                  "args": ["bot.py"]
                }
                """);

            JsonRpcDeckExecutorProvider safeProvider = new(
                kind: "jsonrpc",
                manifestDirectories: [tempDir],
                allowProcessTransport: false);

            IReadOnlyList<ExternalDeckDescriptor> loaded = safeProvider.GetRegisteredDecks();
            // HTTP 清单正常加载，而未授权的 stdio 子进程清单被默认安全策略拒绝
            AssertTrue(loaded.Any(d => d.Name == "TsSkyStriker" && d.Kind == "typescript"));
            AssertFalse(loaded.Any(d => d.Name == "UnsafeStdioBot"));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void MultiLocaleBotsResolveIndependentCardNamesDialogsAndHintsConcurrently()
    {
        INamedCardRepository defaultEn = new InMemoryNamedCardRepository(
            [new NamedCard(89631139, 3, 0, 0xdd, 0x11, 8, 0, 0, 1, 1, 3000, 2500, 0, "Blue-Eyes White Dragon", "Legendary dragon.")]);
        INamedCardRepository zhCn = new InMemoryNamedCardRepository(
            [new NamedCard(89631139, 3, 0, 0xdd, 0x11, 8, 0, 0, 1, 1, 3000, 2500, 0, "青眼白龙", "传说之龙。")]);
        INamedCardRepository zhTw = new InMemoryNamedCardRepository(
            [new NamedCard(89631139, 3, 0, 0xdd, 0x11, 8, 0, 0, 1, 1, 3000, 2500, 0, "青眼白龍", "傳說之龍。")]);
        INamedCardRepository jaJp = new InMemoryNamedCardRepository(
            [new NamedCard(89631139, 3, 0, 0xdd, 0x11, 8, 0, 0, 1, 1, 3000, 2500, 0, "青眼の白龍", "伝説のドラゴン。")]);
        INamedCardRepository koKr = new InMemoryNamedCardRepository(
            [new NamedCard(89631139, 3, 0, 0xdd, 0x11, 8, 0, 0, 1, 1, 3000, 2500, 0, "푸른 눈의 백룡", "전설의 드래곤.")]);

        CardDatabase.ClearLocaleRepositories();
        CardDatabase.Initialize(defaultEn);
        CardDatabase.RegisterLocaleRepository("zh-CN", zhCn);
        CardDatabase.RegisterLocaleRepository("zh-TW", zhTw);
        CardDatabase.RegisterLocaleRepository("ja-JP", jaJp);
        CardDatabase.RegisterLocaleRepository("ko-KR", koKr);

        try
        {
            (string InputLocale, string ExpectedCanonical, string ExpectedCardName, string ExpectedFacedown)[] cases =
            [
                ("chs", "zh-CN", "青眼白龙", "怪兽"),
                ("zh_TW", "zh-TW", "青眼白龍", "裏側表示怪獸"),
                ("jp", "ja-JP", "青眼の白龍", "裏側表示モンスター"),
                ("kr", "ko-KR", "푸른 눈의 백룡", "뒷면 표시 몬스터"),
                ("en", "en-US", "Blue-Eyes White Dragon", "face-down monster")
            ];

            foreach (var item in cases)
            {
                GameClient client = new(new WindBotInfo
                {
                    Name = $"Bot_{item.ExpectedCanonical}",
                    Dialog = "default",
                    Locale = item.InputLocale,
                    Chat = true
                }, defaultEn);

                Duel duel = new();
                using Dialogs dialogs = new(client, duel);

                AssertEqual(item.ExpectedCanonical, dialogs.Locale);
                AssertEqual(item.ExpectedCardName, client.ResolveCardName(89631139));
                AssertTrue(dialogs.GetLines("newturn").Count > 0);
                AssertTrue(dialogs.GetLines("summon").Count > 0);
                AssertEqual(item.ExpectedFacedown, dialogs.FacedownMonsterName);

                LuaI18nHelper luaHelper = new(client);
                AssertEqual(item.ExpectedCanonical, luaHelper.Locale);
                AssertEqual(item.ExpectedCardName, luaHelper.CardName(89631139));
                AssertTrue(!string.IsNullOrWhiteSpace(luaHelper.Phase((int)DuelPhase.Main1)));
                AssertTrue(!string.IsNullOrWhiteSpace(luaHelper.Hint(HintMsg.Destroy)));
            }
        }
        finally
        {
            CardDatabase.ClearLocaleRepositories();
        }
    }
}
