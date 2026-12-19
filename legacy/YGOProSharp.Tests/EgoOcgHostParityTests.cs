using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class EgoOcgHostParityTests
{
    [Fact]
    public void LuaDamageAndRecoveryAreReservedUntilRDCompleteAndResolveAsOneBatch()
    {
        using EgoOcgRuntime runtime = new();
        using var session = runtime.CreateSession(new EgoDuelOptions());
        var duel = session.Duel;
        Assert.False(duel.LuaBridge.DuelCheckTiming((uint)EgoTiming.Damage));
        Assert.True(session.LoadScriptSource("batch.lua", """
            Duel.Damage(0, 8000, REASON_EFFECT, true)
            Duel.Recover(0, 200, REASON_EFFECT, true)
            Duel.Damage(1, 1500, REASON_EFFECT, true)
            """));
        Assert.Equal(8000, duel.Players[0].LifePoints);
        Assert.Equal(8000, duel.Players[1].LifePoints);
        Assert.Empty(duel.PendingEvents.OfType<EgoLifePointsChangedEvent>());
        Assert.True(session.LoadScriptSource("finish.lua", "Duel.RDComplete()"));
        Assert.False(duel.IsEnded);
        Assert.Equal(200, duel.Players[0].LifePoints);
        Assert.Equal(6500, duel.Players[1].LifePoints);
        Assert.True(duel.LuaBridge.DuelCheckTiming((uint)EgoTiming.Damage));
        Assert.True(duel.LuaBridge.DuelCheckTiming((uint)EgoTiming.Recover));
        Assert.False(duel.LuaBridge.DuelCheckTiming((uint)EgoTiming.Attack));
        duel.LuaBridge.DuelRDComplete();
        Assert.Equal(3, duel.PendingEvents.OfType<EgoLifePointsChangedEvent>().Count());
        duel.Damage(1, 6500, EgoReason.Effect, isStep: true);
        duel.Damage(0, 200, EgoReason.Effect, isStep: true);
        duel.CompleteDamageAndRecovery();
        Assert.True(duel.IsEnded);
        Assert.Equal(2, duel.Winner);
        Assert.Equal(EgoWinReason.LpZero, duel.WinReason);
    }

    [Fact]
    public void SeedSequenceMatchesStandardMtAndClassicFactoryDistinguishesV1FromV2()
    {
        // 独立 C++ std::seed_seq + std::mt19937 输出，第二组由单种子 42 展开。
        uint[] expected = [455720168, 2943629490, 3808344788, 1496253143, 3976098616, 3260084209, 3407291303, 1368678090];
        uint[] expanded = [473436373, 17268540, 510365946, 1087503640, 3230880951, 3930822181, 423900623, 2451572380];
        using EgoOcgRuntime runtime = new(() => null);
        using var v2 = (EgoDuelSession)runtime.Create([1, 2, 3, 4, 5, 6, 7, 8]);
        using var single = (EgoDuelSession)runtime.Create(42);
        using var legacy = (EgoDuelSession)runtime.CreateLegacy(42);
        Assert.Equal(1608637542U, legacy.Duel.Rng.NextUInt32());
        foreach (uint value in expected) Assert.Equal(value, v2.Duel.Rng.NextUInt32());
        foreach (uint value in expanded) Assert.Equal(value, single.Duel.Rng.NextUInt32());
        Assert.Throws<ArgumentException>(() => runtime.Create([1U, 2U]));
        var rng = new EgoMt19937Rng(42);
        Assert.Equal(1608637542, rng.NextRange(int.MinValue, int.MaxValue));
        Assert.Equal(5, rng.NextRange(5, 5));
        Assert.Equal(4083286876U, rng.NextUInt32());
        int[] deck = [0, 1, 2, 3, 4];
        new EgoMt19937Rng(42).Shuffle(deck);
        Assert.Equal([2, 4, 3, 0, 1], deck);
    }

    [Fact]
    public void ModernCreationReaderLifetimeAndExactPlacementArePerDuel()
    {
        using EgoOcgRuntime runtime = new(() => null);
        Assert.Equal(new Version(11, 0), EgoOcgRuntime.GetVersion());
        int callbacks = 0;
        var options = new EgoDuelOptions { Profile = EgoApiProfile.Kcg, Flags = EgoDuelFlags.ModeMr4 };
        Assert.Equal(EgoDuelCreationStatus.NullDataReader, runtime.CreateDuel([], options, out _));
        options = options with
        {
            CardReader = code => new EgoCardData
            {
                Code = code, SignedLevel = -8, Attribute = 0x80, Ot = 5, SetCodes = [0xAA, 0xBB],
                Type = (uint)(CardType.Monster | CardType.Normal), Attack = 100
            },
            CardReaderDone = data => { callbacks++; data.SetCodes[0] = 0; data.Ot = 0; },
            CardCodes = () => [11, 10, 11, 0]
        };
        Assert.Equal(EgoDuelCreationStatus.NullScriptReader, runtime.CreateDuel([], options, out _));
        options = options with { ScriptReader = _ => null };
        Assert.Equal(EgoDuelCreationStatus.NullRngSeed, runtime.CreateDuel([0, 0, 0, 0], options, out _));
        Assert.Equal(EgoDuelCreationStatus.Success, runtime.CreateDuel([1, 2, 3, 4], options, out var created));
        using var session = Assert.IsType<EgoDuelSession>(created);
        Assert.Equal(4, session.Duel.MasterRule);
        Assert.Equal([10U, 11U], session.Duel.EnumerateCardCodes());
        var info = new EgoNewCardInfo(1, 0, 11, 0, CardLocation.MonsterZone, 5, CardPosition.FaceUpAttack);
        EgoCard card = Assert.IsType<EgoCard>(session.AddCard(info));
        Assert.Equal(1, card.Owner);
        Assert.Equal(0, card.Controller);
        Assert.Equal(-8, unchecked((int)card.GetLevel()));
        Assert.Equal(0, card.GetTributeRequirement().MinTributes);
        Assert.Equal(5U, card.Data.Ot);
        Assert.False(card.IsStatus(EgoCardStatus.ProcComplete));
        Assert.True(card.IsStatus(EgoCardStatus.EffectEnabled));
        Assert.Equal(0xAA, card.Data.SetCodes[0]);
        Assert.Null(session.AddCard(info));
        Assert.Null(session.AddCard(info with { Controller = 1, Sequence = 6 }));
        Assert.Null(session.AddCard(info with { Location = CardLocation.Onfield }));
        Assert.Null(session.AddCard(info with { Duelist = 1 }));
        Assert.Equal(1, callbacks);
        var reserve = info with { Duelist = 2, Location = CardLocation.Deck };
        Assert.Equal(0, session.AddCard(reserve)!.Sequence);
        Assert.Equal(1, session.AddCard(reserve)!.Sequence);
        Assert.Equal(3, callbacks);
        Assert.Equal(0U, session.QueryCount(1, CardLocation.Deck));
        Assert.Equal(3, session.Duel.Players[1].PlayerCount);
    }

    [Fact]
    public void KcgTeamTurnsAndMoveTurnCountPreserveActiveSeatAndPhase()
    {
        using EgoOcgRuntime runtime = new(() => null);
        using var session = runtime.CreateKcgStyle([1, 2, 3, 4], EgoDuelFlags.ModeMr5 | EgoDuelFlags.TagNoSwap);
        session.InitPlayers(8000, 0, 0);
        session.AddTagCard(81, 0, CardLocation.Deck);
        session.AddTagCard(82, 1, CardLocation.Deck);
        session.Start();
        WaitForInput();
        var bytes = session.GetMessageBytes();
        Assert.NotEmpty(bytes);
        Assert.Equal(bytes, session.GetMessageBytes());
        Assert.Equal(bytes, EgoMessageBuffer.EncodeFramedBytes(session.GetMessageFrames()));
        End();
        Assert.Equal(0, session.Duel.TurnPlayer);
        Assert.False(Assert.IsType<EgoIdlePrompt>(session.Duel.CurrentPrompt).CanEnterBattle);
        Assert.Equal(1, session.Duel.Players[0].ActiveDuelistIndex);
        End();
        Assert.Equal(1, session.Duel.TurnPlayer);
        Assert.True(Assert.IsType<EgoIdlePrompt>(session.Duel.CurrentPrompt).CanEnterBattle);
        var prompt = session.Duel.CurrentPrompt;
        session.Duel.MoveTurnCount();
        Assert.Same(prompt, session.Duel.CurrentPrompt);
        Assert.Equal(4, session.Duel.GetTurnCount());
        Assert.Equal(2, session.Duel.GetTurnCount(0));
        Assert.Equal(2, session.Duel.GetTurnCount(1));
        Assert.Equal(new byte[] { 40, 3, 0, 0, 0 }, session.GetMessageFrames()[^1].RawMessage);
        void WaitForInput()
        {
            for (int i = 0; i < 32; i++)
            {
                if (session.ProcessModern() == EgoDuelStatus.Awaiting) return;
            }
            Assert.Fail("未能到达下一处输入请求。");
        }
        void End()
        {
            session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
            WaitForInput();
            Assert.Empty(Assert.IsType<EgoChainPrompt>(session.Duel.CurrentPrompt).Candidates);
            session.SetResponse(-1);
            WaitForInput();
        }
    }

    [Fact]
    public void ChainSkillResolvesThroughTheHostAndRefreshesTheIdleMenu()
    {
        using var duel = new EgoDuel(new EgoDuelOptions { Team0StartHand = 0, Team1StartHand = 0 });
        var skill = duel.RegisterSkill(0, new EgoSkillDefinition
        {
            Key = "one_shot", Name = "一回合一次", Speed = EgoSkillSpeed.Chain,
            Actions = [new DamageAction(EgoTargetPlayer.Opponent, 500)]
        });
        duel.Step();
        Assert.Contains(skill, Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt).ActivatableSkills!);
        Assert.True(duel.ActivateSkill(0, skill));
        Assert.False(duel.ActivateSkill(0, skill));
        Assert.Equal(7500, duel.Players[1].LifePoints);
        Assert.Equal(1, skill.UsesThisDuel);
        Assert.Empty(duel.CurrentChain);
        Assert.DoesNotContain(skill, Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt).ActivatableSkills ?? []);
    }
}
