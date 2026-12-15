using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Protocol;
using YGOProSharp.NativeApi.Edo;
using YGOProSharp.NativeApi.Kcg;

namespace YGOProSharp.Tests;

/// <summary>使用相同初始牌序与客户端响应，对照真实内核的通召、攻击和战斗破坏。</summary>
public sealed class EgoOcgNativeSummonTests
{
    private const uint Defender = 98500012;
    private const uint Attacker = 98500112;
    private static int Attack(uint code, int? defenderAttack) => code < 98500100 ? defenderAttack ?? 1500 : 2000;

    [Fact]
    public void NegatedAttackDoesNotCancelTheNextClassicDeclaration()
    {
        using var duel = new EgoDuel(new EgoDuelOptions
        {
            Profile = EgoApiProfile.Classic, PromptEmptyChains = false,
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.AttackFirstTurn,
            Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
            CardReader = id => EgoCardData.CreateSimpleMonster(id, 2000, 1000, isEffect: true)
        });
        var attacker = duel.AddCard(Attacker, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var trigger = duel.CreateEffect(attacker);
        trigger.Type = EgoEffectType.Single | EgoEffectType.TriggerForced;
        trigger.Code = EgoEffectCode.EventAttackAnnounce;
        trigger.Condition = ctx => ctx.Duel.TurnCount == 1;
        trigger.Operation = ctx => ctx.Duel.NegateAttack();
        attacker.RegisterEffect(trigger);

        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        Respond((int)EgoIdleCommand.ToBattlePhase);
        Respond((int)EgoBattleCommand.Attack);
        Assert.Equal(8000, duel.Players[1].LifePoints);
        Assert.Empty(Assert.IsType<EgoBattlePrompt>(duel.CurrentPrompt).Attackable);
        Respond((int)EgoBattleCommand.ToEndPhase);
        Respond((int)EgoIdleCommand.ToEndPhase);
        Assert.Equal(3, duel.TurnCount);
        Respond((int)EgoIdleCommand.ToBattlePhase);
        Respond((int)EgoBattleCommand.Attack);
        Assert.Equal(6000, duel.Players[1].LifePoints);

        void Respond(int response)
        {
            duel.SetResponse(response);
            Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        }
    }

    // 不依赖原生库。放弃选发与实际入链后都要继续原战斗，不能把响应误当成下一条攻击命令。
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AttackTriggerCanNegateOrPass(bool activate)
    {
        using var duel = new EgoDuel(new EgoDuelOptions
        {
            Profile = EgoApiProfile.Edo, Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.AttackFirstTurn,
            Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
            CardReader = id => EgoCardData.CreateSimpleMonster(id, 2000, 1000, isEffect: true)
        });
        var attacker = duel.AddCard(Attacker, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var trigger = duel.CreateEffect(attacker);
        trigger.Type = EgoEffectType.Single | EgoEffectType.TriggerOptional;
        trigger.Code = EgoEffectCode.EventAttackAnnounce;
        trigger.Operation = ctx => ctx.Duel.NegateAttack();
        attacker.RegisterEffect(trigger);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        Respond(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        Respond(-1);
        Assert.IsType<EgoBattlePrompt>(duel.CurrentPrompt);
        Respond(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack));
        Assert.Same(trigger, Assert.Single(Assert.IsType<EgoChainPrompt>(duel.CurrentPrompt).Candidates));
        Respond(activate ? 0 : -1);
        Assert.Equal(EgoChainContinuation.AttackDeclaration, Assert.IsType<EgoChainPrompt>(duel.CurrentPrompt).Continuation);
        for (int i = 0; i < 20 && duel.CurrentPrompt is EgoChainPrompt chain; i++)
        {
            Assert.Empty(chain.Candidates);
            Respond(-1);
        }
        Assert.Empty(Assert.IsType<EgoBattlePrompt>(duel.CurrentPrompt).Attackable);
        Assert.Equal(activate ? 8000 : 6000, duel.Players[1].LifePoints);
        Assert.Equal(activate ? 0 : 1, duel.PendingEvents.OfType<EgoBattleCalculatedEvent>().Count());

        void Respond(int response)
        {
            duel.SetResponse(response);
            Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        }
    }

    [Theory]
    [InlineData(1500)]
    [InlineData(2000)]
    [InlineData(2500)]
    [InlineData(null)]
    public void EdoSummonsAndBattleAgreeWithNative(int? defenderAttack)
    {
        RequireRuntime("ocgcore_edo");
        using var native = EdoDuelSession.Create(new EdoDuelOptions
        {
            Seed = [1, 2, 3, 4], Flags = EdoDuelFlags.ModeMr5, ScriptReader = _ => null,
            CardReader = id => new EdoCardData
            {
                Code = id, Type = EdoCardType.Monster | EdoCardType.Normal, Level = 4,
                Race = EdoRace.Warrior, Attribute = EdoAttribute.Light, Attack = Attack(id, defenderAttack), Defense = 1000
            }
        });
        Compare(EgoApiProfile.Edo, defenderAttack, (code, p) => native.AddCard(code, p, p, EdoLocation.Deck), native.Start,
            () => (EgoDuelStatus)native.Process(), () => native.GetMessageFrames().Select(f => f.RawPayload),
            bytes => native.SetResponse(bytes), native.QueryField, q => native.QueryLocation(new EdoQueryInfo
            {
                Controller = q.Controller, Location = (EdoLocation)q.Location, Flags = (EdoQueryFlags)q.Flags
            }));
    }

    [Theory]
    [InlineData(1500)]
    [InlineData(2000)]
    [InlineData(2500)]
    [InlineData(null)]
    public void KcgSummonsAndBattleAgreeWithNative(int? defenderAttack)
    {
        RequireRuntime("ocgcore_kcg");
        using var native = KcgDuelSession.Create(new KcgDuelOptions
        {
            Seed = [1, 2, 3, 4], Flags = KcgDuelFlags.ModeMr5, ScriptReader = _ => null,
            CardReader = id => new KcgCardData
            {
                Code = id, Type = KcgCardType.Monster | KcgCardType.Normal, Level = 4,
                Race = KcgRace.Warrior, Attribute = KcgAttribute.Light, Attack = Attack(id, defenderAttack), Defense = 1000
            }
        });
        Compare(EgoApiProfile.Kcg, defenderAttack, (code, p) => native.AddCard(code, p, p, KcgLocation.Deck), native.Start,
            () => (EgoDuelStatus)native.Process(), () => native.GetMessageFrames().Select(f => f.RawPayload),
            bytes => native.SetResponse(bytes), native.QueryField, q => native.QueryLocation(new KcgQueryInfo
            {
                Controller = q.Controller, Location = (KcgLocation)q.Location, Flags = (KcgQueryFlags)q.Flags
            }));
    }

    private static void RequireRuntime(string library)
    {
        string file = OperatingSystem.IsWindows() ? library + ".dll" :
            OperatingSystem.IsMacOS() ? $"lib{library}.dylib" : $"lib{library}.so";
        Assert.SkipUnless(File.Exists(Path.Combine(AppContext.BaseDirectory, file)) ||
            File.Exists(Path.Combine(AppContext.BaseDirectory, "runtimes", RuntimeInformation.RuntimeIdentifier, "native", file)),
            $"当前平台未部署 {file}。");
    }

    private static void Compare(EgoApiProfile profile, int? defenderAttack, Action<uint, byte> add, Action start,
        Func<EgoDuelStatus> process, Func<IEnumerable<byte[]>> read, Action<byte[]> respond,
        Func<byte[]> field, Func<EgoQueryInfo, byte[]> region)
    {
        using var ego = new EgoDuelSession(new EgoDuelOptions
        {
            Profile = profile, Rng = new EgoXoshiro256Rng([1, 2, 3, 4]),
            CardReader = id => EgoCardData.CreateSimpleMonster(id, Attack(id, defenderAttack), 1000)
        });
        for (byte p = 0; p < 2; p++)
        {
            for (uint i = 1; i <= 12; i++)
            {
                uint code = 98500000U + 100U * p + i;
                add(code, p);
                ego.AddCard((int)code, p, CardLocation.Deck);
            }
        }
        start();
        ego.Start();
        CardLocation[] zones = [CardLocation.Deck, CardLocation.Hand, CardLocation.MonsterZone, CardLocation.Grave];
        Check("开局", GameMessage.SelectIdleCmd, 1, DuelPhase.Main1, 5, 5);
        // null 表示先攻玩家不召唤，走后攻直接攻击的分支。
        int hand = defenderAttack.HasValue ? 4 : 5;
        uint? defender = defenderAttack.HasValue ? Defender : null;
        if (defenderAttack.HasValue)
        {
            Send(Int32(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon)));
            Check("先攻选格", GameMessage.SelectPlace, 1, DuelPhase.Main1, 5, 5);
            Send([0, (byte)CardLocation.MonsterZone, 2]);
            Check("先攻通召", GameMessage.SelectIdleCmd, 1, DuelPhase.Main1, 4, 5, Defender);
        }
        Send(Int32(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase)));
        Check("后攻抽卡", GameMessage.SelectIdleCmd, 2, DuelPhase.Main1, hand, 6, defender);
        Send(Int32(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon)));
        Check("后攻选格", GameMessage.SelectPlace, 2, DuelPhase.Main1, hand, 6, defender);
        Send([1, (byte)CardLocation.MonsterZone, 2]);
        Check("后攻通召", GameMessage.SelectIdleCmd, 2, DuelPhase.Main1, hand, 5, defender, Attacker);
        Send(Int32(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase)));
        Check("战斗阶段", GameMessage.SelectBattleCmd, 2, DuelPhase.BattleStep, hand, 5, defender, Attacker);
        Send(Int32(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack)));
        if (defenderAttack.HasValue)
        {
            Check("攻击选卡", GameMessage.SelectCard, 2, DuelPhase.BattleStep, 4, 5, Defender, Attacker);
            Send(EgoResponseDecoder.EncodeTypedCardSelection(EgoCardSelectionEncoding.UInt32Array, [0], 1));
        }
        uint? monster0 = defenderAttack > 2000 ? Defender : null;
        uint? monster1 = defenderAttack >= 2000 ? null : Attacker;
        Check("战斗结算", GameMessage.SelectBattleCmd, 2, DuelPhase.BattleStep, hand, 5, monster0, monster1, true);
        Send(Int32(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.ToMainPhase2)));
        Check("主要阶段二", GameMessage.SelectIdleCmd, 2, DuelPhase.Main2, hand, 5, monster0, monster1, true);
        Send(Int32(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase)));
        Check("第三回合", GameMessage.SelectIdleCmd, 3, DuelPhase.Main1, hand + 1, 5, monster0, monster1, true);

        void Send(byte[] response)
        {
            respond(response);
            ego.SetResponse(response);
        }

        // 每个 Process 返回后立即查询双方卡片，防止一次性结算后再分开发送消息，导致宿主提前看见后续场面。
        byte[] Advance(string stage)
        {
            for (int batch = 0; batch < 100; batch++)
            {
                EgoDuelStatus expected = process();
                EgoDuelStatus actual = ego.ProcessModern();
                byte[][] frames = read().ToArray();
                var managed = ego.GetMessageFrames();
                string label = $"{profile} {stage} 批次 {batch}";
                Assert.True(expected == actual, $"{label} 期望 {expected}，实际 {actual}");
                Assert.True(frames.Length == managed.Count, $"{label} 期望 {frames.Length} 帧，实际 {managed.Count}");
                for (int i = 0; i < frames.Length; i++)
                {
                    Assert.NotEqual((byte)GameMessage.Retry, frames[i][0]);
                    Assert.Equal(frames[i], managed[i].RawMessage);
                }
                Assert.Equal(field(), ego.QueryField());
                for (byte p = 0; p < 2; p++)
                {
                    foreach (var zone in zones)
                    {
                        var query = new EgoQueryInfo(EgoTlvQueryTag.All, p, zone);
                        byte[] left = region(query);
                        byte[] right = ego.QueryLocation(query);
                        if (!left.AsSpan().SequenceEqual(right))
                        {
                            int offset = left.AsSpan().CommonPrefixLength(right);
                            Assert.Fail($"{label} P{p} {zone} 在偏移 {offset} 的查询内容不一致。");
                        }
                    }
                }
                if (expected == EgoDuelStatus.Continue) continue;
                Assert.Equal(EgoDuelStatus.Awaiting, expected);
                Assert.NotEmpty(frames);
                byte[] prompt = frames[^1];
                if (prompt[0] != (byte)GameMessage.SelectChain) return prompt;
                Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(prompt.AsSpan(12)));
                Send(Int32(-1));
            }
            throw new InvalidOperationException($"{profile} {stage} 在 100 步内未收到操作提示。");
        }

        void Check(string stage, GameMessage prompt, int turn, DuelPhase phase, int hand0, int hand1,
            uint? monster0 = null, uint? monster1 = null, bool afterBattle = false)
        {
            byte[] frame = Advance(stage);
            int player = (turn - 1) % 2;
            Assert.Equal(prompt, (GameMessage)frame[0]);
            Assert.Equal(player, frame[1]);
            Assert.Equal(turn, ego.Duel.TurnCount);
            Assert.Equal(player, ego.Duel.TurnPlayer);
            Assert.Equal(phase, ego.Duel.CurrentPhase);
            for (byte p = 0; p < 2; p++)
            {
                var side = ego.Duel.Players[p];
                int damage = p == 0 ? 2000 - (defenderAttack ?? 0) : (defenderAttack ?? 0) - 2000;
                Assert.Equal(afterBattle ? 8000 - Math.Max(0, damage) : 8000, side.LifePoints);
                Assert.Equal(p == 0 ? hand0 : hand1, side.Hand.Count);
                Assert.Equal(turn >= 3 - p ? 6 : 7, side.MainDeck.Count);
                if (afterBattle && (p == 0 ? defenderAttack <= 2000 : defenderAttack >= 2000))
                    Assert.Equal(p == 0 ? Defender : Attacker, Assert.Single(side.Grave).OriginalCode);
                else Assert.Empty(side.Grave);
                if ((p == 0 ? monster0 : monster1) is uint id)
                {
                    var monster = Assert.Single(side.MonsterZones.OfType<EgoCard>());
                    Assert.Same(monster, side.MonsterZones[2]);
                    Assert.Equal(id, monster.OriginalCode);
                    Assert.Equal(CardPosition.FaceUpAttack, monster.Position);
                    Assert.Equal(Attack(id, defenderAttack), monster.GetAttack());
                }
                else Assert.Empty(side.MonsterZones.OfType<EgoCard>());
            }
        }
    }

    private static byte[] Int32(int value)
    {
        byte[] response = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(response, value);
        return response;
    }
}
