using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.Tests;

public sealed class EgoOcgHookTests
{
    private static EgoDuelOptions EmptyGame(EgoApiProfile profile = EgoApiProfile.Classic) => new()
    {
        Profile = profile,
        Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
        PromptEmptyChains = false,
        CardReader = id => EgoCardData.CreateSimpleMonster(id, 1600, 1000)
    };

    [Theory]
    [InlineData(EgoApiProfile.Classic)]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void RuntimeAndSessionHooksAreInstalledPerDuelAndReleasedOnce(EgoApiProfile profile)
    {
        List<string> order = [];
        using EgoOcgRuntime runtime = new()
        {
            ConfigureHooks = hooks =>
            {
                hooks.OnStarting(d => order.Add($"start-{d.Options.Profile}"));
                hooks.On<EgoDuelEndedEvent>((_, e) => order.Add($"win-{e.Winner}"));
                hooks.OnDisposing(_ => order.Add("dispose"));
            }
        };
        var options = EmptyGame(profile) with
        {
            Team0StartHand = 1,
            ConfigureHooks = hooks =>
            {
                hooks.OnStarting(d => order.Add($"deck-{d.Players[0].MainDeck.Count}"));
                hooks.On<EgoCardsDrawnEvent>((_, e) => order.Add($"draw-{e.Cards.Count}"));
            }
        };
        using var session = runtime.CreateSession(options);
        using var other = runtime.CreateSession(options);
        var hooks = session.Duel.Hooks;
        using var turn = hooks.On<EgoTurnStartedEvent>((_, e) => order.Add($"turn-{e.TurnNumber}"));
        session.AddCard(42, 0, CardLocation.Deck);
        other.AddCard(43, 0, CardLocation.Deck);
        session.Start();
        session.Start();
        Assert.Equal(EgoDuelStatus.Awaiting, session.StepDirect());
        session.Duel.DeclareWin(1, EgoWinReason.Effect);
        session.Duel.DeclareWin(0, EgoWinReason.Effect);
        session.Dispose();
        session.Dispose();
        Assert.Equal([$"start-{profile}", "deck-1", "draw-1", "turn-1", "win-1", "dispose"], order);
        Assert.Throws<ObjectDisposedException>(() => hooks.OnStarting(_ => { }));

        order.Clear();
        other.StepDirect();
        other.Dispose();
        Assert.Equal([$"start-{profile}", "deck-1", "draw-1", "dispose"], order);
    }

    [Fact]
    public void AllRuntimeFactoriesApplyDefaultsWithoutSharingRegistrations()
    {
        List<EgoApiProfile> profiles = [];
        using EgoOcgRuntime runtime = new(() => null)
        {
            ConfigureHooks = hooks => hooks.OnStarting(d => profiles.Add(d.Options.Profile))
        };
        using var classic = runtime.DuelFactory.Create(7);
        using var legacy = runtime.DuelFactory.CreateLegacy(8);
        using var edo = runtime.CreateEdoStyle([1, 2, 3, 4]);
        using var kcg = runtime.CreateKcgStyle([1, 2, 3, 4]);
        var options = EmptyGame(EgoApiProfile.Kcg) with { ScriptReader = _ => null };
        Assert.Equal(EgoDuelCreationStatus.Success, runtime.CreateDuel([1, 2, 3, 4], options, out var strict));
        using (strict)
        {
            classic.Start(0);
            legacy.Start(0);
            edo.Start();
            kcg.Start();
            strict!.Start();
        }
        Assert.Equal([EgoApiProfile.Classic, EgoApiProfile.Classic, EgoApiProfile.Edo, EgoApiProfile.Kcg, EgoApiProfile.Kcg], profiles);
    }

    [Fact]
    public void DrawModifiersRunInPriorityOrderAndCancelWithoutDeckOut()
    {
        using var duel = new EgoDuel(EmptyGame());
        for (uint id = 1; id <= 4; id++)
            duel.AddCard(id, 0, 0, CardLocation.Deck);
        List<int> counts = [];
        duel.Hooks.BeforeDraw((_, r) => { counts.Add(r.Amount); return r.Amount + 1; });
        duel.Hooks.BeforeDraw((_, r) => { counts.Add(r.Amount); return r.Amount * 2; }, priority: 10);
        duel.Hooks.BeforeDraw((_, r) => { counts.Add(r.Amount); return r.Amount; });
        Assert.Equal(3, duel.Draw(0, 1, EgoReason.Effect));
        Assert.Equal([1, 2, 3], counts);
        Assert.Equal(3, Assert.Single(duel.PendingEvents.OfType<EgoCardsDrawnEvent>()).Cards.Count);
        duel.DrainEvents();
        duel.Messages.Clear();
        using var prevent = duel.Hooks.BeforeDraw((_, _) => -1, priority: 20);
        Assert.Equal(0, duel.Draw(0, 5, EgoReason.Rule));
        Assert.False(duel.IsEnded);
        Assert.Single(duel.Players[0].MainDeck);
        Assert.Empty(duel.LastOperatedGroup);
        Assert.Empty(duel.PendingEvents);
        Assert.False(duel.Messages.HasMessages);
        Assert.Equal(3, counts.Count);
    }

