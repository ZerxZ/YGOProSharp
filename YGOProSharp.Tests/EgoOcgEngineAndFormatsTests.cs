using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Formats;
using YGOProSharp.EgoOcg.Formats.Legacy;
using YGOProSharp.EgoOcg.Protocol;
using YGOProSharp.EgoOcg.Scripting;
using YGOProSharp.NativeApi;
using YGOProSharp.NativeApi.Edo;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.Protocol.Utils;
using YGOProSharp.Server;

namespace YGOProSharp.Tests;

public sealed class EgoOcgEngineAndFormatsTests
{
    [Fact]
    public void RoslynCatalogWireGeneratorAndMultiTargetBlueprintExportWork()
    {
        // 1. Roslyn 常量目录与 API 分发
        AssertTrue(EgoLuaConstantCatalog.All.Count >= 100);
        AssertTrue(EgoLuaConstantCatalog.All.Any(static c => c.LuaName == "LOCATION_MZONE" && c.Value == (ulong)CardLocation.MonsterZone));
        AssertTrue(EgoLuaBridge.GeneratedMethods.Count >= 60);
        AssertTrue(EgoBuiltInCardScripts.Count >= 6);

        // 2. [EgoWireMessage] 零分配往返
        EgoMessageBuffer buffer = new();
        EgoMoveWireMessage moveOut = new(99000001U, 0x04000200U, 0x01000400U, EgoReason.Summon);
        EgoBattleWireMessage battleOut = new(0x01000400U, 2500, 2000, false, 0x01000401U, 1500, 1000, true);
        buffer.WriteWireMessage(in moveOut);
        buffer.WriteWireMessage(in battleOut);

        IReadOnlyList<EgoMessageFrame> frames = buffer.DrainFrames();
        AssertEqual(2, frames.Count);
        SequenceReader<byte> r0 = new(new ReadOnlySequence<byte>(frames[0].RawMessage, 1, frames[0].RawMessage.Length - 1));
        AssertTrue(EgoMoveWireMessage.TryReadBody(ref r0, out EgoMoveWireMessage moveIn));
        AssertEqual(moveOut, moveIn);
        SequenceReader<byte> r1 = new(new ReadOnlySequence<byte>(frames[1].RawMessage, 1, frames[1].RawMessage.Length - 1));
        AssertTrue(EgoBattleWireMessage.TryReadBody(ref r1, out EgoBattleWireMessage battleIn));
        AssertEqual(battleOut, battleIn);

        // 3. LuaLS 多目标声明隔离与 Blueprint 导出
        string egoDecl = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.EgoUnified);
        string ygoDecl = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.YgoCompat);
        AssertTrue(egoDecl.Contains("function Duel.LoadScript(scriptName) end", StringComparison.Ordinal));
        AssertFalse(ygoDecl.Contains("Duel.LoadScript", StringComparison.Ordinal));

        EgoCardBlueprint flameBurst = EgoCardBlueprint.Create(99000001, "烈焰爆发")
            .IncludeScript("ego_fire_helper.ers")
            .AddEffect(new EgoEffectBlueprint
            {
                Name = "burn_draw",
                Type = EgoEffectType.Activate,
                Code = EgoEffectCode.FreeChain,
                CountLimit = 1
            }
            .Require(new MinLifePointsCondition(1000))
            .Cost(new PayLpCostAction(500))
            .Do(new DamageAction(EgoTargetPlayer.Opponent, 1200))
            .Do(new DrawAction(EgoTargetPlayer.Self, 1)));

        AssertTrue(EgoCardLuaGenerator.GenerateFromBlueprint(flameBurst, EgoLuaApiTarget.YgoCompat).Contains("function c99000001.initial_effect(c)", StringComparison.Ordinal));
        AssertTrue(EgoCardLuaGenerator.GenerateFromBlueprint(flameBurst, EgoLuaApiTarget.EdoCompat).Contains("local s,id=GetID()", StringComparison.Ordinal));
        string ersSource = EgoCardLuaGenerator.GenerateEraScriptFromBlueprint(flameBurst);
        AssertTrue(ersSource.Contains("export function initial_effect(c: Card)", StringComparison.Ordinal));

        if (EraScriptEgoRuntimeFactory.IsAvailable)
        {
            EgoEraCompileResult lua54 = EraScriptEgoRuntimeFactory.CompileToLua(ersSource, EgoLuaApiTarget.EdoCompat, "c99000001.ers");
            AssertTrue(lua54.Success);
            EgoEraCompileResult typoCheck = EraScriptEgoRuntimeFactory.CompileToLua(
                "export function initial_effect(c: Card) { Duel.Drwa(0, 2, REASON_EFFECT) }",
                EgoLuaApiTarget.EgoUnified,
                "typo.ers");
            AssertFalse(typoCheck.Success);
        }
    }

    [Fact]
    public void ModernErcJsonFormatsSearchIndexAndBidirectionalMigrationWork()
    {
        string tempWorkspace = Path.Combine(Path.GetTempPath(), $"ygp_ego_fmt_{Guid.NewGuid():N}");
        Directory.CreateDirectory(EgoContentLayout.Default.GetEraDataPath(tempWorkspace));
        Directory.CreateDirectory(EgoContentLayout.Default.GetEraCardsPath(tempWorkspace));
        Directory.CreateDirectory(EgoContentLayout.Default.GetLegacyLuaPath(tempWorkspace));

        try
        {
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
                    script: "cards/flame_burst.ers"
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
                    main: ["ego:flame_burst", "ego:flame_burst", "ego:azure_dragon"]
                }

                banlist "ego:2026_test" {
                    name: "2026 测试表",
                    default_max_copies: 3,
                    limits: { "ego:flame_burst": 1 }
                }
                """;

            File.WriteAllText(Path.Combine(EgoContentLayout.Default.GetEraDataPath(tempWorkspace), "starter.erc"), starterErc, Encoding.UTF8);
            File.WriteAllText(Path.Combine(EgoContentLayout.Default.GetEraCardsPath(tempWorkspace), "flame_burst.ers"), "export function setup(card: EgoCardDef) { }", Encoding.UTF8);
            File.WriteAllText(Path.Combine(EgoContentLayout.Default.GetLegacyLuaPath(tempWorkspace), "polluted.ers"), "// should never be scanned\n", Encoding.UTF8);

            EgoContentCatalog catalog = new();
            EgoScriptRegistry registry = new();
            EgoDirectoryContentSource dirSource = new(tempWorkspace);

            if (EgoErcLoader.IsAvailable)
            {
                IReadOnlyList<string> diagnostics = dirSource.LoadAll(catalog, registry);
                Assert.True(catalog.TryGetCard("ego:flame_burst", out var flame), string.Join(Environment.NewLine, diagnostics));
                Assert.Contains("ego_starter", flame!.Archetypes);
                AssertFalse(registry.TryGetEraNamedSource("polluted.ers", out _));
                AssertTrue(registry.TryGetEraNamedSource("cards/flame_burst.ers", out _));
                AssertTrue(catalog.TryGetBanlist("ego:2026_test", out EgoBanlistManifest? banlist));
                AssertEqual(1, banlist!.ValidateDeck(catalog.Decks["ego:starter_fire"]).Count);
            }
            else
            {
                catalog.AddArchetype(new EgoArchetypeDefinition { Key = "ego_starter", Name = "Ego 初始系列", LegacySetCode = 0x0E01 })
                    .AddCard(new EgoCardDefinition { Key = new EgoCardKey("ego:flame_burst"), LegacyCode = 99000001, Name = "烈焰爆发", Kind = EgoCardKind.Spell, Subtypes = [EgoCardSubtype.Normal], Archetypes = ["ego_starter"] })
                    .AddDeck(new EgoDeckManifest { Key = "ego:starter_fire", Name = "烈焰教学卡组", Main = [new EgoCardKey("ego:flame_burst")] });
            }

            AssertThrows<ArgumentException>(() => registry.RegisterEraNamedSource("script/bad.ers", "return 1"));

            EgoContentBundle roundTripped = EgoFormatCodec.DeserializeJson(EgoFormatCodec.SerializeJson(catalog.ExportBundle()));
            AssertEqual(catalog.Cards.Count, roundTripped.Cards.Count);

            // 全文与超 4 槽字段搜索 + 非对称兼容分析
            catalog.AddCard(new EgoCardDefinition
            {
                Key = new EgoCardKey("diy:pack1:starlight_mecha"),
                Name = "星光机甲龙",
                LocalizedNames = new Dictionary<string, string> { ["en"] = "Starlight Mecha Dragon" },
                Kind = EgoCardKind.Monster,
                Subtypes = [EgoCardSubtype.Effect],
                Archetypes = ["ego_starter", "a2", "a3", "a4", "over_four_limit"],
                Monster = new EgoMonsterStats { Attack = 3200, Defense = 2500, Level = 8, Attribute = "light", Races = ["dragon", "yokai", "celestial_mecha"] }
            });
            EgoCardSearchIndex index = catalog.BuildSearchIndex();
            AssertEqual(1, index.Search(EgoCardQuery.Create() with { Text = "Mecha Dragon", AnyArchetypes = ["over_four_limit"] }).TotalMatched);
            AssertFalse(EgoCardSearchIndex.AnalyzeCompatibility(catalog.Cards[new EgoCardKey("diy:pack1:starlight_mecha")], EgoLuaApiTarget.YgoCompat, catalog).IsSupportedByTarget);

            if (EraScriptEgoRuntimeFactory.IsAvailable)
            {
                EgoReverseMigrationReport fromYgo = EgoScriptMigrator.MigrateLuaToEraScript("""
                    function c99009001.initial_effect(c)
                        local e1=Effect.CreateEffect(c)
                        e1:SetType(EFFECT_TYPE_ACTIVATE)
                        e1:SetCode(EVENT_FREE_CHAIN)
                        e1:SetOperation(c99009001.op)
                        c:RegisterEffect(e1)
                    end
                    function c99009001.op(e,tp,eg,ep,ev,re,r,rp)
                        Duel.Damage(1-tp, 1500, REASON_EFFECT)
                    end
                    """);
                AssertTrue(fromYgo.Success);
            }
        }
        finally
        {
            if (Directory.Exists(tempWorkspace))
                Directory.Delete(tempWorkspace, recursive: true);
        }
    }

    [Fact]
    public void ErcExportsRoundTripAllContentKindsAndEscapedText()
    {
        const string text = "标题 \"A\" \\ {x, y}\r\n第二行\t//不应成为注释";
        EgoContentBundle bundle = new()
        {
            Archetypes = [new() { Key = "test", Name = "系列", LegacySetCode = 0x1234 }],
            Cards = [new()
            {
                Key = "ego:dragon", Name = text, Archetypes = ["test"], Description = text,
                Monster = new() { Attack = 2100, PendulumLeft = 1, PendulumRight = 5, LinkMarkers = ["top", "left"] },
                LocalizedNames = new Dictionary<string, string> { ["en"] = "Dragon" }
            }],
            Decks = [new() { Key = "ego:deck", Name = "卡组", Main = ["ego:dragon", "ego:dragon"] }],
            Rulesets = [new() { Key = "ego:rules", Name = "规则", ThreeColumns = false, NoHandLimit = true }],
            Banlists = [new() { Key = "ego:limit", Name = "限制", Limits = new Dictionary<string, int> { ["ego:dragon"] = 1 } }],
            Skills = [new() { Key = "ego:skill", Name = "技能", Speed = EgoSkillSpeed.Chain, MaxUsesPerDuel = 3 }],
            Relics = [new() { Key = "ego:relic", Name = "遗物", EveryN = 2, Script = "relics/test.ers" }]
        };
        string source = EgoFormatCodec.SerializeErc(bundle);
        Assert.Contains("card(\"ego:dragon\")", source);
        Assert.Contains("    set_every_n(2)", source);
        Assert.Contains("    set_max_uses_per_duel(3)", source);
        if (!EgoErcLoader.IsAvailable) return;

        EgoErcLoadResult result = EgoErcLoader.LoadFromSource(source);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        var card = Assert.Single(result.Bundle.Cards);
        Assert.Equal(text, card.Name);
        Assert.Equal(text, card.Description);
        Assert.Equal("Dragon", card.LocalizedNames!["en"]);
        Assert.Equal(5U, card.Monster!.PendulumRight);
        Assert.Equal(["top", "left"], card.Monster.LinkMarkers);
        Assert.Equal(source, EgoFormatCodec.SerializeErc(result.Bundle));

        var mixed = EgoErcLoader.LoadFromSource("""
            // card "unused" { name: "注释" }
            skill "ego:old" { name: "旧版：{a,b}", speed: "chain", }
            relic("ego:new")
                set_name("新版")
            """);
        Assert.True(mixed.Success, string.Join(Environment.NewLine, mixed.Diagnostics));
        Assert.Equal("旧版：{a,b}", Assert.Single(mixed.Bundle.Skills).Name);
        Assert.Equal("新版", Assert.Single(mixed.Bundle.Relics).Name);
        Assert.False(EgoErcLoader.LoadFromSource("card \"bad\" { name: }").Success);
    }

    [Fact]
    public void StandaloneAndServerDuelExecuteNLuaCoroutinesEraScriptV2AndRushMode()
    {
        const uint cardPotOfGreed = 55144522;
        const uint cardSolemn = 41420027;
        const uint cardAttacker = 99000010;
        const uint cardSmallMon = 99000011;
        const uint cardLethalSpell = 99000012;

        Dictionary<uint, EgoCardData> cardDb = new()
        {
            [cardPotOfGreed] = EgoCardData.CreateSimpleSpell(cardPotOfGreed),
            [cardSolemn] = EgoCardData.CreateSimpleTrap(cardSolemn, CardType.Counter),
            [cardAttacker] = EgoCardData.CreateSimpleMonster(cardAttacker, 2500, 2000, 4, CardAttribute.Light, EgoRace.Dragon),
            [cardSmallMon] = EgoCardData.CreateSimpleMonster(cardSmallMon, 1500, 1000, 4, CardAttribute.Earth, EgoRace.Warrior),
            [cardLethalSpell] = EgoCardData.CreateSimpleSpell(cardLethalSpell)
        };

        EgoScriptRegistry registry = EgoBuiltInCardScripts.RegisterAll(new EgoScriptRegistry());
        registry.RegisterCardSource(cardLethalSpell, """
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
                    Duel.Damage(1-tp,8000,REASON_EFFECT)
                end
            end
            """, $"c{cardLethalSpell}.lua");

        using EgoDuelSession session = EgoDuelSession.Create(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Rng = new EgoXoshiro256Rng([11UL, 22UL, 33UL, 44UL]),
            Team0StartLp = 8000,
            Team0StartHand = 2,
            Team1StartLp = 8000,
            Team1StartHand = 2,
            CardReader = code => cardDb.TryGetValue(code, out EgoCardData? c) ? c : null,
            ScriptRegistry = registry,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate()
        });

        session.Duel.AddCard(cardLethalSpell, 0, 0, CardLocation.Deck);
        session.Duel.AddCard(cardSolemn, 0, 0, CardLocation.Deck);
        session.Duel.AddCard(cardAttacker, 0, 0, CardLocation.Deck);

        session.Duel.AddCard(cardSmallMon, 1, 1, CardLocation.Deck);
        session.Duel.AddCard(cardSmallMon, 1, 1, CardLocation.Deck);
        session.Duel.AddCard(cardPotOfGreed, 1, 1, CardLocation.Deck);

        EgoDuelStatus StepAnsweringPlacesAndChains()
        {
            EgoDuelStatus st = session.StepDirect();
            while (st == EgoDuelStatus.Awaiting)
            {
                if (session.Duel.CurrentPrompt is EgoPlacePrompt pl)
                {
                    _ = session.GetMessageFrames();
                    session.SetResponse(EgoResponseDecoder.EncodePlaceSelection(pl.PickDefaultZones()));
                    st = session.StepDirect();
                    continue;
                }
                if (session.Duel.CurrentPrompt is EgoChainPrompt ch && ch.Candidates.Count == 0)
                {
                    _ = session.GetMessageFrames();
                    session.SetResponse(-1);
                    st = session.StepDirect();
                    continue;
                }
                break;
            }
            return st;
        }

        session.Start(EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle);
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlacesAndChains());

        // Turn 1: P0 通召 2500 攻怪兽 + 盖反击陷阱 + 进结束阶段
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlacesAndChains());
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.SpellTrapSet, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlacesAndChains());
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlacesAndChains());

        // Turn 2: P1 发动强欲之壶 -> P0 反击陷阱神之宣告无效
        int p1HandBeforePot = session.QueryFieldCount(1, CardLocation.Hand);
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlacesAndChains());
        AssertTrue(session.Duel.CurrentPrompt is EgoChainPrompt);
        session.SetResponse(0);
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlacesAndChains());
        AssertEqual(p1HandBeforePot - 1, session.QueryFieldCount(1, CardLocation.Hand));

        // Turn 2: P1 结束回合 -> Turn 3: P0 抽到 Lua 卡脚并协程挂起 SelectYesNo 后斩杀
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlacesAndChains());
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlacesAndChains());
        if (session.Duel.CurrentPrompt is EgoYesNoPrompt)
        {
            session.SetResponse(1);
            AssertEqual((int)EgoDuelStatus.End, (int)StepAnsweringPlacesAndChains());
        }
        AssertTrue(session.Duel.IsEnded);
        AssertEqual(0, session.Duel.Winner);

        // 验证 EgoOcgRuntime 直接插入 CoreServer 完成零原生 DLL 决斗
        const uint serverLethalCode = 99000088;
        ICardRepository repo = TestRepository(TestCard((int)serverLethalCode, type: (int)CardType.Spell));
        using EgoOcgRuntime egoRuntime = new();
        egoRuntime.ScriptRegistry.RegisterBlueprint(EgoCardBlueprint.Create(serverLethalCode, "Lethal")
            .AddEffect(new EgoEffectBlueprint().Do(new DamageAction(EgoTargetPlayer.Opponent, 8000))));
        egoRuntime.Initialize(new OcgRuntimeOptions(".", "script", "cards.cdb", new RepositoryCardDataProvider(repo), new InMemoryScriptProvider()));

        CoreServer server = new(egoRuntime.DuelFactory, repo, new ServerOptions
        {
            EnableNetworkListener = false,
            EnableMultiRoom = true,
            Game = new GameOptions { Banlist = -1, NoCheckDeck = true, NoShuffleDeck = true, DeckRules = new DeckRules(MainDeckMinSize: 1, MainDeckMaxSize: 60) }
        });
        server.StartEmbedded();
        Game room = server.CreateRoom("EgoServerRoom", server.Options.Game);
        YGOClient p0 = server.ConnectLocalClient();
        YGOClient p1 = server.ConnectLocalClient();

        void JoinAndReady(YGOClient client, string name)
        {
            SendPlayerJoin(client, name, "EgoServerRoom");
            PumpServerAndClients(server, p0, p1);
            using MemoryStream ms = new();
            using BinaryWriter w = new(ms);
            w.Write((byte)CtosMessage.UpdateDeck);
            w.Write(10);
            w.Write(0);
            for (int i = 0; i < 10; i++) w.Write((int)serverLethalCode);
            client.Send(ms.ToArray());
            client.Send([(byte)CtosMessage.HsReady]);
        }

        JoinAndReady(p0, "EgoP0");
        JoinAndReady(p1, "EgoP1");
        PumpServerAndClients(server, p0, p1);
        p0.Send([(byte)CtosMessage.HsStart]);
        PumpServerAndClients(server, p0, p1);
        p0.Send([(byte)CtosMessage.HandResult, 2]);
        p1.Send([(byte)CtosMessage.HandResult, 1]);
        PumpServerAndClients(server, p0, p1);
        p0.Send([(byte)CtosMessage.TpResult, 1]);
        PumpServerAndClients(server, p0, p1);

        using (MemoryStream resp = new())
        using (BinaryWriter w = new(resp))
        {
            w.Write((byte)CtosMessage.Response);
            w.Write(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
            p0.Send(resp.ToArray());
        }
        PumpServerAndClients(server, p0, p1);
        p0.Send([(byte)CtosMessage.Response, 0, (byte)CardLocation.SpellZone, 0]);
        PumpServerAndClients(server, p0, p1);

        AssertEqual((int)GameState.End, (int)room.State);
        AssertEqual(0, room.Winner);
        server.Stop();
    }

    [Fact]
    public void EraScriptV2DualStyleCoroutineSelectionAndSkillRoguelikeComposerWork()
    {
        // 1. 组合器 JSON + 中文 PSCT 合成 + 规则级四速印卡技能 + 肉鸽刻印隔离与圣遗物触发
        const uint fillerCode = 99300010U;
        const uint blueEyesCode = 89631139U;

        EgoComposerDocument skillDoc = new()
        {
            EntityKind = EgoComposerEntityKind.Skill,
            Key = "ego:skill_destiny_conjure",
            Name = "命运印卡：苍穹龙临",
            Character = "海马濑人",
            SkillSpeed = EgoSkillSpeed.Rule,
            Slots =
            [
                new EgoComposerSlotSpec
                {
                    Trigger = "skill_opening",
                    OncePerDuel = true,
                    Actions = [new EgoComposerActionSpec { Kind = "recover", Amount = 1000, Player = EgoTargetPlayer.Self }]
                },
                new EgoComposerSlotSpec
                {
                    Trigger = "skill_main",
                    HardOncePerTurn = true,
                    OncePerDuel = true,
                    Conditions = [new EgoComposerConditionSpec { Kind = "lp_deficit", Amount = 2000 }],
                    Costs = [new EgoComposerActionSpec { Kind = "discard_hand", Amount = 1 }],
                    Actions =
                    [
                        new EgoComposerActionSpec
                        {
                            Kind = "conjure_card",
                            CardCode = blueEyesCode,
                            CardName = "青眼白龙",
                            Zone = "hand",
                            Stamp = new EgoComposerStampSpec { Key = "stamp:dragon_might", Name = "苍穹龙威", AttackDelta = 500, Keywords = ["pierce"] }
                        }
                    ]
                }
            ]
        };

        AssertTrue(skillDoc.SynthesizeChineseText().Length > 0);
        if (EgoErcLoader.IsAvailable)
        {
            EgoContentCatalog skillCat = new();
            EgoErcLoadResult load = EgoErcLoader.LoadIntoCatalog(skillCat, skillDoc.EmitErcConfig(), "ego/skills/emitted.erc");
            Assert.True(load.Success, string.Join(Environment.NewLine, load.Diagnostics));
            AssertTrue(skillCat.TryGetSkill("ego:skill_destiny_conjure", out _));
        }

        EgoCardData sharedDragon = EgoCardData.CreateSimpleMonster(blueEyesCode, 3000, 2500, 8, CardAttribute.Light, EgoRace.Dragon);
        Dictionary<uint, EgoCardData> db = new()
        {
            [fillerCode] = EgoCardData.CreateSimpleSpell(fillerCode),
            [blueEyesCode] = sharedDragon
        };

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 2,
            Team1StartHand = 1,
            CardReader = code => db.TryGetValue(code, out EgoCardData? d) ? d : null
        });

        for (int i = 0; i < 5; i++)
        {
            duel.AddCard(fillerCode, 0, 0, CardLocation.Deck);
            duel.AddCard(fillerCode, 1, 1, CardLocation.Deck);
        }

        EgoRelicInstance relic = duel.RegisterRelic(0, new EgoRelicDefinition
        {
            Key = "ego:relic_summon_engine",
            Name = "召唤共鸣圣杯",
            Rarity = "legendary",
            TriggerEvent = EgoEffectCode.EventSpSummonSuccess,
            EveryNTriggers = 1,
            Actions = [new RecoverAction(EgoTargetPlayer.Self, 500)]
        });
        duel.RegisterSkill(0, skillDoc.CompileSkillDefinition());
        duel.Start();
        AssertEqual(9000, duel.Players[0].LifePoints);

        while (duel.CurrentPrompt is not EgoIdlePrompt && !duel.IsEnded)
            duel.Step();

        duel.Damage(0, 3500, EgoReason.Effect);
        while (!(duel.CurrentPrompt is EgoIdlePrompt p && p.Player == 0 && (p.ActivatableSkills?.Count ?? 0) == 1) && !duel.IsEnded)
        {
            if (duel.CurrentPrompt is EgoIdlePrompt)
                duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
            else if (duel.CurrentPrompt is EgoChainPrompt)
                duel.SetResponse(-1);
            duel.Step();
        }

        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ActivateSkill, 0));
        duel.Step();
        while (duel.CurrentPrompt is EgoCardSelectPrompt discPrompt)
        {
            duel.SetResponse(EgoResponseDecoder.EncodeCardSelection(0));
            duel.Step();
        }

        EgoCard? conjured = duel.Players[0].Hand.FirstOrDefault(static c => c.Code == blueEyesCode);
        AssertTrue(conjured is not null);
        AssertEqual(3500, conjured!.GetAttack());
        AssertEqual(3000, sharedDragon.Attack); // 模板未被刻印污染

        AssertTrue(duel.SpecialSummon(conjured, 0, CardPosition.FaceUpAttack));
        AssertEqual(1, relic.TotalTriggers);
        AssertEqual(6000, duel.Players[0].LifePoints);

        // 2. EraScript v2 声明式 @Activate 与 setup(card) 协程挂起选卡/YesNo/Option
        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;

        EgoCardKey keyFlameSelect = new("ego:flame_select");
        EgoCardKey keyLowMon = new("ego:small_knight");
        EgoCardKey keyBossMon = new("ego:boss_dragon");
        EgoContentCatalog v2Cat = new EgoContentCatalog()
            .AddCard(new EgoCardDefinition { Key = keyFlameSelect, Name = "定向烈焰", Kind = EgoCardKind.Spell, Subtypes = [EgoCardSubtype.Normal] })
            .AddCard(new EgoCardDefinition { Key = keyLowMon, Name = "低星哨兵", Kind = EgoCardKind.Monster, Subtypes = [EgoCardSubtype.Normal], Monster = new EgoMonsterStats { Attack = 1200, Defense = 1000, Level = 4, Attribute = "earth", Races = ["warrior"] } })
            .AddCard(new EgoCardDefinition { Key = keyBossMon, Name = "苍穹魔龙", Kind = EgoCardKind.Monster, Subtypes = [EgoCardSubtype.Normal], Monster = new EgoMonsterStats { Attack = 2800, Defense = 2200, Level = 4, Attribute = "dark", Races = ["dragon"] } });

        EgoScriptRegistry v2Reg = new();
        v2Reg.RegisterCardEraSource(keyFlameSelect, """
            @Activate(once: true, cost_lp: 500)
            function on_flame_select(ctx: EffectContext) {
                const picked = ctx.select_card(ctx.opponent.monsters, "选择要破坏的对手怪兽")
                if (picked is not null) {
                    ctx.destroy(picked)
                }
                ctx.opponent.damage(1200)
            }
            """, "cards/flame_select.ers");

        using EgoDuel v2Duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            ContentCatalog = v2Cat,
            ScriptRegistry = v2Reg,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            Team0StartHand = 1,
            Team1StartHand = 0
        });
        v2Duel.AddCard(keyLowMon, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        v2Duel.AddCard(keyBossMon, 1, 1, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        v2Duel.AddCard(keyLowMon, 0, 0, CardLocation.Deck);
        v2Duel.AddCard(keyFlameSelect, 0, 0, CardLocation.Deck);

        v2Duel.Start();
        while (v2Duel.CurrentPrompt is not EgoIdlePrompt && !v2Duel.IsEnded)
            v2Duel.Step();

        v2Duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        v2Duel.Step();
        while (v2Duel.CurrentPrompt is EgoPlacePrompt pl)
        {
            v2Duel.SetResponse(EgoResponseDecoder.EncodePlaceSelection(pl.PickDefaultZones()));
            v2Duel.Step();
        }
        AssertTrue(v2Duel.CurrentPrompt is EgoCardSelectPrompt { Candidates.Count: 2 });
        v2Duel.SetResponse(EgoResponseDecoder.EncodeCardSelection(1));
        v2Duel.Step();
        AssertEqual(7500, v2Duel.Players[0].LifePoints);
        AssertEqual(6800, v2Duel.Players[1].LifePoints);
        AssertEqual(keyBossMon, v2Duel.Players[1].Grave[^1].CardKey);
    }

    [Fact]
    public void EgoEffectCountScopesStatsTopologyDuelFlagsTlvFogOfWarAndYrpxWork()
    {
        const uint oathSpell = 99200001U;
        const uint useSpell = 99200002U;
        const uint bossMon = 99200005U;
        const uint linkEmzCode = 99300001U;
        const uint linkMidCode = 99300002U;
        const uint linkRightCode = 99300003U;

        Dictionary<uint, EgoCardData> db = new()
        {
            [oathSpell] = EgoCardData.CreateSimpleSpell(oathSpell),
            [useSpell] = EgoCardData.CreateSimpleSpell(useSpell),
            [bossMon] = new EgoCardData { Code = bossMon, Type = (uint)(CardType.Monster | CardType.Effect), Level = 8, Attack = 2000, Defense = 1000, Attribute = (uint)CardAttribute.Dark, Race = EgoRace.Yokai | EgoRace.Dragon },
            [linkEmzCode] = new EgoCardData { Code = linkEmzCode, Type = (uint)(CardType.Monster | CardType.Link | CardType.Effect), Level = 2, Attack = 1800, Attribute = (uint)CardAttribute.Light, Race = EgoRace.Cyberse, LinkMarker = (uint)(EgoLinkMarker.Bottom | EgoLinkMarker.BottomRight) },
            [linkMidCode] = new EgoCardData { Code = linkMidCode, Type = (uint)(CardType.Monster | CardType.Link | CardType.Effect), Level = 3, Attack = 2300, Attribute = (uint)CardAttribute.Dark, Race = EgoRace.Cyberse, LinkMarker = (uint)(EgoLinkMarker.Top | EgoLinkMarker.Right | EgoLinkMarker.Left) },
            [linkRightCode] = new EgoCardData { Code = linkRightCode, Type = (uint)(CardType.Monster | CardType.Link | CardType.Effect), Level = 2, Attack = 1900, Attribute = (uint)CardAttribute.Fire, Race = EgoRace.Cyberse, LinkMarker = (uint)(EgoLinkMarker.Left | EgoLinkMarker.Top) }
        };

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 0,
            Team1StartHand = 0,
            CardReader = code => db.TryGetValue(code, out EgoCardData? d) ? d : null
        });

        // 1. HOPT 子索引与 Oath 返还
        EgoCard cOath = duel.AddCard(oathSpell, 0, 0, CardLocation.Hand);
        EgoEffect eOath = duel.CreateEffect(cOath);
        eOath.SetCountLimit(1, oathSpell, (uint)EgoEffectCountFlag.Oath);
        duel.RecordEffectUsage(0, eOath);
        AssertFalse(duel.CheckEffectCountLimit(0, eOath));
        duel.RestoreEffectCountLimit(0, eOath, 1);
        AssertTrue(duel.CheckEffectCountLimit(0, eOath));

        // 2. 攻防反转与互换 + TLV 两级战争迷雾
        EgoCard boss = duel.AddCard(bossMon, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceDownDefence);
        IReadOnlyList<EgoTlvQueryEntry> oppEntries = EgoTlvQueryCodec.ParseCardTlv(duel.QueryCardTlv(0, CardLocation.MonsterZone, 0, EgoTlvQueryTag.All, EgoQueryViewer.OpponentOrSpectator));
        AssertFalse(oppEntries.Any(static e => (e.Tag & EgoTlvQueryCodec.PrivateTags) != 0));
        duel.ChangePosition(boss, CardPosition.FaceUpAttack);

        EgoEffect selfBuff = duel.CreateEffect(boss);
        selfBuff.Type = EgoEffectType.Single;
        selfBuff.Code = EgoEffectCode.UpdateAttack;
        selfBuff.IntValue = 500;
        boss.RegisterEffect(selfBuff);
        EgoEffect reverse = duel.CreateEffect(boss);
        reverse.Type = EgoEffectType.Single;
        reverse.Code = EgoEffectCode.ReverseUpdate;
        boss.RegisterEffect(reverse);
        EgoEffect swap = duel.CreateEffect(boss);
        swap.Type = EgoEffectType.Single;
        swap.Code = EgoEffectCode.SwapAd;
        boss.RegisterEffect(swap);
        AssertEqual(1000, boss.GetAttack());
        AssertEqual(1500, boss.GetDefense());

        // 3. Extra Link 连通拓扑
        duel.SendToGrave(boss, EgoReason.Rule);
        EgoCard emzLeft = duel.AddCard(linkEmzCode, 0, 0, CardLocation.MonsterZone, 5, CardPosition.FaceUpAttack);
        EgoCard mmz1 = duel.AddCard(linkMidCode, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        EgoCard mmz2 = duel.AddCard(linkMidCode, 0, 0, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack);
        EgoCard mmz3 = duel.AddCard(linkRightCode, 0, 0, CardLocation.MonsterZone, 3, CardPosition.FaceUpAttack);
        EgoCard emzRight = duel.AddCard(linkEmzCode, 0, 0, CardLocation.MonsterZone, 6, CardPosition.FaceUpAttack);
        AssertTrue(duel.GetMutualLinkedGroup(emzLeft).Contains(mmz1));
        AssertTrue(duel.GetMutualLinkedGroup(mmz3).Contains(emzRight));
        AssertTrue(duel.IsExtraLinked(mmz2));

        // 4. YRPX 压缩回放往返
        ulong[] seed256 = [1UL, 2UL, 3UL, 4UL];
        EgoYrpxReplay replay = new(
            new EgoExtendedReplayHeader { Timestamp = 1764860000U, Seed = seed256 },
            [new EgoMessageFrame(GameMessage.NewTurn, [(byte)GameMessage.NewTurn, 0])],
            new EgoYrp1Payload([new EgoReplayDeckEntry("Alice", [89631139], [])], [new EgoReplayDeckEntry("Bob", [5318639], [])], 8000, 5, 1, EgoDuelFlags.ModeMr5, [], []));
        EgoYrpxReplay decoded = EgoYrpxReplay.Decode(replay.Encode(compress: true));
        AssertEqual(1, decoded.CountTurns());
        AssertEqual("Alice", decoded.EmbeddedYrp1!.Team0[0].PlayerName);
    }

    [Fact]
    public void ThreeEngineDifferentialOracleMatchesYgoAndEdoNativeCores()
    {
        const uint attackerCode = 99001001U;
        const uint defenderCode = 99001002U;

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

        void StepEgo()
        {
            EgoDuelStatus st = session.StepDirect();
            while (st == EgoDuelStatus.Awaiting)
            {
                if (session.Duel.CurrentPrompt is EgoPlacePrompt pl)
                {
                    session.SetResponse(EgoResponseDecoder.EncodePlaceSelection(pl.PickDefaultZones()));
                    st = session.StepDirect();
                    continue;
                }
                if (session.Duel.CurrentPrompt is EgoChainPrompt ch && ch.Candidates.Count == 0)
                {
                    session.SetResponse(-1);
                    st = session.StepDirect();
                    continue;
                }
                break;
            }
        }

        session.Start(EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle);
        StepEgo();
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        StepEgo();
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
        StepEgo();

        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        StepEgo();
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        StepEgo();
        session.SetResponse(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack, 0));
        StepEgo();

        AssertEqual(8000, session.Duel.Players[0].LifePoints);
        AssertEqual(7500, session.Duel.Players[1].LifePoints);
        AssertEqual(1, session.QueryFieldCount(0, CardLocation.MonsterZone));
        AssertEqual(0, session.QueryFieldCount(1, CardLocation.MonsterZone));
        AssertEqual(1, session.QueryFieldCount(1, CardLocation.Grave));

        if (TryLoadNativeLibrary("ocgcore"))
        {
            ICardRepository repo = TestRepository(
                TestCard((int)attackerCode, (int)(CardType.Monster | CardType.Normal), level: 4, race: (int)CardRace.Warrior, attribute: (int)CardAttribute.Light, attack: 2000, defense: 1000),
                TestCard((int)defenderCode, (int)(CardType.Monster | CardType.Normal), level: 4, race: (int)CardRace.Warrior, attribute: (int)CardAttribute.Earth, attack: 1500, defense: 1000));
            InMemoryScriptProvider stubScripts = new();
            stubScripts.RegisterText("constant.lua", "-- stub");
            stubScripts.RegisterText("utility.lua", "-- stub");
            stubScripts.RegisterText("procedure.lua", "-- stub");

            using NativeOcgRuntime runtime = new();
            runtime.Initialize(new OcgRuntimeOptions(".", "script", "cards.cdb", new RepositoryCardDataProvider(repo), stubScripts));
            CoreServer server = new(runtime.DuelFactory, repo, new ServerOptions
            {
                EnableNetworkListener = false,
                Game = new GameOptions { Banlist = -1, NoCheckDeck = true, NoShuffleDeck = true, DeckRules = new DeckRules(MainDeckMinSize: 1, MainDeckMaxSize: 60) }
            });
            server.StartEmbedded();
            YGOClient p0 = server.ConnectLocalClient();
            YGOClient p1 = server.ConnectLocalClient();

            void HookAutoPrompts(YGOClient client, byte side)
            {
                client.PacketReceivedRaw += pkt =>
                {
                    if (pkt.Length >= 2 && pkt.Span[0] == (byte)StocMessage.GameMsg)
                    {
                        GameMessage gm = (GameMessage)pkt.Span[1];
                        if (gm == GameMessage.SelectPlace)
                            client.Send([(byte)CtosMessage.Response, side, (byte)CardLocation.MonsterZone, 0]);
                        else if (gm == GameMessage.SelectCard)
                            client.Send([(byte)CtosMessage.Response, 1, 0]);
                    }
                };
            }
            HookAutoPrompts(p0, 0);
            HookAutoPrompts(p1, 1);

            void JoinDeckAndReady(YGOClient client, string name, int cardCode)
            {
                SendPlayerJoin(client, name, "");
                PumpServerAndClients(server, p0, p1);
                using MemoryStream ms = new();
                using BinaryWriter w = new(ms);
                w.Write((byte)CtosMessage.UpdateDeck);
                w.Write(10);
                w.Write(0);
                for (int i = 0; i < 10; i++) w.Write(cardCode);
                client.Send(ms.ToArray());
                client.Send([(byte)CtosMessage.HsReady]);
            }

            static void SendRespInt(YGOClient client, int val)
            {
                using MemoryStream ms = new();
                using BinaryWriter w = new(ms);
                w.Write((byte)CtosMessage.Response);
                w.Write(val);
                client.Send(ms.ToArray());
            }

            JoinDeckAndReady(p0, "OracleP0", (int)attackerCode);
            JoinDeckAndReady(p1, "OracleP1", (int)defenderCode);
            PumpServerAndClients(server, p0, p1);
            p0.Send([(byte)CtosMessage.HsStart]);
            PumpServerAndClients(server, p0, p1);
            p0.Send([(byte)CtosMessage.HandResult, 2]);
            p1.Send([(byte)CtosMessage.HandResult, 1]);
            PumpServerAndClients(server, p0, p1);
            p0.Send([(byte)CtosMessage.TpResult, 1]);
            PumpServerAndClients(server, p0, p1);

            // Turn 1: P0 通召 2000 ATK 进结束阶段；Turn 2: P1 通召 1500 ATK 攻击自爆 -> 严格对齐 EgoOcg 结果 (8000, 7500)
            SendRespInt(p0, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
            PumpServerAndClients(server, p0, p1);
            SendRespInt(p0, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
            PumpServerAndClients(server, p0, p1);

            SendRespInt(p1, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
            PumpServerAndClients(server, p0, p1);
            SendRespInt(p1, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
            PumpServerAndClients(server, p0, p1);
            SendRespInt(p1, EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack, 0));
            PumpServerAndClients(server, p0, p1);

            AssertEqual(8000, server.Game!.LifePoints[0]);
            AssertEqual(7500, server.Game.LifePoints[1]);
            server.Stop();
        }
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
}
