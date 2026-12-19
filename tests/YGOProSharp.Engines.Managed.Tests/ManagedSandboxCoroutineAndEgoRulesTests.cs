using System.Buffers.Binary;
using System.Diagnostics;
using Xunit;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Scripts;
using YGOProSharp.Engines.Managed;
using YGOProSharp.Engines.Managed.State;
using YGOProSharp.Protocol.FogOfWar;
using YGOProSharp.Protocol.Prompts;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Engines.Managed.Tests;

/// <summary>
/// 托管微内核（ego）专属规则校验：入链 GetCurrentChain vs GetReadyChain、对象关联失效、
/// Ego 技能钩子 charge 仅非无效结算记账、超量叠放与 Query.Code/Alias 分离、以及 NLua 5.4 沙箱熔断。
/// </summary>
public sealed class ManagedSandboxCoroutineAndEgoRulesTests
{
    [Fact]
    public void ManagedChainAndEgoHook_EnforceReadyVsCurrentChain_TargetRelation_AndNegateSuppressesChargeHook()
    {
        // Card #91005001: Ignition paying 500 LP, verifying GetCurrentChain()==1 & GetReadyChain()==0 during Cost (matching ocgcore),
        // selecting ally target, boosting +600 only if IsRelateToEffect(e), with Ego post-resolve hook "charge"
        const string ChargeMonsterLua = """
            local s, id, o = GetID()
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_IGNITION)
                e1:SetRange(LOCATION_MZONE)
                e1:SetEgoHook("charge")
                e1:SetCost(function(e, tp, eg, ep, ev, re, r, rp, chk)
                    if chk == 0 then return Duel.CheckLPCost(tp, 500) end
                    assert(Duel.GetCurrentChain() == 1, "GetCurrentChain must be 1 during Cost")
                    assert(Duel.GetReadyChain() == 0, "GetReadyChain must be 0 during Cost")
                    assert(Duel.GetCurrentChain(true) == 0, "GetCurrentChain(true) must be 0 during Cost")
                    assert(EgoSkill.GetEnergy(tp) == 0, "SkillEnergy must be 0 before resolution")
                    Duel.PayLPCost(tp, 500)
                end)
                e1:SetTarget(function(e, tp, eg, ep, ev, re, r, rp, chk)
                    if chk == 0 then return Duel.IsExistingTarget(Card.IsFaceup, tp, LOCATION_MZONE, 0, 1, nil) end
                    Duel.SelectTarget(tp, Card.IsFaceup, tp, LOCATION_MZONE, 0, 1, 1, nil)
                end)
                e1:SetOperation(function(e, tp, eg, ep, ev, re, r, rp)
                    local tc = Duel.GetFirstTarget()
                    if tc and tc:IsRelateToEffect(e) then
                        local e2 = Effect.CreateEffect(e:GetHandler())
                        e2:SetType(EFFECT_TYPE_SINGLE)
                        e2:SetCode(EFFECT_UPDATE_ATTACK)
                        e2:SetValue(600)
                        e2:SetReset(RESET_EVENT + RESETS_STANDARD + RESET_PHASE + PHASE_END)
                        tc:RegisterEffect(e2)
                    end
                end)
                c:RegisterEffect(e1)
            end
            """;

        // Card #91005002: Opponent Quick Effect in Hand that chains and negates Chain Link 1 + destroys target
        const string NegateQuickLua = """
            local s, id, o = GetID()
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_QUICK_O)
                e1:SetRange(LOCATION_HAND)
                e1:SetCondition(function(e, tp) return Duel.GetCurrentChain() >= 1 end)
                e1:SetOperation(function(e, tp)
                    Duel.NegateActivation(1)
                end)
                c:RegisterEffect(e1)
            end
            """;

        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91005001, Type = 0x21, Attribute = 0x10, Race = 0x2UL, Level = 4, Attack = 1500, Defense = 1000, Name = "Ego Charger" },
            new CardDefinition { Code = 91005002, Type = 0x21, Attribute = 0x20, Race = 0x2UL, Level = 4, Attack = 1000, Defense = 1000, Name = "Hand Negator" },
        ]);

        // Case A: Unnegated resolution -> SkillEnergy becomes 1 and ATK rises to 2100
        using (var unnegated = CreateTwoCardDuel(catalog, ChargeMonsterLua, NegateQuickLua, giveOpponentNegator: false))
        {
            RunSummonAndActivate(unnegated, negateChain: false);
            Assert.Equal(1, unnegated.State.Players[0].SkillEnergy);
            Assert.Equal(3500, unnegated.State.Players[0].LifePoints);
            Assert.Equal(2100, unnegated.State.Players[0].MonsterZones[0]!.CurrentAttack);
        }

        // Case B: Opponent chains Hand Negator -> Chain Link 1 negated -> paid 500 LP NOT refunded, SkillEnergy stays 0, ATK stays 1500!
        using (var negated = CreateTwoCardDuel(catalog, ChargeMonsterLua, NegateQuickLua, giveOpponentNegator: true))
        {
            RunSummonAndActivate(negated, negateChain: true);
            Assert.Equal(0, negated.State.Players[0].SkillEnergy);
            Assert.Equal(3500, negated.State.Players[0].LifePoints);
            Assert.Equal(1500, negated.State.Players[0].MonsterZones[0]!.CurrentAttack);
        }
    }

    [Fact]
    public void ManagedQueryAndOverlay_KeepPrintedCodeSeparateFromChangedAliasAndSanitizeUnderFogOfWar()
    {
        const string RenameAndOverlayLua = """
            local s, id = GetID()
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_SINGLE)
                e1:SetCode(EFFECT_CHANGE_CODE)
                e1:SetRange(LOCATION_MZONE)
                e1:SetValue(89631139)
                c:RegisterEffect(e1)

                local e2 = Effect.CreateEffect(c)
                e2:SetType(EFFECT_TYPE_IGNITION)
                e2:SetRange(LOCATION_MZONE)
                e2:SetOperation(function(e, tp)
                    local hand = Duel.GetFieldGroup(tp, LOCATION_HAND, 0)
                    local first = hand:GetFirst()
                    if first then
                        Duel.Overlay(e:GetHandler(), first)
                    end
                end)
                c:RegisterEffect(e2)
            end
            """;

        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91005010, Type = 0x21, Attribute = 0x10, Race = 0x2000UL, Level = 4, Attack = 1600, Defense = 1200, Name = "Alias Shifter" },
        ]);
        var scripts = new CompositeScriptProvider(new Dictionary<string, string> { ["c91005010.lua"] = RenameAndOverlayLua });

        using var engine = new ManagedDuelEngine(
            new DuelEngineOptions { Seed = Xoshiro256Seed.FromSingleSeed(1234UL), StartHand = 3 },
            catalog,
            scripts,
            DuelWireFormat.ModernTlv);

        for (byte side = 0; side < 2; side++)
        {
            for (byte i = 0; i < 10; i++)
            {
                engine.AddCard(91005010, side, side, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
            }
        }

        engine.StartDuel();
        RunSummonAndActivate(engine, negateChain: false);

        // 1. Overlay material attached to host monster (StartHand 3 - 1 summoned - 1 overlayed = 1 left in hand)
        ManagedCardInstance host = engine.State.Players[0].MonsterZones[0]!;
        Assert.Single(host.OverlayMaterials);
        Assert.Single(engine.State.Players[0].Hand);

        // 2. Query.Code == printed 91005010 while Query.Alias == active renamed 89631139
        ReadOnlyMemory<byte> rawQuery = engine.QueryCard(0, OcgConstants.LocationMonsterZone, 0, OcgConstants.QueryCode | OcgConstants.QueryAlias | OcgConstants.QueryPosition);
        Assert.Equal(91005010u, ReadModernTlvU32(rawQuery.Span, OcgConstants.QueryCode));
        Assert.Equal(89631139u, ReadModernTlvU32(rawQuery.Span, OcgConstants.QueryAlias));

        // 3. Hand location query passes cleanly through Protocol QueryPayloadSanitizer hiding Team 0's hand from Team 1!
        ReadOnlyMemory<byte> rawHandStream = engine.QueryFieldLocation(0, OcgConstants.LocationHand, OcgConstants.QueryCode | OcgConstants.QueryPosition);
        var oppViewer = new SeatVisibilityContext(ViewerRole.Duelist, LogicalTeamSide: 1, IsActiveTeamHolder: true, IsTagDuel: false);
        byte[] sanitizedHand = QueryPayloadSanitizer.SanitizeRawQueryStream(rawHandStream.Span, 0, OcgConstants.LocationHand, DuelWireFormat.ModernTlv, oppViewer);
        Assert.Equal(0u, ReadModernTlvU32(sanitizedHand.AsSpan(4), OcgConstants.QueryCode));
    }

    [Fact]
    public void ManagedLuaSandbox_BlocksForbiddenGlobalsBytecodeAndTripsInstructionFuseOnInfiniteLoop()
    {
        const string InfiniteLoopLua = """
            local s, id = GetID()
            function s.initial_effect(c)
                assert(os == nil and io == nil and package == nil and require == nil)
                assert(debug == nil and dofile == nil and loadfile == nil and load == nil and loadstring == nil)
                assert(luanet == nil and import == nil and clr == nil and collectgarbage == nil)
                assert(string.dump == nil)
                assert(getmetatable(c) == "locked")
                assert(not pcall(string.rep, "A", 70000))

                local e1 = Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_IGNITION)
                e1:SetRange(LOCATION_HAND)
                e1:SetOperation(function()
                    while true do end
                end)
                c:RegisterEffect(e1)
            end
            """;

        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91005099, Type = 0x21, Level = 4, Attack = 1000, Defense = 1000, Name = "Loop Fuse Probe" },
        ]);

        var scripts = new CompositeScriptProvider(new Dictionary<string, string> { ["c91005099.lua"] = InfiniteLoopLua });
        using var engine = new ManagedDuelEngine(
            new DuelEngineOptions { Seed = Xoshiro256Seed.FromSingleSeed(99UL), StartHand = 5 },
            catalog,
            scripts,
            DuelWireFormat.ModernTlv,
            scriptTimeoutMilliseconds: 300);

        for (byte side = 0; side < 2; side++)
        {
            for (byte i = 0; i < 10; i++)
            {
                engine.AddCard(91005099, side, side, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
            }
        }

        engine.StartDuel();

        var sw = Stopwatch.StartNew();
        DuelStepResult? fault = null;
        for (int i = 0; i < 16; i++)
        {
            DuelStepResult res = engine.Process();
            if (res.Status == DuelStepStatus.Faulted)
            {
                fault = res;
                break;
            }

            if (res.Status == DuelStepStatus.AwaitingPrompt && res.PendingPromptType == (byte)DuelMessageId.SelectIdleCmd)
            {
                engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 5, index: 0));
            }
        }

        sw.Stop();
        Assert.NotNull(fault);
        Assert.Contains("sandbox budget exceeded", fault.Value.FaultDiagnostic, StringComparison.OrdinalIgnoreCase);
        Assert.True(sw.ElapsedMilliseconds < 2000, $"Infinite loop fuse took too long: {sw.ElapsedMilliseconds}ms");
    }

    private static ManagedDuelEngine CreateTwoCardDuel(
        CardCatalogSnapshot catalog,
        string card1Lua,
        string card2Lua,
        bool giveOpponentNegator)
    {
        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["c91005001.lua"] = card1Lua,
            ["c91005002.lua"] = card2Lua,
        });

        var engine = new ManagedDuelEngine(
            new DuelEngineOptions { Seed = Xoshiro256Seed.FromSingleSeed(42UL), StartLpTeamA = 4000, StartLpTeamB = 4000, StartHand = 5 },
            catalog,
            scripts,
            DuelWireFormat.ModernTlv);

        for (byte i = 0; i < 10; i++)
        {
            engine.AddCard(91005001, 0, 0, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
            engine.AddCard(giveOpponentNegator ? 91005002u : 91005001u, 1, 1, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
        }

        engine.StartDuel();
        return engine;
    }

    private static void RunSummonAndActivate(ManagedDuelEngine engine, bool negateChain)
    {
        bool summoned = false;
        bool activated = false;
        for (int step = 0; step < 32; step++)
        {
            DuelStepResult res = engine.Process();
            Assert.NotEqual(DuelStepStatus.Faulted, res.Status);
            if (res.Status != DuelStepStatus.AwaitingPrompt) continue;

            IReadOnlyList<DecodedDuelMessage> frames = ModernTlvFrameReader.ParseAll(res.RawMessages);
            DecodedDuelMessage last = frames[^1];
            switch (last.Id)
            {
                case DuelMessageId.SelectPlace:
                    var place = Assert.IsType<PlacePrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, DuelWireFormat.ModernTlv));
                    engine.SetResponse(PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, OcgConstants.LocationMonsterZone, 0));
                    break;
                case DuelMessageId.SelectCard:
                    var sel = EphemeralCardSelectionPrompt.DecodeSelectCard(last.Body.Span, DuelWireFormat.ModernTlv);
                    engine.SetResponse(sel.BuildResponse(DuelWireFormat.ModernTlv, [0]));
                    break;
                case DuelMessageId.SelectChain:
                    var chain = Assert.IsType<ChainPrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, DuelWireFormat.ModernTlv));
                    if (negateChain && chain.WaitingTeamSide == 1 && chain.Options.Count > 0)
                    {
                        engine.SetResponse(ChainPrompt.BuildSelectResponse(0));
                    }
                    else
                    {
                        engine.SetResponse(ChainPrompt.BuildCancelResponse());
                    }
                    break;
                case DuelMessageId.SelectIdleCmd:
                    var idle = Assert.IsType<IdleCmdPrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, DuelWireFormat.ModernTlv));
                    if (!summoned && idle.Summonable.Count > 0)
                    {
                        summoned = true;
                        engine.SetResponse(IdleCmdPrompt.BuildResponse(0, 0));
                    }
                    else if (summoned && !activated && idle.Activatable.Count > 0)
                    {
                        activated = true;
                        engine.SetResponse(IdleCmdPrompt.BuildResponse(5, 0));
                    }
                    else
                    {
                        return;
                    }
                    break;
            }
        }
    }

    private static uint ReadModernTlvU32(ReadOnlySpan<byte> tlvChunks, uint targetFlag)
    {
        int offset = 0;
        while (offset + 6 <= tlvChunks.Length)
        {
            ushort size = BinaryPrimitives.ReadUInt16LittleEndian(tlvChunks.Slice(offset, 2));
            if (size == 0)
            {
                offset += 2;
                continue;
            }

            if (size < 4 || offset + 2 + size > tlvChunks.Length) break;
            uint flag = BinaryPrimitives.ReadUInt32LittleEndian(tlvChunks.Slice(offset + 2, 4));
            if (flag == targetFlag && size >= 8)
            {
                return BinaryPrimitives.ReadUInt32LittleEndian(tlvChunks.Slice(offset + 6, 4));
            }

            offset += 2 + size;
        }

        return 0u;
    }
}
