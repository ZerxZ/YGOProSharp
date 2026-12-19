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
/// M3 切片 2 四核差分对拍测试：覆盖上级祭品召唤、特殊召唤触发 EVENT_SPSUMMON_SUCCESS、
/// 以及入链支付代价后对象在结算前离场失效（跳过依赖动作、保留独立动作、代价不返还）。
/// </summary>
public sealed class M3Slice2TributeSpecialAndTargetLossTests
{
    private const string ConstantsLua = """
        LOCATION_HAND = 0x02
        LOCATION_MZONE = 0x04
        LOCATION_GRAVE = 0x10
        POS_FACEUP_ATTACK = 0x01
        TYPE_MONSTER = 0x1
        EFFECT_TYPE_SINGLE = 0x0001
        EFFECT_TYPE_ACTIVATE = 0x0010
        EFFECT_TYPE_IGNITION = 0x0040
        EFFECT_TYPE_TRIGGER_O = 0x0080
        EFFECT_TYPE_QUICK_O = 0x0100
        EFFECT_FLAG_CARD_TARGET = 0x0010
        EFFECT_FLAG_DELAY = 0x10000
        EFFECT_UPDATE_ATTACK = 100
        EVENT_SPSUMMON_SUCCESS = 1102
        EVENT_FREE_CHAIN = 1002
        RESET_EVENT = 0x1000
        RESET_PHASE = 0x40000000
        RESETS_STANDARD = 0x01FE0000
        PHASE_END = 0x0200
        REASON_EFFECT = 0x40
        """;

