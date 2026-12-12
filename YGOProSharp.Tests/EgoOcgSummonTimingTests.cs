using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.Tests;

public sealed class EgoOcgSummonTimingTests
{
    private static EgoDuel CreateDuel(bool promptEmptyChains = false) => new(new EgoDuelOptions
    {
        Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
        PromptEmptyChains = promptEmptyChains,
        CardReader = id => EgoCardData.CreateSimpleMonster(id, 1500, 1000, isEffect: true)
    });

    private static EgoEffect Register(EgoDuel duel, EgoCard card, EgoEffectType type, EgoEffectCode code, CardLocation range)
    {
        EgoEffect effect = duel.CreateEffect(card);
        effect.Type = type;
        effect.Code = code;
        effect.Range = range;
        card.RegisterEffect(effect);
        return effect;
    }

    private static T Next<T>(EgoDuel duel, int? response = null) where T : EgoPendingPrompt
    {
        if (response.HasValue)
            duel.SetResponse(response.Value);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        return Assert.IsType<T>(duel.CurrentPrompt);
    }

    [Fact]
    public void DirectActivationsWhileIdleResolveOnceInOrder()
    {
        using var duel = CreateDuel();
        var card = duel.AddCard(1, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        Next<EgoIdlePrompt>(duel);
        List<int> resolved = [];
        foreach (int i in new[] { 1, 2 })
        {
            var effect = duel.CreateEffect(card);
            effect.Type = EgoEffectType.Ignition;
            effect.Operation = _ => resolved.Add(i);
            duel.ActivateEffectNow(effect);
        }
        Assert.Equal([1, 2], resolved);
        Assert.Empty(duel.CurrentChain);
    }

    [Fact]
    public void DirectRuleSummonsCompleteBothProceduresWithoutOverwritingTheFirst()
    {
        using var duel = CreateDuel();
        var cards = new[] { duel.AddCard(1, 0, 0, CardLocation.Hand), duel.AddCard(2, 0, 0, CardLocation.Hand) };
        foreach (var card in cards)
            Register(duel, card, EgoEffectType.Field, EgoEffectCode.SpSummonProc, CardLocation.Hand);
        Next<EgoIdlePrompt>(duel);
        foreach (var card in cards)
            Assert.True(duel.SpecialSummonRule(0, card));

        Assert.Equal(cards, duel.PendingEvents.OfType<EgoCardSummonedEvent>().Select(e => e.Card));
        Assert.Equal(2, duel.Players[0].SpecialSummonsUsedThisTurn);
        Assert.All(cards, card =>
        {
            Assert.True(card.IsStatus(EgoCardStatus.ProcComplete));
            Assert.True(card.IsStatus(EgoCardStatus.EffectEnabled));
        });
    }

    [Fact]
    public void PassingOptionalSummonSuccessTriggerStillOffersQuickEffectsToBothPlayers()
    {
        using var duel = CreateDuel(promptEmptyChains: true);
        var card = duel.AddCard(1, 0, 0, CardLocation.Hand);
        var other = duel.AddCard(2, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var trigger = Register(duel, card, EgoEffectType.Single | EgoEffectType.TriggerOptional,
            EgoEffectCode.EventSummonSuccess, CardLocation.MonsterZone);
        var quick = Register(duel, other, EgoEffectType.QuickOptional, EgoEffectCode.FreeChain, CardLocation.MonsterZone);
        Next<EgoIdlePrompt>(duel);
        var before = Next<EgoChainPrompt>(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon));
        Assert.Equal(EgoChainContinuation.NormalSummoning, before.Continuation);
        Assert.Empty(before.Candidates);
        Assert.Empty(Next<EgoChainPrompt>(duel, -1).Candidates);
        var optional = Next<EgoChainPrompt>(duel, -1);
        Assert.True(optional.IsSegocPrompt);
        Assert.Same(trigger, Assert.Single(optional.Candidates));
        var first = Next<EgoChainPrompt>(duel, -1);
        Assert.Equal(EgoChainContinuation.AfterSummon, first.Continuation);
        Assert.Equal(0, first.Player);
        Assert.Empty(first.Candidates);
        var second = Next<EgoChainPrompt>(duel, -1);
        Assert.Equal(1, second.Player);
        Assert.Same(quick, Assert.Single(second.Candidates));
        Next<EgoIdlePrompt>(duel, -1);
    }

    [Fact]
    public void TributeGraveTriggerEntersChainOnlyAfterSummonSucceeds()
    {
        using var duel = CreateDuel();
        var tribute = duel.AddCard(1, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var monster = duel.AddCard(2, 0, 0, CardLocation.Hand);
        monster.Data.Level = 6;
        var trigger = Register(duel, tribute, EgoEffectType.Single | EgoEffectType.TriggerForced,
            EgoEffectCode.EventToGrave, CardLocation.Grave);
        Next<EgoIdlePrompt>(duel);
        Next<EgoTributePrompt>(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon));
        duel.SetResponse(EgoResponseDecoder.EncodeCardSelection(0));
        Next<EgoIdlePrompt>(duel);
        Assert.Collection(duel.PendingEvents.Where(e => e is EgoCardSummonedEvent or EgoChainLinkAddedEvent),
            e => Assert.Same(monster, Assert.IsType<EgoCardSummonedEvent>(e).Card),
            e => Assert.Same(trigger, Assert.IsType<EgoChainLinkAddedEvent>(e).Link.Effect));
    }

    [Theory]
    [InlineData(CardType.Synchro, EgoSummonType.Synchro, EgoReason.Synchro)]
    [InlineData(CardType.Xyz, EgoSummonType.Xyz, EgoReason.Xyz)]
    [InlineData(CardType.Link, EgoSummonType.Link, EgoReason.Link)]
    public void ProcedureReportsMaterialReasonBeforeAndAfterSuccess(CardType type, EgoSummonType summon, EgoReason reason)
    {
        using var duel = CreateDuel();
        var material = duel.AddCard(1, 0, 0, CardLocation.Grave);
        var monster = duel.AddCard(2, 0, 0, CardLocation.Extra);
        monster.Data.Type |= (uint)type;
        var proc = Register(duel, monster, EgoEffectType.Field, EgoEffectCode.SpSummonProc, CardLocation.Extra);
        proc.IntValue = (int)summon;
        proc.Operation = _ => monster.SummonMaterials.Add(material);
        List<(EgoEffectCode, EgoReason)> seen = [];
        foreach (var code in new[] { EgoEffectCode.EventBePreMaterial, EgoEffectCode.EventBeMaterial })
            Register(duel, material, EgoEffectType.Single | EgoEffectType.Continuous, code, CardLocation.Grave)
                .Operation = ctx => seen.Add((code, ctx.Reason & reason));

        Assert.Same(monster, Assert.Single(Next<EgoIdlePrompt>(duel).SpSummonable));
        Next<EgoIdlePrompt>(duel, EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.SpecialSummon));
        Assert.Equal([(EgoEffectCode.EventBePreMaterial, reason), (EgoEffectCode.EventBeMaterial, reason)], seen);
    }
}
