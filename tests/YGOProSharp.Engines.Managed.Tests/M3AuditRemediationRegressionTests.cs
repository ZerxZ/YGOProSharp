using System.Buffers.Binary;
using System.Diagnostics;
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
/// 小鲸鱼 M3 只读审计缺陷独立复现与回归验证套件（M3-F1 ~ M3-F8）。
/// </summary>
public sealed class M3AuditRemediationRegressionTests
{
    [Theory]
    [InlineData("pcall_loop", """
        local s, id = GetID()
        function s.initial_effect(c)
            assert(coroutine == nil, "coroutine global must be stripped")
            local e1 = Effect.CreateEffect(c)
            e1:SetType(EFFECT_TYPE_IGNITION)
            e1:SetRange(LOCATION_HAND)
            e1:SetOperation(function(e, tp)
                while true do
                    pcall(function() while true do end end)
                end
            end)
            c:RegisterEffect(e1)
        end
        """)]
    [InlineData("xpcall_loop", """
        local s, id = GetID()
        function s.initial_effect(c)
            local e1 = Effect.CreateEffect(c)
            e1:SetType(EFFECT_TYPE_IGNITION)
            e1:SetRange(LOCATION_HAND)
            e1:SetOperation(function(e, tp)
                while true do
                    xpcall(function() while true do end end, function() while true do end end)
                end
            end)
            c:RegisterEffect(e1)
        end
        """)]
    [InlineData("initial_effect_pcall_loop", """
        local s, id = GetID()
        function s.initial_effect(c)
            while true do
                pcall(function() while true do end end)
            end
        end
        """)]
    public void M3_F1_PcallAndXpcallCannotSwallowSandboxBudgetError(string _, string probeLua)
    {
        var sw = Stopwatch.StartNew();
        DuelStepResult result = RunHandIgnitionProbe(probeLua);
        sw.Stop();

        Assert.Equal(DuelStepStatus.Faulted, result.Status);
        Assert.Contains("budget exceeded", result.FaultDiagnostic, StringComparison.OrdinalIgnoreCase);
        Assert.True(sw.ElapsedMilliseconds < 2000, $"Sandbox fuse took too long: {sw.ElapsedMilliseconds}ms");
    }

