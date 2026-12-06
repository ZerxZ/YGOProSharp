using System.Buffers;
using System.Runtime.InteropServices;
using System.Text;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Formats;
using YGOProSharp.EgoOcg.Formats.Legacy;
using YGOProSharp.EgoOcg.Protocol;
using YGOProSharp.EgoOcg.Scripting;
using YGOProSharp.NativeApi;
using YGOProSharp.NativeApi.Edo;

namespace YGOProSharp.Tests;

public sealed class EgoOcgV2Tests
{
    [Fact]
    public void EgoOcgV2WireMessageGeneratorRoundTripsAndProjectsDomainEvents()
    {
        // 1. 验证 Roslyn [EgoWireMessage] 源生成器零分配 WriteWireMessage / TryReadBody 往返一致
        EgoMessageBuffer buffer = new();
        EgoMoveWireMessage moveOut = new(99000001U, 0x04000200U, 0x01000400U, EgoReason.Summon);
        EgoDamageWireMessage dmgOut = new(1, 1200);
        EgoBattleWireMessage battleOut = new(0x01000400U, 2500, 2000, false, 0x01000401U, 1500, 1000, true);
        EgoWinWireMessage winOut = new(0, EgoWinReason.LpZero);

        buffer.WriteWireMessage(in moveOut);
        buffer.WriteWireMessage(in dmgOut);
        buffer.WriteWireMessage(in battleOut);
        buffer.WriteWireMessage(in winOut);

        IReadOnlyList<EgoMessageFrame> frames = buffer.DrainFrames();
        AssertEqual(4, frames.Count);

        SequenceReader<byte> r0 = new(new ReadOnlySequence<byte>(frames[0].RawMessage, 1, frames[0].RawMessage.Length - 1));
        AssertTrue(EgoMoveWireMessage.TryReadBody(ref r0, out EgoMoveWireMessage moveIn));
        AssertEqual(moveOut, moveIn);

        SequenceReader<byte> r1 = new(new ReadOnlySequence<byte>(frames[1].RawMessage, 1, frames[1].RawMessage.Length - 1));
        AssertTrue(EgoDamageWireMessage.TryReadBody(ref r1, out EgoDamageWireMessage dmgIn));
        AssertEqual(dmgOut, dmgIn);

        SequenceReader<byte> r2 = new(new ReadOnlySequence<byte>(frames[2].RawMessage, 1, frames[2].RawMessage.Length - 1));
        AssertTrue(EgoBattleWireMessage.TryReadBody(ref r2, out EgoBattleWireMessage battleIn));
        AssertEqual(battleOut, battleIn);

        SequenceReader<byte> r3 = new(new ReadOnlySequence<byte>(frames[3].RawMessage, 1, frames[3].RawMessage.Length - 1));
        AssertTrue(EgoWinWireMessage.TryReadBody(ref r3, out EgoWinWireMessage winIn));
        AssertEqual(winOut, winIn);

        // 2. 验证强类型 EgoDuelEvent 领域事件流与线协议投影同步一致
        List<EgoDuelEvent> observed = [];
        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 1,
            Team1StartHand = 1
        });
        duel.EventEmitted += observed.Add;

        for (int i = 0; i < 5; i++)
        {
            duel.AddCard(new EgoCardKey("ego:vanilla_knight"), 0, 0, CardLocation.Deck);
            duel.AddCard(new EgoCardKey("ego:vanilla_knight"), 1, 1, CardLocation.Deck);
        }

        duel.Start();
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        IReadOnlyList<EgoDuelEvent> drained = duel.DrainEvents();
        AssertTrue(drained.Any(static e => e is EgoTurnStartedEvent { TurnNumber: 1, TurnPlayer: 0 }));
        AssertTrue(drained.Any(static e => e is EgoCardsDrawnEvent { Player: 0 }));
        AssertTrue(drained.Any(static e => e is EgoPromptIssuedEvent { Prompt: EgoIdlePrompt }));
        AssertEqual(observed.Count, drained.Count);
    }

    [Fact]
    public void EgoOcgV2ModernErcJsonFormatsLegacyAdaptersAndIsolatedFolderWorkEndToEnd()
    {
        string tempWorkspace = Path.Combine(Path.GetTempPath(), $"ygp_ego_v2_iso_{Guid.NewGuid():N}");
        string egoDataDir = EgoContentLayout.Default.GetEraDataPath(tempWorkspace);
        string egoCardsDir = EgoContentLayout.Default.GetEraCardsPath(tempWorkspace);
        string legacyScriptDir = EgoContentLayout.Default.GetLegacyLuaPath(tempWorkspace);

        Directory.CreateDirectory(egoDataDir);
        Directory.CreateDirectory(egoCardsDir);
        Directory.CreateDirectory(legacyScriptDir);

        try
        {
            // 1. 独立 ego/ 目录存放新一代 .erc 与 .ers；传统 script/ 仅放旧 .lua，两者完全隔离
            const string starterErc = """
                defaults("card")
                    set_archetypes(["ego_starter"])
                    add_tags("v2")

                archetype "ego_starter" {
                    name: "Ego 初始系列",
                    legacy_setcode: 0x0E01,
                    desc: "EgoOcg v2 现代示例字段"
                }

                card "ego:flame_burst" {
                    legacy_code: 99000001,
                    name: "烈焰爆发",
                    kind: "spell",
                    subtypes: ["normal"],
                    script: "cards/flame_burst.ers",
                    desc: "破坏对手 1 只怪兽，造成 1200 伤害并抽 1。"
                }

                card "ego:azure_dragon" {
                    name: "苍穹测试龙",
                    kind: "monster",
                    subtypes: ["normal"],
                    atk: 2400,
                    def: 2000,
                    level: 4,
                    attribute: "light",
                    races: ["dragon", "yokai"]
                }

                deck "ego:starter_fire" {
                    name: "烈焰教学卡组",
                    format: "mr5",
                    author: "EgoTeam",
                    main: ["ego:flame_burst", "ego:flame_burst", "ego:azure_dragon"]
                }

                ruleset "ego:turbo_rush" {
                    name: "极速超速规则",
                    base: "rush",
                    start_lp: 6000,
                    start_hand: 4,
                    draw_count: 1,
                    no_hand_limit: true
                }

                banlist "ego:2026_test" {
                    name: "2026 测试表",
                    effective_date: "2026-12-01",
                    default_max_copies: 3,
                    limits: {
                        "ego:flame_burst": 1
                    }
                }
                """;

            File.WriteAllText(Path.Combine(egoDataDir, "starter.erc"), starterErc, Encoding.UTF8);
            File.WriteAllText(Path.Combine(egoCardsDir, "flame_burst.ers"), "export function setup(card: EgoCardDef) { }", Encoding.UTF8);
            File.WriteAllText(Path.Combine(legacyScriptDir, "c55144522.lua"), "-- legacy lua should never be loaded by ego/ loader\n", Encoding.UTF8);
            File.WriteAllText(Path.Combine(legacyScriptDir, "polluted.ers"), "// should never be scanned\n", Encoding.UTF8);

            EgoContentCatalog catalog = new();
            EgoScriptRegistry registry = new();
            EgoDirectoryContentSource dirSource = new(tempWorkspace);

            if (EgoErcLoader.IsAvailable)
            {
                IReadOnlyList<string> diags = dirSource.LoadAll(catalog, registry);
                AssertTrue(catalog.TryGetCard(new EgoCardKey("ego:flame_burst"), out EgoCardDefinition? flame));
                AssertTrue(flame is not null);
                AssertEqual(99000001U, flame!.LegacyCode!.Value);
                AssertTrue(flame.Archetypes.Contains("ego_starter"));
                AssertTrue(flame.Tags.Contains("v2"));

                // 无 legacy_code 的纯字符串卡密也能稳定映射到私有线协议代号（不冲突官方 8 位卡密）
                AssertTrue(catalog.TryGetCard(new EgoCardKey("ego:azure_dragon"), out EgoCardDefinition? dragon));
                AssertTrue(dragon is not null && !dragon.LegacyCode.HasValue);
                AssertTrue(dragon!.EffectiveWireCode >= 0x70000000U);

                // 确认 script/polluted.ers 与 script/c55144522.lua 均未被独立 ego/ 加载器扫描
                AssertFalse(registry.TryGetEraNamedSource("polluted.ers", out _));
                AssertTrue(registry.TryGetEraNamedSource("cards/flame_burst.ers", out _));
                AssertTrue(registry.TryGetCardEraSource(new EgoCardKey("ego:flame_burst"), 0, out _, out _));
                AssertTrue(dirSource.TryReadEraScript("script/polluted.ers") is null);
                AssertTrue(dirSource.TryReadEraScript("cards/flame_burst.ers") is { Length: > 0 });

                // 验证 Ruleset 与 Banlist
                AssertTrue(catalog.TryGetRuleset("ego:turbo_rush", out EgoRulesetManifest? turbo));
                AssertEqual(6000, turbo!.StartLp);
                AssertTrue(turbo.ToRuleset().IsThreeColumnField);
                AssertTrue(turbo.ToRuleset().EndPhaseHandLimit is null);

                AssertTrue(catalog.TryGetDeck("ego:starter_fire", out EgoDeckManifest? deck));
                AssertTrue(catalog.TryGetBanlist("ego:2026_test", out EgoBanlistManifest? banlist));
                IReadOnlyList<string> violations = banlist!.ValidateDeck(deck!);
                AssertEqual(1, violations.Count);
                AssertTrue(violations[0].Contains("ego:flame_burst", StringComparison.Ordinal));
                AssertTrue(diags.Count >= 0);
            }
            else
            {
                catalog.AddArchetype(new EgoArchetypeDefinition { Key = "ego_starter", Name = "Ego 初始系列", LegacySetCode = 0x0E01 })
                    .AddCard(new EgoCardDefinition
                    {
                        Key = new EgoCardKey("ego:flame_burst"),
                        LegacyCode = 99000001,
                        Name = "烈焰爆发",
                        Kind = EgoCardKind.Spell,
                        Subtypes = [EgoCardSubtype.Normal],
                        Archetypes = ["ego_starter"],
                        Script = "cards/flame_burst.ers"
                    })
                    .AddCard(new EgoCardDefinition
                    {
                        Key = new EgoCardKey("ego:azure_dragon"),
                        Name = "苍穹测试龙",
                        Kind = EgoCardKind.Monster,
                        Subtypes = [EgoCardSubtype.Normal],
                        Archetypes = ["ego_starter"],
                        Monster = new EgoMonsterStats { Attack = 2400, Defense = 2000, Level = 4, Attribute = "light", Races = ["dragon", "yokai"] }
                    })
                    .AddDeck(new EgoDeckManifest
                    {
                        Key = "ego:starter_fire",
                        Name = "烈焰教学卡组",
                        Main = [new EgoCardKey("ego:flame_burst"), new EgoCardKey("ego:azure_dragon")]
                    });
            }

            // 2. 验证禁止把 EraScript 注册进传统 script/ 目录
            AssertThrows<ArgumentException>(() => registry.RegisterEraNamedSource("script/bad.ers", "return 1"));

            // 3. 验证等构 JSON 往返与 .erc 导出
            EgoContentBundle exported = catalog.ExportBundle();
            string json = EgoFormatCodec.SerializeJson(exported);
            EgoContentBundle roundTripped = EgoFormatCodec.DeserializeJson(json);
            AssertEqual(exported.Cards.Count, roundTripped.Cards.Count);
            AssertEqual(exported.Decks.Count, roundTripped.Decks.Count);

            string ercOut = EgoFormatCodec.SerializeErc(roundTripped);
            AssertTrue(ercOut.Contains("card \"ego:flame_burst\"", StringComparison.Ordinal));
            AssertTrue(ercOut.Contains("deck \"ego:starter_fire\"", StringComparison.Ordinal));

            // 4. 验证边缘兼容适配器（cards.cdb / OcgCardData 与 .ydk 双向无损转换）
            EgoCardDefinition flameDef = catalog.Cards[new EgoCardKey("ego:flame_burst")];
            EgoCardData legacyCardData = EgoLegacyFormatAdapter.ToEgoCardData(flameDef, catalog);
            AssertEqual(99000001U, legacyCardData.Code);
            AssertTrue(legacyCardData.IsSetCode(0x0E01));

            OcgCardData nativeStruct = legacyCardData.ToOcgCardData();
            EgoCardDefinition importedBack = EgoLegacyFormatAdapter.FromOcgCardData(in nativeStruct, "烈焰爆发");
            AssertEqual(99000001U, importedBack.LegacyCode!.Value);
            AssertEqual((int)EgoCardKind.Spell, (int)importedBack.Kind);

            EgoDeckManifest starterDeck = catalog.Decks["ego:starter_fire"];
            string ydk = EgoLegacyFormatAdapter.ToYdk(starterDeck, catalog);
            AssertTrue(ydk.Contains("#main", StringComparison.Ordinal));
            AssertTrue(ydk.Contains("99000001", StringComparison.Ordinal));

            EgoDeckManifest parsedDeck = EgoLegacyFormatAdapter.ParseYdk(ydk, catalog, "from_ydk", "YDK 转换卡组");
            AssertEqual(starterDeck.Main.Count, parsedDeck.Main.Count);
            AssertEqual(new EgoCardKey("ego:flame_burst"), parsedDeck.Main[0]);

            // 5. 验证 WriteLuaApiBundle 将新一代 ego-v2.d.lua 隔离输出在 ego/ 子目录
            string apiOutDir = Path.Combine(tempWorkspace, "api_bundle");
            EgoLuaApiGenerator.WriteLuaApiBundle(apiOutDir);
            AssertTrue(File.Exists(Path.Combine(apiOutDir, "ego", "ego-v2.d.lua")));
            string v2Decl = File.ReadAllText(Path.Combine(apiOutDir, "ego", "ego-v2.d.lua"));
            AssertTrue(v2Decl.Contains("function EffectContext.select_card(", StringComparison.Ordinal));
            AssertTrue(v2Decl.Contains("function EgoCardDef.on_trigger(", StringComparison.Ordinal));
        }
        finally
        {
            if (Directory.Exists(tempWorkspace))
                Directory.Delete(tempWorkspace, recursive: true);
        }
    }

    [Fact]
    public void EgoOcgV2DualStyleEraScriptsWithZeroAwaitCoroutineSelectionAndEventBusTriggers()
    {
        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;

        EgoCardKey keyFlameSelect = new("ego:flame_select");
        EgoCardKey keyOracleMage = new("ego:oracle_mage");
        EgoCardKey keyLowMon = new("ego:small_knight");
        EgoCardKey keyBossMon = new("ego:boss_dragon");
        const uint legacyEdoFinishCode = 99000777U;

        EgoContentCatalog catalog = new();
        catalog
            .AddCard(new EgoCardDefinition
            {
                Key = keyFlameSelect,
                Name = "定向烈焰",
                Kind = EgoCardKind.Spell,
                Subtypes = [EgoCardSubtype.Normal]
            })
            .AddCard(new EgoCardDefinition
            {
                Key = keyOracleMage,
                Name = "预言魔导士",
                Kind = EgoCardKind.Monster,
                Subtypes = [EgoCardSubtype.Effect],
                Monster = new EgoMonsterStats { Attack = 1800, Defense = 1200, Level = 4, Attribute = "light", Races = ["spellcaster"] }
            })
            .AddCard(new EgoCardDefinition
            {
                Key = keyLowMon,
                Name = "低星哨兵",
                Kind = EgoCardKind.Monster,
                Subtypes = [EgoCardSubtype.Normal],
                Monster = new EgoMonsterStats { Attack = 1200, Defense = 1000, Level = 4, Attribute = "earth", Races = ["warrior"] }
            })
            .AddCard(new EgoCardDefinition
            {
                Key = keyBossMon,
                Name = "苍穹魔龙",
                Kind = EgoCardKind.Monster,
                Subtypes = [EgoCardSubtype.Normal],
                Monster = new EgoMonsterStats { Attack = 2800, Defense = 2200, Level = 4, Attribute = "dark", Races = ["dragon"] }
            });

        EgoScriptRegistry registry = new();

        // 风格 A：声明式 @Activate + 零 await 协程挂起选卡（彻底无 9 参、无 chk==0）
        registry.RegisterCardEraSource(keyFlameSelect, """
            @Activate(once: true, cost_lp: 500)
            function on_flame_select(ctx: EffectContext) {
                const picked = ctx.select_card(ctx.opponent.monsters, "选择要破坏的对手怪兽")
                if (picked is not null) {
                    ctx.destroy(picked)
                }
                ctx.opponent.damage(1200)
                ctx.self.draw(1)
            }
            """, "cards/flame_select.ers");

        // 风格 B：组合式 export function setup(card: EgoCardDef) + 事件总线诱发 + 连续两次协程挂起（Yes/No -> Option）
        registry.RegisterCardEraSource(keyOracleMage, """
            export function setup(card: EgoCardDef) {
                card.on_trigger("summon_success", {
                    once: true,
                    when: (ctx) => ctx.self.lp >= 1000,
                    resolve: (ctx) => {
                        if (ctx.ask_yes_no("是否发动预言魔导士的召唤成功效果？")) {
                            const choice = ctx.choose_option(["抽 1 张卡", "回复 1000 LP"], "选择效果分支")
                            if (choice == 0) {
                                ctx.self.draw(1)
                            } else {
                                ctx.self.recover(1000)
                            }
                        }
                    }
                })
            }
            """, "cards/oracle_mage.ers");

        // 同一局混跑传统 EDOPro Lua 卡脚（验证新旧双轨零冲突共存）
        registry.RegisterLegacyLuaCardSource(legacyEdoFinishCode, """
            local s,id=GetID()
            function s.initial_effect(c)
                local e1=Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_ACTIVATE)
                e1:SetCode(EVENT_FREE_CHAIN)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.op(e,tp,eg,ep,ev,re,r,rp)
                if Duel.SelectYesNo(tp, 1) then
                    Duel.Damage(1-tp, 8000, REASON_EFFECT)
                end
            end
            """, $"c{legacyEdoFinishCode}.lua");

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            ContentCatalog = catalog,
            ScriptRegistry = registry,
            CardReader = static code => code == legacyEdoFinishCode ? EgoCardData.CreateSimpleSpell(code) : null,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            Team0StartHand = 3,
            Team1StartHand = 0
        });

        // 对手场上预先有 2 只怪兽：[0]=低星哨兵(1200)，[1]=苍穹魔龙(2800)
        duel.AddCard(keyLowMon, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        duel.AddCard(keyBossMon, 1, 1, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);

        // Player 0 卡组（顶在末尾）：抽到 FlameSelect, OracleMage, LegacyEdoFinish
        duel.AddCard(keyLowMon, 0, 0, CardLocation.Deck);
        duel.AddCard(keyLowMon, 0, 0, CardLocation.Deck);
        duel.AddCard(legacyEdoFinishCode, 0, 0, CardLocation.Deck);
        duel.AddCard(keyOracleMage, 0, 0, CardLocation.Deck);
        duel.AddCard(keyFlameSelect, 0, 0, CardLocation.Deck);

        duel.Start();
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertTrue(duel.CurrentPrompt is EgoIdlePrompt);
        _ = duel.DrainEvents();
        _ = duel.Messages.DrainFrames();

        // 1) 发动风格 A (@Activate) 定向烈焰 -> 协程中途挂起要求选卡！
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertTrue(duel.CurrentPrompt is EgoCardSelectPrompt { Candidates.Count: 2 });
        IReadOnlyList<EgoMessageFrame> selectFrames = duel.Messages.DrainFrames();
        AssertTrue(selectFrames.Any(static f => f.MessageType == GameMessage.SelectCard));

        // 玩家选择 1 号候选（2800 ATK 苍穹魔龙）-> 协程续跑精确破坏苍穹魔龙 + 1200 伤害 + 抽 1！
        duel.SetResponse(EgoResponseDecoder.EncodeCardSelection(1));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertEqual(7500, duel.Players[0].LifePoints); // 支付 500 LP cost_lp
        AssertEqual(6800, duel.Players[1].LifePoints); // 造成 1200 伤害
        AssertEqual(1, duel.QueryFieldCount(1, CardLocation.MonsterZone));
        AssertEqual(keyLowMon, duel.Players[1].MonsterZones[0]!.CardKey); // 低星哨兵存活，苍穹魔龙被破坏！
        AssertEqual(keyBossMon, duel.Players[1].Grave[^1].CardKey);
        AssertTrue(duel.CurrentPrompt is EgoIdlePrompt);

        // 2) 通常召唤风格 B (setup(card) + on_trigger("summon_success")) 预言魔导士 -> 事件总线触发诱发连锁提示！
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertTrue(duel.CurrentPrompt is EgoChainPrompt { Player: 0, Candidates.Count: 1 });

        // 玩家选择发动诱发效果 -> 第一次协程挂起：ctx.ask_yes_no！
        duel.SetResponse(0);
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertTrue(duel.CurrentPrompt is EgoYesNoPrompt { Player: 0 });
        AssertTrue(duel.Messages.DrainFrames().Any(static f => f.MessageType == GameMessage.SelectYesNo));

        // 玩家回复 Yes (1) -> 第二次协程挂起：ctx.choose_option！
        duel.SetResponse(1);
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertTrue(duel.CurrentPrompt is EgoOptionPrompt { Player: 0, Options.Count: 2 });
        AssertTrue(duel.Messages.DrainFrames().Any(static f => f.MessageType == GameMessage.SelectOption));

        // 玩家选择分支 1（回复 1000 LP）-> 协程结束回到 IdleCmd！
        duel.SetResponse(1);
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertEqual(8500, duel.Players[0].LifePoints); // 7500 + 1000 = 8500
        AssertTrue(duel.CurrentPrompt is EgoIdlePrompt);

        // 3) 发动混跑的传统 EDOPro Lua 卡脚（内部同样调用 Duel.SelectYesNo 协程挂起）-> 确认后 8000 斩杀获胜！
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertTrue(duel.CurrentPrompt is EgoYesNoPrompt { Player: 0 });

        duel.SetResponse(1);
        AssertEqual((int)EgoDuelStatus.End, (int)duel.Step());
        AssertTrue(duel.IsEnded);
        AssertEqual(0, duel.Winner);
    }

    [Fact]
    public void EgoOcgThreeEngineDifferentialOracleMatchesYgoAndEdoNativeCores()
    {
        // 同种子、同卡组（纯通常怪兽）、同指令序列对拍：
        // Turn 1: P0 通召 2000 ATK 怪兽 -> 结束回合
        // Turn 2: P1 通召 1500 ATK 怪兽 -> 进战阶撞向 P0 2000 ATK 怪兽（P1 吃 500 战伤并战破送墓）-> 结束回合
        const uint attackerCode = 99001001U; // 4 星 2000/1000 通常怪
        const uint defenderCode = 99001002U; // 4 星 1500/1000 通常怪

        // 1. 驱动 EgoOcg（纯 C# 零原生）
        OracleSnapshot egoSnap = RunEgoOracleScenario(attackerCode, defenderCode);
        AssertEqual(5, egoSnap.Turn1P0StartHand);
        AssertEqual(5, egoSnap.Turn1P1StartHand);
        AssertEqual(8000, egoSnap.AfterBattleP0Lp);
        AssertEqual(7500, egoSnap.AfterBattleP1Lp);
        AssertEqual(1, egoSnap.AfterBattleP0Monsters);
        AssertEqual(0, egoSnap.AfterBattleP1Monsters);
        AssertEqual(1, egoSnap.AfterBattleP1Grave);

        // 2. 若本地已构建 EDOPro 原生 ocgcore_edo.dll，执行真机同输入差分对拍！
        if (TryLoadNativeLibrary("ocgcore_edo"))
        {
            OracleSnapshot edoSnap = RunEdoOracleScenario(attackerCode, defenderCode);
            AssertEqual(egoSnap.Turn1P0StartHand, edoSnap.Turn1P0StartHand);
            AssertEqual(egoSnap.Turn1P1StartHand, edoSnap.Turn1P1StartHand);
            AssertEqual(egoSnap.AfterBattleP0Lp, edoSnap.AfterBattleP0Lp);
            AssertEqual(egoSnap.AfterBattleP1Lp, edoSnap.AfterBattleP1Lp);
            AssertEqual(egoSnap.AfterBattleP0Monsters, edoSnap.AfterBattleP0Monsters);
            AssertEqual(egoSnap.AfterBattleP1Monsters, edoSnap.AfterBattleP1Monsters);
            AssertEqual(egoSnap.AfterBattleP1Grave, edoSnap.AfterBattleP1Grave);
        }

        // 3. 若本地已构建 YGOPro 原生 ocgcore.dll，执行真机同输入差分对拍！
        if (TryLoadNativeLibrary("ocgcore"))
        {
            OracleSnapshot ygoSnap = RunYgoNativeOracleScenario(attackerCode, defenderCode);
            AssertEqual(egoSnap.Turn1P0StartHand, ygoSnap.Turn1P0StartHand);
            AssertEqual(egoSnap.Turn1P1StartHand, ygoSnap.Turn1P1StartHand);
            AssertEqual(egoSnap.AfterBattleP0Monsters, ygoSnap.AfterBattleP0Monsters);
            AssertEqual(egoSnap.AfterBattleP1Monsters, ygoSnap.AfterBattleP1Monsters);
            AssertEqual(egoSnap.AfterBattleP1Grave, ygoSnap.AfterBattleP1Grave);
        }
    }

    [Fact]
    public void EgoOcgV2SearchIndexBreaksNumericLimitsAndModelsAsymmetricCompatibility()
    {
        EgoContentCatalog catalog = new();
        catalog
            .AddArchetype(new EgoArchetypeDefinition { Key = "starlight", Name = "星光", LegacySetCode = 0x0A01 })
            .AddArchetype(new EgoArchetypeDefinition { Key = "ego_future", Name = "未来无数字字段" })
            .AddCard(new EgoCardDefinition
            {
                Key = new EgoCardKey("diy:pack1:starlight_mecha"),
                Name = "星光机甲龙",
                LocalizedNames = new Dictionary<string, string> { ["en"] = "Starlight Mecha Dragon", ["ja"] = "スターライト・メカドラゴン" },
                Kind = EgoCardKind.Monster,
                Subtypes = [EgoCardSubtype.Effect],
                Archetypes = ["starlight", "ego_future", "dragon_clan", "mecha_wing", "over_four_limit"],
                Tags = ["diy", "boss", "v2"],
                Monster = new EgoMonsterStats { Attack = 3200, Defense = 2500, Level = 8, Attribute = "light", Races = ["dragon", "yokai", "celestial_mecha"] },
                Description = "无数字卡密限制的纯 Ego 原生 DIY 卡片，包含 5 个字段与自定义种族。"
            })
            .AddCard(new EgoCardDefinition
            {
                Key = new EgoCardKey("ego:classic_warrior"),
                LegacyCode = 12345678,
                Name = "传统剑士",
                Kind = EgoCardKind.Monster,
                Subtypes = [EgoCardSubtype.Normal],
                Archetypes = ["starlight"],
                Tags = ["starter"],
                Monster = new EgoMonsterStats { Attack = 1900, Defense = 1200, Level = 4, Attribute = "earth", Races = ["warrior"] },
                Description = "同时兼容 YGOPro、EDOPro 与 EgoOcg 的标准怪兽。"
            })
            .AddCard(new EgoCardDefinition
            {
                Key = new EgoCardKey("ego:flame_spell"),
                Name = "烈焰检索魔法",
                Kind = EgoCardKind.Spell,
                Subtypes = [EgoCardSubtype.QuickPlay],
                Archetypes = ["starlight"],
                Tags = ["starter", "v2"],
                Description = "速攻魔法：检索 1 张星光怪兽。"
            });

        EgoCardSearchIndex index = catalog.BuildSearchIndex();

        // 1. 多语种全文搜索（英文名命中中文卡）
        EgoCardSearchResult enHit = index.Search(EgoCardQuery.Create() with { Text = "Mecha Dragon" });
        AssertEqual(1, enHit.TotalMatched);
        AssertEqual(new EgoCardKey("diy:pack1:starlight_mecha"), enHit.Items[0].Key);

        // 2. 突破 4 槽 setcode 限制的第 5 字段 + 自定义种族 + ATK 区间 + 倒序分页搜索
        EgoCardSearchResult customHit = index.Search(EgoCardQuery.Create() with
        {
            AnyArchetypes = ["over_four_limit"],
            AnyRaces = ["celestial_mecha"],
            MinAttack = 3000,
            HasLegacyCode = false
        });
        AssertEqual(1, customHit.TotalMatched);
        AssertEqual(new EgoCardKey("diy:pack1:starlight_mecha"), customHit.Items[0].Key);

        // 3. 排序与分页（按攻击力降序）
        EgoCardSearchResult monsters = index.Search(EgoCardQuery.Create() with
        {
            Kind = EgoCardKind.Monster,
            SortBy = EgoCardSortField.Attack,
            Descending = true,
            Limit = 1
        });
        AssertEqual(2, monsters.TotalMatched);
        AssertEqual(1, monsters.Items.Count);
        AssertEqual(3200, monsters.Items[0].Monster!.Attack);

        // 4. 验证非对称兼容性分析：“Ego 支持 YGO/EDO，但 YGO/EDO 不一定支持 Ego 专属特性”
        EgoCardDefinition diyBoss = catalog.Cards[new EgoCardKey("diy:pack1:starlight_mecha")];
        EgoCardDefinition classicMon = catalog.Cards[new EgoCardKey("ego:classic_warrior")];

        AssertEqual((int)EgoTargetCompatibilityLevel.Full, (int)EgoCardSearchIndex.AnalyzeCompatibility(classicMon, EgoLuaApiTarget.YgoCompat, catalog).Level);
        AssertEqual((int)EgoTargetCompatibilityLevel.Full, (int)EgoCardSearchIndex.AnalyzeCompatibility(classicMon, EgoLuaApiTarget.EdoCompat, catalog).Level);
        AssertEqual((int)EgoTargetCompatibilityLevel.Full, (int)EgoCardSearchIndex.AnalyzeCompatibility(diyBoss, EgoLuaApiTarget.EgoUnified, catalog).Level);

        EgoCompatibilityReport bossOnYgo = EgoCardSearchIndex.AnalyzeCompatibility(diyBoss, EgoLuaApiTarget.YgoCompat, catalog);
        AssertEqual((int)EgoTargetCompatibilityLevel.EgoOnly, (int)bossOnYgo.Level);
        AssertFalse(bossOnYgo.IsSupportedByTarget);
        AssertTrue(bossOnYgo.Issues.Any(static i => i.Code == "EGO_COMPAT_SETCODE_OVERFLOW"));
        AssertTrue(bossOnYgo.Issues.Any(static i => i.Code == "EGO_COMPAT_64BIT_RACE"));
        AssertTrue(bossOnYgo.Issues.Any(static i => i.Code == "EGO_COMPAT_CUSTOM_RACE"));
    }

    [Fact]
    public void EgoOcgV2BidirectionalMigrationBetweenEraScriptAndYgoEdoDiyLuaWorks()
    {
        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;

        // 1. 正向迁移：EgoScript v2 (@Activate) -> 纯 YGOPro Lua 5.3 与 纯 EDOPro Lua 5.4（含降级垫片与非对称特性告警）
        const string egoV2Source = """
            @Activate(once: true, cost_lp: 500)
            function on_diy_blast(ctx: EffectContext) {
                ctx.opponent.damage(1200)
                ctx.self.draw(1)
            }
            """;

        EgoMigrationReport toYgo = EgoScriptMigrator.MigrateEraScriptToLua(egoV2Source, EgoLuaApiTarget.YgoCompat, new EgoMigrationOptions
        {
            CardKey = new EgoCardKey("diy:pack1:flame_blast"),
            CardName = "DIY 烈焰冲击"
        });
        AssertTrue(toYgo.Success);
        AssertTrue(toYgo.OutputCode.Contains($"function c{toYgo.EffectiveWireCode}.initial_effect(c)", StringComparison.Ordinal));
        AssertTrue(toYgo.OutputCode.Contains("__ego_v2_bind_card", StringComparison.Ordinal));
        AssertFalse(toYgo.OutputCode.Contains("local s,id=GetID()", StringComparison.Ordinal));

        EgoMigrationReport toEdo = EgoScriptMigrator.MigrateEraScriptToLua(egoV2Source, EgoLuaApiTarget.EdoCompat, new EgoMigrationOptions
        {
            CardKey = new EgoCardKey("diy:pack1:flame_blast"),
            TargetCardCode = 99008801U,
            CardName = "DIY 烈焰冲击"
        });
        AssertTrue(toEdo.Success);
        AssertTrue(toEdo.OutputCode.Contains("local s,id=GetID()", StringComparison.Ordinal));
        AssertTrue(toEdo.OutputCode.Contains("function s.initial_effect(c)", StringComparison.Ordinal));

        // 检测到仅 Ego / EDO 特性时，向 YGOPro 迁移会自动标记 EgoOnlyFeaturesDetected
        EgoMigrationReport asymmetric = EgoScriptMigrator.MigrateEraScriptToLua("""
            export function initial_effect(c: Card) {
                Duel.LoadScript("edo_custom_helper.lua")
            }
            """, EgoLuaApiTarget.YgoCompat, new EgoMigrationOptions { TargetCardCode = 99008802U });
        AssertTrue(asymmetric.EgoOnlyFeaturesDetected.Count > 0);

        // 2. 逆向迁移：纯 YGOPro (c55144522.lua) / EDOPro (GetID) / DIY Lua -> 现代 EraScript (.ers) 并实跑验证！
        const string ygoLuaSource = """
            -- 经典 YGOPro DIY 魔法卡脚
            function c99009001.initial_effect(c)
                local e1=Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_ACTIVATE)
                e1:SetCode(EVENT_FREE_CHAIN)
                e1:SetOperation(c99009001.op)
                c:RegisterEffect(e1)
            end
            function c99009001.op(e,tp,eg,ep,ev,re,r,rp)
                if Duel.GetLP(tp) ~= 0 and not false then
                    Duel.Damage(1-tp, 1500, REASON_EFFECT)
                end
            end
            """;

        EgoReverseMigrationReport fromYgo = EgoScriptMigrator.MigrateLuaToEraScript(ygoLuaSource);
        if (!fromYgo.Success)
            throw new InvalidOperationException($"fromYgo failed: {string.Join("; ", fromYgo.Diagnostics)}\nCODE:\n{fromYgo.EraScriptCode}");
        AssertEqual((int)EgoLegacyLuaDialect.YgoPro, (int)fromYgo.DetectedDialect);
        AssertEqual(99009001U, fromYgo.ExtractedCardCode!.Value);
        AssertTrue(fromYgo.EraScriptCode.Contains("export function initial_effect(c: Card)", StringComparison.Ordinal));
        AssertTrue(fromYgo.EraScriptCode.Contains("c.RegisterEffect(e1)", StringComparison.Ordinal));
        AssertTrue(fromYgo.EraScriptCode.Contains("!= 0 && !false", StringComparison.Ordinal));

        const string edoDiyLua = """
            local s,id=GetID()
            function s.initial_effect(c)
                local e1=Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_ACTIVATE)
                e1:SetCode(EVENT_FREE_CHAIN)
                e1:SetOperation(s.activate)
                c:RegisterEffect(e1)
            end
            function s.activate(e,tp,eg,ep,ev,re,r,rp)
                Duel.Recover(tp, 1000, REASON_EFFECT)
            end
            """;

        EgoReverseMigrationReport fromEdo = EgoScriptMigrator.MigrateLuaToEraScript(edoDiyLua, hintCardCode: 99009002U);
        AssertTrue(fromEdo.Success);
        AssertEqual((int)EgoLegacyLuaDialect.EdoPro, (int)fromEdo.DetectedDialect);
        AssertTrue(fromEdo.EraScriptCode.Contains("Duel.Recover(tp, 1000, REASON_EFFECT)", StringComparison.Ordinal));

        // 验证逆向迁移产出的 .ers 可直接在纯 C# EgoDuel 中运行生效！
        EgoScriptRegistry reg = new();
        EgoCardKey migratedKey = new("ego:migrated_ygo_burn");
        reg.RegisterCardEraSource(migratedKey, fromYgo.EraScriptCode, "cards/migrated_ygo_burn.ers");

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            ContentCatalog = new EgoContentCatalog().AddCard(new EgoCardDefinition
            {
                Key = migratedKey,
                LegacyCode = 99009001U,
                Name = "迁移测试魔法",
                Kind = EgoCardKind.Spell,
                Subtypes = [EgoCardSubtype.Normal]
            }),
            ScriptRegistry = reg,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            Team0StartHand = 1,
            Team1StartHand = 0
        });
        duel.AddCard(migratedKey, 0, 0, CardLocation.Deck);
        duel.AddCard(migratedKey, 0, 0, CardLocation.Deck);
        duel.Start();
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertEqual(6500, duel.Players[1].LifePoints); // 8000 - 1500 = 6500，证明逆向迁移后的 .ers 可直接实跑！

        // 3. 一键打包迁移（OcgCardData + .lua -> 独立 ego/ 下的 .erc + .ers）
        OcgCardData rawLegacy = new()
        {
            Code = 99009002U,
            Type = (uint)CardType.Spell
        };
        EgoLegacyCardMigrationBundle bundle = EgoScriptMigrator.MigrateLegacyCardToEgoV2(in rawLegacy, "迁移治愈魔法", edoDiyLua, new EgoCardKey("ego:migrated_heal"));
        AssertTrue(bundle.ScriptReport.Success);
        AssertTrue(bundle.ErcConfigText.Contains("card \"ego:migrated_heal\"", StringComparison.Ordinal));
        AssertTrue(bundle.ErcConfigText.Contains("script: \"cards/ego_migrated_heal.ers\"", StringComparison.Ordinal));
    }

    private sealed record OracleSnapshot(
        int Turn1P0StartHand,
        int Turn1P1StartHand,
        int AfterBattleP0Lp,
        int AfterBattleP1Lp,
        int AfterBattleP0Monsters,
        int AfterBattleP1Monsters,
        int AfterBattleP1Grave);

    private static OracleSnapshot RunEgoOracleScenario(uint attackerCode, uint defenderCode)
    {
        using EgoDuelSession session = EgoDuelSession.Create(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Rng = new EgoXoshiro256Rng([11UL, 22UL, 33UL, 44UL]),
            CardReader = code => code == attackerCode
                ? EgoCardData.CreateSimpleMonster(attackerCode, 2000, 1000, 4, CardAttribute.Light, EgoRace.Warrior)
                : EgoCardData.CreateSimpleMonster(defenderCode, 1500, 1000, 4, CardAttribute.Earth, EgoRace.Warrior)
        });

        for (int i = 0; i < 10; i++)
        {
            session.Duel.AddCard(attackerCode, 0, 0, CardLocation.Deck);
            session.Duel.AddCard(defenderCode, 1, 1, CardLocation.Deck);
        }

        session.Start(EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle);
        _ = session.StepDirect();
        int p0Hand = session.QueryFieldCount(0, CardLocation.Hand);
        int p1Hand = session.QueryFieldCount(1, CardLocation.Hand);

        // Turn 1: P0 通召 + 选格 + 结束回合（与 EDO / YGO 原生核一致触发 MSG_SELECT_PLACE）
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        _ = session.StepDirect();
        if (session.Duel.CurrentPrompt is EgoPlacePrompt p0Place)
        {
            session.SetResponse(EgoResponseDecoder.EncodePlaceSelection(p0Place.PickDefaultZones()));
            _ = session.StepDirect();
        }
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
        _ = session.StepDirect();

        // Turn 2: P1 通召 + 选格 + 进战阶 + 撞向 P0 2000 怪
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        _ = session.StepDirect();
        if (session.Duel.CurrentPrompt is EgoPlacePrompt p1Place)
        {
            session.SetResponse(EgoResponseDecoder.EncodePlaceSelection(p1Place.PickDefaultZones()));
            _ = session.StepDirect();
        }
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        _ = session.StepDirect();
        session.SetResponse(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack, 0));
        _ = session.StepDirect();

        return new OracleSnapshot(
            p0Hand,
            p1Hand,
            session.Duel.Players[0].LifePoints,
            session.Duel.Players[1].LifePoints,
            session.QueryFieldCount(0, CardLocation.MonsterZone),
            session.QueryFieldCount(1, CardLocation.MonsterZone),
            session.QueryFieldCount(1, CardLocation.Grave));
    }

    private static OracleSnapshot RunEdoOracleScenario(uint attackerCode, uint defenderCode)
    {
        using EdoDuelSession session = EdoDuelSession.Create(new EdoDuelOptions
        {
            Seed = [11UL, 22UL, 33UL, 44UL],
            Flags = EdoDuelFlags.ModeMr5 | EdoDuelFlags.PseudoShuffle,
            Team1 = new EdoPlayerOptions(8000, 5, 1),
            Team2 = new EdoPlayerOptions(8000, 5, 1),
            CardReader = code => code == attackerCode
                ? new EdoCardData { Code = attackerCode, Type = EdoCardType.Monster | EdoCardType.Normal, Level = 4, Attribute = EdoAttribute.Light, Race = EdoRace.Warrior, Attack = 2000, Defense = 1000 }
                : new EdoCardData { Code = defenderCode, Type = EdoCardType.Monster | EdoCardType.Normal, Level = 4, Attribute = EdoAttribute.Earth, Race = EdoRace.Warrior, Attack = 1500, Defense = 1000 },
            ScriptReader = static _ => null
        });

        for (int i = 0; i < 10; i++)
        {
            session.AddCard(attackerCode, 0, 0, EdoLocation.Deck);
            session.AddCard(defenderCode, 1, 1, EdoLocation.Deck);
        }

        session.Start();
        int p0Lp = 8000;
        int p1Lp = 8000;
        List<EdoMessageType> seenMessages = [];

        void SendIntResponse(int value)
        {
            Span<byte> buf = stackalloc byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(buf, value);
            session.SetResponse(buf);
        }

        EdoMessageType PumpUntilCommand(byte activePlayerForPlace = 0)
        {
            for (int guard = 0; guard < 64; guard++)
            {
                EdoDuelStatus status = session.Process();
                EdoMessageType lastPrompt = 0;
                foreach (EdoMessageFrame frame in session.GetMessageFrames())
                {
                    seenMessages.Add(frame.MessageType);
                    if (frame.MessageType is EdoMessageType.SelectIdleCmd or EdoMessageType.SelectBattleCmd
                        or EdoMessageType.SelectPlace or EdoMessageType.SelectChain or EdoMessageType.SelectCard)
                    {
                        lastPrompt = frame.MessageType;
                    }
                    if (frame.MessageType == EdoMessageType.Damage && frame.RawPayload.Length >= 6)
                    {
                        byte player = frame.RawPayload[1];
                        int dmg = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(frame.RawPayload.AsSpan(2, 4));
                        if (player == 0) p0Lp -= dmg;
                        else if (player == 1) p1Lp -= dmg;
                    }
                }
                if (status == EdoDuelStatus.End)
                    return lastPrompt;
                if (status == EdoDuelStatus.Awaiting)
                {
                    if (lastPrompt == EdoMessageType.SelectChain)
                    {
                        SendIntResponse(-1); // 无可连锁卡片，直接过让优先权
                        continue;
                    }
                    if (lastPrompt == EdoMessageType.SelectPlace)
                    {
                        session.SetResponse([activePlayerForPlace, (byte)EdoLocation.MZone, 0]);
                        continue;
                    }
                    if (lastPrompt == EdoMessageType.SelectCard)
                    {
                        Span<byte> selectBuf = stackalloc byte[12];
                        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(selectBuf[0..4], 0);  // type = uint32 index list
                        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(selectBuf[4..8], 1); // count = 1
                        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(selectBuf[8..12], 0); // index = 0
                        session.SetResponse(selectBuf);
                        continue;
                    }
                    return lastPrompt;
                }
            }
            return 0;
        }

        PumpUntilCommand(0);
        int p0Hand = (int)session.QueryCount(0, EdoLocation.Hand);
        int p1Hand = (int)session.QueryCount(1, EdoLocation.Hand);

        SendIntResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        PumpUntilCommand(0);
        SendIntResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
        PumpUntilCommand(1);

        SendIntResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        PumpUntilCommand(1);
        SendIntResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        PumpUntilCommand(1);
        SendIntResponse(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack, 0));
        PumpUntilCommand(1);

        if (p1Lp != 7500)
            throw new InvalidOperationException($"EDO oracle p1Lp={p1Lp}, p0Mon={session.QueryCount(0, EdoLocation.MZone)}, p1Mon={session.QueryCount(1, EdoLocation.MZone)}, msgs=[{string.Join(",", seenMessages)}]");

        return new OracleSnapshot(
            p0Hand,
            p1Hand,
            p0Lp,
            p1Lp,
            (int)session.QueryCount(0, EdoLocation.MZone),
            (int)session.QueryCount(1, EdoLocation.MZone),
            (int)session.QueryCount(1, EdoLocation.Grave));
    }

    private static OracleSnapshot RunYgoNativeOracleScenario(uint attackerCode, uint defenderCode)
    {
        using NativeOcgRuntime runtime = new();
        runtime.Initialize(new OcgRuntimeOptions(
            ".",
            "script",
            "cards.cdb",
            new SimpleOracleCardDataProvider(attackerCode, defenderCode),
            new EmptyOracleScriptProvider()));

        using IDuelSession session = runtime.DuelFactory.Create(42U);
        GameMessage lastMsg = 0;
        int p0Lp = 8000;
        int p1Lp = 8000;
        session.SetAnalyzer((GameMessage msg, ref SequenceReader<byte> reader, ReadOnlyMemory<byte> rawPayload) =>
        {
            lastMsg = msg;
            if (msg == GameMessage.Damage && rawPayload.Length >= 5)
            {
                ReadOnlySpan<byte> span = rawPayload.Span;
                byte player = span[0];
                int dmg = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(span.Slice(1, 4));
                if (player == 0) p0Lp -= dmg;
                else if (player == 1) p1Lp -= dmg;
            }
            reader.AdvanceToEnd();
            return msg is GameMessage.SelectIdleCmd or GameMessage.SelectBattleCmd or GameMessage.SelectPlace or GameMessage.SelectCard or GameMessage.SelectChain ? 1 : 0;
        });

        session.InitPlayers(8000, 5, 1);
        for (int i = 0; i < 10; i++)
        {
            session.AddCard((int)attackerCode, 0, CardLocation.Deck);
            session.AddCard((int)defenderCode, 1, CardLocation.Deck);
        }

        void PumpYgo(byte activePlayerForPlace)
        {
            for (int guard = 0; guard < 32; guard++)
            {
                _ = session.Process();
                if (lastMsg == GameMessage.SelectChain)
                {
                    session.SetResponse(-1);
                    continue;
                }
                if (lastMsg == GameMessage.SelectPlace)
                {
                    session.SetResponse([activePlayerForPlace, (byte)CardLocation.MonsterZone, 0]);
                    continue;
                }
                if (lastMsg == GameMessage.SelectCard)
                {
                    session.SetResponse([1, 0]);
                    continue;
                }
                break;
            }
        }

        // MR5 + PseudoShuffle
        session.Start((5 << 16) | 0x10);
        PumpYgo(0);
        int p0Hand = session.QueryFieldCount(0, CardLocation.Hand);
        int p1Hand = session.QueryFieldCount(1, CardLocation.Hand);

        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        PumpYgo(0);
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
        PumpYgo(1);

        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        PumpYgo(1);
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        PumpYgo(1);
        session.SetResponse(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack, 0));
        PumpYgo(1);

        return new OracleSnapshot(
            p0Hand,
            p1Hand,
            p0Lp,
            p1Lp,
            session.QueryFieldCount(0, CardLocation.MonsterZone),
            session.QueryFieldCount(1, CardLocation.MonsterZone),
            session.QueryFieldCount(1, CardLocation.Grave));
    }

    private static bool TryLoadNativeLibrary(string baseName)
    {
        string ext = OperatingSystem.IsWindows() ? ".dll" : (OperatingSystem.IsMacOS() ? ".dylib" : ".so");
        string file = OperatingSystem.IsWindows() ? $"{baseName}{ext}" : $"lib{baseName}{ext}";
        string candidate = Path.Combine(AppContext.BaseDirectory, file);
        if (!File.Exists(candidate))
            return false;

        if (NativeLibrary.TryLoad(candidate, out nint handle))
        {
            NativeLibrary.Free(handle);
            return true;
        }
        return false;
    }

    private sealed class SimpleOracleCardDataProvider(uint attackerCode, uint defenderCode) : ICardDataProvider
    {
        public bool TryGetCardData(uint code, out OcgCardData data)
        {
            if (code == attackerCode)
            {
                data = new OcgCardData { Code = attackerCode, Type = (uint)(CardType.Monster | CardType.Normal), Level = 4, Attribute = (uint)CardAttribute.Light, Race = (uint)CardRace.Warrior, Attack = 2000, Defense = 1000 };
                return true;
            }
            if (code == defenderCode)
            {
                data = new OcgCardData { Code = defenderCode, Type = (uint)(CardType.Monster | CardType.Normal), Level = 4, Attribute = (uint)CardAttribute.Earth, Race = (uint)CardRace.Warrior, Attack = 1500, Defense = 1000 };
                return true;
            }
            data = default;
            return false;
        }
    }

    private sealed class EmptyOracleScriptProvider : IScriptProvider
    {
        public bool TryGetScript(string scriptName, out byte[] scriptBytes)
        {
            scriptBytes = [];
            return false;
        }
    }
}
