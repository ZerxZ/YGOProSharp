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
/// 托管微内核（ego）与原生三核（ocgcore / ocgcore_edo / ocgcore_kcg）同种子、同卡组、同决策差分对拍测试。
/// </summary>
public sealed class DifferentialParityAgainstNativeTriCoreTests
{
    private const byte LocationDeck = OcgConstants.LocationDeck;
    private const byte PosFaceDownDef = OcgConstants.PosFaceDownDefense;

    private const string MinimalConstantsLua = """
        LOCATION_MZONE = 0x04
        LOCATION_HAND = 0x02
        EFFECT_TYPE_SINGLE = 0x0001
        EFFECT_TYPE_IGNITION = 0x0040
        EFFECT_TYPE_TRIGGER_O = 0x0080
        EFFECT_FLAG_CARD_TARGET = 0x0010
        EFFECT_FLAG_DELAY = 0x10000
        EFFECT_UPDATE_ATTACK = 100
        EVENT_SUMMON_SUCCESS = 1100
        RESET_EVENT = 0x1000
        RESET_PHASE = 0x40000000
        RESETS_STANDARD = 0x01FE0000
        PHASE_END = 0x0200
        REASON_EFFECT = 0x40
        """;

    private const string BurnIgnitionLua = """
        c91002001 = c91002001 or {}
        local s = GetID and select(1, GetID()) or c91002001
        function s.initial_effect(c)
            local e1 = Effect.CreateEffect(c)
            e1:SetType(EFFECT_TYPE_IGNITION)
            e1:SetRange(LOCATION_MZONE)
            e1:SetCost(function(e, tp, eg, ep, ev, re, r, rp, chk)
                if chk == 0 then return Duel.CheckLPCost(tp, 500) end
                Duel.PayLPCost(tp, 500)
            end)
            e1:SetOperation(function(e, tp, eg, ep, ev, re, r, rp)
                Duel.Damage(1 - tp, 4000, REASON_EFFECT)
            end)
            c:RegisterEffect(e1)
        end
        """;

    // 对齐 docs/specs/compositional-diy-spec.md 示例：summon -> pay(500) -> ally -> boost(800)
    private const string SummonPayAllyBoostLua = """
        c91004010 = c91004010 or {}
        local s = GetID and select(1, GetID()) or c91004010
        function s.initial_effect(c)
            local e1 = Effect.CreateEffect(c)
            e1:SetType(EFFECT_TYPE_SINGLE + EFFECT_TYPE_TRIGGER_O)
            e1:SetCode(EVENT_SUMMON_SUCCESS)
            e1:SetProperty(EFFECT_FLAG_CARD_TARGET + EFFECT_FLAG_DELAY)
            e1:SetCost(function(e, tp, eg, ep, ev, re, r, rp, chk)
                if chk == 0 then return Duel.CheckLPCost(tp, 500) end
                Duel.PayLPCost(tp, 500)
            end)
            e1:SetTarget(function(e, tp, eg, ep, ev, re, r, rp, chk, chkc)
                if chkc then return chkc:IsLocation(LOCATION_MZONE) and chkc:IsControler(tp) and chkc:IsFaceup() end
                if chk == 0 then return Duel.IsExistingTarget(Card.IsFaceup, tp, LOCATION_MZONE, 0, 1, nil) end
                Duel.SelectTarget(tp, Card.IsFaceup, tp, LOCATION_MZONE, 0, 1, 1, nil)
            end)
            e1:SetOperation(function(e, tp, eg, ep, ev, re, r, rp)
                local tc = Duel.GetFirstTarget()
                if tc and tc:IsRelateToEffect(e) and tc:IsFaceup() then
                    local e2 = Effect.CreateEffect(e:GetHandler())
                    e2:SetType(EFFECT_TYPE_SINGLE)
                    e2:SetCode(EFFECT_UPDATE_ATTACK)
                    e2:SetValue(800)
                    e2:SetReset(RESET_EVENT + RESETS_STANDARD + RESET_PHASE + PHASE_END)
                    tc:RegisterEffect(e2)
                end
            end)
            c:RegisterEffect(e1)
        end
        """;