    [Fact]
    public void AllFourCores_MatchOnLevel6TributeSummonAndGraveyardMove()
    {
        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91006001, Type = 0x11, Attribute = 0x10, Race = 0x1UL, Level = 4, Attack = 1400, Defense = 1000, Name = "Tribute Fodder" },
            new CardDefinition { Code = 91006002, Type = 0x11, Attribute = 0x10, Race = 0x2000UL, Level = 6, Attack = 2400, Defense = 1800, Name = "Monarch Dragon" },
        ]);
        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = ConstantsLua,
            ["utility.lua"] = string.Empty,
            ["procedure.lua"] = string.Empty,
        });

        IDuelEngineFactory[] factories =
        [
            .. NativeDuelEngineCatalog.CreateFactories(),
            new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv),
        ];

        foreach (IDuelEngineFactory factory in factories)
        {
            using IDuelEngine engine = factory.Create(
                new DuelEngineOptions { CoreKind = factory.CoreKind, Seed = Xoshiro256Seed.FromSingleSeed(6001UL), StartHand = 2 },
                catalog,
                scripts);

            for (byte i = 0; i < 6; i++)
            {
                engine.AddCard(91006002, 0, 0, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
                engine.AddCard(91006001, 1, 1, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
            }

            // 预置 1 只 4 星怪兽在 Team 0 场上作为祭品
            engine.AddCard(91006001, 0, 0, OcgConstants.LocationMonsterZone, 0, OcgConstants.PosFaceUpAttack);
            engine.StartDuel();

            bool promptedTribute = false;
            bool summonedMonarch = false;
            for (int step = 0; step < 32 && !summonedMonarch; step++)
            {
                DuelStepResult res = engine.Process();
                Assert.NotEqual(DuelStepStatus.Faulted, res.Status);
                IReadOnlyList<DecodedDuelMessage> frames = Decode(res.RawMessages, engine.WireFormat);
                foreach (DecodedDuelMessage f in frames)
                {
                    if (f.Id == DuelMessageId.Summoning && BinaryPrimitives.ReadUInt32LittleEndian(f.Body.Span[..4]) == 91006002u)
                    {
                        summonedMonarch = true;
                    }
                }

                if (res.Status != DuelStepStatus.AwaitingPrompt || frames.Count == 0) continue;
                DecodedDuelMessage last = frames[^1];
                switch (last.Id)
                {
                    case DuelMessageId.SelectChain:
                        engine.SetResponse(ChainPrompt.BuildCancelResponse());
                        break;
                    case DuelMessageId.SelectIdleCmd:
                        engine.SetResponse(IdleCmdPrompt.BuildResponse(0, 0));
                        break;
                    case DuelMessageId.SelectTribute:
                        promptedTribute = true;
                        engine.SetResponse(BuildPickOneResponse(engine.WireFormat, 0));
                        break;
                    case DuelMessageId.SelectPlace:
                        var place = Assert.IsType<PlacePrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat));
                        byte placeLoc = (place.SelectableFieldMask & 0x1Fu) != 0x1Fu
                            ? OcgConstants.LocationMonsterZone
                            : OcgConstants.LocationSpellZone;
                        engine.SetResponse(PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, placeLoc, 0));
                        break;
                }
            }

            Assert.True(promptedTribute, $"Core {factory.CoreKind} never prompted MSG_SELECT_TRIBUTE.");
            Assert.True(summonedMonarch, $"Core {factory.CoreKind} failed to Tribute Summon Lv6 monster.");
        }
    }

    [Fact]
    public void AllFourCores_MatchOnSpecialSummonTriggerDrawAndRecover()
    {
        const string SpSummonSpellLua = """
            c91006010 = c91006010 or {}
            local s = GetID and select(1, GetID()) or c91006010
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_ACTIVATE)
                e1:SetCode(EVENT_FREE_CHAIN)
                e1:SetTarget(function(e, tp, eg, ep, ev, re, r, rp, chk)
                    if chk == 0 then return Duel.GetLocationCount(tp, LOCATION_MZONE) > 0 and Duel.IsExistingMatchingCard(Card.IsType, tp, LOCATION_HAND, 0, 1, nil, TYPE_MONSTER) end
                end)
                e1:SetOperation(function(e, tp)
                    local g = Duel.SelectMatchingCard(tp, Card.IsType, tp, LOCATION_HAND, 0, 1, 1, nil, TYPE_MONSTER)
                    if g:GetCount() > 0 then Duel.SpecialSummon(g, 0, tp, tp, false, false, POS_FACEUP_ATTACK) end
                end)
                c:RegisterEffect(e1)
            end
            """;

        const string OnSpSummonMonsterLua = """
            c91006011 = c91006011 or {}
            local s = GetID and select(1, GetID()) or c91006011
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_SINGLE + EFFECT_TYPE_TRIGGER_O)
                e1:SetCode(EVENT_SPSUMMON_SUCCESS)
                e1:SetProperty(EFFECT_FLAG_DELAY)
                e1:SetOperation(function(e, tp)
                    Duel.Draw(tp, 2, REASON_EFFECT)
                    Duel.Recover(tp, 500, REASON_EFFECT)
                end)
                c:RegisterEffect(e1)
            end
            """;

        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91006010, Type = 0x2, Name = "Call of Starlight" },
            new CardDefinition { Code = 91006011, Type = 0x21, Attribute = 0x10, Race = 0x2UL, Level = 4, Attack = 1600, Defense = 1200, Name = "Starlight Envoy" },
        ]);
        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = ConstantsLua,
            ["utility.lua"] = string.Empty,
            ["procedure.lua"] = string.Empty,
            ["c91006010.lua"] = SpSummonSpellLua,
            ["c91006011.lua"] = OnSpSummonMonsterLua,
        });

        IDuelEngineFactory[] factories =
        [
            .. NativeDuelEngineCatalog.CreateFactories(),
            new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv),
        ];

        foreach (IDuelEngineFactory factory in factories)
        {
            using IDuelEngine engine = factory.Create(
                new DuelEngineOptions { CoreKind = factory.CoreKind, Seed = Xoshiro256Seed.FromSingleSeed(6011UL), StartHand = 2 },
                catalog,
                scripts);

            for (byte i = 0; i < 6; i++)
            {
                engine.AddCard(91006011, 0, 0, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
                engine.AddCard(91006011, 1, 1, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
            }

            engine.AddCard(91006010, 0, 0, OcgConstants.LocationHand, 0, OcgConstants.PosFaceDown);
            engine.StartDuel();

            bool activatedSpell = false;
            bool sawSpSummoned = false;
            int recoveredLp = 0;
            int effectDrawn = 0;

            for (int step = 0; step < 48 && recoveredLp == 0; step++)
            {
                DuelStepResult res = engine.Process();
                Assert.NotEqual(DuelStepStatus.Faulted, res.Status);
                IReadOnlyList<DecodedDuelMessage> frames = Decode(res.RawMessages, engine.WireFormat);
                foreach (DecodedDuelMessage f in frames)
                {
                    if (f.Id == DuelMessageId.SpSummoned) sawSpSummoned = true;
                    if (f.Id == DuelMessageId.Recover && f.Body.Length >= 5)
                        recoveredLp += BinaryPrimitives.ReadInt32LittleEndian(f.Body.Span.Slice(1, 4));
                    if (f.Id == DuelMessageId.Draw && sawSpSummoned)
                        effectDrawn += engine.WireFormat == DuelWireFormat.ModernTlv
                            ? BinaryPrimitives.ReadInt32LittleEndian(f.Body.Span.Slice(1, 4))
                            : f.Body.Span[1];
                }

                if (res.Status != DuelStepStatus.AwaitingPrompt || frames.Count == 0) continue;
                DecodedDuelMessage last = frames[^1];
                switch (last.Id)
                {
                    case DuelMessageId.SelectIdleCmd when !activatedSpell:
                        activatedSpell = true;
                        engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 5, index: 0));
                        break;
                    case DuelMessageId.SelectCard:
                        var sel = EphemeralCardSelectionPrompt.DecodeSelectCard(last.Body.Span, engine.WireFormat);
                        engine.SetResponse(sel.BuildResponse(engine.WireFormat, [0]));
                        break;
                    case DuelMessageId.SelectPlace:
                        var place = Assert.IsType<PlacePrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat));
                        byte placeLoc = (place.SelectableFieldMask & 0x1Fu) != 0x1Fu
                            ? OcgConstants.LocationMonsterZone
                            : OcgConstants.LocationSpellZone;
                        engine.SetResponse(PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, placeLoc, 0));
                        break;
                    case DuelMessageId.SelectEffectYn:
                        engine.SetResponse(EffectYesNoPrompt.BuildResponse(accept: true));
                        break;
                    case DuelMessageId.SelectChain:
                        var chain = Assert.IsType<ChainPrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat));
                        engine.SetResponse(chain.Options.Count > 0 ? ChainPrompt.BuildSelectResponse(0) : ChainPrompt.BuildCancelResponse());
                        break;
                }
            }

            Assert.True(sawSpSummoned, $"Core {factory.CoreKind} never emitted MSG_SPSUMMONED.");
            Assert.Equal(2, effectDrawn);
            Assert.Equal(500, recoveredLp);
        }
    }

    [Fact]
    public void AllFourCores_MatchWhenTargetLeavesFieldMidChain_SkippingBoostWhileKeepingIndependentDrawAndPaidCost()
    {
        // CL1: 支付 500 LP，取己方 1 只怪兽为对象；结算时若对象仍关联则 +800 ATK，独立动作抽 1 张卡始终执行
        const string TargetAndIndependentDrawLua = """
            c91006020 = c91006020 or {}
            local s = GetID and select(1, GetID()) or c91006020
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_IGNITION)
                e1:SetRange(LOCATION_MZONE)
                e1:SetProperty(EFFECT_FLAG_CARD_TARGET)
                e1:SetCost(function(e, tp, eg, ep, ev, re, r, rp, chk)
                    if chk == 0 then return Duel.CheckLPCost(tp, 500) end
                    Duel.PayLPCost(tp, 500)
                end)
                e1:SetTarget(function(e, tp, eg, ep, ev, re, r, rp, chk, chkc)
                    if chkc then return chkc:IsLocation(LOCATION_MZONE) and chkc:IsControler(tp) and chkc:IsFaceup() end
                    if chk == 0 then return Duel.IsExistingTarget(Card.IsFaceup, tp, LOCATION_MZONE, 0, 1, nil) end
                    Duel.SelectTarget(tp, Card.IsFaceup, tp, LOCATION_MZONE, 0, 1, 1, nil)
                end)
                e1:SetOperation(function(e, tp)
                    local tc = Duel.GetFirstTarget()
                    if tc and tc:IsRelateToEffect(e) and tc:IsFaceup() then
                        local e2 = Effect.CreateEffect(e:GetHandler())
                        e2:SetType(EFFECT_TYPE_SINGLE)
                        e2:SetCode(EFFECT_UPDATE_ATTACK)
                        e2:SetValue(800)
                        e2:SetReset(RESET_EVENT + RESETS_STANDARD + RESET_PHASE + PHASE_END)
                        tc:RegisterEffect(e2)
                    end
                    Duel.Draw(tp, 1, REASON_EFFECT)
                end)
                c:RegisterEffect(e1)
            end
            """;

        // CL2: 对方手牌诱发即时效果连锁破坏对手场上全部怪兽（使 CL1 对象离场失联）
        const string QuickPopHandTrapLua = """
            c91006021 = c91006021 or {}
            local s = GetID and select(1, GetID()) or c91006021
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_QUICK_O)
                e1:SetCode(EVENT_FREE_CHAIN)
                e1:SetRange(LOCATION_HAND)
                e1:SetCondition(function(e, tp) return Duel.GetCurrentChain() == 1 end)
                e1:SetOperation(function(e, tp)
                    local g = Duel.GetFieldGroup(tp, 0, LOCATION_MZONE)
                    if g:GetCount() > 0 then Duel.Destroy(g, REASON_EFFECT) end
                end)
                c:RegisterEffect(e1)
            end
            """;

        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91006020, Type = 0x21, Attribute = 0x10, Race = 0x2UL, Level = 4, Attack = 1500, Defense = 1000, Name = "Target Loss Probe" },
            new CardDefinition { Code = 91006021, Type = 0x21, Attribute = 0x20, Race = 0x8UL, Level = 4, Attack = 1000, Defense = 1000, Name = "Quick Destroyer" },
        ]);
        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = ConstantsLua,
            ["utility.lua"] = string.Empty,
            ["procedure.lua"] = string.Empty,
            ["c91006020.lua"] = TargetAndIndependentDrawLua,
            ["c91006021.lua"] = QuickPopHandTrapLua,
        });

        IDuelEngineFactory[] factories =
        [
            .. NativeDuelEngineCatalog.CreateFactories(),
            new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv),
        ];

        foreach (IDuelEngineFactory factory in factories)
        {
            using IDuelEngine engine = factory.Create(
                new DuelEngineOptions { CoreKind = factory.CoreKind, Seed = Xoshiro256Seed.FromSingleSeed(6020UL), StartLpTeamA = 4000, StartHand = 2 },
                catalog,
                scripts);

            for (byte i = 0; i < 8; i++)
            {
                engine.AddCard(91006020, 0, 0, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
                engine.AddCard(91006021, 1, 1, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
            }

            engine.AddCard(91006020, 0, 0, OcgConstants.LocationMonsterZone, 0, OcgConstants.PosFaceUpAttack);
            engine.StartDuel();

            bool activated = false;
            bool chainedPop = false;
            bool chainEnded = false;
            int paidCost = 0;
            int resolvedDraws = 0;

            for (int step = 0; step < 48 && !chainEnded; step++)
            {
                DuelStepResult res = engine.Process();
                Assert.NotEqual(DuelStepStatus.Faulted, res.Status);
                IReadOnlyList<DecodedDuelMessage> frames = Decode(res.RawMessages, engine.WireFormat);
                foreach (DecodedDuelMessage f in frames)
                {
                    if (f.Id == DuelMessageId.PayLpCost && f.Body.Length >= 5)
                        paidCost += BinaryPrimitives.ReadInt32LittleEndian(f.Body.Span.Slice(1, 4));
                    if (f.Id == DuelMessageId.Draw && activated)
                        resolvedDraws += engine.WireFormat == DuelWireFormat.ModernTlv
                            ? BinaryPrimitives.ReadInt32LittleEndian(f.Body.Span.Slice(1, 4))
                            : f.Body.Span[1];
                    if (f.Id == DuelMessageId.ChainEnd) chainEnded = true;
                }

                if (res.Status != DuelStepStatus.AwaitingPrompt || frames.Count == 0) continue;
                DecodedDuelMessage last = frames[^1];
                switch (last.Id)
                {
                    case DuelMessageId.SelectIdleCmd when !activated:
                        activated = true;
                        engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 5, index: 0));
                        break;
                    case DuelMessageId.SelectCard:
                        var sel = EphemeralCardSelectionPrompt.DecodeSelectCard(last.Body.Span, engine.WireFormat);
                        engine.SetResponse(sel.BuildResponse(engine.WireFormat, [0]));
                        break;
                    case DuelMessageId.SelectChain:
                        var chain = Assert.IsType<ChainPrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat));
                        if (!chainedPop && chain.WaitingTeamSide == 1 && chain.Options.Count > 0)
                        {
                            chainedPop = true;
                            engine.SetResponse(ChainPrompt.BuildSelectResponse(0));
                        }
                        else
                        {
                            engine.SetResponse(ChainPrompt.BuildCancelResponse());
                        }
                        break;
                }
            }

            Assert.True(chainedPop, $"Core {factory.CoreKind} never chained opponent quick pop.");
            Assert.True(chainEnded, $"Core {factory.CoreKind} never finished chain.");
            Assert.Equal(500, paidCost);
            Assert.Equal(1, resolvedDraws); // 独立抽卡照常执行
            ReadOnlySpan<byte> slotQuery = engine.QueryCard(0, OcgConstants.LocationMonsterZone, 0, OcgConstants.QueryCode).Span;
            bool slotIsEmpty = engine.WireFormat == DuelWireFormat.Classic
                ? slotQuery.Length <= 4
                : slotQuery.IsEmpty || (slotQuery.Length >= 2 && BinaryPrimitives.ReadUInt16LittleEndian(slotQuery[..2]) == 0);
            Assert.True(slotIsEmpty, $"Core {factory.CoreKind} did not remove destroyed target from MonsterZone[0].");
        }
    }

    private static IReadOnlyList<DecodedDuelMessage> Decode(ReadOnlyMemory<byte> raw, DuelWireFormat format) =>
        format == DuelWireFormat.Classic ? ClassicMessageReader.ParseAll(raw) : ModernTlvFrameReader.ParseAll(raw);

    private static byte[] BuildPickOneResponse(DuelWireFormat format, int idx)
    {
        if (format == DuelWireFormat.ModernTlv)
        {
            byte[] buf = new byte[12];
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(4, 4), 1u);
            BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(8, 4), idx);
            return buf;
        }

        return [1, (byte)idx];
    }
}
