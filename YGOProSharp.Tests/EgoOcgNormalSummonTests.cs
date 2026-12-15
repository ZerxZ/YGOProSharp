using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class EgoOcgNormalSummonTests
{
    private static EgoDuel CreateDuel(bool chooseZone = false) => new(new EgoDuelOptions
    {
        Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
        PromptEmptyChains = false, PromptZoneSelection = chooseZone,
        CardReader = id => EgoCardData.CreateSimpleMonster(id, 1500, 1000, isEffect: true)
    });

    private static EgoCard InHand(EgoDuel duel, uint code, uint level, int player = 0)
    {
        var card = duel.AddCard(code, player, player, CardLocation.Hand);
        card.Data.Level = level;
        return card;
    }

    private static T Next<T>(EgoDuel duel) where T : EgoPendingPrompt
    {
        Assert.Equal(EgoDuelStatus.Awaiting, duel.Step());
        return Assert.IsType<T>(duel.CurrentPrompt);
    }

    [Fact]
    public void ScriptCannotNormalSummonOrSetWithoutRequiredTributes()
    {
        using var duel = CreateDuel();
        var card = InHand(duel, 1, 7);
        var lua = duel.LuaBridge;
        Assert.False(lua.CardIsSummonable(card));
        Assert.False(lua.CardIsMSetable(card));
        Assert.False(lua.DuelSummon(0, card, false, null, 2, 8));
        Assert.False(lua.DuelMSet(0, card, true, null, 2, 8));
        Assert.Equal(CardLocation.Hand, card.Location);
        Assert.Empty(card.SummonMaterials);
        Assert.Equal(0, duel.Players[0].NormalSummonsUsedThisTurn);
        Assert.Equal(0, duel.Players[0].SpecialSummonsUsedThisTurn);
        Assert.Null(duel.CurrentPrompt);
        Assert.Empty(duel.PendingEvents.OfType<EgoSummonAnnouncedEvent>());
        var idle = Next<EgoIdlePrompt>(duel);
        Assert.Empty(idle.Summonable);
        Assert.Empty(idle.MonsterSetable);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void UsesRequestedPlayerZoneAndNormalAllowance(int player, bool set)
    {
        using var duel = CreateDuel();
        var first = InHand(duel, 1, 4, player);
        var second = InHand(duel, 2, 4, player);
        var lua = duel.LuaBridge;
        Next<EgoIdlePrompt>(duel);
        Assert.False(lua.DuelSummon(1 - player, first, false));
        Assert.False(lua.DuelSummon(player, first, false, null, 0, 0));
        Assert.False(lua.DuelSummon(player, first, false, null, 1));
        Assert.True(set ? lua.DuelMSet(player, first, false, null, 0, 8)
                        : lua.DuelSummon(player, first, false, null, 0, 8));
        Assert.Same(first, duel.Players[player].MonsterZones[3]);
        Assert.Equal(player, first.SummonPlayer);
        Assert.Equal(CardLocation.Hand, first.SummonLocation);
        Assert.Equal(set ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack, first.Position);
        Assert.Equal(EgoSummonType.Normal, first.SummonType);
        Assert.Equal(1, duel.Players[player].NormalSummonsUsedThisTurn);
        Assert.Equal(0, duel.Players[1 - player].NormalSummonsUsedThisTurn);
        Assert.False(lua.CardIsSummonable(second));
        Assert.False(lua.CardIsMSetable(second));
        Assert.False(lua.DuelSummon(player, second, false));
        Assert.False(lua.DuelMSet(player, second, false));
        Assert.False(lua.DuelSummon(player, second, true, null, 0, 8));
        Assert.True(lua.CardIsSummonable(second, true));
        Assert.True(lua.DuelSummon(player, second, true, null, 0, 2));
        Assert.Same(second, duel.Players[player].MonsterZones[1]);
        Assert.Equal(1, duel.Players[player].NormalSummonsUsedThisTurn);
        Assert.Equal(0, duel.Players[player].SpecialSummonsUsedThisTurn);
        Assert.Equal(2, duel.GetActivityCount(player, (int)EgoActivityType.NormalSummon));
        Assert.Equal(set ? 1 : 2, duel.GetActivityCount(player, (int)EgoActivityType.Summon));
        var events = duel.PendingEvents.OfType<EgoCardSummonedEvent>().ToArray();
        Assert.Equal(set ? 1 : 2, events.Length);
        Assert.All(events, e => Assert.Equal(GameMessage.Summoning, e.SummonMessage));
        Assert.Equal(set, duel.PendingEvents.OfType<EgoCardSetEvent>().Any(e => e.Card == first));
    }

    [Fact]
    public void WrongTributesDoNotMoveCardsOrConsumeAllowance()
    {
        using var duel = CreateDuel(chooseZone: true);
        var field = Enumerable.Range(0, 5).Select(i => duel.AddCard((uint)(10 + i), 0, 0,
            CardLocation.MonsterZone, i, CardPosition.FaceUpAttack)).ToArray();
        var card = InHand(duel, 1, 7);
        int checks = 0;
        var check = duel.CreateEffect(card);
        check.Type = EgoEffectType.Single;
        check.Code = EgoEffectCode.MaterialCheck;
        check.ValueFunc = (_, summoned) =>
        {
            Assert.Same(card, summoned);
            Assert.Equal([field[1], field[3]], card.SummonMaterials);
            Assert.All(card.SummonMaterials, mat =>
            {
                Assert.Same(card, mat.ReasonCard);
                Assert.Equal(CardLocation.MonsterZone, mat.Location);
            });
            return ++checks;
        };
        card.RegisterEffect(check);
        var lua = duel.LuaBridge;
        Assert.Contains(card, Next<EgoIdlePrompt>(duel).Summonable);
        Assert.False(duel.CheckTribute(card, 2, 2, new EgoGroup([field[0], field[1]]), 0, 8));
        Assert.False(duel.CheckTribute(card, 2, 1));
        Assert.False(duel.CheckTribute(card, 0, 0));
        Assert.True(lua.CardIsSummonable(card, false, null, 2, 8));
        Assert.True(lua.DuelSummon(0, card, false, null, 2, 8));
        var prompt = Assert.IsType<EgoTributePrompt>(duel.CurrentPrompt);
        Assert.False(prompt.Cancelable);
        Assert.Equal(2, prompt.RequiredCount);
        duel.SetResponse(-1);
        Assert.Same(prompt, Next<EgoTributePrompt>(duel));
        duel.SetResponse(EgoResponseDecoder.EncodeCardSelection(0, 1));
        Assert.Same(prompt, Next<EgoTributePrompt>(duel));
        Assert.Equal(0, duel.Players[0].NormalSummonsUsedThisTurn);
        Assert.Empty(duel.Players[0].Grave);
        Assert.Empty(card.SummonMaterials);
        Assert.Equal(CardLocation.Hand, card.Location);
        Assert.Equal(0, checks);
        duel.SetResponse(EgoResponseDecoder.EncodeCardSelection(1, 3));
        Next<EgoIdlePrompt>(duel);
        Assert.Equal(1, checks);
        Assert.Same(card, duel.Players[0].MonsterZones[3]);
        Assert.Equal(EgoSummonType.Advance, card.SummonType);
        Assert.Equal([field[1], field[3]], card.SummonMaterials);
        Assert.All(card.SummonMaterials, mat => Assert.Equal(CardLocation.Grave, mat.Location));
        Assert.Equal(1, duel.Players[0].NormalSummonsUsedThisTurn);
        Assert.Equal(0, duel.Players[0].SpecialSummonsUsedThisTurn);
    }

    [Fact]
    public void OnlyOneExtraNormalSummonCanBeUsedAndProcedureMustBelongToCard()
    {
        using var duel = CreateDuel();
        var first = InHand(duel, 1, 4);
        var second = InHand(duel, 2, 7);
        var third = InHand(duel, 3, 4);
        foreach (var card in new[] { second, third })
        {
            var extra = duel.CreateEffect(card);
            extra.Type = EgoEffectType.Single;
            extra.Code = EgoEffectCode.ExtraSummonCount;
            card.RegisterEffect(extra);
        }
        var proc = duel.CreateEffect(second);
        proc.Code = EgoEffectCode.LimitSummonProc;
        proc.Range = CardLocation.Hand;
        proc.Type = EgoEffectType.Field;
        proc.Condition = _ => false;
        int calls = 0;
        proc.Operation = _ => calls++;
        second.RegisterEffect(proc);
        Next<EgoIdlePrompt>(duel);
        var lua = duel.LuaBridge;
        Assert.False(lua.DuelSummon(0, first, false, proc));
        Assert.True(lua.DuelSummon(0, first, false));
        Assert.False(lua.DuelSummon(0, second, false, proc));
        proc.Condition = _ => true;
        Assert.True(lua.DuelSummon(0, second, false, proc));
        Assert.Equal(1, calls);
        Assert.False(lua.CardIsSummonable(third));
        Assert.False(lua.DuelSummon(0, third, false));
        Assert.DoesNotContain(third, Assert.IsType<EgoIdlePrompt>(duel.CurrentPrompt).Summonable);
    }

    [Fact]
    public void ReducedAndWeightedTributesStillRespectCountAndDisabledZones()
    {
        using var duel = CreateDuel();
        var target = InHand(duel, 1, 7);
        var material = duel.AddCard(2, 0, 0, CardLocation.MonsterZone, 3, CardPosition.FaceUpAttack);
        var lua = duel.LuaBridge;
        var pool = new EgoGroup([material]);
        Assert.False(lua.CardIsSummonable(target));
        Assert.Empty(lua.DuelSelectTribute(0, target, 2, 2, pool));
        var weight = duel.CreateEffect(material);
        weight.Type = EgoEffectType.Single;
        weight.Code = EgoEffectCode.DoubleTribute;
        material.RegisterEffect(weight);
        Assert.Same(material, Assert.Single(lua.DuelSelectTribute(0, target, 2, 2, pool)));
        var disable = duel.CreateEffect(material);
        disable.Type = EgoEffectType.Field;
        disable.Range = CardLocation.MonsterZone;
        disable.Code = EgoEffectCode.DisableField;
        disable.IntValue = 8;
        material.RegisterEffect(disable);
        Assert.False(lua.DuelSummon(0, target, false, null, 2, 8));
        Assert.Same(material, duel.Players[0].MonsterZones[3]);
        var reduction = duel.CreateEffect(target);
        reduction.Type = EgoEffectType.Single;
        reduction.Code = EgoEffectCode.DecreaseTribute;
        reduction.IntValue = 1 | (1 << 16);
        target.RegisterEffect(reduction);
        Assert.Equal((1, 1), target.GetTributeRequirement());
        Assert.False(lua.DuelSummon(0, target, false, null, 2));
        Assert.True(lua.DuelSummon(0, target, false, null, 1, 2));
        Assert.Equal(1, Assert.IsType<EgoTributePrompt>(duel.CurrentPrompt).RequiredCount);
        duel.SetResponse(EgoResponseDecoder.EncodeCardSelection(0));
        Next<EgoIdlePrompt>(duel);
        Assert.Same(target, duel.Players[0].MonsterZones[1]);
        Assert.Same(material, Assert.Single(target.SummonMaterials));
    }

    [Fact]
    public void CustomLuaProcedureReceivesNormalSummonParametersAndWaitsForTribute()
    {
        const uint code = 91230889;
        EgoScriptRegistry scripts = new();
        scripts.RegisterLegacyLuaCardSource(code, """
            local s = GetID()
            function s.initial_effect(c)
                local e=Effect.CreateEffect(c)
                e:SetType(EFFECT_TYPE_SINGLE)
                e:SetCode(EFFECT_LIMIT_SUMMON_PROC)
                e:SetValue(SUMMON_TYPE_ADVANCE)
                e:SetCondition(function(e,c,min,zone)
                    return min==1 and zone==8 and Duel.CheckTribute(c,1,1,nil,0,zone)
                end)
                e:SetTarget(function(e,tp,eg,ep,ev,re,r,rp,c,min,zone)
                    assert(c==e:GetHandler() and min==1 and zone==8)
                    return true
                end)
                e:SetOperation(function(e,tp,eg,ep,ev,re,r,rp,c,min,zone)
                    assert(c==e:GetHandler() and min==1 and zone==8)
                    local g=Duel.SelectTribute(tp,c,1,1,nil,tp,zone,false)
                    c:SetMaterial(g)
                    Duel.Release(g,REASON_SUMMON|REASON_MATERIAL)
                end)
                c:RegisterEffect(e)
            end
            """);
        List<string> errors = [];
        using var duel = new EgoDuel(new EgoDuelOptions
        {
            Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
            PromptEmptyChains = false, CardReader = id => EgoCardData.CreateSimpleMonster(id, 1000, 1000, isEffect: true),
            ScriptRegistry = scripts, LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (msg, type) => { if (type == EgoLogType.Error) errors.Add(msg); }
        });
        var target = InHand(duel, code, 7);
        var tribute = duel.AddCard(3, 0, 0, CardLocation.MonsterZone, 3, CardPosition.FaceUpAttack);
        var proc = Assert.Single(target.Effects, e => e.Code == EgoEffectCode.LimitSummonProc);
        var lua = duel.LuaBridge;
        Assert.DoesNotContain(target, Next<EgoIdlePrompt>(duel).Summonable);
        Assert.False(lua.CardIsSummonable(target, false, proc, 1, 2));
        Assert.True(lua.CardIsSummonable(target, false, proc, 1, 8));
        Assert.True(lua.DuelSummon(0, target, false, proc, 1, 8), string.Join("\n", errors));
        Assert.False(Assert.IsType<EgoTributePrompt>(duel.CurrentPrompt).Cancelable);
        duel.SetResponse(EgoResponseDecoder.EncodeCardSelection(0));
        Next<EgoIdlePrompt>(duel);
        Assert.Empty(errors);
        Assert.Same(target, duel.Players[0].MonsterZones[3]);
        Assert.Same(tribute, Assert.Single(target.SummonMaterials));
        Assert.Equal(EgoSummonType.Advance, target.SummonType);
        Assert.Equal(1, duel.Players[0].NormalSummonsUsedThisTurn);
    }

    [Fact]
    public void LuaSummonResolvesAfterChainAndUsesRequestedZone()
    {
        const uint code = 91230888;
        EgoScriptRegistry scripts = new();
        scripts.RegisterLegacyLuaCardSource(code, """
            local s = GetID()
            function s.initial_effect(c)
                local e=Effect.CreateEffect(c)
                e:SetType(EFFECT_TYPE_IGNITION)
                e:SetRange(LOCATION_MZONE)
                e:SetOperation(function(e,tp)
                    local m=Duel.GetFirstMatchingCard(nil,tp,LOCATION_HAND,0,nil)
                    assert(m:IsSummonable(false,nil,0,10))
                    Duel.Summon(tp,m,false,nil,0,10)
                end)
                c:RegisterEffect(e)
            end
            """);
        List<string> errors = [];
        using var duel = new EgoDuel(new EgoDuelOptions
        {
            Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
            PromptEmptyChains = false, PromptZoneSelection = true,
            CardReader = id => EgoCardData.CreateSimpleMonster(id, 1000, 1000, isEffect: true),
            ScriptRegistry = scripts,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (msg, type) => { if (type == EgoLogType.Error) errors.Add(msg); }
        });
        var source = duel.AddCard(code, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var card = InHand(duel, 2, 4);
        var idle = Next<EgoIdlePrompt>(duel);
        int index = idle.Activatable.ToList().FindIndex(e => e.Handler == source);
        Assert.True(index >= 0);
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, index));
        var place = Next<EgoPlacePrompt>(duel);
        Assert.Empty(errors);
        Assert.Empty(duel.CurrentChain);
        Assert.Equal(10U, ~place.DisabledZoneMask);
        Assert.Equal(CardLocation.Hand, card.Location);
        duel.SetResponse(new byte[] { 0, (byte)CardLocation.MonsterZone, 3 });
        Next<EgoIdlePrompt>(duel);
        Assert.Same(card, duel.Players[0].MonsterZones[3]);
        Assert.Equal(EgoSummonType.Normal, card.SummonType);
        Assert.Equal(1, duel.Players[0].NormalSummonsUsedThisTurn);
        Assert.Equal(0, duel.Players[0].SpecialSummonsUsedThisTurn);
        Assert.Empty(errors);
    }
}
