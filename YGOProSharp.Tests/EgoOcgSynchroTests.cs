using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class EgoOcgSynchroTests
{
    private const uint Synchro = 10240001;
    private static EgoCardData ReadCard(uint id)
    {
        var card = EgoCardData.CreateSimpleMonster(id, 1000, 1000, id == Synchro ? 8 : id % 10, isEffect: true);
        if (id == Synchro) card.Type |= (uint)CardType.Synchro;
        else if (id < 10) card.Type |= (uint)CardType.Tuner;
        return card;
    }

    private static EgoCard Add(EgoDuel duel, uint code, int slot) =>
        duel.AddCard(code, 0, 0, CardLocation.MonsterZone, slot, CardPosition.FaceUpAttack);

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
}