    [Fact]
    public void RuleHookSeesTheOriginalGroupBeforeContinuousEffectsWithoutChangingIt()
    {
        using var duel = new EgoDuel(EmptyGame());
        duel.AddCard(42, 0, 0, CardLocation.Deck);
        var observer = duel.CreateGlobalEffect();
        observer.Type = EgoEffectType.Field | EgoEffectType.Continuous;
        observer.Code = EgoEffectCode.EventDraw;
        List<string> order = [];
        observer.Operation = _ => order.Add("continuous");
        duel.RegisterFieldEffect(observer, 0);
        duel.Hooks.OnRule(EgoEffectCode.EventDraw, (_, ev) =>
        {
            order.Add($"draw-{ev.TriggerPlayer}-{ev.EventValue}");
            ev.EventGroup!.Clear();
        });
        duel.Hooks.OnRule(null, (_, ev) => order.Add($"{ev.Code}-{ev.EventGroup?.Count}"));
        duel.Hooks.On<EgoCardsDrawnEvent>((_, _) => order.Add("message"));
        duel.EventEmitted += _ => order.Add("legacy");
        Assert.Equal(1, duel.Draw(0, 1, EgoReason.Effect));
        Assert.Equal(["message", "legacy", "draw-0-1", "EventDraw-1", "continuous", "EventToHand-1"], order);
        Assert.Single(duel.LastOperatedGroup);
    }