    [Fact]
    public void M3_F2_GetCurrentChainIs1AndGetReadyChainIs0DuringCostAndTarget_MatchingNativeCores()
    {
        // 在 Cost 与 Target 期间：Duel.GetCurrentChain() 必须 == 1（含建链中），Duel.GetReadyChain() / GetCurrentChain(true) 必须 == 0
        const string ChainCountProbeLua = """
            c91007002 = c91007002 or {}
            local s = GetID and select(1, GetID()) or c91007002
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(0x0040) -- EFFECT_TYPE_IGNITION
                e1:SetRange(0x02)  -- LOCATION_HAND
                e1:SetCost(function(e, tp, eg, ep, ev, re, r, rp, chk)
                    if chk == 0 then return true end
                    assert(Duel.GetCurrentChain() == 1, "GetCurrentChain must be 1 during Cost")
                    if Duel.GetReadyChain then
                        assert(Duel.GetReadyChain() == 0, "GetReadyChain must be 0 during Cost")
                    end
                end)
                e1:SetTarget(function(e, tp, eg, ep, ev, re, r, rp, chk)
                    if chk == 0 then return true end
                    assert(Duel.GetCurrentChain() == 1, "GetCurrentChain must be 1 during Target")
                    if Duel.GetReadyChain then
                        assert(Duel.GetReadyChain() == 0, "GetReadyChain must be 0 during Target")
                    end
                end)
                e1:SetOperation(function(e, tp)
                    assert(Duel.GetCurrentChain() == 1, "GetCurrentChain must be 1 during Operation")
                    Duel.Damage(1 - tp, 700, 0x40)
                end)
                c:RegisterEffect(e1)
            end
            """;

        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91007002, Type = 0x21, Level = 4, Attack = 1000, Defense = 1000, Name = "Chain Count Probe" },
        ]);
        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = string.Empty,
            ["utility.lua"] = string.Empty,
            ["procedure.lua"] = string.Empty,
            ["c91007002.lua"] = ChainCountProbeLua,
        });

        IDuelEngineFactory[] factories =
        [
            .. NativeDuelEngineCatalog.CreateFactories(),
            new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv),
        ];

        foreach (IDuelEngineFactory factory in factories)
        {
            using IDuelEngine engine = factory.Create(
                new DuelEngineOptions { CoreKind = factory.CoreKind, Seed = Xoshiro256Seed.FromSingleSeed(7002UL), StartHand = 3 },
                catalog,
                scripts);

            for (byte side = 0; side < 2; side++)
                for (byte i = 0; i < 6; i++)
                    engine.AddCard(91007002, side, side, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);

            engine.StartDuel();
            int dealt = 0;
            bool activated = false;
            for (int step = 0; step < 32 && dealt == 0; step++)
            {
                DuelStepResult res = engine.Process();
                Assert.NotEqual(DuelStepStatus.Faulted, res.Status);
                IReadOnlyList<DecodedDuelMessage> frames = engine.WireFormat == DuelWireFormat.Classic
                    ? ClassicMessageReader.ParseAll(res.RawMessages)
                    : ModernTlvFrameReader.ParseAll(res.RawMessages);
                foreach (DecodedDuelMessage f in frames)
                {
                    if (f.Id == DuelMessageId.Damage && f.Body.Length >= 5)
                        dealt += BinaryPrimitives.ReadInt32LittleEndian(f.Body.Span.Slice(1, 4));
                }

                if (res.Status != DuelStepStatus.AwaitingPrompt || frames.Count == 0) continue;
                if (frames[^1].Id == DuelMessageId.SelectChain) engine.SetResponse(ChainPrompt.BuildCancelResponse());
                else if (frames[^1].Id == DuelMessageId.SelectIdleCmd && !activated)
                {
                    activated = true;
                    engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 5, index: 0));
                }
            }

            Assert.Equal(700, dealt);
        }
    }

    [Fact]
    public void M3_F3_InternalBridgeFunctionsAreHiddenFromGlobalEnvironment()
    {
        const string BridgeLeakProbeLua = """
            local s, id = GetID()
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_IGNITION)
                e1:SetRange(LOCATION_HAND)
                e1:SetOperation(function(e, tp)
                    assert(_G["__ego_b_skill_energy"] == nil, "__ego_b_skill_energy must not exist on _G")
                    assert(_G["__ego_b_duel_damage"] == nil, "__ego_b_duel_damage must not exist on _G")
                    assert(EgoSkill.AddEnergy == nil, "EgoSkill.AddEnergy must not be directly callable by user scripts")
                    Duel.Damage(1 - tp, 300, REASON_EFFECT)
                end)
                c:RegisterEffect(e1)
            end
            """;

        DuelStepResult result = RunHandIgnitionProbe(BridgeLeakProbeLua);
        Assert.NotEqual(DuelStepStatus.Faulted, result.Status);
    }

    [Fact]
    public void M3_F5_And_M3_F6_QueryIsHiddenHonorsRequestedFlags_AndTagSeatMapsByTeamHalves()
    {
        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91007005, Type = 0x11, Level = 4, Attack = 1600, Defense = 1200, Name = "Query Probe" },
        ]);
        var scripts = new CompositeScriptProvider(new Dictionary<string, string>());

        using var engine = new ManagedDuelEngine(
            new DuelEngineOptions { Seed = Xoshiro256Seed.FromSingleSeed(7005UL), StartHand = 1, IsTagDuel = true },
            catalog,
            scripts,
            DuelWireFormat.ModernTlv);

        // M3-F6: 2v2 Tag seats {0, 1} belong to Team 0, seats {2, 3} belong to Team 1 (NOT owner & 1!)
        engine.AddCard(91007005, owner: 1, player: 1, OcgConstants.LocationMonsterZone, 0, OcgConstants.PosFaceUpAttack);
        engine.AddCard(91007005, owner: 2, player: 2, OcgConstants.LocationMonsterZone, 0, OcgConstants.PosFaceUpAttack);
        Assert.NotNull(engine.State.Players[0].MonsterZones[0]);
        Assert.NotNull(engine.State.Players[1].MonsterZones[0]);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            engine.AddCard(91007005, owner: 4, player: 0, OcgConstants.LocationDeck, 0, OcgConstants.PosFaceDownDefense));

        // 1v1 rejects seats >= 2 instead of silently masking with & 1
        using var duel1v1 = new ManagedDuelEngine(
            new DuelEngineOptions { Seed = Xoshiro256Seed.FromSingleSeed(7006UL), StartHand = 0, IsTagDuel = false },
            catalog,
            scripts,
            DuelWireFormat.ModernTlv);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            duel1v1.AddCard(91007005, owner: 2, player: 2, OcgConstants.LocationDeck, 0, OcgConstants.PosFaceDownDefense));

        // M3-F5: QueryCard requesting ONLY QueryCode must NOT emit QUERY_IS_HIDDEN chunk
        ReadOnlyMemory<byte> query = engine.QueryCard(0, OcgConstants.LocationMonsterZone, 0, OcgConstants.QueryCode);
        Assert.False(ContainsModernTlvFlag(query.Span, OcgConstants.QueryIsHidden));

        // Requesting QueryIsHidden explicitly DOES include QUERY_IS_HIDDEN chunk
        ReadOnlyMemory<byte> queryWithHidden = engine.QueryCard(0, OcgConstants.LocationMonsterZone, 0, OcgConstants.QueryCode | OcgConstants.QueryIsHidden);
        Assert.True(ContainsModernTlvFlag(queryWithHidden.Span, OcgConstants.QueryIsHidden));
    }

    [Fact]
    public void M3_F8_Xoshiro256ShuffleAndDrawOrder_MatchesNativeEdoAndKcgBitForBit()
    {
        // 15 张互不相同的异构卡组，调用 Duel.ShuffleDeck(0) 后抽 5 张，校验 EDO / KCG / Managed 抽到的 5 张卡密序列位级完全一致！
        const string ShuffleAndDrawSpellLua = """
            c91007099 = c91007099 or {}
            local s = GetID and select(1, GetID()) or c91007099
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(0x0010) -- EFFECT_TYPE_ACTIVATE
                e1:SetCode(1002)   -- EVENT_FREE_CHAIN
                e1:SetOperation(function(e, tp)
                    Duel.ShuffleDeck(tp)
                    Duel.Draw(tp, 5, 0x40)
                end)
                c:RegisterEffect(e1)
            end
            """;

        var cards = new List<CardDefinition>
        {
            new() { Code = 91007099, Type = 0x2, Name = "Shuffle Parity Spell" },
        };
        for (uint code = 91007101; code <= 91007115; code++)
        {
            cards.Add(new CardDefinition { Code = code, Type = 0x11, Level = 4, Attack = 1500, Defense = 1000, Name = $"Unique #{code}" });
        }

        var catalog = new CardCatalogSnapshot(cards);
        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = string.Empty,
            ["utility.lua"] = string.Empty,
            ["procedure.lua"] = string.Empty,
            ["c91007099.lua"] = ShuffleAndDrawSpellLua,
        });

        Xoshiro256Seed sharedSeed = new(0x1122334455667788UL, 0x99AABBCCDDEEFF01UL, 0x13579BDF2468ACE0UL, 0xFEDCBA9876543210UL);
        IDuelEngineFactory[] factories =
        [
            .. NativeDuelEngineCatalog.CreateFactories().Where(f => f.CoreKind is DuelCoreKind.Edo or DuelCoreKind.Kcg),
            new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv),
        ];

        var drawnByCore = new List<(DuelCoreKind Core, uint[] DrawnCodes)>();
        foreach (IDuelEngineFactory factory in factories)
        {
            using IDuelEngine engine = factory.Create(
                new DuelEngineOptions { CoreKind = factory.CoreKind, Seed = sharedSeed, StartHand = 0, DrawCount = 0 },
                catalog,
                scripts);

            for (byte i = 0; i < 15; i++)
            {
                engine.AddCard(91007101u + i, 0, 0, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
                engine.AddCard(91007101u + i, 1, 1, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
            }

            engine.AddCard(91007099, 0, 0, OcgConstants.LocationHand, 0, OcgConstants.PosFaceDown);
            engine.StartDuel();

            uint[]? drawn = null;
            bool activated = false;
            for (int step = 0; step < 32 && drawn is null; step++)
            {
                DuelStepResult res = engine.Process();
                Assert.NotEqual(DuelStepStatus.Faulted, res.Status);
                IReadOnlyList<DecodedDuelMessage> frames = ModernTlvFrameReader.ParseAll(res.RawMessages);
                foreach (DecodedDuelMessage f in frames)
                {
                    if (f.Id == DuelMessageId.Draw && f.Body.Length >= 5)
                    {
                        int count = BinaryPrimitives.ReadInt32LittleEndian(f.Body.Span.Slice(1, 4));
                        if (count == 5)
                        {
                            drawn = new uint[5];
                            for (int k = 0; k < 5; k++)
                                drawn[k] = BinaryPrimitives.ReadUInt32LittleEndian(f.Body.Span.Slice(5 + k * 8, 4));
                        }
                    }
                }

                if (res.Status != DuelStepStatus.AwaitingPrompt || frames.Count == 0) continue;
                DecodedDuelMessage last = frames[^1];
                if (last.Id == DuelMessageId.SelectIdleCmd && !activated)
                {
                    activated = true;
                    engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 5, index: 0));
                }
                else if (last.Id == DuelMessageId.SelectPlace)
                {
                    var place = Assert.IsType<PlacePrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, DuelWireFormat.ModernTlv));
                    engine.SetResponse(PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, OcgConstants.LocationSpellZone, 0));
                }
                else if (last.Id == DuelMessageId.SelectChain)
                {
                    engine.SetResponse(ChainPrompt.BuildCancelResponse());
                }
            }

            Assert.NotNull(drawn);
            drawnByCore.Add((factory.CoreKind, drawn!));
        }

        uint[] edoSequence = drawnByCore[0].DrawnCodes;
        Assert.Equal(edoSequence, drawnByCore[1].DrawnCodes); // EDO == KCG
        Assert.Equal(edoSequence, drawnByCore[2].DrawnCodes); // EDO == EgoManaged (位级洗牌完全一致!)
    }

    private static DuelStepResult RunHandIgnitionProbe(string cardLua)
    {
        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91007001, Type = 0x21, Level = 4, Attack = 1000, Defense = 1000, Name = "Probe" },
        ]);
        var scripts = new CompositeScriptProvider(new Dictionary<string, string> { ["c91007001.lua"] = cardLua });

        using var engine = new ManagedDuelEngine(
            new DuelEngineOptions { Seed = Xoshiro256Seed.FromSingleSeed(7001UL), StartHand = 2 },
            catalog,
            scripts,
            DuelWireFormat.ModernTlv,
            scriptTimeoutMilliseconds: 300);

        for (byte side = 0; side < 2; side++)
            for (byte i = 0; i < 6; i++)
                engine.AddCard(91007001, side, side, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);

        engine.StartDuel();
        bool activated = false;
        for (int step = 0; step < 16; step++)
        {
            DuelStepResult res = engine.Process();
            if (res.Status is DuelStepStatus.Faulted or DuelStepStatus.Completed) return res;
            if (res.Status == DuelStepStatus.AwaitingPrompt && res.PendingPromptType == (byte)DuelMessageId.SelectIdleCmd)
            {
                if (!activated)
                {
                    activated = true;
                    engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 5, index: 0));
                }
                else
                {
                    return res;
                }
            }
        }

        return new DuelStepResult(DuelStepStatus.Continuing, ReadOnlyMemory<byte>.Empty);
    }

    private static bool ContainsModernTlvFlag(ReadOnlySpan<byte> tlvChunks, uint targetFlag)
    {
        int offset = 0;
        while (offset + 6 <= tlvChunks.Length)
        {
            ushort size = BinaryPrimitives.ReadUInt16LittleEndian(tlvChunks.Slice(offset, 2));
            if (size < 4 || offset + 2 + size > tlvChunks.Length) break;
            uint flag = BinaryPrimitives.ReadUInt32LittleEndian(tlvChunks.Slice(offset + 2, 4));
            if (flag == targetFlag) return true;
            offset += 2 + size;
        }

        return false;
    }
}
