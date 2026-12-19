using System.Buffers.Binary;
using Xunit;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Scripts;
using YGOProSharp.Engines.Managed;
using YGOProSharp.Engines.Managed.State;
using YGOProSharp.Engines.Native;
using YGOProSharp.Protocol.Prompts;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Engines.Managed.Tests;

/// <summary>
/// 小鲸鱼 M3 二次攻防复验新发现缺陷回归测试（M3R-F1 / M3R-F3）：
/// 1. 阻断 string.gsub / string.format / string.find / string.pack / table.concat 单次 C 调用内存放大与 ReDoS；
/// 2. 校验 CL2 连锁结算弹出后，CL1 Operation 期间 GetCurrentChain() / GetReadyChain() 与原生三核严格一致。
/// </summary>
public sealed class M3ReauditHardeningRegressionTests
{
    [Fact]
    public void M3R_F1_StringGsubFormatPackAndTableConcat_BlockSingleCallMemoryAmplification()
    {
        const string MemoryBombProbeLua = """
            local s, id = GetID()
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_IGNITION)
                e1:SetRange(LOCATION_HAND)
                e1:SetOperation(function(e, tp)
                    assert(string.pack == nil and string.unpack == nil and string.packsize == nil)

                    -- 小鲸鱼 PoC: string.rep(65536) + string.gsub 单次 C 调用 4GiB 放大
                    local s64k = string.rep("a", 65536)
                    local ok1 = pcall(string.gsub, s64k, "a", string.rep("b", 65536))
                    assert(not ok1, "string.gsub 4GiB bomb must be blocked")

                    -- 较小输入但乘积超 64 KiB 同样被拦截
                    local s2k = string.rep("a", 2000)
                    local ok2 = pcall(string.gsub, s2k, "a", string.rep("b", 200))
                    assert(not ok2, "string.gsub amplification above 64KiB must be blocked")

                    -- M4-F1: string.format 动态 '*' 宽度、超大精度与多参数拼接拦截
                    local ok3 = pcall(string.format, "%9999999s", "x")
                    assert(not ok3, "string.format width bomb must be blocked")
                    local ok3b = pcall(string.format, "%*d", 2000000000, 0)
                    assert(not ok3b, "string.format '*' dynamic width must be blocked")
                    local ok3c = pcall(string.format, "%.9999999f", 1.5)
                    assert(not ok3c, "string.format huge precision must be blocked")
                    local ok3d = pcall(string.format, "%s%s", s64k, s64k)
                    assert(not ok3d, "string.format multi-arg amplification must be blocked")

                    -- M4-F2: string.gsub 函数与表替换放大拦截（256 MiB PoC）
                    local s4k = string.rep("a", 4096)
                    local okFnGsub = pcall(string.gsub, s4k, ".", function() return string.rep("b", 4096) end)
                    assert(not okFnGsub, "string.gsub function replacement bomb must be blocked")
                    local okTblGsub = pcall(string.gsub, s4k, ".", { a = string.rep("b", 4096) })
                    assert(not okTblGsub, "string.gsub table replacement bomb must be blocked")

                    local ok4 = pcall(string.find, "aaaaaaaaaaaaaaaaaaaaab", "a?a?a?a?a?a?a?a?a?a?a?c")
                    assert(not ok4, "pattern quantifier ReDoS must be blocked")

                    -- table.concat 放大拦截
                    local parts = {}
                    local chunk = string.rep("z", 4096)
                    for i = 1, 20 do parts[i] = chunk end
                    local ok5 = pcall(table.concat, parts)
                    assert(not ok5, "table.concat above 64KiB must be blocked")

                    Duel.Damage(1 - tp, 250, REASON_EFFECT)
                end)
                c:RegisterEffect(e1)
            end
            """;

        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91007200, Type = 0x21, Level = 4, Attack = 1000, Defense = 1000, Name = "Memory Bomb Probe" },
        ]);
        var scripts = new CompositeScriptProvider(new Dictionary<string, string> { ["c91007200.lua"] = MemoryBombProbeLua });

        using var engine = new ManagedDuelEngine(
            new DuelEngineOptions { Seed = Xoshiro256Seed.FromSingleSeed(7200UL), StartHand = 2 },
            catalog,
            scripts,
            DuelWireFormat.ModernTlv);

        for (byte side = 0; side < 2; side++)
            for (byte i = 0; i < 6; i++)
                engine.AddCard(91007200, side, side, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);

        engine.StartDuel();
        bool activated = false;
        int dealt = 0;
        for (int step = 0; step < 24 && dealt == 0; step++)
        {
            DuelStepResult res = engine.Process();
            Assert.NotEqual(DuelStepStatus.Faulted, res.Status);
            IReadOnlyList<DecodedDuelMessage> frames = ModernTlvFrameReader.ParseAll(res.RawMessages);
            foreach (DecodedDuelMessage f in frames)
            {
                if (f.Id == DuelMessageId.Damage && f.Body.Length >= 5)
                    dealt += BinaryPrimitives.ReadInt32LittleEndian(f.Body.Span.Slice(1, 4));
            }

            if (res.Status == DuelStepStatus.AwaitingPrompt && frames[^1].Id == DuelMessageId.SelectIdleCmd && !activated)
            {
                activated = true;
                engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 5, index: 0));
            }
        }

        Assert.Equal(250, dealt);
    }

    [Fact]
    public void M3R_F3_MultiChainCl2Resolution_DecrementsCurrentAndReadyChainBeforeCl1Operation_MatchingNativeCores()
    {
        const string Cl1Lua = """
            c91007201 = c91007201 or {}
            local s = GetID and select(1, GetID()) or c91007201
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(0x0040) -- EFFECT_TYPE_IGNITION
                e1:SetRange(0x02)  -- LOCATION_HAND
                e1:SetOperation(function(e, tp)
                    assert(Duel.GetCurrentChain() == 1, "CL1 Operation must see GetCurrentChain() == 1 after CL2 pops")
                    if Duel.GetReadyChain then
                        assert(Duel.GetReadyChain() == 1, "CL1 Operation must see GetReadyChain() == 1")
                    end
                    Duel.Damage(1 - tp, 400, 0x40)
                end)
                c:RegisterEffect(e1)
            end
            """;

        const string Cl2QuickLua = """
            c91007202 = c91007202 or {}
            local s = GetID and select(1, GetID()) or c91007202
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(0x0100) -- EFFECT_TYPE_QUICK_O
                e1:SetCode(1002)   -- EVENT_FREE_CHAIN
                e1:SetRange(0x02)  -- LOCATION_HAND
                e1:SetCondition(function(e, tp) return Duel.GetCurrentChain() == 1 end)
                e1:SetCost(function(e, tp, eg, ep, ev, re, r, rp, chk)
                    if chk == 0 then return true end
                    assert(Duel.GetCurrentChain() == 2, "CL2 Cost must see GetCurrentChain() == 2")
                    if Duel.GetReadyChain then
                        assert(Duel.GetReadyChain() == 1, "CL2 Cost must see GetReadyChain() == 1")
                    end
                end)
                e1:SetOperation(function(e, tp)
                    assert(Duel.GetCurrentChain() == 2, "CL2 Operation must see GetCurrentChain() == 2")
                    Duel.Damage(1 - tp, 300, 0x40)
                end)
                c:RegisterEffect(e1)
            end
            """;

        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91007201, Type = 0x21, Level = 4, Attack = 1000, Defense = 1000, Name = "CL1 Probe" },
            new CardDefinition { Code = 91007202, Type = 0x21, Level = 4, Attack = 1000, Defense = 1000, Name = "CL2 Quick Probe" },
        ]);
        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = string.Empty,
            ["utility.lua"] = string.Empty,
            ["procedure.lua"] = string.Empty,
            ["c91007201.lua"] = Cl1Lua,
            ["c91007202.lua"] = Cl2QuickLua,
        });

        IDuelEngineFactory[] factories =
        [
            .. NativeDuelEngineCatalog.CreateFactories(),
            new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv),
        ];

        foreach (IDuelEngineFactory factory in factories)
        {
            using IDuelEngine engine = factory.Create(
                new DuelEngineOptions { CoreKind = factory.CoreKind, Seed = Xoshiro256Seed.FromSingleSeed(7201UL), StartHand = 3 },
                catalog,
                scripts);

            for (byte i = 0; i < 6; i++)
            {
                engine.AddCard(91007201, 0, 0, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
                engine.AddCard(91007202, 1, 1, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
            }

            engine.StartDuel();
            int team0Damaged = 0;
            int team1Damaged = 0;
            bool cl1Activated = false;
            bool cl2Chained = false;

            for (int step = 0; step < 48 && (team0Damaged == 0 || team1Damaged == 0); step++)
            {
                DuelStepResult res = engine.Process();
                Assert.NotEqual(DuelStepStatus.Faulted, res.Status);
                IReadOnlyList<DecodedDuelMessage> frames = engine.WireFormat == DuelWireFormat.Classic
                    ? ClassicMessageReader.ParseAll(res.RawMessages)
                    : ModernTlvFrameReader.ParseAll(res.RawMessages);

                foreach (DecodedDuelMessage f in frames)
                {
                    if (f.Id == DuelMessageId.Damage && f.Body.Length >= 5)
                    {
                        byte target = f.Body.Span[0];
                        int amt = BinaryPrimitives.ReadInt32LittleEndian(f.Body.Span.Slice(1, 4));
                        if (target == 0) team0Damaged += amt; else team1Damaged += amt;
                    }
                }

                if (res.Status != DuelStepStatus.AwaitingPrompt || frames.Count == 0) continue;
                DecodedDuelMessage last = frames[^1];
                if (last.Id == DuelMessageId.SelectIdleCmd && !cl1Activated)
                {
                    cl1Activated = true;
                    engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 5, index: 0));
                }
                else if (last.Id == DuelMessageId.SelectChain)
                {
                    var chain = (ChainPrompt)DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat);
                    if (!cl2Chained && chain.WaitingTeamSide == 1 && chain.Options.Count > 0)
                    {
                        cl2Chained = true;
                        engine.SetResponse(ChainPrompt.BuildSelectResponse(0));
                    }
                    else
                    {
                        engine.SetResponse(ChainPrompt.BuildCancelResponse());
                    }
                }
            }

            Assert.Equal(300, team0Damaged);
            Assert.Equal(400, team1Damaged);
        }
    }
}
