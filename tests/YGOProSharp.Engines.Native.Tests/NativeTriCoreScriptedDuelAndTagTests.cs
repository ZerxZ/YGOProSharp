using Xunit;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Scripts;
using YGOProSharp.Engines.Native;
using YGOProSharp.Protocol.Prompts;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Engines.Native.Tests;

public sealed class NativeTriCoreScriptedDuelAndTagTests
{
    private const byte LocationDeck = 0x01;
    private const byte PositionFaceDownDefense = 0x08;

    private const string MinimalOcgConstantsLua = """
        LOCATION_MZONE = 0x04
        EFFECT_TYPE_IGNITION = 0x0040
        REASON_EFFECT = 0x40
        """;

    // 标准起动效果怪兽：支付 500 LP 作为 Cost，给对方造成 4000 效果伤害（同时兼容传统 c<code> 表与现代 GetID()）
    private const string BurnEffectMonsterLua = """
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

    [Fact]
    public void AllThreeNativeCores_ExecuteScriptedNormalSummonIgnitionChainCostDamageAndWin()
    {
        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition
            {
                Code = 91002001,
                Type = 0x21, // TYPE_MONSTER | TYPE_EFFECT
                Attribute = 0x04,
                Race = 0x80UL,
                Level = 4,
                Ot = 0x3u,
                Attack = 1900,
                Defense = 1200,
                SetCodes = [0x00DD],
                Name = "Solar Flare Burner",
            },
        ]);

        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = MinimalOcgConstantsLua,
            ["utility.lua"] = "",
            ["procedure.lua"] = "",
            ["c91002001.lua"] = BurnEffectMonsterLua,
        });

        foreach (IDuelEngineFactory factory in NativeDuelEngineCatalog.CreateFactories())
        {
            using IDuelEngine engine = factory.Create(
                new DuelEngineOptions
                {
                    CoreKind = factory.CoreKind,
                    Seed = Xoshiro256Seed.FromSingleSeed(20261219UL),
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
                    engine.AddCard(91002001, owner: side, player: side, LocationDeck, sequence: i, PositionFaceDownDefense);
                }
            }

            engine.StartDuel();

            var timeline = new List<DuelMessageId>();
            bool summoned = false;
            bool activated = false;
            byte? winner = null;

            for (int step = 0; step < 64; step++)
            {
                DuelStepResult res = engine.Process();
                IReadOnlyList<DecodedDuelMessage> frames = engine.WireFormat == DuelWireFormat.Classic
                    ? ClassicMessageReader.ParseAll(res.RawMessages)
                    : ModernTlvFrameReader.ParseAll(res.RawMessages);

                foreach (DecodedDuelMessage frame in frames)
                {
                    timeline.Add(frame.Id);
                    if (frame.Id == DuelMessageId.Win && frame.Body.Length >= 1)
                    {
                        winner = frame.Body.Span[0];
                    }
                }

                if (res.Status == DuelStepStatus.Completed)
                {
                    break;
                }

                if (res.Status != DuelStepStatus.AwaitingPrompt || frames.Count == 0)
                {
                    continue;
                }

                DecodedDuelMessage promptFrame = frames[^1];
                switch (promptFrame.Id)
                {
                    case DuelMessageId.SelectChain:
                        var chain = Assert.IsType<ChainPrompt>(DuelPromptDecoder.Decode(promptFrame.Id, promptFrame.Body.Span, engine.WireFormat));
                        Assert.Empty(chain.Options);
                        engine.SetResponse(ChainPrompt.BuildCancelResponse());
                        break;

                    case DuelMessageId.SelectPlace:
                        var place = Assert.IsType<PlacePrompt>(DuelPromptDecoder.Decode(promptFrame.Id, promptFrame.Body.Span, engine.WireFormat));
                        engine.SetResponse(PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, location: 0x04, sequence: 2));
                        break;

                    case DuelMessageId.SelectPosition:
                        var pos = Assert.IsType<PositionPrompt>(DuelPromptDecoder.Decode(promptFrame.Id, promptFrame.Body.Span, engine.WireFormat));
                        engine.SetResponse(PositionPrompt.BuildResponse(chosenPosition: 0x01)); // FaceUpAttack
                        break;

                    case DuelMessageId.SelectIdleCmd:
                        var idle = Assert.IsType<IdleCmdPrompt>(DuelPromptDecoder.Decode(promptFrame.Id, promptFrame.Body.Span, engine.WireFormat));
                        if (!summoned && idle.Summonable.Count > 0)
                        {
                            summoned = true;
                            engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 0, index: 0));
                        }
                        else if (summoned && !activated && idle.Activatable.Count > 0)
                        {
                            activated = true;
                            engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 5, index: 0));
                        }
                        else
                        {
                            engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 7, index: 0));
                        }
                        break;

                    default:
                        Assert.Fail($"Unexpected prompt {promptFrame.Id} on core {factory.CoreKind}.");
                        break;
                }
            }

            Assert.True(summoned, $"Core {factory.CoreKind} never Normal Summoned #91002001.");
            Assert.True(activated, $"Core {factory.CoreKind} never activated #91002001 ignition effect.");
            Assert.Equal((byte)0, winner);

            // 验证三核严格入链与伤害结算轨迹：Summoning -> Summoned -> Chaining -> PayLpCost -> Chained -> ChainSolving -> Damage -> Win
            int idxChaining = timeline.IndexOf(DuelMessageId.Chaining);
            int idxPayCost = timeline.IndexOf(DuelMessageId.PayLpCost);
            int idxChained = timeline.IndexOf(DuelMessageId.Chained);
            int idxDamage = timeline.IndexOf(DuelMessageId.Damage);
            int idxWin = timeline.IndexOf(DuelMessageId.Win);

            Assert.True(idxChaining >= 0 && idxPayCost > idxChaining && idxChained > idxPayCost && idxDamage > idxChained && idxWin > idxDamage,
                $"Core {factory.CoreKind} violated chain/cost/damage order: [{string.Join(", ", timeline)}]");
        }
    }

    [Fact]
    public void AllThreeNativeCores_SupportFourSeatTagDuelLoadingAndTurnTransitionWithoutBoundsCorruption()
    {
        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91001001, Type = 0x11, Attribute = 0x10, Race = 0x2UL, Level = 4, Attack = 1800, Defense = 1200, Name = "Tag Mage" },
        ]);

        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = MinimalOcgConstantsLua,
            ["utility.lua"] = "",
            ["procedure.lua"] = "",
        });

        foreach (IDuelEngineFactory factory in NativeDuelEngineCatalog.CreateFactories())
        {
            using IDuelEngine engine = factory.Create(
                new DuelEngineOptions
                {
                    CoreKind = factory.CoreKind,
                    IsTagDuel = true,
                    Seed = Xoshiro256Seed.FromSingleSeed(424242UL),
                    StartLpTeamA = 16000,
                    StartLpTeamB = 16000,
                    StartHand = 5,
                    DrawCount = 1,
                },
                catalog,
                scripts);

            // 检验越界席位号 (>= 4) 在托管层被立即拒绝，绝不流入 C++
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                engine.AddCard(91001001, owner: 4, player: 0, LocationDeck, sequence: 0, PositionFaceDownDefense));

            // 4 个席位 (0=A1, 1=A2, 2=B1, 3=B2) 各自装载 10 张主卡组
            for (byte seat = 0; seat < 4; seat++)
            {
                for (byte i = 0; i < 10; i++)
                {
                    engine.AddCard(91001001, owner: seat, player: seat, LocationDeck, sequence: i, PositionFaceDownDefense);
                }
            }

            engine.StartDuel();

            var seen = new List<DuelMessageId>();
            int turnsSeen = 0;
            for (int step = 0; step < 48 && turnsSeen < 2; step++)
            {
                DuelStepResult res = engine.Process();
                IReadOnlyList<DecodedDuelMessage> frames = engine.WireFormat == DuelWireFormat.Classic
                    ? ClassicMessageReader.ParseAll(res.RawMessages)
                    : ModernTlvFrameReader.ParseAll(res.RawMessages);

                foreach (DecodedDuelMessage f in frames)
                {
                    seen.Add(f.Id);
                    if (f.Id == DuelMessageId.NewTurn)
                    {
                        turnsSeen++;
                    }
                }

                if (res.Status == DuelStepStatus.AwaitingPrompt && frames.Count > 0)
                {
                    DecodedDuelMessage last = frames[^1];
                    if (last.Id == DuelMessageId.SelectChain)
                    {
                        engine.SetResponse(ChainPrompt.BuildCancelResponse());
                    }
                    else if (last.Id == DuelMessageId.SelectIdleCmd)
                    {
                        engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 7)); // End Turn -> triggers Turn 2 & TagSwap!
                    }
                }
            }

            Assert.Equal(2, turnsSeen);
            if (factory.CoreKind == DuelCoreKind.YgoClassic)
            {
                Assert.Contains(DuelMessageId.TagSwap, seen);
            }
        }
    }
}