    [Fact]
    public void ManagedAndAllThreeNativeCores_MatchExactlyOnScriptedSummonIgnitionCostDamageAndWin()
    {
        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91002001, Type = 0x21, Attribute = 0x04, Race = 0x80UL, Level = 4, Ot = 3, Attack = 1900, Defense = 1200, Name = "Solar Flare Burner" },
        ]);

        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = MinimalConstantsLua,
            ["utility.lua"] = "",
            ["procedure.lua"] = "",
            ["c91002001.lua"] = BurnIgnitionLua,
        });

        IDuelEngineFactory[] factories =
        [
            .. NativeDuelEngineCatalog.CreateFactories(),
            new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv),
            new ManagedDuelEngineFactory(DuelWireFormat.Classic),
        ];

        var signatures = new List<(string Label, byte Winner, int PayLpAmount, int DamageAmount, bool StrictOrder)>();
        foreach (IDuelEngineFactory factory in factories)
        {
            var opts = new DuelEngineOptions
            {
                CoreKind = factory.CoreKind,
                Seed = Xoshiro256Seed.FromSingleSeed(20261219UL),
                StartLpTeamA = 4000,
                StartLpTeamB = 4000,
                StartHand = 5,
                DrawCount = 1,
            };

            using IDuelEngine engine = factory.Create(opts, catalog, scripts);
            for (byte side = 0; side < 2; side++)
            {
                for (byte i = 0; i < 15; i++)
                {
                    engine.AddCard(91002001, side, side, LocationDeck, i, PosFaceDownDef);
                }
            }

            engine.StartDuel();

            var timeline = new List<DuelMessageId>();
            bool summoned = false;
            bool activated = false;
            byte winner = 0xFF;
            int paidLp = 0;
            int dealtDmg = 0;

            for (int step = 0; step < 64; step++)
            {
                DuelStepResult res = engine.Process();
                Assert.NotEqual(DuelStepStatus.Faulted, res.Status);

                IReadOnlyList<DecodedDuelMessage> frames = DecodeFrames(res.RawMessages, engine.WireFormat);
                foreach (DecodedDuelMessage f in frames)
                {
                    timeline.Add(f.Id);
                    if (f.Id == DuelMessageId.Win && f.Body.Length >= 1) winner = f.Body.Span[0];
                    if (f.Id == DuelMessageId.PayLpCost && f.Body.Length >= 5) paidLp += BinaryPrimitives.ReadInt32LittleEndian(f.Body.Span.Slice(1, 4));
                    if (f.Id == DuelMessageId.Damage && f.Body.Length >= 5) dealtDmg += BinaryPrimitives.ReadInt32LittleEndian(f.Body.Span.Slice(1, 4));
                }

                if (res.Status == DuelStepStatus.Completed) break;
                if (res.Status != DuelStepStatus.AwaitingPrompt || frames.Count == 0) continue;

                DecodedDuelMessage last = frames[^1];
                switch (last.Id)
                {
                    case DuelMessageId.SelectChain:
                        engine.SetResponse(ChainPrompt.BuildCancelResponse());
                        break;
                    case DuelMessageId.SelectPlace:
                        var place = Assert.IsType<PlacePrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat));
                        engine.SetResponse(PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, OcgConstants.LocationMonsterZone, sequence: 2));
                        break;
                    case DuelMessageId.SelectIdleCmd:
                        var idle = Assert.IsType<IdleCmdPrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat));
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
                            engine.SetResponse(IdleCmdPrompt.BuildResponse(7, 0));
                        }
                        break;
                }
            }

            int iSum = timeline.IndexOf(DuelMessageId.Summoned);
            int iChaining = timeline.IndexOf(DuelMessageId.Chaining);
            int iPay = timeline.IndexOf(DuelMessageId.PayLpCost);
            int iChained = timeline.IndexOf(DuelMessageId.Chained);
            int iSolve = timeline.IndexOf(DuelMessageId.ChainSolving);
            int iDmg = timeline.IndexOf(DuelMessageId.Damage);
            int iWin = timeline.IndexOf(DuelMessageId.Win);

            bool strictOrder = iSum >= 0 && iChaining > iSum && iPay > iChaining && iChained > iPay && iSolve > iChained && iDmg > iSolve && iWin > iDmg;
            signatures.Add(($"{factory.CoreKind}/{engine.WireFormat}", winner, paidLp, dealtDmg, strictOrder));
        }

        Assert.All(signatures, s =>
        {
            Assert.Equal((byte)0, s.Winner);
            Assert.Equal(500, s.PayLpAmount);
            Assert.Equal(4000, s.DamageAmount);
            Assert.True(s.StrictOrder, $"Engine {s.Label} violated strict OCG chain/cost/damage order.");
        });
    }

    [Fact]
    public void ManagedAndNativeCores_MatchExactlyOnMultiTurnBattleMonsterDestructionAndDirectAttackWin()
    {
        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91004001, Type = 0x11, Attribute = 0x10, Race = 0x1UL, Level = 4, Attack = 1800, Defense = 1000, Name = "Vanguard Knight" },
            new CardDefinition { Code = 91004002, Type = 0x11, Attribute = 0x20, Race = 0x1UL, Level = 4, Attack = 1200, Defense = 900, Name = "Scout Squire" },
        ]);

        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = MinimalConstantsLua,
            ["utility.lua"] = "",
            ["procedure.lua"] = "",
        });

        IDuelEngineFactory[] factories =
        [
            .. NativeDuelEngineCatalog.CreateFactories(),
            new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv),
        ];

        foreach (IDuelEngineFactory factory in factories)
        {
            using IDuelEngine engine = factory.Create(
                new DuelEngineOptions
                {
                    CoreKind = factory.CoreKind,
                    Seed = Xoshiro256Seed.FromSingleSeed(888888UL),
                    StartLpTeamA = 2400,
                    StartLpTeamB = 2400,
                    StartHand = 5,
                    DrawCount = 1,
                },
                catalog,
                scripts);

            // Team 0 deck = 1200 ATK Squire; Team 1 deck = 1800 ATK Knight
            for (byte i = 0; i < 15; i++)
            {
                engine.AddCard(91004002, 0, 0, LocationDeck, i, PosFaceDownDef);
                engine.AddCard(91004001, 1, 1, LocationDeck, i, PosFaceDownDef);
            }

            engine.StartDuel();

            var damages = new List<(byte Player, int Amount)>();
            byte winner = 0xFF;
            int turnCount = 0;
            bool t1Summoned = false;
            bool t2Summoned = false;
            bool t2EnteredBp = false;
            bool t4EnteredBp = false;

            for (int step = 0; step < 120; step++)
            {
                DuelStepResult res = engine.Process();
                Assert.NotEqual(DuelStepStatus.Faulted, res.Status);
                IReadOnlyList<DecodedDuelMessage> frames = DecodeFrames(res.RawMessages, engine.WireFormat);

                foreach (DecodedDuelMessage f in frames)
                {
                    if (f.Id == DuelMessageId.NewTurn) turnCount++;
                    if (f.Id == DuelMessageId.Damage && f.Body.Length >= 5)
                    {
                        damages.Add((f.Body.Span[0], BinaryPrimitives.ReadInt32LittleEndian(f.Body.Span.Slice(1, 4))));
                    }

                    if (f.Id == DuelMessageId.Win && f.Body.Length >= 1)
                    {
                        winner = f.Body.Span[0];
                    }
                }

                if (res.Status == DuelStepStatus.Completed) break;
                if (res.Status != DuelStepStatus.AwaitingPrompt || frames.Count == 0) continue;

                DecodedDuelMessage last = frames[^1];
                switch (last.Id)
                {
                    case DuelMessageId.SelectChain:
                        engine.SetResponse(ChainPrompt.BuildCancelResponse());
                        break;
                    case DuelMessageId.SelectPlace:
                        var place = Assert.IsType<PlacePrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat));
                        engine.SetResponse(PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, OcgConstants.LocationMonsterZone, sequence: 0));
                        break;
                    case DuelMessageId.SelectCard:
                        var sel = EphemeralCardSelectionPrompt.DecodeSelectCard(last.Body.Span, engine.WireFormat);
                        engine.SetResponse(sel.BuildResponse(engine.WireFormat, [0]));
                        break;
                    case DuelMessageId.SelectIdleCmd:
                        var idle = Assert.IsType<IdleCmdPrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat));
                        if (turnCount == 1 && !t1Summoned && idle.Summonable.Count > 0) { t1Summoned = true; engine.SetResponse(IdleCmdPrompt.BuildResponse(0, 0)); }
                        else if (turnCount == 2 && !t2Summoned && idle.Summonable.Count > 0) { t2Summoned = true; engine.SetResponse(IdleCmdPrompt.BuildResponse(0, 0)); }
                        else if (turnCount == 2 && t2Summoned && !t2EnteredBp && idle.CanEnterBattlePhase) { t2EnteredBp = true; engine.SetResponse(IdleCmdPrompt.BuildResponse(6, 0)); }
                        else if (turnCount == 4 && !t4EnteredBp && idle.CanEnterBattlePhase) { t4EnteredBp = true; engine.SetResponse(IdleCmdPrompt.BuildResponse(6, 0)); }
                        else { engine.SetResponse(IdleCmdPrompt.BuildResponse(7, 0)); }
                        break;
                    case DuelMessageId.SelectBattleCmd:
                        var battle = Assert.IsType<BattleCmdPrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat));
                        engine.SetResponse(BattleCmdPrompt.BuildResponse(actionType: battle.Attackable.Count > 0 ? 1 : 3, index: 0));
                        break;
                }
            }

            // 所有内核必须在 Turn 2 结算 600 战斗伤害（1800 vs 1200），Turn 4 直接攻击结算 1800 斩杀 Team 0 -> Team 1 获胜
            Assert.Equal([(0, 600), (0, 1800)], damages);
            Assert.Equal((byte)1, winner);
        }
    }

    [Fact]
    public void ManagedAndModernNativeCores_MatchExactlyOnSummonTriggerCoroutineSelectTargetBoostAndEndPhaseReset()
    {
        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91004010, Type = 0x21, Attribute = 0x10, Race = 0x2UL, Level = 4, Ot = 3, Attack = 1800, Defense = 1200, Name = "Starlight Booster" },
        ]);

        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = MinimalConstantsLua,
            ["utility.lua"] = "",
            ["procedure.lua"] = "",
            ["c91004010.lua"] = SummonPayAllyBoostLua,
        });

        IDuelEngineFactory[] factories =
        [
            .. NativeDuelEngineCatalog.CreateFactories(),
            new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv),
            new ManagedDuelEngineFactory(DuelWireFormat.Classic),
        ];

        foreach (IDuelEngineFactory factory in factories)
        {
            using IDuelEngine engine = factory.Create(
                new DuelEngineOptions
                {
                    CoreKind = factory.CoreKind,
                    Seed = Xoshiro256Seed.FromSingleSeed(777777UL),
                    StartLpTeamA = 4000,
                    StartLpTeamB = 4000,
                    StartHand = 5,
                    DrawCount = 1,
                },
                catalog,
                scripts);

            for (byte side = 0; side < 2; side++)
            {
                for (byte i = 0; i < 15; i++)
                {
                    engine.AddCard(91004010, side, side, LocationDeck, i, PosFaceDownDef);
                }
            }

            engine.StartDuel();

            bool summoned = false;
            bool chainedTrigger = false;
            bool selectedTarget = false;
            int atkAfterBoost = -1;
            int atkAfterTurnEnd = -1;
            int turns = 0;

            for (int step = 0; step < 96 && atkAfterTurnEnd < 0; step++)
            {
                DuelStepResult res = engine.Process();
                Assert.NotEqual(DuelStepStatus.Faulted, res.Status);
                IReadOnlyList<DecodedDuelMessage> frames = DecodeFrames(res.RawMessages, engine.WireFormat);

                foreach (DecodedDuelMessage f in frames)
                {
                    if (f.Id == DuelMessageId.NewTurn) turns++;
                }

                if (res.Status != DuelStepStatus.AwaitingPrompt || frames.Count == 0) continue;

                DecodedDuelMessage last = frames[^1];
                switch (last.Id)
                {
                    case DuelMessageId.SelectPlace:
                        var place = Assert.IsType<PlacePrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat));
                        engine.SetResponse(PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, OcgConstants.LocationMonsterZone, sequence: 1));
                        break;
                    case DuelMessageId.SelectEffectYn:
                        var eyn = Assert.IsType<EffectYesNoPrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat));
                        Assert.Equal(91004010u, eyn.Code);
                        chainedTrigger = true;
                        engine.SetResponse(EffectYesNoPrompt.BuildResponse(accept: true));
                        break;
                    case DuelMessageId.SelectChain:
                        var chain = Assert.IsType<ChainPrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat));
                        if (!chainedTrigger && chain.Options.Count > 0)
                        {
                            chainedTrigger = true;
                            engine.SetResponse(ChainPrompt.BuildSelectResponse(0));
                        }
                        else
                        {
                            engine.SetResponse(ChainPrompt.BuildCancelResponse());
                        }
                        break;
                    case DuelMessageId.SelectCard:
                        var sel = EphemeralCardSelectionPrompt.DecodeSelectCard(last.Body.Span, engine.WireFormat);
                        selectedTarget = true;
                        engine.SetResponse(sel.BuildResponse(engine.WireFormat, [0]));
                        break;
                    case DuelMessageId.SelectIdleCmd:
                        var idle = Assert.IsType<IdleCmdPrompt>(DuelPromptDecoder.Decode(last.Id, last.Body.Span, engine.WireFormat));
                        if (turns == 1 && !summoned)
                        {
                            summoned = true;
                            engine.SetResponse(IdleCmdPrompt.BuildResponse(0, 0));
                        }
                        else if (turns == 1 && summoned)
                        {
                            atkAfterBoost = ReadQueryAttack(engine.QueryCard(0, OcgConstants.LocationMonsterZone, sequence: 1, OcgConstants.QueryAttack).Span, engine.WireFormat);
                            engine.SetResponse(IdleCmdPrompt.BuildResponse(7, 0));
                        }
                        else if (turns == 2)
                        {
                            atkAfterTurnEnd = ReadQueryAttack(engine.QueryCard(0, OcgConstants.LocationMonsterZone, sequence: 1, OcgConstants.QueryAttack).Span, engine.WireFormat);
                        }
                        break;
                }
            }

            Assert.True(chainedTrigger, $"Core {factory.CoreKind} missed EVENT_SUMMON_SUCCESS trigger.");
            Assert.True(selectedTarget, $"Core {factory.CoreKind} never prompted SelectTarget.");
            Assert.Equal(2600, atkAfterBoost);
            Assert.Equal(1800, atkAfterTurnEnd);
        }
    }

    private static IReadOnlyList<DecodedDuelMessage> DecodeFrames(ReadOnlyMemory<byte> raw, DuelWireFormat format) =>
        format == DuelWireFormat.Classic
            ? ClassicMessageReader.ParseAll(raw)
            : ModernTlvFrameReader.ParseAll(raw);

    private static int ReadQueryAttack(ReadOnlySpan<byte> queryBytes, DuelWireFormat format)
    {
        if (format == DuelWireFormat.Classic)
        {
            return queryBytes.Length >= 12 ? BinaryPrimitives.ReadInt32LittleEndian(queryBytes.Slice(8, 4)) : -1;
        }

        int offset = 0;
        while (offset + 6 <= queryBytes.Length)
        {
            ushort size = BinaryPrimitives.ReadUInt16LittleEndian(queryBytes.Slice(offset, 2));
            if (size < 4 || offset + 2 + size > queryBytes.Length) break;
            uint flag = BinaryPrimitives.ReadUInt32LittleEndian(queryBytes.Slice(offset + 2, 4));
            if (flag == OcgConstants.QueryAttack && size >= 8)
            {
                return BinaryPrimitives.ReadInt32LittleEndian(queryBytes.Slice(offset + 6, 4));
            }

            offset += 2 + size;
        }

        return -1;
    }
}
