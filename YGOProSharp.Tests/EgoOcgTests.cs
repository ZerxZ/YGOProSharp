using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.Protocol.Utils;
using YGOProSharp.Server;

namespace YGOProSharp.Tests;

public sealed class EgoOcgTests
{
    [Fact]
    public void EgoOcgRoslynGeneratorProducesZeroReflectionConstantsCatalogDispatcherAndBuiltInScripts()
    {
        // 1. 验证 Roslyn 源生成器自动产出的常量目录（零手写常量表）与位掩码格式化器
        AssertTrue(EgoLuaConstantCatalog.All.Count >= 100);
        AssertTrue(EgoLuaConstantCatalog.All.Any(static c => c.LuaName == "LOCATION_MZONE" && c.Value == (ulong)CardLocation.MonsterZone));
        AssertTrue(EgoLuaConstantCatalog.All.Any(static c => c.LuaName == "POS_FACEUP_DEFENSE" && c.Value == (ulong)CardPosition.FaceUpDefence));
        AssertTrue(EgoLuaConstantCatalog.All.Any(static c => c.LuaName == "RACE_YOKAI" && c.Value == (ulong)EgoRace.Yokai));
        AssertTrue(EgoLuaConstantCatalog.All.Any(static c => c.LuaName == "DUEL_MODE_RUSH" && c.Value == (ulong)EgoDuelFlags.ModeRush));
        AssertEqual("EFFECT_TYPE_ACTIVATE", EgoLuaConstantCatalog.FormatEffectType(EgoEffectType.Activate));
        AssertEqual("EVENT_FREE_CHAIN", EgoLuaConstantCatalog.FormatEffectCode(EgoEffectCode.FreeChain));
        AssertEqual("LOCATION_MZONE", EgoLuaConstantCatalog.FormatLocation(CardLocation.MonsterZone));

        // 2. 验证 Roslyn 源生成器产出的 5 大库 API 元数据目录与内置卡脚自动注册表
        AssertTrue(EgoLuaBridge.GeneratedMethods.Count >= 60);
        AssertTrue(EgoLuaBridge.GeneratedMethods.Any(static m => m.Library == "Duel" && m.LuaName == "LoadScript" && (m.Compat & EgoLuaApiCompat.Edo) != 0));
        AssertTrue(EgoLuaBridge.GeneratedMethods.Any(static m => m.Library == "Card" && m.LuaName == "GetRace"));
        AssertTrue(EgoLuaBridge.GeneratedMethods.Any(static m => m.Library == "Effect" && m.LuaName == "SetOperation"));
        AssertTrue(EgoLuaBridge.GeneratedMethods.Any(static m => m.Library == "Group" && m.LuaName == "GetCount"));
        AssertTrue(EgoLuaBridge.GeneratedMethods.Any(static m => m.Library == "Debug" && m.LuaName == "AddCard"));

        AssertTrue(EgoBuiltInCardScripts.Count >= 6);
        EgoScriptRegistry registry = EgoBuiltInCardScripts.RegisterAll(new EgoScriptRegistry());
        AssertTrue(registry.TryGetCardScript(55144522, out _));
        AssertTrue(registry.TryGetCardScript(41420027, out _));

        // 3. 验证零反射静态分发器 TryInvoke 直接驱动对局状态
        List<string> logs = [];
        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Rng = new EgoXoshiro256Rng([1UL, 2UL, 3UL, 4UL]),
            ScriptRegistry = registry,
            CardReader = static code => EgoCardData.CreateSimpleMonster(code, 2500, 2000, 7, CardAttribute.Dark, EgoRace.Yokai | EgoRace.Dragon, isEffect: true, setCodes: [0x00DD]),
            LogHandler = (msg, _) => logs.Add(msg)
        });

        for (int i = 0; i < 10; i++)
            duel.AddCard(89631139, 0, 0, CardLocation.Deck);

        EgoLuaBridge bridge = duel.LuaBridge;
        AssertTrue(bridge.TryInvoke("Duel", "Draw", [0, 2, EgoReason.Effect], out object? drawRes));
        AssertEqual(2, (int)drawRes!);

        AssertTrue(bridge.TryInvoke("Duel", "Damage", [1, 1500, EgoReason.Effect], out _));
        AssertTrue(bridge.TryInvoke("Duel", "GetLP", [1], out object? lpRes));
        AssertEqual(6500, (int)lpRes!);

        EgoCard handCard = duel.Players[0].Hand[0];
        AssertTrue(bridge.TryInvoke("Card", "GetRace", [handCard], out object? raceRes));
        AssertEqual((ulong)(EgoRace.Yokai | EgoRace.Dragon), (ulong)raceRes!);

        AssertTrue(bridge.TryInvoke("Card", "AddCounter", [handCard, 0x1001, 3], out _));
        AssertTrue(bridge.TryInvoke("Card", "GetCounter", [handCard, 0x1001], out object? cntRes));
        AssertEqual(3, (int)cntRes!);

        AssertTrue(bridge.TryInvoke("Group", "CreateGroup", [], out object? grpObj));
        AssertTrue(grpObj is EgoGroup);
        AssertTrue(bridge.TryInvoke("Group", "AddCard", [grpObj, handCard], out _));
        AssertTrue(bridge.TryInvoke("Group", "GetCount", [grpObj], out object? grpCount));
        AssertEqual(1, (int)grpCount!);

        AssertTrue(bridge.TryInvoke("Debug", "Message", ["ego-bridge-ok"], out _));
        AssertTrue(logs.Contains("ego-bridge-ok"));
        AssertFalse(bridge.TryInvoke("Duel", "NonExistentMethod", [], out _));
    }

    [Fact]
    public void EgoOcgAutoGeneratesLuaLsDeclarationsCoverageAndMultiTargetCardScripts()
    {
        // 1. 验证三套 LuaLS 类型声明（EGO / YGO / EDO）均由 Roslyn 目录自动生成
        string egoDecl = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.EgoUnified);
        string ygoDecl = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.YgoCompat);
        string edoDecl = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.EdoCompat);

        AssertTrue(egoDecl.StartsWith("---@meta", StringComparison.Ordinal));
        AssertTrue(egoDecl.Contains("function Duel.LoadScript(scriptName) end", StringComparison.Ordinal));
        AssertTrue(egoDecl.Contains("function Card:GetRace() end", StringComparison.Ordinal));
        AssertTrue(egoDecl.Contains("function Effect:SetOperation(callback) end", StringComparison.Ordinal));
        AssertTrue(egoDecl.Contains("function GetID() end", StringComparison.Ordinal));
        AssertTrue(egoDecl.Contains("RACE_YOKAI = 0x4000000000000000", StringComparison.Ordinal));

        AssertTrue(edoDecl.Contains("function Duel.LoadScript(scriptName) end", StringComparison.Ordinal));
        AssertTrue(edoDecl.Contains("DUEL_MODE_RUSH", StringComparison.Ordinal));

        // YGO 兼容档案不应泄露 EDO 独有 API 与 64 位扩展种族
        AssertFalse(ygoDecl.Contains("Duel.LoadScript", StringComparison.Ordinal));
        AssertFalse(ygoDecl.Contains("RACE_YOKAI", StringComparison.Ordinal));
        AssertTrue(ygoDecl.Contains("function Duel.Draw(player, count, reason) end", StringComparison.Ordinal));

        string coverageMd = EgoLuaApiGenerator.GenerateApiCoverageMarkdown();
        AssertTrue(coverageMd.Contains("| `Duel` | `Duel.LoadScript`", StringComparison.Ordinal));
        AssertTrue(coverageMd.Contains("| `Card` | `Card:GetCode`", StringComparison.Ordinal));

        // 2. 验证多态组合 Blueprint 零硬编码导出 YGOPro Lua / EDOPro Lua / 真实 EraScript (.ers)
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

        string ygoLua = EgoCardLuaGenerator.GenerateFromBlueprint(flameBurst, EgoLuaApiTarget.YgoCompat);
        AssertTrue(ygoLua.Contains("function c99000001.initial_effect(c)", StringComparison.Ordinal));
        AssertTrue(ygoLua.Contains("e1:SetCountLimit(1,99000001)", StringComparison.Ordinal));
        AssertTrue(ygoLua.Contains("Duel.PayLPCost(tp,500)", StringComparison.Ordinal));
        AssertTrue(ygoLua.Contains("Duel.Damage(1-tp,1200,REASON_EFFECT)", StringComparison.Ordinal));
        AssertTrue(ygoLua.Contains("Duel.Draw(tp,1,REASON_EFFECT)", StringComparison.Ordinal));
        AssertFalse(ygoLua.Contains("local s,id=GetID()", StringComparison.Ordinal));

        string edoLua = EgoCardLuaGenerator.GenerateFromBlueprint(flameBurst, EgoLuaApiTarget.EdoCompat);
        AssertTrue(edoLua.Contains("local s,id=GetID()", StringComparison.Ordinal));
        AssertTrue(edoLua.Contains("Duel.LoadScript(\"ego_fire_helper.ers\")", StringComparison.Ordinal));
        AssertTrue(edoLua.Contains("function s.initial_effect(c)", StringComparison.Ordinal));
        AssertTrue(edoLua.Contains("e1:SetCountLimit(1,id)", StringComparison.Ordinal));

        string ersSource = EgoCardLuaGenerator.GenerateEraScriptFromBlueprint(flameBurst);
        AssertTrue(ersSource.Contains("export function initial_effect(c: Card)", StringComparison.Ordinal));
        AssertTrue(ersSource.Contains("e1.SetType(EFFECT_TYPE_ACTIVATE)", StringComparison.Ordinal));
        AssertTrue(ersSource.Contains("c.RegisterEffect(e1)", StringComparison.Ordinal));

        // 3. 若本地存在真实 EraScript 仓库，进一步校验生成的 .ers 可直接通过 EraCompiler 静态类型检查并编译为 Lua 5.3 / 5.4！
        if (EraScriptEgoRuntimeFactory.IsAvailable)
        {
            EgoEraCompileResult lua54 = EraScriptEgoRuntimeFactory.CompileToLua(ersSource, EgoLuaApiTarget.EdoCompat, "c99000001.ers");
            if (!lua54.Success)
                throw new InvalidOperationException($"EraScript Lua 5.4 compile failed: {string.Join("; ", lua54.Diagnostics)}");
            AssertTrue(lua54.LuaCode.Contains("local CARD_ID <const> = 99000001", StringComparison.Ordinal));

            EgoEraCompileResult lua53 = EraScriptEgoRuntimeFactory.CompileToLua(ersSource, EgoLuaApiTarget.YgoCompat, "c99000001.ers");
            // YgoCompat 不暴露 Duel.LoadScript，应由静态类型检查器精准拦截！
            AssertFalse(lua53.Success);
            AssertTrue(lua53.Diagnostics.Any(static d => d.Contains("ERA206", StringComparison.Ordinal)));

            // 拼写错误 API（Duel.Drwa）应被 EraScript 静态类型检查器在编译期报错拦截
            EgoEraCompileResult typoCheck = EraScriptEgoRuntimeFactory.CompileToLua("""
                export function initial_effect(c: Card) {
                    Duel.Drwa(0, 2, REASON_EFFECT)
                }
                """, EgoLuaApiTarget.EgoUnified, "typo.ers");
            AssertFalse(typoCheck.Success);
            AssertTrue(typoCheck.Diagnostics.Any(static d => d.Contains("ERA206", StringComparison.Ordinal)));
        }

        // 4. 验证批量写出 Lua API 声明包
        string tempDir = Path.Combine(Path.GetTempPath(), $"ygp_ego_luaapi_{Guid.NewGuid():N}");
        try
        {
            EgoLuaApiGenerator.WriteLuaApiBundle(tempDir);
            AssertTrue(File.Exists(Path.Combine(tempDir, "ego-ocg.d.lua")));
            AssertTrue(File.Exists(Path.Combine(tempDir, "ygopro-ocg.d.lua")));
            AssertTrue(File.Exists(Path.Combine(tempDir, "edopro-ocg.d.lua")));
            AssertTrue(File.Exists(Path.Combine(tempDir, "API-COVERAGE.md")));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void EgoOcgStandaloneDuelPlaysFullMatchWithRealEraScriptNativeLuaChainNegateBattleAndRushMode()
    {
        const uint cardFlameBurst = 99000001;  // 真实 EraScript (.ers) 或 Blueprint：付 500 LP，给对手 1200 伤害并抽 1
        const uint cardPotOfGreed = 55144522;  // 内置 C# 卡脚：抽 2
        const uint cardSolemn = 41420027;      // 内置反击陷阱：付一半 LP 无效连锁 1
        const uint cardAttacker = 99000010;    // 4 星 2500/2000 怪兽
        const uint cardSmallMon = 99000011;    // 4 星 1500/1000 怪兽
        const uint cardLethalSpell = 99000012; // 真实 EDOPro Lua (`local s,id=GetID()`) 或 Blueprint：直接 8000 伤害

        Dictionary<uint, EgoCardData> cardDb = new()
        {
            [cardFlameBurst] = EgoCardData.CreateSimpleSpell(cardFlameBurst),
            [cardPotOfGreed] = EgoCardData.CreateSimpleSpell(cardPotOfGreed),
            [cardSolemn] = EgoCardData.CreateSimpleTrap(cardSolemn, CardType.Counter),
            [cardAttacker] = EgoCardData.CreateSimpleMonster(cardAttacker, 2500, 2000, 4, CardAttribute.Light, EgoRace.Dragon),
            [cardSmallMon] = EgoCardData.CreateSimpleMonster(cardSmallMon, 1500, 1000, 4, CardAttribute.Earth, EgoRace.Warrior),
            [cardLethalSpell] = EgoCardData.CreateSimpleSpell(cardLethalSpell)
        };

        EgoScriptRegistry registry = EgoBuiltInCardScripts.RegisterAll(new EgoScriptRegistry());
        List<string> runtimeLogs = [];

        if (EraScriptEgoRuntimeFactory.IsAvailable)
        {
            // 1) 真实 EraScript (.ers) 带类型卡脚（含 helper 动态加载 + 枚举 + 点号调用！）
            registry.RegisterNamedSource("ego_helper.ers", """
                export const BONUS_DAMAGE = 200
                Debug.Message("ego_helper_loaded")
                """);
            registry.RegisterCardSource(cardFlameBurst, """
                function cost1(e: Effect, tp: int, eg: any, ep: int, ev: int, re: any, r: int, rp: int, chk: int): bool {
                    if (chk == 0) {
                        return Duel.CheckLPCost(tp, 500)
                    }
                    return Duel.PayLPCost(tp, 500)
                }

                function op1(e: Effect, tp: int) {
                    Duel.LoadScript("ego_helper.ers")
                    Duel.Damage(1 - tp, 1200, REASON_EFFECT)
                    Duel.Draw(tp, 1, REASON_EFFECT)
                }

                export function initial_effect(c: Card) {
                    const e1 = Effect.CreateEffect(c)
                    e1.SetType(EFFECT_TYPE_ACTIVATE)
                    e1.SetCode(EVENT_FREE_CHAIN)
                    e1.SetCost(cost1)
                    e1.SetOperation(op1)
                    c.RegisterEffect(e1)
                }
                """, $"c{cardFlameBurst}.ers");

            // 2) 真实 EDOPro Lua 卡脚（`local s,id=GetID()` + 冒号语法，在纯 C# LuaCSharp 沙箱直接执行！）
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
                    Duel.Damage(1-tp,8000,REASON_EFFECT)
                end
                """, $"c{cardLethalSpell}.lua");
        }
        else
        {
            registry.RegisterBlueprint(EgoCardBlueprint.Create(cardFlameBurst, "FlameBurst")
                .AddEffect(new EgoEffectBlueprint()
                    .Cost(new PayLpCostAction(500))
                    .Do(new DamageAction(EgoTargetPlayer.Opponent, 1200))
                    .Do(new DrawAction(EgoTargetPlayer.Self, 1))));
            registry.RegisterBlueprint(EgoCardBlueprint.Create(cardLethalSpell, "FinalSpark")
                .AddEffect(new EgoEffectBlueprint()
                    .Do(new DamageAction(EgoTargetPlayer.Opponent, 8000))));
        }

        using EgoDuelSession session = EgoDuelSession.Create(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Rng = new EgoXoshiro256Rng([11UL, 22UL, 33UL, 44UL]),
            Team0StartLp = 8000,
            Team0StartHand = 3,
            Team1StartLp = 8000,
            Team1StartHand = 3,
            CardReader = code => cardDb.TryGetValue(code, out EgoCardData? c) ? c : null,
            ScriptRegistry = registry,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (msg, _) => runtimeLogs.Add(msg)
        });

        // 牌堆顶（列表末尾）最先抽出
        session.Duel.AddCard(cardLethalSpell, 0, 0, CardLocation.Deck);
        session.Duel.AddCard(cardSmallMon, 0, 0, CardLocation.Deck);
        session.Duel.AddCard(cardSolemn, 0, 0, CardLocation.Deck);
        session.Duel.AddCard(cardAttacker, 0, 0, CardLocation.Deck);
        session.Duel.AddCard(cardFlameBurst, 0, 0, CardLocation.Deck);

        session.Duel.AddCard(cardSmallMon, 1, 1, CardLocation.Deck);
        session.Duel.AddCard(cardSmallMon, 1, 1, CardLocation.Deck);
        session.Duel.AddCard(cardSmallMon, 1, 1, CardLocation.Deck);
        session.Duel.AddCard(cardSmallMon, 1, 1, CardLocation.Deck);
        session.Duel.AddCard(cardPotOfGreed, 1, 1, CardLocation.Deck);

        session.Start(EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle);
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)session.StepDirect());
        IReadOnlyList<EgoMessageFrame> startFrames = session.GetMessageFrames();
        AssertTrue(startFrames.Any(static f => f.MessageType == GameMessage.Draw));
        AssertTrue(startFrames.Any(static f => f.MessageType == GameMessage.SelectIdleCmd));
        AssertEqual(3, session.QueryFieldCount(0, CardLocation.Hand));
        AssertEqual(3, session.QueryFieldCount(1, CardLocation.Hand));

        EgoDuelStatus StepAnsweringPlaces()
        {
            EgoDuelStatus st = session.StepDirect();
            while (st == EgoDuelStatus.Awaiting && session.Duel.CurrentPrompt is EgoPlacePrompt pl)
            {
                _ = session.GetMessageFrames();
                session.SetResponse(EgoResponseDecoder.EncodePlaceSelection(pl.PickDefaultZones()));
                st = session.StepDirect();
            }
            return st;
        }

        // Turn 1: Player 0 发动真实 EraScript (.ers) 魔法 FlameBurst
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlaces());
        _ = session.GetMessageFrames();
        AssertEqual(7500, session.Duel.Players[0].LifePoints);
        AssertEqual(6800, session.Duel.Players[1].LifePoints);
        AssertEqual(3, session.QueryFieldCount(0, CardLocation.Hand));
        if (EraScriptEgoRuntimeFactory.IsAvailable)
            AssertTrue(runtimeLogs.Contains("ego_helper_loaded"));

        // Turn 1: Player 0 通召 2500 ATK 怪兽
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlaces());
        _ = session.GetMessageFrames();
        AssertEqual(1, session.QueryFieldCount(0, CardLocation.MonsterZone));

        // Turn 1: Player 0 盖放反击陷阱 Solemn
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.SpellTrapSet, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlaces());
        _ = session.GetMessageFrames();
        AssertEqual(1, session.QueryFieldCount(0, CardLocation.SpellZone));

        // Turn 1: 结束回合进入 Turn 2
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlaces());
        _ = session.GetMessageFrames();
        AssertEqual(2, session.Duel.TurnCount);
        AssertEqual(1, session.Duel.TurnPlayer);

        // Turn 2: Player 1 发动强欲之壶 -> 选格后触发 Player 0 盖放的 Solemn 连锁提示
        int p1HandBeforePot = session.QueryFieldCount(1, CardLocation.Hand);
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlaces());
        IReadOnlyList<EgoMessageFrame> chainPromptFrames = session.GetMessageFrames();
        AssertTrue(chainPromptFrames.Any(static f => f.MessageType == GameMessage.SelectChain));

        // Player 0 选择连锁 0 号反击陷阱，验证不会自连锁而是直接逆序结算并无效强欲之壶！
        session.SetResponse(0);
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlaces());
        IReadOnlyList<EgoMessageFrame> chainResolveFrames = session.GetMessageFrames();
        AssertTrue(chainResolveFrames.Any(static f => f.MessageType == GameMessage.ChainNegated));
        AssertEqual(p1HandBeforePot - 1, session.QueryFieldCount(1, CardLocation.Hand));

        // Turn 2: Player 1 通召 1500 ATK 怪兽，进战阶撞向 2500 ATK 怪兽
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlaces());
        _ = session.GetMessageFrames();

        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlaces());
        _ = session.GetMessageFrames();

        session.SetResponse(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlaces());
        IReadOnlyList<EgoMessageFrame> battleFrames = session.GetMessageFrames();
        AssertTrue(battleFrames.Any(static f => f.MessageType == GameMessage.Battle));
        AssertEqual(5800, session.Duel.Players[1].LifePoints);
        AssertEqual(0, session.QueryFieldCount(1, CardLocation.MonsterZone));
        AssertEqual(1, session.QueryFieldCount(0, CardLocation.MonsterZone));

        // Turn 2: 结束回合进入 Turn 3
        session.SetResponse(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.ToEndPhase));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepAnsweringPlaces());
        _ = session.GetMessageFrames();
        AssertEqual(3, session.Duel.TurnCount);
        AssertEqual(0, session.Duel.TurnPlayer);

        // Turn 3: Player 0 抽到 EDOPro Lua 斩杀魔法，选格发动获胜！
        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        AssertEqual((int)EgoDuelStatus.End, (int)StepAnsweringPlaces());
        IReadOnlyList<EgoMessageFrame> winFrames = session.GetMessageFrames();
        AssertTrue(winFrames.Any(static f => f.MessageType == GameMessage.Win));
        AssertTrue(session.Duel.IsEnded);
        AssertEqual(0, session.Duel.Winner);
        AssertEqual((int)EgoWinReason.LpZero, (int)session.Duel.WinReason);

        // 验证数据驱动 Rush Duel（DrawUntil5 + UnlimitedSummons + 3 列布局）
        using EgoDuelSession rush = EgoDuelSession.Create(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeRush | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 2,
            Team1StartHand = 2,
            CardReader = code => cardDb.TryGetValue(code, out EgoCardData? c) ? c : null
        });
        for (int i = 0; i < 15; i++)
        {
            rush.Duel.AddCard(cardSmallMon, 0, 0, CardLocation.Deck);
            rush.Duel.AddCard(cardSmallMon, 1, 1, CardLocation.Deck);
        }
        rush.Start(EgoDuelFlags.ModeRush | EgoDuelFlags.PseudoShuffle);
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)rush.StepDirect());
        AssertEqual(5, rush.QueryFieldCount(0, CardLocation.Hand));
        AssertTrue(rush.Duel.Ruleset.IsThreeColumnField);

        EgoDuelStatus StepRushAnsweringPlaces()
        {
            EgoDuelStatus st = rush.StepDirect();
            while (st == EgoDuelStatus.Awaiting && rush.Duel.CurrentPrompt is EgoPlacePrompt pl)
            {
                rush.SetResponse(EgoResponseDecoder.EncodePlaceSelection(pl.PickDefaultZones()));
                st = rush.StepDirect();
            }
            return st;
        }

        rush.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepRushAnsweringPlaces());
        rush.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)StepRushAnsweringPlaces());
        AssertEqual(2, rush.QueryFieldCount(0, CardLocation.MonsterZone));
        AssertTrue(rush.Duel.Players[0].MonsterZones[0] is null);
    }

    [Fact]
    public void EgoOcgPlugsDirectlyIntoYGOProSharpServerAndCompletesDuelWithZeroNative()
    {
        const uint lethalCode = 99000088;
        List<Card> cards = [TestCard((int)lethalCode, type: (int)CardType.Spell)];
        for (int i = 1; i <= 19; i++)
            cards.Add(TestCard(99000100 + i, type: (int)(CardType.Monster | CardType.Normal)));

        ICardRepository repo = TestRepository([.. cards]);
        InMemoryScriptProvider scriptProvider = new();

        using EgoOcgRuntime egoRuntime = new();
        EgoBuiltInCardScripts.RegisterAll(egoRuntime.ScriptRegistry);

        if (EraScriptEgoRuntimeFactory.IsAvailable)
        {
            // 服务端通过独立 ego/ 槽位加载真正的 .ers 卡脚（绝不污染传统 script/ 目录，且零原生 DLL！）
            egoRuntime.ScriptRegistry.RegisterCardEraSource(
                YGOProSharp.EgoOcg.Formats.EgoCardKey.FromLegacyCode(lethalCode),
                """
                export function initial_effect(c: Card) {
                    const e1 = Effect.CreateEffect(c)
                    e1.SetType(EFFECT_TYPE_ACTIVATE)
                    e1.SetCode(EVENT_FREE_CHAIN)
                    e1.SetOperation((e, tp) => {
                        Duel.Damage(1 - tp, 8000, REASON_EFFECT)
                    })
                    c.RegisterEffect(e1)
                }
                """,
                $"cards/c{lethalCode}.ers");
        }
        else
        {
            egoRuntime.ScriptRegistry.RegisterBlueprint(EgoCardBlueprint.Create(lethalCode, "ServerZeroNativeLethal")
                .AddEffect(new EgoEffectBlueprint().Do(new DamageAction(EgoTargetPlayer.Opponent, 8000))));
        }

        egoRuntime.Initialize(new OcgRuntimeOptions(".", "script", "cards.cdb", new RepositoryCardDataProvider(repo), scriptProvider));

        CoreServer server = new(egoRuntime.DuelFactory, repo, new ServerOptions
        {
            EnableNetworkListener = false,
            EnableMultiRoom = true,
            Game = new GameOptions
            {
                Banlist = -1,
                NoCheckDeck = true,
                NoShuffleDeck = true,
                DeckRules = new DeckRules(MainDeckMinSize: 1, MainDeckMaxSize: 60)
            }
        });
        server.StartEmbedded();

        Game room = server.CreateRoom("EgoServerRoom", server.Options.Game);
        YGOClient p0 = server.ConnectLocalClient();
        YGOClient p1 = server.ConnectLocalClient();

        int idleCmdCount = 0;
        int winMsgCount = 0;
        p0.PacketReceivedRaw += pkt =>
        {
            if (pkt.Length < 2 || (StocMessage)pkt.Span[0] != StocMessage.GameMsg)
                return;
            GameMessage gm = (GameMessage)pkt.Span[1];
            if (gm == GameMessage.SelectIdleCmd) idleCmdCount++;
            if (gm == GameMessage.Win) winMsgCount++;
        };

        void JoinAndUploadDeck(YGOClient client, string name)
        {
            using (MemoryStream ms = new())
            using (BinaryWriter w = new(ms))
            {
                w.Write((byte)CtosMessage.PlayerInfo);
                w.WriteUnicode(name, 20);
                client.Send(ms.ToArray());
            }
            using (MemoryStream ms = new())
            using (BinaryWriter w = new(ms))
            {
                w.Write((byte)CtosMessage.JoinGame);
                w.Write((short)0x1362);
                w.Write(0);
                w.Write((short)0);
                w.WriteUnicode("EgoServerRoom", 20);
                client.Send(ms.ToArray());
            }
            Pump(server, p0, p1);
            using (MemoryStream ms = new())
            using (BinaryWriter w = new(ms))
            {
                w.Write((byte)CtosMessage.UpdateDeck);
                w.Write(10);
                w.Write(0);
                for (int i = 0; i < 10; i++)
                    w.Write((int)lethalCode);
                client.Send(ms.ToArray());
            }
            client.Send([(byte)CtosMessage.HsReady]);
        }

        JoinAndUploadDeck(p0, "EgoPlayer0");
        JoinAndUploadDeck(p1, "EgoPlayer1");
        Pump(server, p0, p1);

        p0.Send([(byte)CtosMessage.HsStart]);
        Pump(server, p0, p1);

        p0.Send([(byte)CtosMessage.HandResult, 2]);
        p1.Send([(byte)CtosMessage.HandResult, 1]);
        Pump(server, p0, p1);

        p0.Send([(byte)CtosMessage.TpResult, 1]);
        Pump(server, p0, p1);

        AssertEqual((int)GameState.Duel, (int)room.State);
        AssertTrue(idleCmdCount > 0);

        using (MemoryStream resp = new())
        using (BinaryWriter w = new(resp))
        {
            w.Write((byte)CtosMessage.Response);
            w.Write(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
            p0.Send(resp.ToArray());
        }
        Pump(server, p0, p1);

        // 响应手牌发动通常魔法时的 MSG_SELECT_PLACE（选择己方魔陷区第 0 格）
        p0.Send([(byte)CtosMessage.Response, 0, (byte)CardLocation.SpellZone, 0]);
        Pump(server, p0, p1);

        AssertTrue(winMsgCount > 0);
        AssertEqual((int)GameState.End, (int)room.State);
        AssertEqual(0, room.Winner);

        server.Stop();
    }

    private static void Pump(CoreServer server, params YGOClient[] clients)
    {
        for (int i = 0; i < 20; i++)
        {
            server.Tick();
            for (int c = 0; c < clients.Length; c++)
                clients[c].Update();
        }
    }
}
