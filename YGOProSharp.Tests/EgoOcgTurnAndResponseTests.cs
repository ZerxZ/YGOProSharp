using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.Tests;

public sealed class EgoOcgTurnAndResponseTests
{
    private static EgoDuel CreateDuel(int hand = 0) => new(new EgoDuelOptions
    {
        Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle | EgoDuelFlags.AttackFirstTurn,
        Team0StartHand = hand, Team1StartHand = 0,
        Team0DrawCount = 0, Team1DrawCount = 0,
        CardReader = static code => EgoCardData.CreateSimpleMonster(code, 1500, 1000, 4)
    });

    private static void Respond(EgoDuel duel, int answer)
    {
        duel.SetResponse(answer);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
    }

    private static void EndTurn(EgoDuel duel) =>
        Respond(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));

    [Fact]
    public void ReplayUsesItsOwnQuestionAndDoesNotAnnounceTwice()
    {
        using EgoDuel duel = CreateDuel();
        duel.AddCard(901, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        EgoCard defender = duel.AddCard(902, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        EgoEffect remove = duel.CreateGlobalEffect();
        remove.Type = EgoEffectType.Field | EgoEffectType.Continuous;
        remove.Code = EgoEffectCode.EventAttackAnnounce;
        remove.Operation = ctx => ctx.Duel.SendToGrave(defender, EgoReason.Effect);
        duel.RegisterFieldEffect(remove, 1);
        duel.Step();
        Respond(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        Respond(duel, EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack));
        var replay = Assert.IsType<EgoYesNoPrompt>(duel.CurrentPrompt);
        Assert.Equal(30U, replay.Description);
        Respond(duel, 2);
        Assert.Same(replay, duel.CurrentPrompt);
        Respond(duel, 1);
        Assert.Equal(6500, duel.Players[1].LifePoints);
        Assert.Single(duel.PendingEvents.OfType<EgoAttackAnnouncedEvent>());
    }

    [Fact]
    public void InvalidDiscardRetriesInsteadOfTreatingCountAsCardIndex()
    {
        using EgoDuel duel = CreateDuel(7);
        for (uint code = 901; code <= 907; code++)
            duel.AddCard(code, 0, 0, CardLocation.Deck);
        duel.Step();
        EndTurn(duel);
        var prompt = Assert.IsType<EgoCardSelectPrompt>(duel.CurrentPrompt);
        EgoCard chosen = prompt.Candidates[4];
        foreach (byte[] invalid in new byte[][] { [], [1], [1, 99], [2, 0, 0] })
        {
            duel.SetResponse(invalid);
            Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
            Assert.Same(prompt, duel.CurrentPrompt);
            Assert.IsType<EgoRetryEvent>(duel.PendingEvents.Last());
            Assert.Empty(duel.Players[0].Grave);
        }
        duel.SetResponse(EgoResponseDecoder.EncodeCardSelection(4));
        duel.Step();
        Assert.Same(chosen, Assert.Single(duel.Players[0].Grave));
        Assert.Equal(1, duel.TurnPlayer);
    }

    [Fact]
    public void PositionRequiresOneAllowedBitAndResumesWithoutPostingToTheBlockedCaller()
    {
        using EgoDuel duel = CreateDuel(1);
        EgoCard card = duel.AddCard(901, 0, 0, CardLocation.Deck);
        duel.Start(duel.Flags | EgoDuelFlags.NormalSummonFaceupDef);
        duel.Step();
        var original = SynchronizationContext.Current;
        var context = new RecordingContext();
        try
        {
            SynchronizationContext.SetSynchronizationContext(context);
            Respond(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon));
            var prompt = Assert.IsType<EgoPositionPrompt>(duel.CurrentPrompt);
            Respond(duel, (int)CardPosition.FaceUp);
            Assert.Same(prompt, duel.CurrentPrompt);
            Assert.Equal(CardLocation.Hand, card.Location);
            Respond(duel, (int)CardPosition.FaceUpDefence);
            Assert.Equal(CardPosition.FaceUpDefence, card.Position);
            Assert.Same(context, SynchronizationContext.Current);
            Assert.Equal(0, context.Posts);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(original);
        }
    }

    // 测试时允许线程池执行被投递的工作，避免回归时整个测试进程卡死。
    private sealed class RecordingContext : SynchronizationContext
    {
        public int Posts;
        public override void Post(SendOrPostCallback d, object? state)
        {
            Interlocked.Increment(ref Posts);
            base.Post(d, state);
        }
    }
}
