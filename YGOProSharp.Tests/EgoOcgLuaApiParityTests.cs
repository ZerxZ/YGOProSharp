using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class EgoOcgLuaApiParityTests
{
    [Fact]
    public void LuaDeclarations_SeparateKcgExtensionsAndIncludeInheritedEdoApi()
    {
        string kcg = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.KcgCompat);
        string edo = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.EdoCompat);
        string classic = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.YgoCompat);
        Assert.Contains("function Duel.GetCardLevelFromCode(", kcg);
        Assert.Contains("function Duel.GetCardLevelFromCode(", edo);
        Assert.DoesNotContain("function Duel.GetCardLevelFromCode(", classic);
        Assert.Contains("function Duel.ReadCard(", kcg);
        Assert.Contains("function Effect:SetHandler(", kcg);
        Assert.Contains("CARDDATA_LINK_MARKER = 0xC", kcg);
        Assert.DoesNotContain("CARDDATA_LINK_MARKER", edo);
        Assert.DoesNotContain("function Duel.ReadCard(", edo);
        Assert.DoesNotContain("function Effect:SetHandler(", classic);
    }

    [Fact]
    public void ModernLuaPrompts_PreserveEffectCardAndWideDescriptionsAcrossYields()
    {
        const uint code = 91230109;
        const ulong description = (1UL << 42) + 35;
        EgoScriptRegistry scripts = new();
        scripts.RegisterLegacyLuaCardSource(code, """
            local s = GetID()
            function s.initial_effect(c)
                local e = Effect.CreateEffect(c)
                e:SetType(EFFECT_TYPE_IGNITION)
                e:SetRange(LOCATION_MZONE)
                e:SetOperation(function(e, tp)
                    local desc = (1 << 42) + 35
                    Duel.Hint(3, tp, desc)
                    assert(Duel.GetLastSelectHint() == desc and Duel.GetLastSelectHint(1-tp) == 0)
                    if not Duel.SelectEffectYesNo(tp, e:GetHandler(), desc) then return end
                    if not Duel.SelectYesNo(tp, desc + 1) then return end
                    local n = Duel.SelectOption(tp, false, {desc + 2, desc + 3})
                    Duel.Hint(4, tp, desc + 2 + n)
                    local choice = Duel.SelectMatchingCard(tp, Card.IsCode, tp, LOCATION_MZONE, 0,
                        1, 1, true, nil, 91230109)
                    assert(choice == nil)
                    local empty = Group.FromCards(e:GetHandler()):Select(tp, 0, 1, true, nil)
                    assert(empty ~= nil and #empty == 0)
                end)
                c:RegisterEffect(e)
            end
            """);
        List<string> errors = [];
        using EgoDuel duel = new(new EgoDuelOptions
        {
            Profile = EgoApiProfile.Edo,
            Team0StartHand = 0,
            Team1StartHand = 0,
            CardReader = id => EgoCardData.CreateSimpleMonster(id, 1000, 1000, isEffect: true),
            ScriptRegistry = scripts,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (msg, type) => { if (type == EgoLogType.Error) errors.Add(msg); }
        });
        EgoCard card = duel.AddCard(code, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        duel.Start();
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        var idle = Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        int index = idle.Activatable.ToList().FindIndex(e => e.Handler == card);
        Assert.True(index >= 0);
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, index));
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        foreach (int player in new[] { 1, 0 })
        {
            var response = Assert.IsType<EgoChainPrompt>(duel.CurrentPrompt);
            Assert.Equal(player, response.Player);
            Assert.Empty(response.Candidates);
            duel.SetResponse(-1);
            Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        }
        Assert.Empty(errors);
        var effect = Assert.IsType<EgoYesNoPrompt>(duel.CurrentPrompt);
        Assert.Same(card, effect.EffectCard);
        Assert.Equal(description, effect.Description);
        var request = Assert.Single(duel.Messages.DrainFrames(), frame => frame.MessageType == GameMessage.SelectEffectYn);
        Assert.Equal(description, BinaryPrimitives.ReadUInt64LittleEndian(request.RawMessage.AsSpan()[^8..]));
        duel.SetResponse(1);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        var yesNo = Assert.IsType<EgoYesNoPrompt>(duel.CurrentPrompt);
        Assert.Null(yesNo.EffectCard);
        Assert.Equal(description + 1, yesNo.Description);
        duel.SetResponse(1);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        var options = Assert.IsType<EgoOptionPrompt>(duel.CurrentPrompt);
        Assert.Equal([(description + 2).ToString(), (description + 3).ToString()], options.Options);
        duel.SetResponse(1);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        var hint = Assert.Single(duel.PendingEvents.OfType<EgoHintEvent>(), e => e.HintType == 4);
        Assert.Equal(1, hint.Player);
        Assert.Equal(description + 3, hint.Data);
        var select = Assert.IsType<EgoCardSelectPrompt>(duel.CurrentPrompt);
        Assert.True(select.Cancelable);
        Assert.Same(card, Assert.Single(select.Candidates));
        duel.SetResponse(-1);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        var optional = Assert.IsType<EgoCardSelectPrompt>(duel.CurrentPrompt);
        Assert.True(optional.Cancelable);
        Assert.Equal(0, optional.MinCount);
        duel.SetResponse(new byte[8]);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        foreach (int player in new[] { 0, 1 })
        {
            var after = Assert.IsType<EgoChainPrompt>(duel.CurrentPrompt);
            Assert.Equal(player, after.Player);
            Assert.Equal(EgoChainContinuation.AfterChain, after.Continuation);
            Assert.Equal((uint)EgoTiming.ChainEnd, after.HintTimingSelf);
            Assert.Empty(after.Candidates);
            duel.SetResponse(-1);
            Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        }
        Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        Assert.Empty(errors);
    }

    [Fact]
    public void MustMaterialChecksAcceptPlayerThenSingleCardGroupOrNil()
    {
        RunLua("""
            local c = Duel.GetFieldCard(0, LOCATION_MZONE, 0)
            local other = Duel.GetFieldCard(1, LOCATION_MZONE, 2)
            local code = EFFECT_MUST_BE_FMATERIAL
            assert(Duel.CheckMustMaterial(0, nil, code))
            local e = Effect.CreateEffect(c)
            e:SetType(EFFECT_TYPE_SINGLE)
            e:SetCode(code)
            c:RegisterEffect(e)
            assert(not Duel.CheckMustMaterial(0, nil, code))
            assert(not Duel.CheckMustMaterial(0, other, code))
            assert(Duel.CheckMustMaterial(0, c, code))
            assert(Duel.CheckMustMaterial(1, nil, code))
            local materials = Group.FromCards(c, other)
            assert(Duel.CheckMustMaterial(0, materials, code))
            materials:RemoveCard(c)
            assert(not Duel.CheckMustMaterial(0, materials, code))
            """);
    }

    [Fact]
    public void FaceupExIncludesFaceDownDeckButNotFaceDownBanishedCards()
    {
        RunLua("""
            local c = Duel.GetFieldCard(0, LOCATION_MZONE, 0)
            assert(Duel.SendtoDeck(c, nil, 0, REASON_EFFECT) == 1)
            assert(not c:IsFaceup() and c:IsFaceupEx())
            assert(Duel.Remove(c, POS_FACEDOWN, REASON_EFFECT) == 1)
            assert(not c:IsFaceupEx())
            """);
    }

    [Fact]
    public void FilterQueries_StopAtRequestedCountAndKeepExcludedArgumentsAligned()
    {
        RunLua("""
            local seen = 0
            local function f(c, expected)
                seen = seen + 1
                assert(expected == 23)
                return true
            end
            local c = Duel.GetFirstMatchingCard(f, 0, LOCATION_MZONE, LOCATION_MZONE, nil, 23)
            assert(c and seen == 1)
            assert(Duel.IsExistingMatchingCard(f, 0, LOCATION_MZONE, LOCATION_MZONE, 1, nil, 23) and seen == 2)
            assert(Duel.IsExistingTarget(f, 0, LOCATION_MZONE, LOCATION_MZONE, 1, nil, 23) and seen == 3)
            local g = Duel.SelectMatchingCard(0, f, 0, LOCATION_MZONE, LOCATION_MZONE, 1, 1, true, c, 23)
            assert(#g == 1 and not g:IsContains(c) and seen == 4)
            local picked = Duel.SelectMatchingCard(0, f, 0, LOCATION_MZONE, LOCATION_MZONE, 1, 1, c, 23)
            assert(picked:Equal(g) and seen == 5)
            assert(not g:IsExists(f, 2, nil, 23) and seen == 5)
            assert(c:IsOriginalCode({[3]=91230001, other=91230002}))
            local cards = Group.FromCards({[2]=c, key=g:GetFirst()})
            assert(#cards == 2)
            local single = Group.FromCards(c)
            assert(single == g and not single:Equal(g))
            single.Merge(g)
            assert(single:Equal(cards))
            local empty = g:Select(0, 0, 1, true, g)
            assert(empty ~= nil and #empty == 0)
            """);
    }

    [Fact]
    public void KcgSetCardData_SeparatesPermanentAndNestedTemporaryEdits()
    {
        RunLua("""
            local c = Duel.GetFieldCard(0, LOCATION_MZONE, 0)
            local other = Duel.GetFieldCard(1, LOCATION_MZONE, 2)
            c:SetCardData(CARDDATA_ATTACK, 700)
            local outer = c:SetCardData(CARDDATA_ATTACK, 2800, 0, RESET_EVENT | RESET_LEAVE, other)
            local inner = c:SetCardData(CARDDATA_DEFENSE, 1800, 0, RESET_EVENT | RESET_LEAVE, c)
            assert(outer:GetHandler() == c and outer:GetOwner() == other)
            assert(outer:GetCode() == EFFECT_SET_ENTITY and c:Attack() == 2800 and c:Defense() == 1800)
            outer:SetHandler(other)
            outer:Reset()
            assert(c:Attack() == 700 and c:Defense() == 1800)
            assert(other:Attack() == 1000)
            inner:Reset()
            assert(c:Attack() == 700 and c:Defense() == 900)
            local set = c:SetCardData(CARDDATA_SETCODE, {0x331, 0x109, 0x109}, 0, RESET_EVENT | RESET_LEAVE, c)
            local a,b = c:Setcode()
            assert(a == 0x109 and b == 0x331)
            c:SetCardData(CARDDATA_RACE, 1 << 45, 0, RESET_EVENT | RESET_LEAVE, c)
            assert(c:Race() == 1 << 45)
            Duel.SendtoGrave(c, REASON_EFFECT)
            local old1,old2 = c:Setcode()
            assert(c:Race() == 1 << 41 and old1 == 0x1183 and old2 == 0x2040)
            assert(c:Attack() == 700 and Duel.GetCardAttackFromCode(91230001) == -2)
            """);
    }

    [Fact]
    public void KcgSetEntityCode_RestoresPrintedIdentityProxyAndPictureOnPhaseReset()
    {
        RunLua("""
            local c = Duel.GetFieldCard(0, LOCATION_MZONE, 0)
            local other = Duel.GetFieldCard(1, LOCATION_MZONE, 2)
            c.marker = 'original'
            other.marker = 'other'
            local entity = c:SetEntityCode(91230002, nil, 91230555, {0x201}, TYPE_MONSTER | TYPE_NORMAL,
                -7, ATTRIBUTE_LIGHT, 1 << 45, 3500, 2400, 2, 8, 0x41,
                0, RESET_PHASE | PHASE_END, other, false, 91230102, 91230202, 91230302, other, false)
            local real, current, previous = c:GetRealCode()
            assert(real == 91230102 and current == 91230002 and previous == 91230002)
            assert(c:IsOType(SCOPE_ANIME) and c:GetOriginalAlias() == real and c:GetCodeAlias() == previous)
            assert(c:Attack() == 3500 and c:GetOriginalLevel() == -7 and c:GetOriginalLinkMarker() == 0x41)
            assert(c.marker == 'other' and other:Attack() == 1000)
            assert(entity:GetOwner() == other and Duel.ReadCard(c, CARDDATA_PICCODE) == 91230555)
            assert(c:SetEntityCode(91239999) == nil and c.marker == 'other')
            """, verify: duel =>
        {
            var card = Assert.IsType<EgoCard>(duel.GetFieldCard(0, CardLocation.MonsterZone, 0));
            var frames = duel.Messages.DrainFrames();
            Assert.Contains(frames, f => (int)f.MessageType == 200);
            Assert.Contains(frames, f => (int)f.MessageType == 201);
            card.RemoveResetEffectsOnPhase(DuelPhase.End, 0);
            Assert.Equal(91230001U, card.Data.Code);
            Assert.Equal(0U, card.Data.RealCode);
            Assert.Equal(0U, card.Data.PicCode);
            Assert.True(duel.LoadLegacyLuaSource("restore.lua", Encoding.UTF8.GetBytes("""
                local c = Duel.GetFieldCard(0, LOCATION_MZONE, 0)
                assert(c.marker == 'original' and c:IsOType(SCOPE_CUSTOM))
                assert(c:GetOriginalLevel() == -2 and c:Attack() == -2)
                """)));
        });
    }

    [Fact]
    public void CardDatabaseQueries_PreserveSignedValuesAndSeparatePrintedAndMutableData()
    {
        RunLua("""
            local c = Duel.GetFieldCard(0, LOCATION_MZONE, 0)
            assert(Duel.GetCardAliasFromCode(91230001) == 91230101)
            assert(Duel.GetCardTypeFromCode(91230001) == TYPE_MONSTER | TYPE_NORMAL)
            assert(Duel.GetCardLevelFromCode(91230001) == -2)
            assert(Duel.GetCardAttributeFromCode(91230001) == ATTRIBUTE_LIGHT)
            assert(Duel.GetCardRaceFromCode(91230001) == 1 << 41)
            assert(Duel.GetCardAttackFromCode(91230001) == -2 and Duel.GetCardDefenseFromCode(91230001) == 900)
            assert(Duel.GetCardLscaleFromCode(91230001) == 3 and Duel.GetCardRscaleFromCode(91230001) == 7)
            assert(Duel.GetCardLinkMarkerFromCode(91230001) == 0x41)
            assert(select('#', Duel.GetCardAttackFromCode(91239999)) == 0)
            assert(select('#', Duel.GetCardAttackFromCode(91230003)) == 1)
            assert(Duel.GetCardAttackFromCode(91230003) == 0)
            assert(select('#', Duel.ReadCard(91239999, CARDDATA_LEVEL)) == 0)
            local a,b,c1,c2,r = Duel.ReadCard(c, CARDDATA_ALIAS, CARDDATA_LEVEL, CARDDATA_SETCODE, CARDDATA_RACE)
            assert(a == 91230101 and b == -2 and c1 == 0x1183 and c2 == 0x2040 and r == 1 << 41)
            assert(c:GetOriginalLinkMarker() == 0x41 and c:GetOriginalAlias() == 91230101)
            assert(c:IsOType(0x20) and not c:IsOType(0x01))
            local scoped, full = c:GetCodeAlias()
            assert(scoped == 91230001 and full == 91230101)
            assert(c:GetOriginalLevel() == -2 and c:GetLevel() == -2 and c:Level() == -2)
            assert(c:IsLevel(-2) and c:IsLevelBelow(-1) and not c:IsLevelAbove(1))
            c:Level(-4)
            c:Attack(3200)
            assert(c:GetOriginalLevel() == -4 and Duel.ReadCard(c, CARDDATA_ATTACK) == 3200)
            assert(Duel.ReadCard(91230001, CARDDATA_LEVEL) == -2 and Duel.GetCardAttackFromCode(91230001) == -2)
            """);
    }

    [Fact]
    public void RegisteredEffectQueries_ClassifyByRegistrationAndReturnStableLuaProxies()
    {
        RunLua("""
            local c = Duel.GetFieldCard(0, LOCATION_MZONE, 0)
            local other = Duel.GetFieldCard(1, LOCATION_MZONE, 2)
            local function register(t, code)
                local e = Effect.CreateEffect(c)
                assert(select('#', e:SetType(t)) == 0)
                e:SetCode(code)
                c:RegisterEffect(e)
                return e
            end
            assert(select('#', c:GetEquipEffect()) == 1 and c:GetEquipEffect() == nil)
            local a = register(EFFECT_TYPE_SINGLE | EFFECT_TYPE_TRIGGER_O, EVENT_TO_GRAVE)
            local b = register(EFFECT_TYPE_IGNITION, 0)
            local f = register(EFFECT_TYPE_FIELD, EFFECT_UPDATE_ATTACK)
            local s = register(EFFECT_TYPE_SINGLE, EFFECT_UPDATE_DEFENSE)
            local eq = register(EFFECT_TYPE_EQUIP, EFFECT_UPDATE_DEFENSE)
            local tg = register(EFFECT_TYPE_TARGET, EFFECT_UPDATE_ATTACK)
            local xm = register(EFFECT_TYPE_XMATERIAL, EFFECT_UPDATE_ATTACK)
            local first,second,extra = c:GetTriggerEffect(true)
            assert(first == b and second == a and extra == nil)
            local field1,field2 = c:GetFieldEffect()
            assert(field1 == f and field2 == s and select('#', c:GetFieldEffect()) == 2)
            assert(c:GetEquipEffect(true) == eq and c:GetTargetEffect() == tg and c:GetXMaterialEffect() == xm)
            eq:SetOwner(other)
            assert(eq:GetHandler() == c and eq:GetOwner() == other)
            eq:SetHandler(other)
            assert(eq:GetHandlerPlayer() == 1 and other:GetEquipEffect() == eq and c:GetEquipEffect() == nil)
            eq:Reset()
            assert(other:GetEquipEffect() == nil)
            """);
    }

    [Fact]
    public void ZoneMasks_UseRelativeSidesAndRestrictSpecialSummonChecks()
    {
        RunLua("""
            local c = Duel.GetFieldCard(0, LOCATION_MZONE, 0)
            local other = Duel.GetFieldCard(1, LOCATION_MZONE, 2)
            local spell = Duel.GetFieldCard(0, LOCATION_SZONE, 4)
            local hand = Duel.GetFieldCard(0, LOCATION_HAND, 0)
            local picked = Duel.GetCardsInZone(0, (1 << 0) | (1 << 12) | (1 << 18))
            assert(#picked == 3 and picked:IsContains(c) and picked:IsContains(spell) and picked:IsContains(other))
            assert(Duel.GetCardsInZone(1, (1 << 28)):GetFirst() == spell)
            assert(Duel.GetCardsInZone(1, 4):GetFirst() == other)
            assert(select('#', Duel.GetCardsInZone(2, 1)) == 0)
            local e = Effect.CreateEffect(c)
            assert(not c:IsCanBeSpecialSummoned(e, 0, 0, false, false))
            assert(not hand:IsCanBeSpecialSummoned(e, 0, 0, false, false, POS_FACEUP, 0, 1))
            assert(hand:IsCanBeSpecialSummoned(e, 0, 0, false, false, POS_FACEUP, 0, 4))
            assert(not hand:IsCanBeSpecialSummoned(e, 0, 0, false, false, POS_FACEUP, 1, 4))
            assert(Duel.SpecialSummon(hand, 0, 0, 0, false, false, POS_FACEUP_ATTACK, 4) == 1)
            assert(Duel.GetFieldCard(0, LOCATION_MZONE, 2) == hand)
            """);
    }

    [Fact]
    public void KcgRandomPool_UsesDatabaseAndTerminatesWhenFiltersExhaustCandidates()
    {
        RunLua("""
            local codes = {Duel.GetRandomGroup(0, 50, TYPE_MONSTER, ATTRIBUTE_LIGHT, 1 << 41, 0x20, {0x183, 0x555}, false)}
            assert(#codes == 3 and codes[1] == 91230001 and codes[2] == codes[1] and codes[3] == codes[1])
            local empty = Duel.GetRandomGroup(1, 10, TYPE_SPELL, 0, 1 << 41)
            assert(#empty == 0)
            assert(Duel.GetRandomGroup(0, 1, TYPE_TOKEN, 0, 0, 0, nil, true, false) == 91230004)
            assert(select('#', Duel.GetRandomGroup(2, 1)) == 0)
            """);
    }

    [Fact]
    public void KcgMoveTurnCount_IncrementsOnlyCurrentPlayerAndPreservesPhase()
    {
        RunLua("""
            local tp, phase = Duel.GetTurnPlayer(), Duel.GetCurrentPhase()
            assert(Duel.GetMasterRule() == 5 and Duel.GetTurnCount() == 1)
            assert(Duel.GetTurnCount(tp) == 1 and Duel.GetTurnCount(1 - tp) == 0)
            assert(select('#', Duel.MoveTurnCount()) == 0)
            assert(Duel.GetTurnCount() == 2 and Duel.GetTurnCount(tp) == 2 and Duel.GetTurnCount(1 - tp) == 0)
            assert(Duel.GetTurnPlayer() == tp and Duel.GetCurrentPhase() == phase)
            """, start: true);
    }

    private static void RunLua(string script, bool start = false, Action<EgoDuel>? verify = null)
    {
        var source = EgoCardData.CreateSimpleMonster(91230001, -2, 900, race: (EgoRace)(1UL << 41), setCodes: [0x1183, 0x2040]);
        source.Alias = 91230101;
        source.Ot = 0x20;
        source.SignedLevel = -2;
        source.LScale = 3;
        source.RScale = 7;
        source.LinkMarker = 0x41;
        EgoCardData token = source.Clone();
        token.Code = 91230004;
        token.Type |= (uint)CardType.Token;
        EgoCardData fusion = source.Clone();
        fusion.Code = 91230005;
        fusion.Type |= (uint)CardType.Fusion;
        Dictionary<uint, EgoCardData> db = new()
        {
            [source.Code] = source,
            [91230002] = EgoCardData.CreateSimpleMonster(91230002, 1000, 1000),
            [91230003] = EgoCardData.CreateSimpleSpell(91230003),
            [token.Code] = token,
            [fusion.Code] = fusion
        };
        List<string> errors = [];
        using EgoDuel duel = new(new EgoDuelOptions
        {
            Profile = EgoApiProfile.Kcg,
            Team0StartHand = 0,
            Team1StartHand = 0,
            CardReader = db.GetValueOrDefault,
            CardCodes = () => db.Keys,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (msg, type) => { if (type == EgoLogType.Error) errors.Add(msg); }
        });
        duel.AddCard(91230001, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        duel.AddCard(91230002, 1, 1, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack);
        duel.AddCard(91230003, 0, 0, CardLocation.SpellZone, 4, CardPosition.FaceUp);
        duel.AddCard(91230002, 0, 0, CardLocation.Hand, 0, CardPosition.FaceDown);
        if (start)
            duel.Start();
        bool loaded = duel.LoadLegacyLuaSource("api-parity.lua", Encoding.UTF8.GetBytes(script));
        Assert.True(loaded && errors.Count == 0, string.Join(Environment.NewLine, errors));
        verify?.Invoke(duel);
        Assert.Empty(errors);
    }
}
