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

    [Fact]
    public void RuntimeAndSessionHooksAreInstalledPerDuelAndReleasedOnce()
    {
        List<string> order = [];
        using EgoOcgRuntime runtime = new()
        {
            ConfigureHooks = hooks =>
            {
                hooks.OnStarting(_ => order.Add("start"));
                hooks.On<EgoDuelEndedEvent>((_, e) => order.Add($"win-{e.Winner}"));
                hooks.OnDisposing(_ => order.Add("dispose"));
            }
        };
        var options = EmptyGame() with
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
        Assert.Equal(["start", "deck-1", "draw-1", "turn-1", "win-1", "dispose"], order);
        Assert.Throws<ObjectDisposedException>(() => hooks.OnStarting(_ => { }));

        order.Clear();
        other.StepDirect();
        other.Dispose();
        Assert.Equal(["start", "deck-1", "draw-1", "dispose"], order);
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
    public void ResponseVetoKeepsThePromptAndStillRequiresNormalValidation()
    {
        using var duel = new EgoDuel(EmptyGame());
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
}
