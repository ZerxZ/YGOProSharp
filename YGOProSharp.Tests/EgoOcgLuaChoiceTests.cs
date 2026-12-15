using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class EgoOcgLuaChoiceTests
{
    private const uint Source = 91230488;
    private readonly List<string> errors = [];

    private EgoDuel Setup(string operation, EgoApiProfile profile = EgoApiProfile.Edo, string initializer = "")
    {
        EgoScriptRegistry scripts = new();
        scripts.RegisterLegacyLuaCardSource(Source, $$"""
            local s = GetID()
            function s.initial_effect(c)
                local e = Effect.CreateEffect(c)
                e:SetType(EFFECT_TYPE_IGNITION)
                e:SetRange(LOCATION_MZONE)
                e:SetOperation(function(e,tp)
                    {{operation}}
                    Duel.SetLP(tp,7777)
                end)
                c:RegisterEffect(e)
                {{initializer}}
            end
            """);
        var duel = new EgoDuel(new EgoDuelOptions
        {
            Profile = profile, Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
            PromptEmptyChains = false, CardReader = id => id switch
            {
                151 or 152 => EgoCardData.CreateSimpleSpell(id),
                153 => new EgoCardData { Code = id, Type = (uint)CardType.Spell, Alias = 151 },
                154 => null,
                _ => EgoCardData.CreateSimpleMonster(id, 1000, 1000, 4, isEffect: true)
            },
            ScriptRegistry = scripts, LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (msg, type) => { if (type == EgoLogType.Error) errors.Add(msg); }
        });
        duel.AddCard(Source, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        return duel;
    }

    private T Next<T>(EgoDuel duel) where T : EgoPendingPrompt
    {
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        Assert.Empty(errors);
        return Assert.IsType<T>(duel.CurrentPrompt);
    }

    private T Activate<T>(EgoDuel duel) where T : EgoPendingPrompt
    {
        var idle = Next<EgoIdlePrompt>(duel);
        int index = idle.Activatable.ToList().FindIndex(e => e.Handler?.Data.Code == Source);
        Assert.True(index >= 0);
        duel.Messages.Clear();
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, index));
        return Next<T>(duel);
    }

    private void Finished(EgoDuel duel)
    {
        Next<EgoIdlePrompt>(duel);
        Assert.Equal(7777, duel.Players[0].LifePoints);
    }

    [Fact]
    public void DestructionSkipsImmuneCardsAndReportsOnlyActuallyDestroyedCards()
    {
        using var duel = Setup("""
            local protected=Duel.GetFieldCard(tp,LOCATION_MZONE,1)
            local vulnerable=Duel.GetFieldCard(tp,LOCATION_MZONE,2)
            local immune=Effect.CreateEffect(protected)
            immune:SetType(EFFECT_TYPE_SINGLE)
            immune:SetCode(EFFECT_IMMUNE_EFFECT)
            immune:SetValue(function(_,source) return source==e end)
            protected:RegisterEffect(immune)
            local both=Group.FromCards(protected,vulnerable)
            assert(Duel.Destroy(both,REASON_EFFECT)==1)
            local moved=Duel.GetOperatedGroup()
            assert(#moved==1 and moved:IsContains(vulnerable))
            assert(Duel.Destroy(protected,REASON_EFFECT)==0)
            assert(#Duel.GetOperatedGroup()==0)
            assert(Duel.Destroy(protected,REASON_COST)==1)
            """);
        var protectedCard = duel.AddCard(155, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        var vulnerable = duel.AddCard(156, 0, 0, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack);
        Activate<EgoIdlePrompt>(duel);
        Assert.Equal(7777, duel.Players[0].LifePoints);
        Assert.Equal(CardLocation.Grave, protectedCard.Location);
        Assert.Equal(CardLocation.Grave, vulnerable.Location);
    }

    [Fact]
    public void IgnoreImmuneStillAllowsDestruction()
    {
        using var duel = Setup("""
            local target=Duel.GetFieldCard(tp,LOCATION_MZONE,1)
            local immune=Effect.CreateEffect(target)
            immune:SetType(EFFECT_TYPE_SINGLE)
            immune:SetCode(EFFECT_IMMUNE_EFFECT)
            immune:SetValue(1)
            target:RegisterEffect(immune)
            assert(target:IsImmuneToEffect(e))
            e:SetProperty(EFFECT_FLAG_IGNORE_IMMUNE)
            assert(Duel.Destroy(target,REASON_EFFECT)==1)
            """);
        var protectedCard = duel.AddCard(155, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        Activate<EgoIdlePrompt>(duel);
        Assert.Equal(7777, duel.Players[0].LifePoints);
        Assert.Equal(CardLocation.Grave, protectedCard.Location);
    }

    [Fact]
    public void XyzCheckAndPromptUseTheSameSuppliedGroupAndRestrictions()
    {
        using var duel = Setup("""
            local xyz=e:GetHandler()
            local g=Duel.GetFieldGroup(tp,LOCATION_HAND,0)
            local blocked=g:Filter(Card.IsCode,nil,157):GetFirst()
            local lock=Effect.CreateEffect(blocked)
            lock:SetType(EFFECT_TYPE_SINGLE)
            lock:SetCode(EFFECT_CANNOT_BE_XYZ_MATERIAL)
            lock:SetValue(function(e,sc) return sc==xyz end)
            blocked:RegisterEffect(lock)
            assert(not blocked:IsCanBeXyzMaterial(xyz))
            local f=function(c) return not c:IsCode(158) end
            assert(Duel.CheckXyzMaterial(xyz,f,4,2,2,g))
            assert(not Duel.CheckXyzMaterial(xyz,f,4,3,3,g))
            local picked=Duel.SelectXyzMaterial(tp,xyz,f,4,2,2,g)
            assert(#picked==2 and picked:FilterCount(Card.IsCode,nil,155,156)==2)
            """, EgoApiProfile.Classic);
        for (uint id = 155; id <= 158; id++)
            duel.AddCard(id, 0, 0, CardLocation.Hand);
        duel.AddCard(159, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        var prompt = Activate<EgoCardSelectPrompt>(duel);
        Assert.Equal([155U, 156U], prompt.Candidates.Select(c => c.Data.Code).Order());
        duel.SetResponse(new byte[] { 2, 0, 1 });
        Finished(duel);
    }

    private static EgoCard Scale(EgoDuel duel, int slot, uint value)
    {
        var card = duel.AddCard((uint)(2250 + slot), 0, 0, CardLocation.SpellZone, slot, CardPosition.FaceUpAttack);
        card.Data.Type |= (uint)CardType.Pendulum;
        card.IsInPendulumZone = true;
        card.Data.LScale = card.Data.RScale = value;
        return card;
    }

    private static EgoCard Extra(EgoDuel duel, uint code)
    {
        var card = duel.AddCard(code, 0, 0, CardLocation.Extra, 0, CardPosition.FaceUpAttack);
        card.Data.Type |= (uint)CardType.Pendulum;
        return card;
    }

    [Theory]
    [InlineData(EgoApiProfile.Edo, "Duel.PendulumSummon(tp)")]
    [InlineData(EgoApiProfile.Kcg, "Duel.ProcedureSummonGroup(tp,SUMMON_TYPE_PENDULUM)")]
    public void EffectReservesMixedPendulumUntilChainEndAndCompletesOnce(EgoApiProfile profile, string request)
    {
        using var duel = Setup($"""
            assert(Duel.IsPlayerCanPendulumSummon(tp))
            assert(Duel.IsPlayerCanProcedureSummonGroup(tp,SUMMON_TYPE_PENDULUM))
            {request}
            assert(Duel.GetFieldGroupCount(tp,LOCATION_HAND,0)==1)
            """, profile);
        var hand = duel.AddCard(42, 0, 0, CardLocation.Hand);
        var extra = Extra(duel, 44);
        var other = Extra(duel, 46);
        duel.AddCard(47, 0, 0, CardLocation.Extra, 0, CardPosition.FaceDownDefence);
        Scale(duel, 0, 8);
        Assert.False(duel.LuaBridge.DuelIsPlayerCanPendulumSummon(0));
        Scale(duel, 4, 1);
        var prompt = Activate<EgoCardSelectPrompt>(duel);
        Assert.Equal(7777, duel.Players[0].LifePoints);
        Assert.Empty(duel.CurrentChain);
        Assert.Equal(2, prompt.MaxCount);
        Assert.False(prompt.Cancelable);
        Assert.Equal(3, prompt.Candidates.Count);
        var cards = prompt.Candidates.ToList();
        Assert.Contains(hand, cards);
        Assert.Contains(extra, cards);
        Assert.Contains(other, cards);
        duel.SetResponse(EgoResponseDecoder.EncodeTypedCardSelection(EgoCardSelectionEncoding.ByteArray,
            [cards.IndexOf(extra), cards.IndexOf(other)]));
        Assert.Same(prompt, Next<EgoCardSelectPrompt>(duel));
        Assert.Equal(0, duel.Players[0].SpecialSummonsUsedThisTurn);
        duel.SetResponse(EgoResponseDecoder.EncodeTypedCardSelection(EgoCardSelectionEncoding.ByteArray,
            [cards.IndexOf(hand), cards.IndexOf(extra)]));
        Assert.Same(hand, Next<EgoPositionPrompt>(duel).Card);
        duel.SetResponse((int)CardPosition.FaceUpAttack);
        Assert.Same(extra, Next<EgoPositionPrompt>(duel).Card);
        Assert.Equal(CardLocation.Hand, hand.Location);
        duel.SetResponse((int)CardPosition.FaceUpDefence);
        Finished(duel);
        Assert.InRange(hand.Sequence, 1, 4);
        Assert.InRange(extra.Sequence, 5, 6);
        Assert.Equal(CardLocation.MonsterZone, hand.Location);
        Assert.Equal(CardLocation.MonsterZone, extra.Location);
        Assert.Equal(CardLocation.Extra, other.Location);
        Assert.Equal(EgoSummonType.Pendulum, hand.SummonType);
        Assert.Equal(EgoSummonType.Pendulum, extra.SummonType);
        Assert.Equal(1, duel.Players[0].SpecialSummonsUsedThisTurn);
        Assert.Single(duel.PendingEvents.OfType<EgoCardSummonedEvent>());
        Assert.Equal(2, duel.PendingEvents.OfType<EgoSummonAnnouncedEvent>().Count());
        duel.AddCard(51, 0, 0, CardLocation.Hand);
        Assert.False(duel.LuaBridge.DuelIsPlayerCanPendulumSummon(0));
    }

    [Theory]
    [InlineData(EgoApiProfile.Classic, "TYPE_SPELL")]
    [InlineData(EgoApiProfile.Edo, "{TYPE_SPELL,OPCODE_ISTYPE,151,OPCODE_ISCODE,OPCODE_AND}")]
    public void DeclarationRequiresLegalDatabaseCardOutsideBothDecks(EgoApiProfile profile, string filter)
    {
        using var duel = Setup($"assert(Duel.AnnounceCard(tp,{filter})==151)", profile);
        duel.AddCard(10330001, 1, 1, CardLocation.Deck);
        var prompt = Activate<EgoAnnounceCardPrompt>(duel);
        Assert.Equal(0, prompt.Player);
        Assert.Equal(8000, duel.Players[0].LifePoints);
        var frame = Assert.Single(duel.Messages.DrainFrames(), f => f.MessageType == GameMessage.AnnounceCard).RawMessage;
        int n = filter == "TYPE_SPELL" ? 2 : 5;
        Assert.Equal(n, frame[2]);
        Assert.Equal(3 + n * (profile == EgoApiProfile.Classic ? 4 : 8), frame.Length);
        if (profile == EgoApiProfile.Classic)
            Assert.Equal(0x40000102u, BitConverter.ToUInt32(frame, 7));
        else
            Assert.Equal(0x4000010200000000ul, BitConverter.ToUInt64(frame, 11));
        foreach (int bad in n == 2 ? new[] { 10330001, 153, 154 } : new[] { 10330001, 152 })
        {
            duel.SetResponse(bad);
            Assert.Same(prompt, Next<EgoAnnounceCardPrompt>(duel));
            Assert.Equal(GameMessage.Retry, Assert.Single(duel.Messages.DrainFrames()).MessageType);
        }
        duel.SetResponse(151);
        Finished(duel);
        Assert.Contains(duel.PendingEvents, ev => ev is EgoHintEvent { HintType: 8, Player: 0, Data: 151 });
        Assert.Equal(10330001u, Assert.Single(duel.Players[1].MainDeck).Data.Code);
    }

    [Theory]
    [InlineData(EgoApiProfile.Kcg, true, false)]
    [InlineData(EgoApiProfile.Classic, false, true)]
    public void SortUsesNewRanksAndDoesNotBroadcastCodes(EgoApiProfile profile, bool bottom, bool cancel)
    {
        using var duel = Setup($"Duel.SortDeck{(bottom ? "bottom" : "top")}(tp,1,3)", profile);
        for (uint id = 1; id <= 4; id++)
            duel.AddCard(id, 1, 1, CardLocation.Deck);
        var deck = duel.Players[1].MainDeck;
        var before = deck.ToArray();
        var prompt = Activate<EgoSortCardPrompt>(duel);
        Assert.Equal((0, 1, bottom), (prompt.Player, prompt.TargetPlayer, prompt.Bottom));
        Assert.Equal(8000, duel.Players[0].LifePoints);
        Assert.Equal((bottom ? before.Take(3) : before.Reverse().Take(3)).ToArray(), prompt.Candidates);
        var frame = Assert.Single(duel.Messages.DrainFrames(), f => f.MessageType == GameMessage.SortCard);
        Assert.Equal(profile == EgoApiProfile.Classic ? 24 : 45, frame.RawMessage.Length);
        foreach (byte[] invalid in new byte[][] { [2, 2, 1], [1, 0], [1, 2, 3] })
        {
            duel.SetResponse(invalid);
            Assert.Same(prompt, Next<EgoSortCardPrompt>(duel));
            Assert.Equal(before, deck);
        }
        duel.SetResponse(cancel ? new byte[] { 255 } : [2, 0, 1]);
        Finished(duel);
        var moves = duel.Messages.DrainFrames().Where(f => f.MessageType == GameMessage.Move).ToArray();
        Assert.Equal(cancel ? 0 : 3, moves.Length);
        Assert.All(moves, f => Assert.Equal(0u, BitConverter.ToUInt32(f.RawMessage, 1)));
        if (profile == EgoApiProfile.Kcg && !cancel)
            Assert.Equal(new byte[] { 1, 0, 0 }, moves.Select(m => m.RawMessage[^2]));
        for (int i = 0; i < deck.Count; i++)
            Assert.Equal(i, deck[i].Sequence);
        if (cancel)
        {
            Assert.Equal(before, deck);
            return;
        }
        var c = prompt.Candidates;
        Assert.Equal(4, duel.Draw(1, 4, EgoReason.Effect));
        Assert.Equal(bottom ? new[] { before[^1], c[1], c[2], c[0] } : [c[1], c[2], c[0], before[0]],
            duel.Players[1].Hand);
    }
}
