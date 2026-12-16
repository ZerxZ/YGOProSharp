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
            assert(Duel.Remove(protected,POS_FACEUP,REASON_EFFECT)==0)
            assert(#Duel.GetOperatedGroup()==0)
            assert(Duel.Destroy(protected,REASON_COST)==1)
            """);
        var protectedCard = duel.AddCard(155, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        var vulnerable = duel.AddCard(156, 0, 0, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack);
        Activate<EgoIdlePrompt>(duel);
        Assert.Equal(7777, duel.Players[0].LifePoints);
        Assert.Equal(CardLocation.Grave, protectedCard.Location);
        Assert.Equal(CardLocation.Grave, vulnerable.Location);
        IgnoreImmuneStillAllowsDestruction();
    }

    private void IgnoreImmuneStillAllowsDestruction()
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
    public void DestructionWaitsForReplacementChoiceBeforeResumingTheOuterEffect()
    {
        VerifyPaidTargetSelection();
        VerifyRejectedActivation();
        foreach (bool accept in new[] { false, true })
        {
            using var duel = Setup("""
                local c=Duel.GetFieldCard(tp,LOCATION_MZONE,1)
                local r=Effect.CreateEffect(c)
                r:SetType(EFFECT_TYPE_SINGLE+EFFECT_TYPE_CONTINUOUS)
                r:SetCode(EFFECT_DESTROY_REPLACE)
                r:SetTarget(function(re,p,eg,ep,ev,reason,flags,rp,chk)
                    if chk==0 then return Duel.GetFieldGroupCount(p,LOCATION_HAND,0)>0 end
                    if not Duel.SelectEffectYesNo(p,c,96) then return false end
                    local g=Duel.SelectMatchingCard(p,nil,p,LOCATION_HAND,0,1,1,nil)
                    Duel.SendtoGrave(g,REASON_EFFECT+REASON_REPLACE)
                    return true
                end)
                c:RegisterEffect(r)
                local g=Group.FromCards(c,Duel.GetFieldCard(tp,LOCATION_MZONE,2))
                local count=Duel.Destroy(g,REASON_EFFECT)
                assert(#Duel.GetOperatedGroup()==count)
                if Duel.GetFieldGroupCount(tp,LOCATION_HAND,0)==0 then
                    assert(count==1)
                    assert(not Duel.GetOperatedGroup():IsContains(c))
                    assert(Duel.Destroy(c,REASON_EFFECT)==1)
                else
                    assert(count==2)
                end
                """, EgoApiProfile.Classic, initializer: """
                local quick=Effect.CreateEffect(c)
                quick:SetType(EFFECT_TYPE_QUICK_O)
                quick:SetCode(EVENT_FREE_CHAIN)
                quick:SetRange(LOCATION_MZONE)
                quick:SetCondition(function(e,tp) return Duel.GetFieldGroupCount(tp,LOCATION_GRAVE,0)>=2 end)
                c:RegisterEffect(quick)
                """);
            var target = duel.AddCard(155, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
            var other = duel.AddCard(156, 0, 0, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack);
            var cost = duel.AddCard(157, 0, 0, CardLocation.Hand);
            Assert.Same(target, Activate<EgoYesNoPrompt>(duel).EffectCard);
            Assert.Equal(8000, duel.Players[0].LifePoints);
            duel.SetResponse(accept ? 1 : 0);
            if (accept)
            {
                Assert.Same(cost, Assert.Single(Next<EgoCardSelectPrompt>(duel).Candidates));
                Assert.Equal(CardLocation.MonsterZone, target.Location);
                duel.SetResponse(new byte[] { 1, 0 });
            }
            // 结算后才满足条件的快速效果不能被省略空询问的选项跳过。
            var after = Next<EgoChainPrompt>(duel);
            Assert.Equal(EgoChainContinuation.AfterChain, after.Continuation);
            Assert.Single(after.Candidates);
            duel.SetResponse(-1);
            Finished(duel);
            Assert.Equal(accept ? CardLocation.Grave : CardLocation.Hand, cost.Location);
            Assert.Equal(CardLocation.Grave, target.Location);
            Assert.Equal(CardLocation.Grave, other.Location);
        }
    }

    private void VerifyPaidTargetSelection()
    {
        using var duel = Setup("""
            assert(Duel.GetReadyChain()==1)
            assert(Duel.Destroy(Duel.GetFirstTarget(),REASON_EFFECT)==1)
            """, EgoApiProfile.Classic, initializer: """
            e:SetProperty(EFFECT_FLAG_CARD_TARGET)
            e:SetCost(function(e,tp,eg,ep,ev,re,r,rp,chk)
                if chk==0 then return Duel.CheckLPCost(tp,500) end
                assert(Duel.GetCurrentChain()==1 and Duel.GetReadyChain()==0)
                Duel.PayLPCost(tp,500)
            end)
            e:SetTarget(function(e,tp,eg,ep,ev,re,r,rp,chk)
                if chk==0 then return true end
                assert(Duel.GetLP(tp)==7500 and Duel.GetReadyChain()==0)
                Duel.SelectTarget(tp,nil,tp,0,LOCATION_MZONE,1,1,nil)
            end)
            """);
        var target = duel.AddCard(155, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        Assert.Same(target, Assert.Single(Activate<EgoCardSelectPrompt>(duel).Candidates));
        Assert.Single(duel.CurrentChain);
        Assert.Empty(duel.PendingEvents.OfType<EgoBecomeTargetEvent>());
        duel.SetResponse(new byte[] { 1, 0 });
        Finished(duel);
        Assert.Equal(CardLocation.Grave, target.Location);
        Assert.Collection(duel.PendingEvents.Where(e => e is EgoChainLinkAddedEvent
                or EgoLifePointsChangedEvent { Kind: EgoLpChangeKind.PayCost }
                or EgoBecomeTargetEvent or EgoChainStepEvent { StepMessage: GameMessage.Chained }),
            e => Assert.IsType<EgoChainLinkAddedEvent>(e),
            e => Assert.Equal(500, Assert.IsType<EgoLifePointsChangedEvent>(e).Amount),
            e => Assert.Same(target, Assert.Single(Assert.IsType<EgoBecomeTargetEvent>(e).Targets)),
            e => Assert.Equal(1, Assert.IsType<EgoChainStepEvent>(e).ChainNumber));
    }

    private void VerifyRejectedActivation()
    {
        using var duel = Setup("error('operation must not run')", EgoApiProfile.Classic, initializer: """
            e:SetCost(function(e,tp,eg,ep,ev,re,r,rp,chk) return chk==0 end)
            e:SetTarget(function(e,tp,eg,ep,ev,re,r,rp,chk)
                assert(chk==0)
                return true
            end)
            """);
        Activate<EgoIdlePrompt>(duel);
        Assert.Empty(duel.CurrentChain);
        Assert.Equal(0, duel.Players[0].ChainsActivatedThisTurn);
        Assert.Equal(8000, duel.Players[0].LifePoints);
        Assert.Equal([GameMessage.Chained, GameMessage.ChainNegated, GameMessage.ChainSolving, GameMessage.ChainSolved],
            duel.PendingEvents.OfType<EgoChainStepEvent>().Select(e => e.StepMessage));
        Assert.Single(duel.PendingEvents.OfType<EgoChainEndedEvent>());
    }

    [Fact]
    public void XyzCheckAndPromptUseTheSameSuppliedGroupAndRestrictions()
    {
        using var duel = Setup("""
            local xyz=e:GetHandler()
            local g=Duel.GetFieldGroup(tp,LOCATION_HAND,0)
            local blocked=g:Filter(Card.IsCode,nil,157):GetFirst()
            -- 侵蚀感染要求回主卡组，不能用场上的超量怪兽支付。
            assert(not xyz:IsAbleToDeckAsCost() and xyz:IsAbleToExtraAsCost())
            assert(xyz:IsAbleToDeckOrExtraAsCost())
            assert(blocked:IsAbleToDeckAsCost() and not blocked:IsAbleToExtraAsCost())
            local noCost=Effect.CreateEffect(blocked)
            noCost:SetType(EFFECT_TYPE_SINGLE)
            noCost:SetCode(EFFECT_CANNOT_USE_AS_COST)
            blocked:RegisterEffect(noCost)
            assert(not blocked:IsAbleToDeckOrExtraAsCost())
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
        duel.Players[0].EnumerateMonsters().Single().Data.Type |= (uint)CardType.Xyz;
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
        if (profile == EgoApiProfile.Classic)
            Assert.Equal(SearchDeck([155, 151, 156, 157]), SearchDeck([157, 156, 151, 155]));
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

    private byte[] SearchDeck(uint[] order)
    {
        using var duel = Setup("""
            local g=Duel.SelectMatchingCard(tp,nil,tp,LOCATION_DECK,0,1,1,nil)
            assert(g:GetFirst():IsCode(157))
            Duel.SendtoHand(g,tp,REASON_EFFECT)
            """, EgoApiProfile.Classic);
        foreach (uint code in order)
            duel.AddCard(code, 0, 0, CardLocation.Deck);
        var prompt = Activate<EgoCardSelectPrompt>(duel);
        Assert.Equal([151U, 157U, 156U, 155U], prompt.Candidates.Select(c => c.Data.Code));
        var frame = Assert.Single(duel.Messages.DrainFrames(), f => f.MessageType == GameMessage.SelectCard).RawMessage;
        var selection = ReadSelection(frame);
        Assert.Equal([0, 1, 2, 3], selection.Cards.Select(c => (int)c.Sequence));

        var cards = prompt.Candidates;
        duel.Messages.WriteSelectUnselectCard(0, true, true, 1, 2, [cards[2]], [cards[0]]);
        var step = ReadSelection(Assert.Single(duel.Messages.DrainFrames()).RawMessage);
        Assert.Equal(0, Assert.Single(step.Cards).Sequence);
        Assert.Equal(1, Assert.Single(step.Selected).Sequence);

        duel.RevealSelectDeckSequence();
        duel.Messages.WriteSelectCard(0, false, 1, 1, cards);
        var visible = ReadSelection(Assert.Single(duel.Messages.DrainFrames()).RawMessage);
        Assert.Equal(cards.Select(c => c.Sequence), visible.Cards.Select(c => (int)c.Sequence));
        duel.Messages.WriteSelectCard(1, false, 1, 1, cards);
        var opponent = ReadSelection(Assert.Single(duel.Messages.DrainFrames()).RawMessage);
        Assert.Equal([0, 1, 2, 3], opponent.Cards.Select(c => (int)c.Sequence));
        duel.SetResponse(new byte[] { 1, 1 });
        Finished(duel);
        Assert.Same(cards[1], Assert.Single(duel.Players[0].Hand));
        return frame;

        static ClassicCardPrompt ReadSelection(byte[] packet)
        {
            using var reader = new BinaryReader(new MemoryStream(packet, 1, packet.Length - 1));
            Assert.True(ClassicCardPrompt.TryRead(reader, packet[0] == (byte)GameMessage.SelectUnselect, out var result));
            Assert.Equal(reader.BaseStream.Length, reader.BaseStream.Position);
            return result;
        }
    }
}
