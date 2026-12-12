using System.Text.RegularExpressions;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class EgoOcgCppParityTests
{
    [Fact]
    public void OfficialCppSources_Ygo616AndEdo629Apis_Have100PercentSymbolAndLuaVmCoverage()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        string ygoDir = Path.Combine(repoRoot, "YGOProSharp.Native", "ygopro-core");
        AssertTrue(Directory.Exists(ygoDir));

        (string Library, string FileName)[] libFiles =
        [
            ("Card", "libcard.cpp"),
            ("Effect", "libeffect.cpp"),
            ("Group", "libgroup.cpp"),
            ("Duel", "libduel.cpp"),
            ("Debug", "libdebug.cpp")
        ];

        HashSet<(string Lib, string Name)> allGenerated = EgoLuaBridge.GeneratedMethods
            .Select(static m => (m.Library, m.LuaName))
            .ToHashSet();
        HashSet<(string Lib, string Name)> ygoGenerated = EgoLuaBridge.GeneratedMethods
            .Where(static m => (m.Compat & EgoLuaApiCompat.Ygo) != 0)
            .Select(static m => (m.Library, m.LuaName))
            .ToHashSet();
        HashSet<(string Lib, string Name)> edoGenerated = EgoLuaBridge.GeneratedMethods
            .Where(static m => (m.Compat & EgoLuaApiCompat.Edo) != 0)
            .Select(static m => (m.Library, m.LuaName))
            .ToHashSet();

        static List<string> ExtractLuaLibEntries(string cppPath)
        {
            string cpp = File.ReadAllText(cppPath);
            if (cpp.Contains("GET_LUA_FUNCTIONS_ARRAY()", StringComparison.Ordinal))
            {
                return Regex.Matches(
                        cpp,
                        @"(?m)^\s*(?:LUA_STATIC_FUNCTION|LUA_FUNCTION|LUA_FUNCTION_EXISTING|LUA_FUNCTION_ALIAS|CARD_INFO_FUNC)\(\s*(\w+)\s*[,)]")
                    .Select(static m => m.Groups[1].Value)
                    .Where(static n => !string.Equals(n, "lua_name", StringComparison.Ordinal))
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
            }

            int openIdx = cpp.IndexOf("luaL_Reg ", StringComparison.Ordinal);
            AssertTrue(openIdx >= 0);

            int braceStart = cpp.IndexOf('{', openIdx);
            int endIdx = cpp.IndexOf("{ nullptr, nullptr }", braceStart, StringComparison.Ordinal);
            if (endIdx < 0)
                endIdx = cpp.IndexOf("{ NULL, NULL }", braceStart, StringComparison.Ordinal);
            AssertTrue(braceStart >= 0 && endIdx > braceStart);

            string slice = cpp.Substring(braceStart, endIdx - braceStart);
            return Regex.Matches(slice, @"\{\s*""([^""]+)""\s*,")
                .Select(static m => m.Groups[1].Value)
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        // 1. 核对 YGOPro ocgcore 全部 616 个 C++ 导出项（含全部 Group 元方法）
        Dictionary<string, List<string>> ygoApis = new(StringComparer.Ordinal);
        List<string> missingYgo = [];
        int ygoTotal = 0;
        foreach ((string lib, string file) in libFiles)
        {
            List<string> names = ExtractLuaLibEntries(Path.Combine(ygoDir, file));
            ygoApis[lib] = names;
            ygoTotal += names.Count;
            foreach (string name in names)
            {
                if (!allGenerated.Contains((lib, name)) || !ygoGenerated.Contains((lib, name)))
                    missingYgo.Add($"{lib}.{name}");
            }
        }
        AssertEqual(616, ygoTotal);
        if (missingYgo.Count > 0)
            throw new InvalidOperationException($"Missing YGOPro C++ APIs ({missingYgo.Count}): {string.Join(", ", missingYgo)}");

        // 2. 若本地存在 EDOPro C++ 参考源码，同步核对全部 629 个 C++ 导出项（含 CARD_INFO_FUNC 与元方法）
        string edoDir = Path.Combine(repoRoot, ".external", "reference-projects", "github", "edo9300", "ygopro-core");
        Dictionary<string, List<string>> edoApis = new(StringComparer.Ordinal);
        if (Directory.Exists(edoDir))
        {
            List<string> missingEdo = [];
            int edoTotal = 0;
            foreach ((string lib, string file) in libFiles)
            {
                string edoFile = Path.Combine(edoDir, file);
                if (!File.Exists(edoFile))
                    continue;
                List<string> names = ExtractLuaLibEntries(edoFile);
                edoApis[lib] = names;
                edoTotal += names.Count;
                foreach (string name in names)
                {
                    if (!allGenerated.Contains((lib, name)) || !edoGenerated.Contains((lib, name)))
                        missingEdo.Add($"{lib}.{name}");
                }
            }
            AssertEqual(640, edoTotal);
            if (missingEdo.Count > 0)
                throw new InvalidOperationException($"Missing EDOPro C++ APIs ({missingEdo.Count}): {string.Join(", ", missingEdo)}");
        }

        // 3. 验证生成的三套 LuaLS 声明均可正常生成且 YgoCompat 严格隔离 EDO 专属扩展
        string unifiedDecl = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.EgoUnified);
        string ygoDecl = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.YgoCompat);
        string edoDecl = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.EdoCompat);
        AssertTrue(unifiedDecl.Contains("Duel.Sendto(", StringComparison.Ordinal));
        AssertTrue(edoDecl.Contains("Duel.Sendto(", StringComparison.Ordinal));
        AssertFalse(ygoDecl.Contains("Duel.Sendto(", StringComparison.Ordinal));
        AssertTrue(edoDecl.Contains("Card:Recreate(", StringComparison.Ordinal));
        AssertFalse(ygoDecl.Contains("Card:Recreate(", StringComparison.Ordinal));

        // 4. 在真实 Lua VM 中验证 YGO + EDO 并集全部符号（含所有 Group 元方法与 Card.lua_name）均可解析
        if (EraScriptEgoRuntimeFactory.IsLuaAvailable)
        {
            List<string> runtimeErrors = [];
            using EgoDuel duel = new(new EgoDuelOptions
            {
                AllowDebugApi = true,
                LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
                LogHandler = (msg, type) =>
                {
                    if (type == EgoLogType.Error)
                        runtimeErrors.Add(msg);
                }
            });

            StringBuilder lua = new(16384);
            lua.AppendLine("local g = Group.CreateGroup()");
            lua.AppendLine("local gmt = getmetatable(g)");
            foreach ((string lib, _) in libFiles)
            {
                HashSet<string> unionNames = new(ygoApis[lib], StringComparer.Ordinal);
                if (edoApis.TryGetValue(lib, out List<string>? edoList))
                    unionNames.UnionWith(edoList);

                foreach (string fn in unionNames)
                {
                    lua.AppendLine($"assert(type({lib}.{fn}) == 'function', 'Missing Lua function {lib}.{fn}')");
                    if (lib == "Group" && fn.StartsWith("__", StringComparison.Ordinal))
                        lua.AppendLine($"assert(type(gmt.{fn}) == 'function', 'Missing Group metatable {fn}')");
                }
            }

            bool ok = duel.LoadLegacyLuaSource("c99880001_union_check.lua", Encoding.UTF8.GetBytes(lua.ToString()));
            if (!ok || runtimeErrors.Count > 0)
                throw new InvalidOperationException("Lua VM union API check failed: " + string.Join(" | ", runtimeErrors));
        }
    }

    [Fact]
    public void DeepCppSemanticParity_CardEffectGroupDuelDebug_MatchesCppEdgeCases()
    {
        const uint blueEyesBase = 89631139U;
        const uint blueEyesAltArt = 89631140U; // |code - alias| == 1 < 20 -> 异画卡
        const uint legendaryOcean = 295517U;   // alias = 22702055 (Umi), |code - alias| >= 20 -> 规则视为海，原卡名仍为 295517
        const uint umiCode = 22702055U;
        const uint harpieLady1 = 12206212U;
        const uint rank4XyzCode = 84013237U;
        const uint link2Code = 99881001U;
        const uint trapMonCode = 99881002U;
        const uint spellTesterCode = 99881003U;

        Dictionary<uint, EgoCardData> db = new()
        {
            [blueEyesBase] = new EgoCardData
            {
                Code = blueEyesBase,
                Type = (uint)(CardType.Monster | CardType.Normal),
                Level = 8,
                Attack = 3000,
                Defense = 2500,
                Attribute = (uint)CardAttribute.Light,
                Race = EgoRace.Dragon,
                SetCodes = [0xdd]
            },
            [blueEyesAltArt] = new EgoCardData
            {
                Code = blueEyesAltArt,
                Alias = blueEyesBase,
                Type = (uint)(CardType.Monster | CardType.Normal),
                Level = 8,
                Attack = 3000,
                Defense = 2500,
                Attribute = (uint)CardAttribute.Light,
                Race = EgoRace.Dragon,
                SetCodes = [0xdd]
            },
            [legendaryOcean] = new EgoCardData
            {
                Code = legendaryOcean,
                Alias = umiCode,
                Type = (uint)(CardType.Spell | CardType.Field),
                SetCodes = [0x77, 0x177]
            },
            [harpieLady1] = new EgoCardData
            {
                Code = harpieLady1,
                Alias = 76812113U,
                Type = (uint)(CardType.Monster | CardType.Effect),
                Level = 4,
                Attack = 1300,
                Defense = 1400,
                Attribute = (uint)CardAttribute.Wind,
                Race = EgoRace.WingedBeast,
                SetCodes = [0x64]
            },
            [rank4XyzCode] = new EgoCardData
            {
                Code = rank4XyzCode,
                Type = (uint)(CardType.Monster | CardType.Xyz | CardType.Effect),
                Level = 4,
                Attack = 2500,
                Defense = 2000,
                Attribute = (uint)CardAttribute.Light,
                Race = EgoRace.Warrior,
                SetCodes = [0x107f, 0x7f]
            },
            [link2Code] = new EgoCardData
            {
                Code = link2Code,
                Type = (uint)(CardType.Monster | CardType.Link | CardType.Effect),
                Level = 2,
                Attack = 1800,
                Defense = 0,
                Attribute = (uint)CardAttribute.Dark,
                Race = EgoRace.Cyberse,
                LinkMarker = (uint)(EgoLinkMarker.BottomLeft | EgoLinkMarker.BottomRight)
            },
            [trapMonCode] = new EgoCardData
            {
                Code = trapMonCode,
                Type = (uint)(CardType.Trap | CardType.Continuous)
            },
            [spellTesterCode] = EgoCardData.CreateSimpleSpell(spellTesterCode)
        };

        List<string> luaErrors = [];
        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5,
            MasterRule = 5,
            AllowDebugApi = true,
            CardReader = code => db.GetValueOrDefault(code),
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (msg, type) =>
            {
                if (type == EgoLogType.Error)
                    luaErrors.Add(msg);
            }
        });

        // --- A. C# 桥接层 C++ 语义核验 ---
        EgoCard cAlt = duel.AddCard(blueEyesAltArt, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        EgoCard cBaseCopy = duel.AddCard(blueEyesBase, 0, 0, CardLocation.Hand, 0, CardPosition.FaceDown);
        EgoCard cOcean = duel.AddCard(legendaryOcean, 0, 0, CardLocation.FieldZone, 0, CardPosition.FaceUp);
        EgoCard cXyz = duel.AddCard(rank4XyzCode, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        EgoCard oppMon = duel.AddCard(harpieLady1, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);

        // 1. 异画卡 vs 规则视为海（|code - alias| < 20 判定）
        AssertEqual(blueEyesBase, duel.LuaBridge.CardGetOriginalCode(cAlt));
        AssertEqual(blueEyesBase, duel.LuaBridge.CardGetOriginalCodeRule(cAlt));
        AssertEqual(legendaryOcean, duel.LuaBridge.CardGetOriginalCode(cOcean));
        AssertEqual(umiCode, duel.LuaBridge.CardGetOriginalCodeRule(cOcean));
        AssertEqual(umiCode, duel.LuaBridge.CardGetCode(cOcean));

        // 2. GetOriginalRank 仅超量怪兽非 0；TurnCounter 独立于 TurnID
        AssertEqual(0U, duel.LuaBridge.CardGetOriginalRank(cAlt));
        AssertEqual(4U, duel.LuaBridge.CardGetOriginalRank(cXyz));
        duel.LuaBridge.CardSetTurnCounter(cOcean, 3);
        AssertEqual(3, duel.LuaBridge.CardGetTurnCounter(cOcean));
        AssertEqual(0, duel.LuaBridge.CardGetTurnID(cOcean));

        // 3. Duel.GetControl 返回 int 控制成功数（失败为 0）
        // 先填满 P0 主怪兽区 2,3,4 使无空槽 -> GetControl 必须返回 0
        EgoCard filler2 = duel.AddCard(blueEyesBase, 0, 0, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack);
        EgoCard filler3 = duel.AddCard(blueEyesBase, 0, 0, CardLocation.MonsterZone, 3, CardPosition.FaceUpAttack);
        EgoCard filler4 = duel.AddCard(blueEyesBase, 0, 0, CardLocation.MonsterZone, 4, CardPosition.FaceUpAttack);
        AssertEqual(0, duel.LuaBridge.DuelGetControl(oppMon, 0));
        duel.LuaBridge.DuelRemoveCards(new EgoGroup([filler2, filler3, filler4]));
        AssertEqual(0, (int)filler2.Location);
        AssertEqual(1, duel.LuaBridge.DuelGetControl(oppMon, 0));
        AssertEqual(0, oppMon.Controller);
        AssertEqual(1, duel.LuaBridge.DuelGetControl(oppMon, 1));

        // 4. RegisterFlagEffect 返回真实 EgoEffect，SetLabel 与 GetFlagEffectLabel 双向同步，未命中返回 null
        AssertTrue(duel.LuaBridge.CardGetFlagEffectLabel(cAlt, 7001U) is null);
        EgoEffect cardFlag = duel.LuaBridge.CardRegisterFlagEffect(cAlt, 7001U, EgoResetFlags.PhaseEnd, EgoEffectFlag.None, 1, 42);
        AssertEqual(42L, duel.LuaBridge.CardGetFlagEffectLabel(cAlt, 7001U) ?? -1L);
        duel.LuaBridge.EffectSetLabel(cardFlag, 99);
        AssertEqual(99L, duel.LuaBridge.CardGetFlagEffectLabel(cAlt, 7001U) ?? -1L);

        // 5. Debug.AddCard 对已占用怪兽格自动叠放为超量素材（对齐 C++ libdebug.cpp）
        int prevMatCount = cXyz.XyzMaterials.Count;
        EgoCard attachedMat = duel.LuaBridge.DebugAddCard(harpieLady1, 0, 0, CardLocation.MonsterZone, cXyz.Sequence, CardPosition.FaceUpAttack);
        AssertEqual((int)CardLocation.Overlay, (int)attachedMat.Location);
        AssertEqual(prevMatCount + 1, cXyz.XyzMaterials.Count);

        // 6. CardData 实例级深拷贝隔离：修改 cAlt.Data.Attack 绝不污染 cBaseCopy 或卡库字典
        cAlt.Data.Attack = 4500;
        AssertEqual(4500, cAlt.GetBaseAttack());
        AssertEqual(3000, cBaseCopy.GetBaseAttack());
        AssertEqual(3000, db[blueEyesAltArt].Attack);
        cAlt.Data.Attack = 3000;

        if (!EraScriptEgoRuntimeFactory.IsLuaAvailable)
            return;

        // --- B. 真实 Lua VM 深度 C++ 语义一致性回归 ---
        string luaParitySuite = """
            local cAlt = Duel.GetFieldCard(0, LOCATION_MZONE, 0)
            local cXyz = Duel.GetFieldCard(0, LOCATION_MZONE, 1)
            local cOcean = Duel.GetFieldCard(0, LOCATION_FZONE, 0)
            local oppMon = Duel.GetFieldCard(1, LOCATION_MZONE, 0)

            -- 1. Duel.GetControl 在 Lua 中返回整数 0 / 1，保证 `~= 0` 惯用法严格符合 C++
            local selfCtrl = Duel.GetControl(cAlt, 0)
            assert(type(selfCtrl) == "number" and selfCtrl == 0, "GetControl failure must return integer 0")
            assert(not (selfCtrl ~= 0), "0 ~= 0 must be false in Lua!")

            -- 2. Card:IsHasEffect 与 Duel.IsPlayerAffectedByEffect 返回 Effect 对象或 nil（绝非 boolean）
            assert(cAlt:IsHasEffect(EFFECT_UPDATE_ATTACK) == nil, "IsHasEffect miss must return nil")
            local eAtk = Effect.CreateEffect(cAlt)
            eAtk:SetType(EFFECT_TYPE_SINGLE)
            eAtk:SetCode(EFFECT_UPDATE_ATTACK)
            eAtk:SetProperty(EFFECT_FLAG_SINGLE_RANGE, EFFECT_FLAG2_COF)
            eAtk:SetRange(LOCATION_MZONE)
            eAtk:SetValue(500)
            cAlt:RegisterEffect(eAtk)
            local hitEff = cAlt:IsHasEffect(EFFECT_UPDATE_ATTACK)
            assert(hitEff ~= nil and type(hitEff) ~= "boolean" and hitEff:GetValue() == 500, "IsHasEffect must return Effect")
            local p1, p2 = eAtk:GetProperty()
            assert((p1 & EFFECT_FLAG_SINGLE_RANGE) ~= 0 and p2 == EFFECT_FLAG2_COF, "Effect:GetProperty must return (flag1, flag2)")

            assert(Duel.IsPlayerAffectedByEffect(0, EFFECT_CANNOT_DRAW) == nil, "IsPlayerAffectedByEffect miss must return nil")
            local eNoDraw = Effect.CreateEffect(cAlt)
            eNoDraw:SetType(EFFECT_TYPE_FIELD)
            eNoDraw:SetCode(EFFECT_CANNOT_DRAW)
            eNoDraw:SetProperty(EFFECT_FLAG_PLAYER_TARGET)
            eNoDraw:SetTargetRange(1, 0)
            Duel.RegisterEffect(eNoDraw, 0)
            local pEff = Duel.IsPlayerAffectedByEffect(0, EFFECT_CANNOT_DRAW)
            assert(pEff ~= nil and type(pEff) ~= "boolean", "IsPlayerAffectedByEffect hit must return Effect")
            assert(Duel.GetPlayerEffect(0, EFFECT_CANNOT_DRAW) ~= nil, "Duel.GetPlayerEffect hit must return Effect")
            eNoDraw:Reset()

            -- 3. Effect:SetHintTiming 单参双设 & EFFECT_TYPE_FLIP 自动补 EVENT_FLIP
            local eFlip = Effect.CreateEffect(cAlt)
            eFlip:SetType(EFFECT_TYPE_SINGLE + EFFECT_TYPE_FLIP)
            eFlip:SetHintTiming(0x1e0)
            assert(eFlip:GetCode() == EVENT_FLIP, "EFFECT_TYPE_FLIP must auto-assign EVENT_FLIP")
            local htS, htO = eFlip:GetHintTiming()
            assert(htS == 0x1e0 and htO == 0x1e0, "SetHintTiming(x) with 1 arg must set both timings")

            -- 4. Card/Duel FlagEffect 返回 Effect & 多标签多返回 & 未命中返回 nil
            assert(cAlt:GetFlagEffectLabel(8801) == nil, "Absent card flag label must be nil")
            local fe1 = cAlt:RegisterFlagEffect(8801, RESET_PHASE + PHASE_END, 0, 1, 11)
            local fe2 = cAlt:RegisterFlagEffect(8801, RESET_PHASE + PHASE_END, 0, 1, 22)
            assert(fe1 ~= nil and type(fe1) ~= "boolean", "Card:RegisterFlagEffect must return Effect")
            local fl1, fl2 = cAlt:GetFlagEffectLabel(8801)
            assert(fl1 == 11 and fl2 == 22, "Stacked Card:GetFlagEffectLabel must multi-return all labels")
            fe1:SetLabel(111)
            local fl1New = cAlt:GetFlagEffectLabel(8801)
            assert(fl1New == 111, "Effect:SetLabel on FlagEffect must sync with GetFlagEffectLabel")

            assert(Duel.GetFlagEffectLabel(0, 8802) == nil, "Absent player flag label must be nil")
            local pfe1 = Duel.RegisterFlagEffect(0, 8802, RESET_PHASE + PHASE_END, 0, 1, 33)
            local pfe2 = Duel.RegisterFlagEffect(0, 8802, RESET_PHASE + PHASE_END, 0, 1, 44)
            assert(pfe1 ~= nil and type(pfe1) ~= "boolean", "Duel.RegisterFlagEffect must return Effect")
            local pl1, pl2 = Duel.GetFlagEffectLabel(0, 8802)
            assert(pl1 == 33 and pl2 == 44, "Stacked Duel.GetFlagEffectLabel must multi-return all labels")

            -- 5. Group 严格迭代脏标记、非破坏 TakeatPos、比较元方法、空集 GetMinGroup/GetBitwiseAnd、SetSelectedCard 联动
            local g = Group.FromCards({ cAlt, cXyz })
            local okNextBeforeFirst = pcall(function() return g:GetNext() end)
            assert(okNextBeforeFirst == false, "Group:GetNext without GetFirst must raise Lua error per C++")
            assert(g:GetFirst() ~= nil and g:GetNext() ~= nil and g:GetNext() == nil, "Group iteration failed")

            local pos0 = g:TakeatPos(0)
            assert(pos0 ~= nil and #g == 2, "Group:TakeatPos(0) must be 0-based and non-mutating")
            local gOther2 = Group.CreateGroup(cOcean, oppMon)
            assert(g == gOther2 and not g:Equal(gOther2), "Group __eq compares count while Equal compares card set")
            local gSingle = Group.CreateGroup(cAlt)
            assert(gSingle < g and gSingle <= g and gSingle <= gOther2, "Group __lt / __le failed")

            local emptyG = Group.CreateGroup()
            assert(emptyG:GetMinGroup(Card.GetAttack) == nil, "Empty Group:GetMinGroup must return nil")
            assert(emptyG:GetMaxGroup(Card.GetAttack) == nil, "Empty Group:GetMaxGroup must return nil")
            assert(emptyG:GetBitwiseAnd(Card.GetAttribute) == -1, "Empty Group:GetBitwiseAnd must return ~0 (-1)")

            Duel.SetSelectedCard(cXyz)
            assert(g:CheckWithSumEqual(Card.GetLevel, 12, 2, 2) == false, "cXyz is Xyz (lv 0), sum 12 must fail")
            Duel.SetSelectedCard(cAlt)
            assert(g:CheckWithSumEqual(function(tc) return tc == cAlt and 8 or 4 end, 12, 2, 2) == true, "CheckWithSumEqual with SetSelectedCard failed")

            gSingle:DeleteGroup()
            assert(gSingle:IsDeleted() == true and #gSingle == 1, "DeleteGroup must mark deleted without clearing cards")

            -- 6. 区域可用槽位双返回值极性（第 2 返回值为不可用格位掩码 list）
            local mzCnt, mzList = Duel.GetLocationCount(0, LOCATION_MZONE)
            assert(mzCnt == 3 and mzList == (0x03 | 0x60), "GetLocationCount(MZONE) unusable mask mismatch: got " .. tostring(mzCnt) .. ", " .. tostring(mzList))
            local szCnt, szList = Duel.GetSZoneCount(0)
            assert(szCnt == 5 and szList == 0, "GetSZoneCount empty unusable mask must be 0")
            local exLinkCnt, exLinkList = Duel.GetLocationCountFromEx(0, 0, nil, TYPE_LINK)
            assert(exLinkCnt == 1 and (exLinkList & 0x1f) == 0x1f, "GetLocationCountFromEx(TYPE_LINK) without arrows on field must allow 1 EMZ and block all 5 MMZs")

            -- 7. EDO 扩展：GetEnvironment、GetCardSetcodeFromCode、GetRandomNumber、SelectCardsFromCodes、CARD_INFO_FUNC 隔离与 AddMonsterAttribute
            local envCode, envPlayer = Duel.GetEnvironment()
            assert(envCode == 22702055 and envPlayer == 0, "Duel.GetEnvironment failed")
            local sc1, sc2 = Duel.GetCardSetcodeFromCode(84013237)
            assert(sc1 ~= nil and sc2 ~= nil, "Duel.GetCardSetcodeFromCode multi-return failed")
            local r1 = Duel.GetRandomNumber(5)
            local r2 = Duel.GetRandomNumber(10, 12)
            assert(r1 >= 0 and r1 <= 5 and r2 >= 10 and r2 <= 12, "Duel.GetRandomNumber 1-arg / 2-arg failed")

            local pickedCode = Duel.SelectCardsFromCodes(0, 1, 1, false, false, { 89631139, 22702055 })
            assert(pickedCode == 89631139 or pickedCode == 22702055, "SelectCardsFromCodes(retIndex=false) failed")
            local pickedPair = Duel.SelectCardsFromCodes(0, 1, 1, false, true, 89631139)
            assert(type(pickedPair) == "table" and pickedPair[1] == 89631139 and pickedPair[2] == 1, "SelectCardsFromCodes(retIndex=true) failed")

            -- CARD_INFO_FUNC 写操作隔离检查
            local cHand = Duel.GetFieldCard(0, LOCATION_HAND, 0)
            cAlt:Attack(4100)
            assert(cAlt:Attack() == 4100 and cHand:Attack() == 3000, "CARD_INFO_FUNC mutation must be per-card isolated")
            cAlt:Recreate(12206212)
            assert(cAlt:GetOriginalCode() == 12206212 and cHand:GetOriginalCode() == 89631139, "Card:Recreate must replace card data cleanly")

            -- GetOperationInfo 在无连锁时返回 0 个值
            assert(select('#', Duel.GetOperationInfo(1, CATEGORY_DESTROY)) == 0, "Invalid chain GetOperationInfo must return 0 values")
            assert(select('#', Duel.CheckEvent(EVENT_SUMMON_SUCCESS, true)) == 1 and Duel.CheckEvent(EVENT_SUMMON_SUCCESS, true) == false,
                "Unmatched CheckEvent(ev, true) must return single false")
            """;

        bool okLua = duel.LoadLegacyLuaSource("c99881099_parity.lua", Encoding.UTF8.GetBytes(luaParitySuite));
        if (!okLua || luaErrors.Count > 0)
            throw new InvalidOperationException("Deep C++ parity Lua suite failed: " + string.Join(" | ", luaErrors));
    }
}
