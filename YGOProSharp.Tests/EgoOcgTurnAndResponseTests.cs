using YGOProSharp.Abstractions.Ocg.Enums;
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

    private static EgoEffect AddEffect(EgoDuel duel, EgoCard card, EgoEffectCode code)
    {
        EgoEffect effect = duel.CreateEffect(card);
        effect.Code = code;
        effect.Type = EgoEffectType.Single;
        effect.IntValue = 1;
        card.RegisterEffect(effect);
        return effect;
    }

    [Fact]
    public void EndPhaseCountsOnceAndUsesTheOutgoingPlayer()
    {
        using EgoDuel duel = CreateDuel();
        EgoCard card = duel.AddCard(901, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        duel.Step();
        EgoEffect boost = duel.AddAttackModifier(card, 500);
        boost.SetOfficialReset(EgoResetFlags.PhaseEnd, 2);
        card.RegisterFlagEffect(10, EgoResetFlags.PhaseEnd | EgoResetFlags.OppoTurn, EgoEffectFlag.None, 1);
        var field = duel.CreateGlobalEffect();
        field.SetOfficialReset(EgoResetFlags.PhaseEnd, 2);
        duel.RegisterFieldEffect(field, 0);
        duel.RegisterPlayerFlagEffect(1, 11, EgoResetFlags.Phase | (EgoResetFlags)DuelPhase.Standby, EgoEffectFlag.None, 1);

        EndTurn(duel);
        Assert.Equal(1, duel.TurnPlayer);
        Assert.Equal(2000, card.GetAttack());
        Assert.Equal(1, boost.ResetCount);
        Assert.Equal(1, field.ResetCount);
        Assert.Equal(1, card.GetFlagEffect(10));
        Assert.Equal(0, duel.GetPlayerFlagEffect(1, 11));
        EndTurn(duel);
        Assert.Equal(1500, card.GetAttack());
        Assert.False(field.IsActive);
        Assert.Equal(0, card.GetFlagEffect(10));
    }

    [Fact]
    public void SkippedTurnStillSendsNewTurnAndConsumesItsPhaseResets()
    {
        using EgoDuel duel = CreateDuel();
        duel.Step();
        EgoEffect skip = duel.CreateGlobalEffect();
        skip.Type = EgoEffectType.Field;
        skip.Property |= EgoEffectFlag.PlayerTarget;
        skip.TargetRangeSelf = 1;
        skip.Code = EgoEffectCode.SkipTurn;
        skip.SetOfficialReset(EgoResetFlags.PhaseEnd | EgoResetFlags.SelfTurn);
        duel.RegisterFieldEffect(skip, 1);
        duel.RegisterPlayerFlagEffect(1, 12, EgoResetFlags.Phase | (EgoResetFlags)DuelPhase.Standby, EgoEffectFlag.None, 1);
        EndTurn(duel);
        Assert.Equal(3, duel.TurnCount);
        Assert.Equal(0, duel.TurnPlayer);
        Assert.Equal([0, 1, 0], duel.PendingEvents.OfType<EgoTurnStartedEvent>().Select(e => e.TurnPlayer));
        Assert.Equal(0, duel.GetPlayerFlagEffect(1, 12));
        EndTurn(duel);
        Assert.Equal(1, duel.TurnPlayer);
    }

    [Fact]
    public void TagRotationStillHandsControlBackToAPlayerWithNoCards()
    {
        using EgoDuel duel = CreateDuel();
        EgoCard ally = duel.AddTagCard(901, 0, CardLocation.Deck);
        EgoCard enemy = duel.AddTagCard(902, 1, CardLocation.Deck);
        duel.Step();

        // 两名首发的手牌、主卡组与额外卡组都为空，仍然占有各自的轮换席位。
        EndTurn(duel);
        Assert.Same(enemy, Assert.Single(duel.Players[1].MainDeck));
        EndTurn(duel);
        Assert.Same(ally, Assert.Single(duel.Players[0].MainDeck));
        EndTurn(duel);
        Assert.Empty(duel.Players[1].MainDeck);
        EndTurn(duel);
        Assert.Empty(duel.Players[0].MainDeck);
        Assert.Equal([1, 0, 1, 0], duel.PendingEvents.OfType<EgoTagSwappedEvent>().Select(e => e.Player));
    }

    [Fact]
    public void SkippingEndPhaseDoesNotSendPhaseOrLeaveTheSkipActive()
    {
        using EgoDuel duel = CreateDuel();
        duel.Step();
        duel.LuaBridge.DuelSkipPhase(0, DuelPhase.End, EgoResetFlags.PhaseEnd);
        EndTurn(duel);
        Assert.Equal(1, duel.TurnPlayer);
        Assert.DoesNotContain(duel.PendingEvents, e => e is EgoPhaseChangedEvent { Phase: DuelPhase.End });
        Assert.False(duel.IsPlayerAffectedByEffect(0, EgoEffectCode.SkipEp));
    }

    [Fact]
    public void LeavingBattleForEndStillResolvesBattleEndWithoutMain2()
    {
        using EgoDuel duel = CreateDuel();
        duel.Step();
        Respond(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        duel.RegisterPlayerFlagEffect(0, 13, EgoResetFlags.Phase | (EgoResetFlags)DuelPhase.Battle, EgoEffectFlag.None, 1);
        Respond(duel, EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.ToEndPhase));
        DuelPhase[] phases = duel.PendingEvents.OfType<EgoPhaseChangedEvent>().Select(e => e.Phase).ToArray();
        Assert.Contains(DuelPhase.Battle, phases);
        Assert.DoesNotContain(DuelPhase.Main2, phases);
        Assert.Equal(0, duel.GetPlayerFlagEffect(0, 13));
    }

    [Fact]
    public void UntargetableMonsterStillBlocksDirectAttacks()
    {
        using EgoDuel duel = CreateDuel();
        duel.AddCard(901, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        EgoCard defender = duel.AddCard(902, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        AddEffect(duel, defender, EgoEffectCode.CannotBeBattleTarget);
        duel.Step();
        Respond(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        Assert.Empty(Assert.IsType<EgoBattlePrompt>(duel.CurrentPrompt).Attackable);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DirectAttackChoiceDoesNotForceAMonsterTarget(bool direct)
    {
        using EgoDuel duel = CreateDuel();
        EgoCard attacker = duel.AddCard(901, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        EgoCard defender = duel.AddCard(902, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpDefence);
        AddEffect(duel, attacker, EgoEffectCode.DirectAttack);
        AddEffect(duel, attacker, EgoEffectCode.ExtraAttackMonster);
        duel.Step();
        Respond(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        Respond(duel, EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack));
        Assert.Equal(31U, Assert.IsType<EgoYesNoPrompt>(duel.CurrentPrompt).Description);
        Respond(duel, direct ? 1 : 0);
        if (!direct)
        {
            Assert.IsType<EgoAttackTargetPrompt>(duel.CurrentPrompt);
            duel.SetResponse(EgoResponseDecoder.EncodeCardSelection(0));
            duel.Step();
        }
        Assert.Equal(direct ? 6500 : 8000, duel.Players[1].LifePoints);
        Assert.Equal(direct ? CardLocation.MonsterZone : CardLocation.Grave, defender.Location);
        Assert.Empty(Assert.IsType<EgoBattlePrompt>(duel.CurrentPrompt).Attackable);
    }

    [Fact]
    public void ReplayAfterANewDefenderHintsTheNewTargetSelection()
    {
        using var duel = CreateDuel();
        var attacker = duel.AddCard(901, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var trigger = duel.CreateEffect(attacker);
        trigger.Type = EgoEffectType.Single | EgoEffectType.TriggerOptional;
        trigger.Code = EgoEffectCode.EventAttackAnnounce;
        trigger.Operation = ctx =>
        {
            ctx.Duel.AddCard(902, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpDefence);
            ctx.Duel.AddCard(903, 1, 1, CardLocation.MonsterZone, 1, CardPosition.FaceUpDefence);
        };
        attacker.RegisterEffect(trigger);
        duel.Step();
        Respond(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        Respond(duel, EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack));
        Assert.Same(trigger, Assert.Single(Assert.IsType<EgoChainPrompt>(duel.CurrentPrompt).Candidates));
        Respond(duel, 0);
        Assert.Equal(30U, Assert.IsType<EgoYesNoPrompt>(duel.CurrentPrompt).Description);
        duel.Messages.Clear();
        Respond(duel, 1);
        Assert.Equal(2, Assert.IsType<EgoCardSelectPrompt>(duel.CurrentPrompt).Candidates.Count);
        var frames = duel.Messages.DrainFrames().ToArray();
        Assert.Equal(new byte[] { (byte)GameMessage.Hint, 3, 0, 0x25, 2, 0, 0 }, frames[^2].RawMessage);
        Assert.Equal(GameMessage.SelectCard, frames[^1].MessageType);
        duel.SetResponse(EgoResponseDecoder.EncodeCardSelection(1));
        duel.Step();
        Assert.Equal(903U, Assert.Single(duel.Players[1].Grave).Data.Code);
    }

    [Fact]
    public void IgnoredMonsterAllowsDirectAttackWithoutAReplay()
    {
        using EgoDuel duel = CreateDuel();
        duel.AddCard(901, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        EgoCard defender = duel.AddCard(902, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        AddEffect(duel, defender, EgoEffectCode.IgnoreBattleTarget);
        duel.Step();
        Respond(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        Respond(duel, EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack));
        Assert.Equal(6500, duel.Players[1].LifePoints);
        Assert.IsType<EgoBattlePrompt>(duel.CurrentPrompt);
    }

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
    public void EmptySelectionAndTypedSelectionsKeepTheirOwnMeaning()
    {
        using EgoDuel duel = CreateDuel();
        EgoCard[] candidates = [duel.AddCard(901, 0, 0, CardLocation.Hand), duel.AddCard(902, 0, 0, CardLocation.Hand)];
        Assert.True(EgoResponseDecoder.TrySelectCards([0], 0, candidates, 0, 1, out var none));
        Assert.Empty(none);
        Assert.True(EgoResponseDecoder.TrySelectCards([], 1, candidates, 1, 1, out var byIndex));
        Assert.Same(candidates[1], Assert.Single(byIndex));
        foreach (var encoding in Enum.GetValues<EgoCardSelectionEncoding>())
        {
            byte[] data = EgoResponseDecoder.EncodeTypedCardSelection(encoding, [1]);
            Assert.True(EgoResponseDecoder.TrySelectCards(data, (int)encoding, candidates, 1, 1, out var picked));
            Assert.Same(candidates[1], Assert.Single(picked));
            byte[] invalid = EgoResponseDecoder.EncodeTypedCardSelection(encoding, [3]);
            Assert.False(EgoResponseDecoder.TrySelectCards(invalid, (int)encoding, candidates, 1, 1, out var rejected));
            Assert.Empty(rejected);
        }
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
