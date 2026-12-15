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

    [Theory]
    [InlineData("Duel.SelectXyzMaterial(tp,e:GetHandler(),nil,4,2,2)", 513)]
    [InlineData("Duel.SelectFusionMaterial(tp,e:GetHandler())", 511)]
    public void BuiltInMaterialChoiceEmitsSelectionHintBeforePrompt(string select, int hint)
    {
        using var duel = Setup($"assert(({select}):GetCount()==2)", EgoApiProfile.Classic);
        duel.AddCard(155, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        duel.AddCard(156, 0, 0, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack);
        var prompt = Activate<EgoCardSelectPrompt>(duel);
        Assert.Equal(3, prompt.Candidates.Count);
        var frames = duel.Messages.DrainFrames().ToArray();
        int index = Array.FindIndex(frames, f => f.MessageType == GameMessage.SelectCard);
        Assert.True(index > 0);
        Assert.Equal(GameMessage.Hint, frames[index - 1].MessageType);
        Assert.Equal(new byte[] { (byte)GameMessage.Hint, 3, 0, (byte)hint, (byte)(hint >> 8), 0, 0 },
            frames[index - 1].RawMessage);
        duel.SetResponse(new byte[] { 2, 1, 2 });
        Finished(duel);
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

    [Fact]
    public void DeferredPendulumRechecksScalesBeforeAskingPlayer()
    {
        using var duel = Setup("""
            assert(Duel.IsPlayerCanPendulumSummon(tp))
            Duel.PendulumSummon(tp)
            Duel.SendtoGrave(Duel.GetFieldCard(tp,LOCATION_SZONE,4),REASON_EFFECT)
            """);
        var hand = duel.AddCard(42, 0, 0, CardLocation.Hand);
        Scale(duel, 0, 1);
        Scale(duel, 4, 8);
        Activate<EgoIdlePrompt>(duel);
        Assert.Equal(7777, duel.Players[0].LifePoints);
        Assert.Equal(CardLocation.Hand, hand.Location);
        Assert.Equal(0, duel.Players[0].SpecialSummonsUsedThisTurn);
        Assert.False(duel.LuaBridge.DuelIsPlayerCanPendulumSummon(0));
    }

    [Fact]
    public void PendulumRequiresOpenScaleIntervalAndAllowsExtraWhenMainZonesAreFull()
    {
        using var duel = Setup("");
        for (int i = 1; i < 5; i++)
            duel.AddCard((uint)(24 + i), 0, 0, CardLocation.MonsterZone, i, CardPosition.FaceUpAttack);
        duel.AddCard(42, 0, 0, CardLocation.Hand);
        var left = Scale(duel, 0, 4);
        Scale(duel, 4, 8);
        Assert.False(duel.LuaBridge.DuelIsPlayerCanPendulumSummon(0));
        var extra = Extra(duel, 44);
        Assert.False(duel.LuaBridge.DuelIsPlayerCanPendulumSummon(0));
        left.Data.LScale = 1;
        Assert.True(duel.LuaBridge.DuelIsPlayerCanPendulumSummon(0));
        var idle = Next<EgoIdlePrompt>(duel);
        var index = idle.SpSummonable.ToList().IndexOf(left);
        Assert.True(index >= 0);
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.SpecialSummon, index));
        var select = Next<EgoCardSelectPrompt>(duel);
        Assert.Same(extra, Assert.Single(select.Candidates));
        Assert.True(select.Cancelable);
        duel.SetResponse(-1);
        Next<EgoIdlePrompt>(duel);
        Assert.Equal(0, duel.Players[0].SpecialSummonsUsedThisTurn);
        Assert.True(duel.LuaBridge.DuelIsPlayerCanPendulumSummon(0));
    }

    [Fact]
    public void GroupProcedureReceivesScriptArgumentsAndFillsOneSummonGroup()
    {
        using var duel = Setup("""
            assert(Duel.IsPlayerCanProcedureSummonGroup(tp,SUMMON_TYPE_SPECIAL))
            Duel.ProcedureSummonGroup(tp,SUMMON_TYPE_SPECIAL)
            """, initializer: """
            local p=Effect.CreateEffect(c)
            p:SetType(EFFECT_TYPE_FIELD)
            p:SetCode(EFFECT_SPSUMMON_PROC_G)
            p:SetRange(LOCATION_MZONE)
            p:SetValue(SUMMON_TYPE_SPECIAL)
            p:SetCondition(function(e,h,mid,re,tp)
                return h==e:GetHandler() and mid and tp==0
            end)
            p:SetOperation(function(e,tp,eg,ep,ev,re,r,rp,h,g,mid)
                assert(h==e:GetHandler() and mid)
                g:AddCard(Duel.GetFirstMatchingCard(nil,tp,LOCATION_HAND,0,nil))
            end)
            c:RegisterEffect(p)
            """);
        var card = duel.AddCard(42, 0, 0, CardLocation.Hand);
        Assert.Same(card, Activate<EgoPositionPrompt>(duel).Card);
        duel.SetResponse((int)CardPosition.FaceUpAttack);
        Finished(duel);
        Assert.Equal(CardLocation.MonsterZone, card.Location);
        Assert.Equal(1, duel.Players[0].SpecialSummonsUsedThisTurn);
        Assert.Single(duel.PendingEvents.OfType<EgoCardSummonedEvent>());
    }

    [Theory]
    [InlineData(EgoApiProfile.Classic, "TYPE_SPELL")]
    [InlineData(EgoApiProfile.Edo, "TYPE_SPELL")]
    [InlineData(EgoApiProfile.Kcg, "TYPE_SPELL")]
    [InlineData(EgoApiProfile.Classic, "TYPE_SPELL,OPCODE_ISTYPE,151,OPCODE_ISCODE,OPCODE_AND")]
    [InlineData(EgoApiProfile.Edo, "{TYPE_SPELL,OPCODE_ISTYPE,151,OPCODE_ISCODE,OPCODE_AND}")]
    [InlineData(EgoApiProfile.Kcg, "TYPE_SPELL,OPCODE_ISTYPE,151,OPCODE_ISCODE,OPCODE_AND")]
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
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    public void MultiSelectSuspendsAndPreservesOrderAndOriginalIndices(int count)
    {
        string operation = count switch
        {
            0 => "assert(Duel.SelectCardsFromCodes(tp,2,3,true,false,11,22,33,44)==nil)",
            2 => "local a,b,c=Duel.SelectCardsFromCodes(tp,2,3,true,false,11,22,33,44) assert(a==22 and b==44 and c==nil)",
            _ => "local a,b,c=Duel.SelectCardsFromCodes(tp,2,3,true,true,{11,22,33,22}) assert(a[1]==22 and a[2]==4 and b[1]==11 and b[2]==1 and c[1]==22 and c[2]==2)"
        };
        using var duel = Setup(operation);
        var prompt = Activate<EgoCardSelectPrompt>(duel);
        Assert.Equal((2, 3, true), (prompt.MinCount, prompt.MaxCount, prompt.Cancelable));
        Assert.Equal(8000, duel.Players[0].LifePoints);
        Assert.Equal(4, prompt.Candidates.Count);
        Assert.All(prompt.Candidates, c => Assert.Equal(0, (int)c.Location));
        var selection = Assert.Single(duel.Messages.DrainFrames(), f => f.MessageType == GameMessage.SelectCard);
        Assert.Equal(15 + 14 * 4, selection.RawMessage.Length);
        foreach (int[] invalid in new[] { new[] { 1 }, [2, 2], [0, 4], [0, 1, 2, 3] })
        {
            duel.SetResponse(EgoResponseDecoder.EncodeTypedCardSelection(EgoCardSelectionEncoding.ByteArray, invalid));
            Assert.Same(prompt, Next<EgoCardSelectPrompt>(duel));
        }
        if (count == 0) duel.SetResponse(-1);
        else duel.SetResponse(EgoResponseDecoder.EncodeTypedCardSelection(EgoCardSelectionEncoding.ByteArray,
            count == 2 ? [1, 3] : [3, 0, 1]));
        Finished(duel);
    }

    [Theory]
    [InlineData(EgoApiProfile.Classic, false, false)]
    [InlineData(EgoApiProfile.Edo, false, false)]
    [InlineData(EgoApiProfile.Edo, true, false)]
    [InlineData(EgoApiProfile.Kcg, true, false)]
    [InlineData(EgoApiProfile.Classic, false, true)]
    [InlineData(EgoApiProfile.Edo, true, true)]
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

    [Theory]
    [InlineData(EgoApiProfile.Classic)]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void OptionalNilHonorsEnumDefaultsAndPreservesLuaBooleanSemantics(EgoApiProfile profile)
    {
        using var duel = Setup("", profile);
        var api = duel.LuaBridge;
        Assert.True(api.TryInvoke("Duel", "RevealSelectDeckSequence", [], out _));
        Assert.True(duel.IsRevealSelectDeckSequenceEnabled);
        Assert.True(api.TryInvoke("Duel", "RevealSelectDeckSequence", [null], out _));
        Assert.False(duel.IsRevealSelectDeckSequenceEnabled);
        Assert.True(api.TryInvoke("Duel", "RevealSelectDeckSequence", [0L], out _));
        Assert.True(duel.IsRevealSelectDeckSequenceEnabled);
        var card = duel.AddCard(42, 0, 0, CardLocation.Hand);
        Assert.True(api.TryInvoke("Duel", "Remove", [card, null, null], out _));
        Assert.Equal(CardLocation.Removed, card.Location);
        Assert.True(card.IsFaceUp);
        Assert.Equal(EgoReason.Effect, card.Reason);
    }

    [Theory]
    [InlineData(EgoApiProfile.Classic)]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void NilOptionalNumericParameterDiffersFromZero(EgoApiProfile profile)
    {
        foreach (string args in new[] { "", ",nil,false", ",0,false" })
        {
            using var duel = Setup($"local c=Duel.GetFirstMatchingCard(nil,1,LOCATION_HAND,0,nil) Duel.SSet(1,c{args})", profile);
            var card = duel.AddCard(151, 1, 1, CardLocation.Hand);
            Activate<EgoIdlePrompt>(duel);
            Assert.Equal(7777, duel.Players[0].LifePoints);
            Assert.Equal(CardLocation.SpellZone, card.Location);
            Assert.Equal(args.StartsWith(",0", StringComparison.Ordinal) ? 0 : 1, card.Controller);
        }
    }
}
