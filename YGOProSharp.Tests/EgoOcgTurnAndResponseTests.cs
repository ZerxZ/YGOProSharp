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
        CardReader = static code => code == 903 ? EgoCardData.CreateSimpleTrap(code)
            : EgoCardData.CreateSimpleMonster(code, 1500, 1000, 4)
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
        VerifyBattleTriggers(activate: false);
        VerifyBattleTriggers(activate: true);
        VerifyAttackResponsePriority();
        VerifyBattleReplacement();
    }

    private static void VerifyAttackResponsePriority()
    {
        using var duel = CreateDuel();
        var attacker = duel.AddCard(901, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var resolved = new List<int>();
        for (int i = 0; i < 2; i++)
        {
            var trap = duel.AddCard(903, 1, 1, CardLocation.SpellZone, i, CardPosition.FaceDown);
            var mirror = duel.CreateEffect(trap);
            mirror.Type = EgoEffectType.Activate;
            mirror.Code = EgoEffectCode.EventAttackAnnounce;
            mirror.Condition = ctx => ctx.EventGroup?.Contains(attacker) == true && ctx.EventPlayer == 0;
            mirror.Operation = ctx => resolved.Add(ctx.TriggerPlayer);
            trap.RegisterEffect(mirror);
        }
        var protect = duel.CreateEffect(attacker);
        protect.Type = EgoEffectType.QuickOptional;
        protect.Code = EgoEffectCode.EventChainActivated;
        protect.Condition = ctx => ctx.Duel.CurrentChain.Count == 1;
        protect.Operation = ctx => resolved.Add(ctx.TriggerPlayer);
        attacker.RegisterEffect(protect);

        duel.Step();
        Respond(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        Respond(duel, EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack));
        // 镜反 → 攻方保护 → 第二张镜反。先让攻方响应，守方再次取得优先权时宣言仍有效。
        foreach (int player in new[] { 1, 0, 1 })
        {
            var prompt = Assert.IsType<EgoChainPrompt>(duel.CurrentPrompt);
            Assert.False(prompt.IsSegocPrompt);
            Assert.Equal(player, prompt.Player);
            Respond(duel, 0);
        }
        Assert.Equal([1, 0, 1], resolved);
        Assert.IsType<EgoBattlePrompt>(duel.CurrentPrompt);
        Assert.Single(duel.PendingEvents.OfType<EgoAttackAnnouncedEvent>());
    }

    private static void VerifyBattleReplacement()
    {
        using var duel = CreateDuel();
        var attacker = duel.AddCard(901, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var defender = duel.AddCard(902, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var replace = duel.CreateEffect(defender);
        replace.Type = EgoEffectType.Single | EgoEffectType.Continuous;
        replace.Code = EgoEffectCode.DestroyReplace;
        replace.AsyncTarget = (ctx, ct) => ctx.Duel.SelectYesNoAsync(ctx.TriggerPlayer, "代替战斗破坏", 96, ct);
        defender.RegisterEffect(replace);
        duel.Step();
        Respond(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        Respond(duel, EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack));
        Assert.Equal(1, Assert.IsType<EgoYesNoPrompt>(duel.CurrentPrompt).Player);
        Assert.Equal(CardLocation.MonsterZone, attacker.Location);
        Respond(duel, 1);
        Assert.Equal(CardLocation.Grave, attacker.Location);
        Assert.Equal(CardLocation.MonsterZone, defender.Location);
        Assert.Single(duel.PendingEvents.OfType<EgoAttackAnnouncedEvent>());
    }

    private static void VerifyBattleTriggers(bool activate)
    {
        using EgoDuel duel = CreateDuel();
        duel.AddCard(901, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var defender = duel.AddCard(902, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var resolved = new List<EgoEffectCode>();
        EgoEffectCode[] triggers = [EgoEffectCode.EventBeBattleTarget, EgoEffectCode.EventBattleConfirm, EgoEffectCode.EventBattled];
        foreach (var code in triggers)
        {
            var trigger = duel.CreateEffect(defender);
            trigger.Type = EgoEffectType.Single | EgoEffectType.TriggerOptional;
            trigger.Code = code;
            trigger.Operation = _ => resolved.Add(code);
            defender.RegisterEffect(trigger);
        }

        duel.Step();
        Respond(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        Respond(duel, EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack));
        // 省略空窗口时，选择发动或放弃都要回到原攻击。战破送墓必须等战斗后诱发处理完毕。
        foreach (var window in new[] { EgoChainContinuation.AttackDeclaration, EgoChainContinuation.BattleConfirm,
                     EgoChainContinuation.AfterDamageCalculation })
        {
            var prompt = Assert.IsType<EgoChainPrompt>(duel.CurrentPrompt);
            Assert.Equal(window, prompt.Continuation);
            Assert.Equal(1, prompt.Player);
            Assert.Equal(CardLocation.MonsterZone, defender.Location);
            Respond(duel, activate ? 0 : -1);
        }
        Assert.Equal(activate ? triggers : Array.Empty<EgoEffectCode>(), resolved);
        Assert.Equal(CardLocation.Grave, defender.Location);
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
