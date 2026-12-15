using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class EgoOcgSynchroTests
{
    private const uint Synchro = 10240001;
    private const uint SumType = (uint)EgoSummonType.Synchro;

    private static EgoCardData ReadCard(uint id)
    {
        var card = EgoCardData.CreateSimpleMonster(id, 1000, 1000, id == Synchro ? 8 : id % 10, isEffect: true);
        if (id == Synchro) card.Type |= (uint)CardType.Synchro;
        else if (id < 10) card.Type |= (uint)CardType.Tuner;
        return card;
    }

    private static EgoCard Add(EgoDuel duel, uint code, int slot) =>
        duel.AddCard(code, 0, 0, CardLocation.MonsterZone, slot, CardPosition.FaceUpAttack);

    private static EgoEffect Register(EgoDuel duel, EgoCard owner, EgoEffectCode code, int value = 1)
    {
        var effect = duel.CreateEffect(owner);
        effect.Code = code;
        effect.Type = EgoEffectType.Single;
        effect.IntValue = value;
        owner.RegisterEffect(effect);
        return effect;
    }

    [Fact]
    public void NoSynchroMaterials()
    {
        using EgoDuel duel = new(new EgoDuelOptions { CardReader = ReadCard });
        var sc = duel.AddCard(Synchro, 0, 0, CardLocation.Extra);
        EgoGroup empty = new();
        var api = duel.LuaBridge;
        Assert.False(api.CardIsSynchroSummonable(sc, null, empty, 2, 2));
        Assert.False(api.DuelSynchroSummon(0, sc, null, empty, 2, 2));
        Assert.False(api.CardIsSpecialSummonable(sc, SumType));
        Assert.False(api.CardIsSpecialSummonable(sc));
        Assert.False(api.DuelProcedureSummon(0, sc, 0));
        Assert.False(api.DuelProcedureSummon(0, sc, (uint)EgoSummonType.Special));
        Assert.False(api.DuelSpecialSummonRule(0, sc, EgoSummonType.Synchro));
        Assert.False(api.CardIsProcedureSummonable(sc, (uint)CardType.Synchro, SumType, null, empty, 2, 2));
        Assert.False(api.DuelProcedureSummon(0, sc, SumType, null, empty, 2, 2));
        Assert.Equal(CardLocation.Extra, sc.Location);
        Assert.Equal(0, duel.Players[0].SpecialSummonsUsedThisTurn);
        Assert.Empty(duel.PendingEvents);
    }

    [Fact]
    public void ManagedProcedureSummonKeepsAnExplicitEmptyPoolWhenCountsAreOmitted()
    {
        using EgoDuel duel = new(new EgoDuelOptions { CardReader = ReadCard });
        var sc = duel.AddCard(Synchro, 0, 0, CardLocation.Extra);
        var tuner = Add(duel, 3, 0);
        var other = Add(duel, 15, 1);
        var api = duel.LuaBridge;
        var empty = new EgoGroup();
        Assert.True(api.CardIsSynchroSummonable(sc));
        Assert.False(api.DuelProcedureSummon(0, sc, SumType, empty));
        Assert.False(api.DuelProcedureSummon(0, sc, SumType, empty, 2));
        Assert.False(api.DuelProcedureSummon(0, sc, SumType, empty, 2, 2));
        Assert.Equal(CardLocation.Extra, sc.Location);
        Assert.Empty(duel.Players[0].Grave);
        Assert.True(api.DuelProcedureSummon(0, sc, SumType, new EgoGroup([tuner, other])));
        Assert.Equal(CardLocation.MonsterZone, sc.Location);
    }

    [Theory]
    [InlineData("twoNonTuners")]
    [InlineData("twoTuners")]
    [InlineData("wrongLevel")]
    [InlineData("tooFew")]
    [InlineData("tooMany")]
    [InlineData("faceDown")]
    [InlineData("blockedMaterial")]
    [InlineData("blockedSynchro")]
    [InlineData("blockedSummon")]
    [InlineData("usedOnce")]
    [InlineData("noZone")]
    [InlineData("wrongTuner")]
    [InlineData("requiredOutsidePool")]
    public void FailedSummonDoesNotConsumeCardsOrRaiseEvents(string test)
    {
        using EgoDuel duel = new(new EgoDuelOptions { CardReader = ReadCard });
        var sc = duel.AddCard(Synchro, 0, 0, CardLocation.Extra);
        var first = Add(duel, test == "twoNonTuners" ? 13U : 3U, 0);
        var second = Add(duel, test switch { "twoTuners" => 5U, "wrongLevel" => 14U, _ => 15U }, 1);
        var must = test switch
        {
            "wrongTuner" => second,
            "requiredOutsidePool" => Add(duel, 3, 2),
            _ => null
        };
        EgoGroup pool = new([first, second]);
        switch (test)
        {
            case "faceDown": second.Position = CardPosition.FaceDownDefence; break;
            case "blockedMaterial": Register(duel, first, EgoEffectCode.CannotBeMaterial); break;
            case "blockedSynchro": Register(duel, second, EgoEffectCode.CannotBeSynchroMaterial); break;
            case "blockedSummon": Register(duel, sc, EgoEffectCode.CannotSpecialSummon); break;
            case "usedOnce":
                sc.SpSummonOnceCode = Synchro;
                duel.MarkSpSummonOnceUsed(0, Synchro);
                break;
            case "noZone": Register(duel, Add(duel, 11, 2), EgoEffectCode.DisableField, 0x7F); break;
        }
        int min = test == "tooFew" ? 3 : 1;
        int max = test == "tooMany" ? 1 : 3;
        var field = duel.Players[0];
        var before = field.MonsterZones.ToArray();
        var events = duel.PendingEvents.ToArray();
        var previous = duel.LastOperatedGroup;
        Assert.False(duel.LuaBridge.CardIsSynchroSummonable(sc, must, pool, min, max));
        Assert.False(duel.LuaBridge.DuelSynchroSummon(0, sc, must, pool, min, max));
        Assert.Equal(CardLocation.Extra, sc.Location);
        Assert.Empty(sc.SummonMaterials);
        Assert.Equal(before, field.MonsterZones);
        Assert.Empty(field.Grave);
        Assert.Equal(0, field.SpecialSummonsUsedThisTurn);
        Assert.Equal(events, duel.PendingEvents);
        Assert.Same(previous, duel.LastOperatedGroup);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlayerChoosesBetweenValidCombinationsBeforePlacement(bool chooseZone)
    {
        using EgoDuel duel = new(new EgoDuelOptions
        {
            Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
            CardReader = ReadCard, PromptZoneSelection = chooseZone, PromptEmptyChains = false
        });
        var sc = duel.AddCard(Synchro, 0, 0, CardLocation.Extra);
        var tuner = Add(duel, 3, 0);
        var skipped = Add(duel, 15, 1);
        var chosen = Add(duel, 25, 2);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        Assert.True(duel.LuaBridge.DuelSynchroSummon(0, sc, tuner));
        var select = Assert.IsType<EgoCardSelectPrompt>(duel.CurrentPrompt);
        Assert.Contains(duel.PendingEvents, ev => ev is EgoHintEvent { HintType: 3, Player: 0, Data: 512 });
        Assert.Equal(new[] { skipped, chosen }, select.Candidates);
        Assert.Empty(duel.Players[0].Grave);
        duel.SetResponse(new byte[] { 1, 1 });
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        if (chooseZone)
        {
            var place = Assert.IsType<EgoPlacePrompt>(duel.CurrentPrompt);
            Assert.Equal(0U, place.DisabledZoneMask & (1U << 2));
            Assert.NotEqual(0U, place.DisabledZoneMask & (1U << 1));
            Assert.Empty(duel.Players[0].Grave);
            duel.SetResponse(new byte[] { 0, (byte)CardLocation.MonsterZone, 2 });
            Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
            Assert.IsType<EgoPositionPrompt>(duel.CurrentPrompt);
            duel.SetResponse((int)CardPosition.FaceUpDefence);
            Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
            Assert.Equal(2, sc.Sequence);
            Assert.Equal(CardPosition.FaceUpDefence, sc.Position);
        }
        Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        Assert.Equal(CardLocation.MonsterZone, sc.Location);
        Assert.Equal(CardLocation.MonsterZone, skipped.Location);
        Assert.Equal(new[] { tuner, chosen }, sc.SummonMaterials);
    }

    [Fact]
    public void ValidCombinationUsesRequiredCardsAndAlternateLevel()
    {
        using EgoDuel duel = new(new EgoDuelOptions { CardReader = ReadCard });
        var sc = duel.AddCard(Synchro, 0, 0, CardLocation.Extra);
        var other = Add(duel, 15, 0);
        var tuner = Add(duel, 3, 1);
        var required = Add(duel, 12, 2);
        Register(duel, required, EgoEffectCode.SynchroLevel, (5 << 16) | 2);
        EgoGroup pool = new([other, required, tuner]);
        EgoGroup must = new([required, tuner]);
        var api = duel.LuaBridge;
        Assert.False(api.DuelCheckTunerMaterial(sc, other, mg: pool));
        Assert.True(api.DuelCheckSynchroMaterial(sc, minc: 1, maxc: 1, smat: required, mg: pool));
        Assert.False(api.DuelCheckSynchroMaterial(sc, minc: 2, maxc: 2, smat: required, mg: pool));
        Assert.True(api.CardIsProcedureSummonable(sc, (uint)CardType.Synchro, SumType, must, pool, 2, 2));
        Assert.True(api.DuelProcedureSummon(0, sc, SumType, must, pool, 2, 2));
        Assert.Equal(CardLocation.MonsterZone, sc.Location);
        Assert.True(sc.IsStatus(EgoCardStatus.ProcComplete));
        Assert.Equal(EgoSummonType.Synchro, sc.SummonType);
        Assert.Equal(CardLocation.MonsterZone, other.Location);
        Assert.Equal(new[] { tuner, required }, sc.SummonMaterials);
        Assert.Equal(1, duel.Players[0].SpecialSummonsUsedThisTurn);
        Assert.All(sc.SummonMaterials, c =>
        {
            Assert.Equal(CardLocation.Grave, c.Location);
            Assert.True(c.Reason.HasFlag(EgoReason.Material | EgoReason.Synchro));
        });
    }

    [Fact]
    public void FullFieldMayUseZoneVacatedByMaterial()
    {
        using EgoDuel duel = new(new EgoDuelOptions { CardReader = ReadCard, Flags = EgoDuelFlags.ModeMr4 });
        var sc = duel.AddCard(Synchro, 0, 0, CardLocation.Extra);
        var tuner = Add(duel, 3, 5);
        var second = Add(duel, 15, 1);
        for (int i = 0; i < 5; i++)
            if (i != 1) Add(duel, 11, i);
        var pool = new EgoGroup([tuner, second]);
        Assert.True(duel.LuaBridge.CardIsSynchroSummonable(sc, tuner, pool, 2, 2));
        Assert.True(duel.LuaBridge.DuelSynchroSummon(0, sc, tuner, pool, 2, 2));
        Assert.Equal(CardLocation.MonsterZone, sc.Location);
        Assert.InRange(sc.Sequence, 5, 6);
        Assert.Equal(2, duel.Players[0].Grave.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LuaProcedureSummonRechecksRequiredMaterialsAfterChain(bool materialLeft)
    {
        const uint source = 91230789;
        EgoScriptRegistry scripts = new();
        scripts.RegisterLegacyLuaCardSource(source, $$"""
            local s = GetID()
            function s.initial_effect(c)
                local e = Effect.CreateEffect(c)
                e:SetType(EFFECT_TYPE_IGNITION)
                e:SetRange(LOCATION_MZONE)
                e:SetOperation(function(e,tp)
                    local sc = Duel.GetFirstMatchingCard(nil,tp,LOCATION_EXTRA,0,nil)
                    local t = Duel.GetFieldCard(tp,LOCATION_MZONE,0)
                    local n = Duel.GetFieldCard(tp,LOCATION_MZONE,1)
                    local pool = Group.FromCards(t,n)
                    assert(not sc:IsSynchroSummonable(nil,Group.CreateGroup(),2,2))
                    assert(sc:IsSynchroSummonable(t,pool,2,2))
                    assert(Duel.CheckTunerMaterial(sc,t,Card.IsTuner,Card.IsNotTuner,1,1,pool))
                    assert(not Duel.CheckSynchroMaterial(sc,Card.IsNotTuner,nil,1,1,nil,pool))
                    assert(sc:IsProcedureSummonable(TYPE_SYNCHRO,SUMMON_TYPE_SYNCHRO,n,pool,2,2))
                    Duel.ProcedureSummon(tp,sc,SUMMON_TYPE_SYNCHRO,n,pool,2,2)
                    assert(sc:IsLocation(LOCATION_EXTRA))
                    {{(materialLeft ? "Duel.SendtoGrave(n,REASON_EFFECT)" : "")}}
                end)
                c:RegisterEffect(e)
            end
            """);
        List<string> errors = [];
        using EgoDuel duel = new(new EgoDuelOptions
        {
            Profile = EgoApiProfile.Edo, PromptEmptyChains = false, CardReader = ReadCard, ScriptRegistry = scripts,
            Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (msg, type) => { if (type == EgoLogType.Error) errors.Add(msg); }
        });
        var sc = duel.AddCard(Synchro, 0, 0, CardLocation.Extra);
        var tuner = Add(duel, 3, 0);
        var required = Add(duel, 15, 1);
        var activator = Add(duel, source, 2);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        var idle = Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        int index = idle.Activatable.ToList().FindIndex(e => e.Handler == activator);
        Assert.True(index >= 0);
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, index));
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        Assert.Empty(errors);
        Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        Assert.Empty(duel.CurrentChain);
        if (materialLeft)
        {
            Assert.Equal(CardLocation.Extra, sc.Location);
            Assert.Equal(CardLocation.MonsterZone, tuner.Location);
            Assert.Equal(CardLocation.Grave, required.Location);
            Assert.Empty(sc.SummonMaterials);
            Assert.Equal(0, duel.Players[0].SpecialSummonsUsedThisTurn);
            return;
        }
        Assert.Equal(CardLocation.MonsterZone, sc.Location);
        Assert.Equal(new[] { tuner, required }, sc.SummonMaterials);
        Assert.Equal(2, duel.Players[0].Grave.Count);
    }

    [Fact]
    public void LuaProcedureReceivesMaterialConstraintsAndCannotFallBackWhenRejected()
    {
        EgoScriptRegistry scripts = new();
        scripts.RegisterLegacyLuaCardSource(Synchro, """
            local s = GetID()
            function s.initial_effect(c)
                local e = Effect.CreateEffect(c)
                e:SetType(EFFECT_TYPE_FIELD)
                e:SetCode(EFFECT_SPSUMMON_PROC)
                e:SetRange(LOCATION_EXTRA)
                e:SetValue(SUMMON_TYPE_SYNCHRO)
                e:SetCondition(function(e, sc, must, pool, min, max)
                    return must and #must == 1 and must:GetFirst():IsCode(15)
                        and pool and #pool == 2 and min == 2 and max == 2
                end)
                e:SetOperation(function(e,tp,eg,ep,ev,re,r,rp,sc,must,pool,min,max)
                    assert(sc == e:GetHandler() and #must == 1 and #pool == 2 and min == 2 and max == 2)
                    sc:SetMaterial(pool)
                    Duel.SendtoGrave(pool, REASON_MATERIAL | REASON_SYNCHRO)
                end)
                c:RegisterEffect(e)
            end
            """);
        List<string> errors = [];
        using EgoDuel duel = new(new EgoDuelOptions
        {
            Profile = EgoApiProfile.Edo, PromptEmptyChains = false, CardReader = ReadCard, ScriptRegistry = scripts,
            Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (msg, type) => { if (type == EgoLogType.Error) errors.Add(msg); }
        });
        var sc = duel.AddCard(Synchro, 0, 0, CardLocation.Extra);
        var tuner = Add(duel, 3, 0);
        var required = Add(duel, 15, 1);
        EgoGroup pool = new([tuner, required]);
        Assert.Empty(errors);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        Assert.False(duel.LuaBridge.CardIsSynchroSummonable(sc, required, new EgoGroup(), 2, 2));
        Assert.False(duel.LuaBridge.DuelSynchroSummon(0, sc, required, new EgoGroup(), 2, 2));
        Assert.False(duel.LuaBridge.CardIsSynchroSummonable(sc, tuner, pool, 2, 2));
        Assert.False(duel.LuaBridge.DuelSynchroSummon(0, sc, tuner, pool, 2, 2));
        var blocked = Register(duel, Add(duel, 11, 2), EgoEffectCode.DisableField, 0x7F);
        Assert.False(duel.LuaBridge.CardIsSynchroSummonable(sc, required, pool, 2, 2));
        Assert.False(duel.LuaBridge.DuelSynchroSummon(0, sc, required, pool, 2, 2));
        Assert.Empty(duel.Players[0].Grave);
        blocked.ResetEffect();
        Assert.Equal(CardLocation.Extra, sc.Location);
        Assert.True(duel.LuaBridge.CardIsSynchroSummonable(sc, required, pool, 2, 2));
        Assert.True(duel.LuaBridge.DuelSynchroSummon(0, sc, required, pool, 2, 2));
        Assert.Empty(errors);
        Assert.IsType<EgoPositionPrompt>(duel.CurrentPrompt);
        duel.SetResponse((int)CardPosition.FaceUpAttack);
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt);
        Assert.Equal(CardLocation.MonsterZone, sc.Location);
        Assert.Equal(2, sc.SummonMaterials.Count);
        Assert.Equal(2, duel.Players[0].Grave.Count);
    }
}