    [Fact]
    public void RuleHookCanNegateTheSolvingLinkAndTheChainStillFinishes()
    {
        using var duel = new EgoDuel(EmptyGame() with { CardReader = id => EgoCardData.CreateSimpleSpell(id) });
        var spell = duel.AddCard(42, 0, 0, CardLocation.Hand);
        var effect = duel.CreateEffect(spell);
        effect.Type = EgoEffectType.Activate;
        effect.Code = EgoEffectCode.FreeChain;
        effect.Operation = ctx => ctx.Duel.Damage(1, 500, EgoReason.Effect);
        spell.RegisterEffect(effect);
        List<int> negated = [];
        int ended = 0;
        duel.Hooks.OnRule(EgoEffectCode.EventChainSolving, (d, e) =>
        {
            if (e.SubjectCard == spell && d.NegateEffect(e.EventValue))
                negated.Add(e.EventValue);
        });
        duel.Hooks.On<EgoChainEndedEvent>((_, _) => ended++);
        duel.Step();
        var idle = Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        Assert.Same(effect, Assert.Single(idle.Activatable));
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate));
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        Assert.Equal([1], negated);
        Assert.Equal(1, ended);
        Assert.Empty(duel.CurrentChain);
        Assert.Equal(CardLocation.Grave, spell.Location);
        Assert.Equal(8000, duel.Players[1].LifePoints);
        Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
    }

    [Fact]
    public void LuaBatchModifiesAmountsOnlyOnceAndPreservesWireValuesAndWinChecks()
    {
        using EgoOcgRuntime runtime = new();
        using var session = runtime.CreateSession(EmptyGame());
        var duel = session.Duel;
        List<EgoAmountRequest> requests = [];
        duel.Hooks.BeforeDamage((_, r) => { requests.Add(r); return r.Amount / 2; });
        duel.Hooks.BeforeRecover((_, r) => { requests.Add(r); return r.Amount * 2; });
        List<int> values = [];
        duel.Hooks.OnRule(EgoEffectCode.EventDamage, (_, e) => values.Add(e.EventValue));
        Assert.True(session.LoadScriptSource("batch.lua", """
            Duel.Damage(0,8000,REASON_EFFECT,true)
            Duel.Recover(0,300,REASON_EFFECT,true)
            """));
        Assert.Equal(8000, duel.Players[0].LifePoints);
        Assert.Empty(duel.PendingEvents);
        Assert.True(session.LoadScriptSource("finish.lua", "Duel.RDComplete()"));
        Assert.Equal([8000, 300], requests.Select(r => r.Amount));
        Assert.All(requests, r => Assert.True(r.IsStep));
        Assert.Equal([4000], values);
        Assert.Equal(4600, duel.Players[0].LifePoints);
        Assert.False(duel.IsEnded);
        var messages = session.GetMessageFrames();
        Assert.Equal([GameMessage.Damage, GameMessage.Recover], messages.Select(m => m.MessageType));
        Assert.Equal([4000, 600], messages.Select(m => BinaryPrimitives.ReadInt32LittleEndian(m.RawMessage.AsSpan(2))));
        Assert.True(duel.PayLpCost(0, 200));
        duel.SetLp(0, 4000);
        Assert.Equal(2, requests.Count);
        Assert.Equal(4000, duel.Damage(0, 8000, EgoReason.Effect));
        Assert.True(duel.IsEnded);
        Assert.Equal(1, duel.Winner);
    }

    [Fact]
    public void ReverseDamageSelectsOnlyTheFinalRecoveryHook()
    {
        using var duel = new EgoDuel(EmptyGame());
        var reverse = duel.CreateGlobalEffect();
        reverse.Type = EgoEffectType.Field;
        reverse.Property |= EgoEffectFlag.PlayerTarget;
        reverse.TargetRangeSelf = 1;
        reverse.Code = EgoEffectCode.ReverseDamage;
        duel.RegisterFieldEffect(reverse, 1);
        int calls = 0;
        duel.Hooks.BeforeDamage((_, _) => { calls++; return 0; });
        EgoAmountRequest? request = null;
        duel.Hooks.BeforeRecover((_, r) => { request = r; return 100; });
        Assert.Equal(100, duel.Damage(1, 300, EgoReason.Effect, reasonPlayer: 0));
        Assert.Equal(0, calls);
        Assert.True(request is { Player: 1, ReasonPlayer: 0, Amount: 300 });
        Assert.True(request.Value.Reason.HasFlag(EgoReason.RDamage));
        Assert.Equal(8100, duel.Players[1].LifePoints);
    }

    [Theory]
    [InlineData(EgoApiProfile.Classic)]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void ResponseVetoKeepsThePromptAndStillRequiresNormalValidation(EgoApiProfile profile)
    {
        using var duel = new EgoDuel(EmptyGame(profile));
        List<EgoResponseRequest> submitted = [];
        List<int> accepted = [];
        duel.Hooks.BeforeResponse((_, r) => { accepted.Add(r.Value); return true; });
        duel.Hooks.BeforeResponse((_, r) => { submitted.Add(r); return submitted.Count > 1; }, priority: 1);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        var idle = Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        duel.DrainEvents();
        duel.Messages.Clear();
        int end = EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase);
        byte[] response = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(response, end);
        duel.SetResponse(response);
        Assert.Empty(submitted);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        Assert.Same(idle, duel.CurrentPrompt);
        Assert.Same(idle, Assert.Single(submitted).Prompt);
        Assert.True(submitted[0].IsByteResponse);
        Assert.Equal(response, submitted[0].Bytes.ToArray());
        Assert.Empty(accepted);
        Assert.IsType<EgoRetryEvent>(Assert.Single(duel.DrainEvents()));
        Assert.Equal(GameMessage.Retry, Assert.Single(duel.Messages.DrainFrames()).MessageType);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        Assert.Single(submitted);
        duel.SetResponse(-1);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        Assert.Same(idle, duel.CurrentPrompt);
        Assert.IsType<EgoRetryEvent>(Assert.Single(duel.DrainEvents()));
        duel.SetResponse(end);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        Assert.Equal(2, duel.TurnCount);
        Assert.Equal([-1, end], accepted);
        Assert.False(submitted[^1].IsByteResponse);
    }

    [Fact]
    public void SubscriptionChangesUseSnapshotsAndARecursiveCallbackDoesNotCallItself()
    {
        using var duel = new EgoDuel(EmptyGame());
        List<string> calls = [];
        var old = duel.Hooks.On<EgoLifePointsChangedEvent>((_, e) => calls.Add($"old-{e.Player}"));
        var first = duel.Hooks.On<EgoLifePointsChangedEvent>((d, e) =>
        {
            calls.Add($"first-{e.Player}");
            old.Dispose();
            d.Hooks.On<EgoLifePointsChangedEvent>((_, inner) => calls.Add($"new-{inner.Player}"));
            if (e.Player == 0)
                d.Recover(1, 200, EgoReason.Effect);
        }, priority: 1);
        duel.Damage(0, 100, EgoReason.Effect);
        first.Dispose();
        first.Dispose();
        old.Dispose();
        duel.Recover(0, 10, EgoReason.Effect);
        Assert.Equal(["first-0", "new-1", "old-0", "new-0"], calls);
    }

    [Fact]
    public void CallbackFailureKeepsThePreviousValueAndOtherObserversRun()
    {
        List<string> errors = [];
        using var duel = new EgoDuel(EmptyGame() with
        {
            LogHandler = (message, type) => { if (type == EgoLogType.Error) errors.Add(message); }
        });
        duel.Hooks.BeforeDamage((_, r) => r.Amount + 10);
        duel.Hooks.BeforeDamage((_, _) => throw new InvalidOperationException("modifier failed"));
        duel.Hooks.BeforeDamage((_, r) => r.Amount * 2);
        duel.Hooks.On<EgoDuelEvent>((_, _) => throw new InvalidOperationException("observer failed"));
        List<int> seen = [];
        duel.Hooks.On<EgoLifePointsChangedEvent>((_, e) => seen.Add(e.Amount));
        Assert.Equal(220, duel.Damage(1, 100, EgoReason.Effect));
        Assert.Equal([220], seen);
        Assert.Collection(errors, e =>
        {
            Assert.Contains("BeforeDamage", e);
            Assert.Contains("modifier failed", e);
        }, e =>
        {
            Assert.Contains("EgoLifePointsChangedEvent", e);
            Assert.Contains("observer failed", e);
        });
        Assert.Equal(7780, duel.Players[1].LifePoints);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(400)]
    public void BattleDamageMatchesLpAndTheLuaQueryDuringResolution(int amount)
    {
        using var duel = new EgoDuel(EmptyGame());
        duel.AddCard(42, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        List<int> damageEvents = [], battleEvents = [], queried = [];
        List<EgoAmountRequest> requests = [];
        duel.Hooks.BeforeDamage((_, r) => { requests.Add(r); return amount; });
        duel.Hooks.OnRule(EgoEffectCode.EventDamage, (d, e) =>
        {
            damageEvents.Add(e.EventValue);
            queried.Add(d.LuaBridge.DuelGetBattleDamage(e.TriggerPlayer));
        });
        duel.Hooks.OnRule(EgoEffectCode.EventBattleDamage, (_, e) => battleEvents.Add(e.EventValue));
        duel.Step();
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
        duel.Step();
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        duel.Step();
        Assert.IsType<EgoBattlePrompt>(duel.CurrentPrompt);
        duel.SetResponse(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack, 0));
        duel.Step();
        var request = Assert.Single(requests);
        Assert.Equal((0, 1600, EgoReason.Battle), (request.Player, request.Amount, request.Reason));
        Assert.Equal(8000 - amount, duel.Players[0].LifePoints);
        int[] expected = amount == 0 ? [] : [amount];
        Assert.Equal(expected, damageEvents);
        Assert.Equal(expected, battleEvents);
        Assert.Equal(expected, queried);
        Assert.Equal(amount, duel.LuaBridge.DuelGetBattleDamage(0));
        duel.Damage(1, 600, EgoReason.Battle);
        Assert.Equal(0, duel.LuaBridge.DuelGetBattleDamage(1));
    }

    [Theory]
    [InlineData(EgoApiProfile.Classic)]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void ObservationDoesNotChangeTheWireOrConsumeTheEventLog(EgoApiProfile profile)
    {
        using var baseline = EgoDuelSession.Create(EmptyGame(profile));
        using var observed = EgoDuelSession.Create(EmptyGame(profile));
        List<EgoDuelEvent> events = [];
        List<EgoEffectCode> codes = [];
        observed.Duel.Hooks.On<EgoDuelEvent>((_, e) => events.Add(e));
        observed.Duel.Hooks.OnRule(null, (_, e) => codes.Add(e.Code));
        foreach (var session in new[] { baseline, observed })
        {
            session.Start();
            session.StepDirect();
            session.Duel.Damage(0, 8000, EgoReason.Effect);
        }
        Assert.Equal(baseline.GetMessageBytes(), observed.GetMessageBytes());
        Assert.Equal(observed.Duel.DrainEvents(), events);
        Assert.Contains(EgoEffectCode.EventStartup, codes);
        Assert.IsType<EgoDuelEndedEvent>(events[^1]);
    }
}
