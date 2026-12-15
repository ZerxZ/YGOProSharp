using System.Text.Json;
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

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    public void BatchedLifeChangesKeepTheMatchingPlayersTriggerContext(bool recover, int subject)
    {
        using var duel = new EgoDuel(new EgoDuelOptions
        {
            Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
            PromptEmptyChains = false,
            CardReader = id => EgoCardData.CreateSimpleMonster(id, 1000, 1000, isEffect: true)
        });
        var observer = duel.AddCard(1001, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var trigger = duel.CreateEffect(observer);
        trigger.Type = EgoEffectType.Field | EgoEffectType.TriggerForced;
        trigger.Range = CardLocation.MonsterZone;
        trigger.Code = recover ? EgoEffectCode.EventRecover : EgoEffectCode.EventDamage;
        trigger.Condition = ctx => ctx.EventPlayer == subject;
        var seen = new List<(int Player, int Amount, int Source)>();
        trigger.Operation = ctx => seen.Add((ctx.EventPlayer, ctx.EventValue, ctx.ReasonPlayer));
        observer.RegisterEffect(trigger);

        for (int player = 0; player <= 1; player++)
        {
            if (recover)
                duel.Recover(player, 300 + player, EgoReason.Effect, isStep: true, reasonPlayer: 1 - player);
            else
                duel.Damage(player, 300 + player, EgoReason.Effect, isStep: true, reasonPlayer: 1 - player);
        }
        duel.CompleteDamageAndRecovery();
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        Assert.Equal([(subject, 300 + subject, 1 - subject)], seen);
    }

    [Fact]
    public void ClassicOptionsExposeActualWireValuesToLua()
    {
        var constants = EgoLuaConstantCatalog.FilterByTarget(EgoLuaApiTarget.YgoCompat)
            .ToDictionary(c => c.LuaName, c => c.Value);
        Assert.Equal(0x20UL, constants["DUEL_TAG_MODE"]);
        Assert.Equal(0x80UL, constants["DUEL_RETURN_DECK_TOP"]);
        Assert.Equal(0x100UL, constants["DUEL_REVEAL_DECK_SEQ"]);
        Assert.DoesNotContain("DUEL_TAG_NOSWAP", constants.Keys);
        Assert.DoesNotContain(EgoLuaConstantCatalog.FilterByTarget(EgoLuaApiTarget.KcgCompat), c => c.LuaName == "DUEL_TAG_MODE");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NegatedSummonDoesNotPublishSuccessEvenAfterInterveningRemoval(bool remove)
    {
        using EgoDuel duel = new(new EgoDuelOptions
        {
            Team0StartHand = 1, Team1StartHand = 0, PromptEmptyChains = true
        });
        var card = duel.AddCard(45, 0, 0, CardLocation.Deck);
        List<EgoEffectCode> seen = [];
        foreach (var code in new[] { EgoEffectCode.EventSummonNegated, EgoEffectCode.EventSummonSuccess })
        {
            var observer = duel.CreateGlobalEffect();
            observer.Type = EgoEffectType.Field | EgoEffectType.Continuous;
            observer.Code = code;
            observer.Operation = _ => seen.Add(code);
            duel.RegisterFieldEffect(observer, 1);
        }
        duel.Step();
        Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        Assert.Equal(0, duel.NegateSummon([card]));
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon));
        duel.Step();
        var window = Assert.IsType<EgoChainPrompt>(duel.CurrentPrompt);
        Assert.Equal(EgoChainContinuation.NormalSummoning, window.Continuation);
        Assert.True(card.IsStatus(EgoCardStatus.Summoning));
        Assert.False(card.IsStatus(EgoCardStatus.EffectEnabled));
        Assert.Equal(1, duel.NegateSummon([card]));
        Assert.Equal(0, duel.NegateSummon([card]));
        Assert.Equal(CardLocation.MonsterZone, card.Location);
        if (remove)
            duel.Remove(card, CardPosition.FaceUp, EgoReason.Effect);
        for (int i = 0; i < 2; i++)
        {
            duel.SetResponse(-1);
            duel.Step();
        }
        Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        Assert.Equal(remove ? CardLocation.Removed : CardLocation.Grave, card.Location);
        Assert.Contains(EgoEffectCode.EventSummonNegated, seen);
        Assert.DoesNotContain(EgoEffectCode.EventSummonSuccess, seen);
        Assert.Empty(duel.PendingEvents.OfType<EgoCardSummonedEvent>());
    }

    [Fact]
    public void SpecialSummonStepsAnnounceIndividuallyAndCompleteTogether()
    {
        using EgoDuel duel = new(new EgoDuelOptions());
        var first = duel.AddCard(45, 0, 0, CardLocation.Hand);
        var second = duel.AddCard(46, 0, 0, CardLocation.Hand);
        Assert.False(duel.SpecialSummonRule(0, first));
        Assert.True(duel.SpecialSummonStep(first, 0, CardPosition.FaceUpAttack));
        Assert.True(duel.SpecialSummonStep(second, 0, CardPosition.FaceDownDefence));
        Assert.Equal(2, duel.PendingEvents.OfType<EgoSummonAnnouncedEvent>().Count());
        Assert.Empty(duel.PendingEvents.OfType<EgoCardSummonedEvent>());
        Assert.True(first.IsStatus(EgoCardStatus.SpSummonStep));
        Assert.False(first.IsStatus(EgoCardStatus.SpSummonTurn));
        Assert.Equal(2, duel.SpecialSummonComplete());
        Assert.Equal(0, duel.SpecialSummonComplete());
        Assert.True(first.IsStatus(EgoCardStatus.EffectEnabled));
        Assert.False(second.IsStatus(EgoCardStatus.EffectEnabled));
        Assert.True(second.IsStatus(EgoCardStatus.SpSummonTurn));
        Assert.Single(duel.PendingEvents.OfType<EgoCardSummonedEvent>());
        var frames = duel.Messages.DrainFrames();
        Assert.Equal(2, frames.Count(f => f.MessageType == GameMessage.SpSummoning));
        Assert.Single(frames, f => f.MessageType == GameMessage.SpSummoned);
    }

    [Fact]
    public void DrawPublishesTheCardsActuallyDrawnBeforeDeckOut()
    {
        using EgoDuel duel = new(new EgoDuelOptions());
        var last = duel.AddCard(45, 0, 0, CardLocation.Deck);
        Assert.Equal(1, duel.Draw(0, int.MaxValue, EgoReason.Effect));
        Assert.Same(last, Assert.Single(duel.Players[0].Hand));
        Assert.Same(last, Assert.Single(Assert.Single(duel.PendingEvents.OfType<EgoCardsDrawnEvent>()).Cards));
        Assert.IsType<EgoDuelEndedEvent>(duel.PendingEvents[^1]);
        Assert.Equal(EgoWinReason.DeckOut, duel.WinReason);
        Assert.Equal(1, duel.Winner);
    }

    [Fact]
    public void KcgSetReasonEffectChangesTheSourceOfAnEffectMove()
    {
        using EgoDuel duel = new(new EgoDuelOptions { Profile = EgoApiProfile.Kcg });
        var source = duel.AddCard(45, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var target = duel.AddCard(46, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var effect = duel.CreateEffect(source);
        duel.LuaBridge.DuelSetReasonEffect(effect);
        Assert.Same(effect, duel.LuaBridge.DuelGetReasonEffect());
        Assert.Equal(1, duel.SendToGrave(target, EgoReason.Effect));
        Assert.Same(effect, target.ReasonEffect);
        Assert.Equal(1, target.ReasonPlayer);
    }

    [Fact]
    public void HandShuffleHasItsOwnCommandAndCannotRepeatInOneMainPhase()
    {
        using EgoDuel duel = new(new EgoDuelOptions
        {
            Team0StartHand = 2, Team1StartHand = 0, Team1DrawCount = 0,
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle
        });
        duel.AddCard(1, 0, 0, CardLocation.Deck);
        duel.AddCard(2, 0, 0, CardLocation.Deck);
        duel.Step();
        Assert.True(Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt).CanShuffle);
        duel.SetResponse(8);
        duel.Step();
        var after = Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        Assert.False(after.CanShuffle);
        duel.SetResponse(8);
        duel.Step();
        Assert.Same(after, duel.CurrentPrompt);
        Assert.IsType<EgoRetryEvent>(duel.PendingEvents[^1]);
        Assert.Single(duel.PendingEvents.OfType<EgoHandShuffledEvent>());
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
    public void ClassicRawApiPreservesDeckOrderReturnsFlagsAndDrainsOnlyOnce()
    {
        using EgoOcgRuntime runtime = new(() => null);
        using var session = (EgoDuelSession)runtime.Create(22);
        session.InitPlayers(8000, 0, 0);
        session.SetPlayerInfo(0, 7100, 2, 0);
        session.SetPlayerInfo(1, -1, -1, -1);
        for (int i = 1; i <= 8; i++) session.AddCard(i, 0, CardLocation.Deck);
        session.AddCard(9, 0, 0, CardLocation.Deck, 1, CardPosition.FaceDownDefence);
        session.Start(5 << 16);
        uint code = session.ProcessClassic();
        Assert.Equal(EgoDuelSession.ProcessorWaiting, code & ~EgoDuelSession.ProcessorLengthMask);
        Assert.Equal([8U, 7U], session.Duel.Players[0].Hand.Select(c => c.Code));
        Assert.Equal(9U, session.Duel.Players[0].MainDeck[0].Code);
        Assert.Equal(7100, session.Duel.Players[0].LifePoints);
        Assert.Equal(8000, session.Duel.Players[1].LifePoints);
        Assert.Equal(code & EgoDuelSession.ProcessorLengthMask, (uint)session.GetMessageBytes().Length);
        Assert.Empty(session.GetMessageBytes());
        Assert.Equal(EgoDuelSession.ProcessorWaiting, session.ProcessClassic());
        session.Duel.Log("test-log", EgoLogType.Error);
        Assert.Equal("test-log", session.GetLogMessage());
        session.Duel.Damage(1, 8000, EgoReason.Effect);
        Assert.Equal(EgoDuelSession.ProcessorEnd, session.ProcessClassic() & ~EgoDuelSession.ProcessorLengthMask);
        Assert.Equal(1, EgoDuelOptions.ConvertClassicOptions(8).MasterRule);
        Assert.Equal(4, EgoDuelOptions.ConvertClassicOptions((4U << 16) | 8).MasterRule);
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
    public void ModernResponsesSeparateWideUnselectAndTypedArray()
    {
        using EgoDuel duel = new(new EgoDuelOptions());
        var pool = Enumerable.Range(1, 300).Select(i => duel.AddCard((uint)i, 0, 0, CardLocation.Deck)).ToList();
        byte[] response = EgoResponseDecoder.EncodeUnselect(288);
        Assert.True(EgoResponseDecoder.TrySelectCards(response, 1, pool, 1, 1, out var selected, true, true));
        Assert.Same(pool[288], Assert.Single(selected));
        Assert.False(EgoResponseDecoder.TrySelectCards(response, 1, pool, 1, 1, out _, true));
        Assert.False(EgoResponseDecoder.TrySelectCards([1, 0, 0, 0], 1, pool, 1, 1, out _, true));
        byte[] bitset = EgoResponseDecoder.EncodeTypedCardSelection(EgoCardSelectionEncoding.Bitset, [299], 300);
        Assert.True(EgoResponseDecoder.TrySelectCards(bitset, 3, pool, 1, 1, out selected, true));
        Assert.Same(pool[299], Assert.Single(selected));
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

    [Fact]
    public void NestedDirectActivationWaitsForTheCurrentLinkToFinish()
    {
        using var duel = new EgoDuel(new EgoDuelOptions { Team0StartHand = 0, Team1StartHand = 0 });
        var card = duel.AddCard(45, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var first = duel.CreateEffect(card);
        var next = duel.CreateEffect(card);
        first.Type = next.Type = EgoEffectType.Ignition;
        List<int> results = [];
        first.Operation = ctx =>
        {
            results.Add(1);
            ctx.Duel.ActivateEffectNow(next);
            results.Add(2);
        };
        next.Operation = _ => results.Add(3);
        duel.Step();
        duel.ActivateEffectNow(first);
        Assert.Equal([1, 2, 3], results);
        Assert.Empty(duel.CurrentChain);
        Assert.Equal(2, duel.PendingEvents.OfType<EgoChainEndedEvent>().Count());
    }

    [Fact]
    public void ComposerAcceptsNamedAndLegacyNumericPlayersWithoutFallingBackToAnotherAction()
    {
        const string json = """
            {"entityKind":"skill","skillSpeed":"rule","slots":[{"trigger":"skill_opening","actions":[
              {"kind":"damage","amount":300,"player":"opponent"},
              {"kind":"recover","amount":100,"player":0},
              {"kind":"damage","amount":50,"player":"both"}]}]}
            """;
        var doc = EgoComposerDocument.FromJson(json);
        using EgoDuel duel = new(new EgoDuelOptions { Team0StartHand = 0, Team1StartHand = 0 });
        duel.RegisterSkill(0, EgoComposerDocument.FromJson(doc.ToJson()).CompileSkillDefinition());
        duel.Start();
        Assert.Equal(8050, duel.Players[0].LifePoints);
        Assert.Equal(7650, duel.Players[1].LifePoints);
        Assert.Throws<JsonException>(() => EgoComposerDocument.FromJson("""{"entityKind":2}"""));
        Assert.Throws<InvalidOperationException>(() => EgoComposerDocument.FromJson(json.Replace("recover", "unknown")).CompileSkillDefinition());
    }
}
