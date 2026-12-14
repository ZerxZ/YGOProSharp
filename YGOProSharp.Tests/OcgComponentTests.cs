using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Formats;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class OcgComponentTests
{
    private const uint Code = 99004103;
    private readonly List<string> errors = [];

    private EgoDuel Create(string source, bool era = false, EgoApiProfile profile = EgoApiProfile.Classic)
    {
        EgoScriptRegistry scripts = new();
        if (era)
            scripts.RegisterCardEraSource(EgoCardKey.FromLegacyCode(Code), source, $"cards/c{Code}.ers");
        else
            scripts.RegisterLegacyLuaCardSource(Code, source);
        var duel = new EgoDuel(new EgoDuelOptions
        {
            Profile = profile,
            Team0StartHand = 0, Team1StartHand = 0, Team0DrawCount = 0, Team1DrawCount = 0,
            PromptEmptyChains = false,
            CardReader = id => id == 10 ? EgoCardData.CreateSimpleSpell(id)
                : id == 30 ? new EgoCardData { Code = id, Type = (uint)(CardType.Monster | CardType.Fusion), Level = 6 }
                : EgoCardData.CreateSimpleMonster(id, id == 20 ? 2200 : 1600, 1000, 4, isEffect: true),
            ScriptRegistry = scripts, LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (msg, type) => { if (type == EgoLogType.Error) errors.Add(msg); }
        });
        duel.AddCard(Code, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        return duel;
    }

    private T Step<T>(EgoDuel duel) where T : EgoPendingPrompt
    {
        duel.Step();
        Assert.Empty(errors);
        return Assert.IsType<T>(duel.CurrentPrompt);
    }

    private void Activate(EgoDuel duel)
    {
        Assert.Single(Step<EgoIdlePrompt>(duel).Activatable);
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
    }

    private void Choose(EgoDuel duel, EgoCard selected, params EgoCard[] candidates)
    {
        var prompt = Step<EgoCardSelectPrompt>(duel);
        Assert.Equal(0, prompt.Player);
        Assert.Equal((1, 1), (prompt.MinCount, prompt.MaxCount));
        Assert.Equal(candidates.Select(c => c.Code).Order(), prompt.Candidates.Select(c => c.Code).Order());
        int index = prompt.Candidates.ToList().IndexOf(selected);
        Assert.True(index >= 0);
        duel.SetResponse(EgoResponseDecoder.EncodeCardSelection((byte)index));
    }

    [Fact]
    public void CostsTargetsAndSearchPromptForTheCorrectFilteredCards()
    {
        string ers = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "examples", "scripts", $"c{Code}.ers"));
        Run(ers.Replace(": ", "= "), false);
        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;
        Run(ers, true);
        foreach (var target in new[] { EgoLuaApiTarget.YgoCompat, EgoLuaApiTarget.EdoCompat, EgoLuaApiTarget.KcgCompat })
        {
            var report = Export(ers, target);
            Assert.Contains("Duel.SelectTarget", report);
            Assert.Contains("Duel.SelectMatchingCard", report);
            Assert.Contains("EFFECT_FLAG_CARD_TARGET", report);
            Assert.Contains("Duel.SetOperationInfo(0,CATEGORY_DESTROY,g,#g,0,0)", report);
            Assert.Contains(":IsType(TYPE_MONSTER)", report);
            Assert.DoesNotContain("$filter", report);
            Assert.DoesNotContain("add_component", report);
            Run(report, false);
        }

        void Run(string source, bool era)
        {
            using var duel = Create(source, era);
            duel.AddCard(10, 0, 0, CardLocation.Hand);
            var first = duel.AddCard(11, 0, 0, CardLocation.Hand);
            var second = duel.AddCard(12, 0, 0, CardLocation.Hand);
            var one = duel.AddCard(13, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
            var two = duel.AddCard(14, 1, 1, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
            duel.AddCard(15, 1, 1, CardLocation.MonsterZone, 2, CardPosition.FaceDownDefence);
            duel.AddCard(20, 0, 0, CardLocation.Deck);
            var a = duel.AddCard(21, 0, 0, CardLocation.Deck);
            var b = duel.AddCard(22, 0, 0, CardLocation.Deck);
            Activate(duel);
            Choose(duel, second, first, second);
            Assert.Equal(501UL, duel.LuaBridge.DuelGetLastSelectHint(0));
            Choose(duel, two, one, two);
            Assert.Equal(502UL, duel.LuaBridge.DuelGetLastSelectHint(0));
            Assert.Equal(CardLocation.Grave, second.Location);
            Assert.Equal(CardLocation.MonsterZone, two.Location);
            Choose(duel, b, a, b);
            Assert.Equal(506UL, duel.LuaBridge.DuelGetLastSelectHint(0));
            Assert.Empty(duel.LuaBridge.DuelGetTargetCards(Assert.Single(duel.CurrentChain).Effect));
            var infos = Assert.Single(duel.CurrentChain).OperationInfos;
            var destroy = Assert.Single(infos, op => op.Category == (ulong)EgoEffectCategory.Destroy);
            Assert.Same(two, Assert.Single(destroy.Targets!));
            Assert.Contains(infos, op => op.Category == (ulong)EgoEffectCategory.ToHand && op.TargetParam == (int)CardLocation.Deck);
            Assert.Equal(CardLocation.Grave, two.Location);
            Assert.Empty(Step<EgoIdlePrompt>(duel).Activatable);
            Assert.Equal(CardLocation.Hand, b.Location);
            Assert.Equal(CardLocation.Deck, a.Location);
            Assert.Equal(CardLocation.MonsterZone, one.Location);
            Assert.Equal(CardLocation.Hand, first.Location);
        }
    }

    private static string Export(string ers, EgoLuaApiTarget target = EgoLuaApiTarget.EdoCompat)
    {
        var result = EgoScriptMigrator.ExportPureLua(ers, target, new() { TargetCardCode = Code });
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        Assert.DoesNotContain("__era_", result.OutputCode);
        Assert.DoesNotContain("__ego_", result.OutputCode);
        return result.OutputCode;
    }

    [Fact]
    public void TextIndicesFlagsMixedCostAndOptionalResolutionRoundTrip()
    {
        string ers = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "examples", "scripts", "c99004104.ers"));
        Run(ers.Replace(": ", "= ").Replace("//", "--"), false, false, false);
        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;
        Run(ers, true, true, false);
        foreach (var target in new[] { EgoLuaApiTarget.YgoCompat, EgoLuaApiTarget.EdoCompat, EgoLuaApiTarget.KcgCompat })
        {
            string lua = Export(ers, target);
            bool classic = target == EgoLuaApiTarget.YgoCompat;
            Assert.Contains(classic ? ":SetCountLimit(1,199004104)" : ":SetCountLimit(1,{id,2})", lua);
            Assert.Contains("Duel.SelectYesNo(tp,aux.Stringid(id,1))", lua);
            Assert.DoesNotContain("set_string_id", lua);
            Run(lua, false, !classic, classic);
        }

        void Run(string source, bool era, bool accept, bool classic)
        {
            using var duel = Create(source, era);
            Assert.True(errors.Count == 0, string.Join("\n", errors));
            var sourceCard = duel.Players[0].MonsterZones[0]!;
            var effect = Assert.Single(sourceCard.Effects);
            Assert.Equal(Code * 16, effect.Description);
            Assert.Equal((uint)EgoTiming.ChainEnd, effect.HintTimingOpp);
            Assert.Equal((byte)(classic ? 0 : 2), effect.CountLimitHoptIndex);
            Assert.Equal(classic ? 199004104U : Code, effect.CountLimitCode);
            var hand = duel.AddCard(10, 0, 0, CardLocation.Hand);
            var ally = duel.AddCard(11, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
            var enemy = duel.AddCard(12, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
            Activate(duel);
            Choose(duel, ally, hand, ally);
            Assert.Equal(504UL, duel.LuaBridge.DuelGetLastSelectHint(0));
            Choose(duel, enemy, enemy);
            Assert.Equal(573UL, duel.LuaBridge.DuelGetLastSelectHint(0));
            Assert.Equal(CardLocation.Grave, ally.Location);
            Assert.Equal(Code * 16UL + 1, Step<EgoYesNoPrompt>(duel).Description);
            Assert.True(enemy.IsDisabled);
            Assert.Equal(7L, sourceCard.TryGetFlagEffectLabel(Code));
            duel.SetResponse(accept ? 1 : 0);
            Assert.Empty(Step<EgoIdlePrompt>(duel).Activatable);
            Assert.Equal(accept ? 8300 : 8000, duel.Players[0].LifePoints);
        }
    }

    [Fact]
    public void CountIndexRequiresExplicitClassicFallback()
    {
        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;
        const string ers = """
            card()
              effect("quick")
                set_count_index(3)
                set_category(CATEGORY_DRAW)
                set_hint_timing(TIMING_DRAW, "main_end")
                add_component("draw", 1)
              effect_end()
            card_end()
            """;
        string edo = Export(ers);
        Assert.Contains("SetHintTiming(TIMING_DRAW,TIMING_MAIN_END)", edo);
        Assert.Contains("SetCountLimit(1,{id,3})", edo);
        var result = EgoScriptMigrator.ExportPureLua(ers, EgoLuaApiTarget.YgoCompat, new() { TargetCardCode = Code });
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, message => message.Contains("set_count_index"));
        Assert.Empty(result.OutputCode);
    }

    [Theory]
    [InlineData(EgoApiProfile.Classic, EgoLuaApiTarget.YgoCompat, 1, 0x40000000, 127)]
    [InlineData(EgoApiProfile.Edo, EgoLuaApiTarget.EdoCompat, 4, 8, 127)]
    [InlineData(EgoApiProfile.Kcg, EgoLuaApiTarget.KcgCompat, 4, 8, 255)]
    public void ScriptConstantsAndCountScopeMatchEachProfile(EgoApiProfile profile, EgoLuaApiTarget target,
        int single, int chain, int attributes)
    {
        var declarations = EgoLuaApiGenerator.GenerateLuaLsDeclarations(target).ReplaceLineEndings("\n").Split('\n');
        Assert.Contains($"EFFECT_COUNT_CODE_SINGLE = 0x{single:X}", declarations);
        Assert.Contains($"EFFECT_COUNT_CODE_CHAIN = 0x{chain:X}", declarations);
        Assert.Contains($"ATTRIBUTE_ALL = 0x{attributes:X}", declarations);
        string limit = profile == EgoApiProfile.Classic
            ? "e:SetCountLimit(1,EFFECT_COUNT_CODE_CHAIN+EFFECT_COUNT_CODE_SINGLE)"
            : "e:SetCountLimit(1,0,EFFECT_COUNT_CODE_CHAIN+EFFECT_COUNT_CODE_SINGLE)";
        using var duel = Create($$"""
            function c99004103.initial_effect(c)
                assert(EFFECT_COUNT_CODE_SINGLE=={{single}} and EFFECT_COUNT_CODE_CHAIN=={{chain}})
                assert(ATTRIBUTE_ALL=={{attributes}} and HINT_SELECTMSG==3 and HINTMSG_SPSUMMON==509)
                assert(RESET_TOGRAVE==RESET_TO_GRAVE and RESETS_WITHOUT_TEMP_REMOVE==0x56e0000)
                assert(RESETS_REDIRECT==0xc7e0000 and TYPES_TOKEN_MONSTER==0x4011)
                local e=Effect.CreateEffect(c)
                e:SetType(EFFECT_TYPE_IGNITION)
                e:SetRange(LOCATION_MZONE)
                {{limit}}
                c:RegisterEffect(e)
            end
            """, profile: profile);
        Assert.Empty(errors);
        var effect = Assert.Single(duel.Players[0].MonsterZones[0]!.Effects);
        Assert.Equal(EgoEffectCountFlag.Chain | EgoEffectCountFlag.Single, effect.CountLimitFlag);
        Assert.Equal(0U, effect.CountLimitCode);
    }

    [Fact]
    public void TypedFilterAndGroupCallbackTakeAdditionalArguments()
    {
        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;
        const string ers = """
            export function initial_effect(c: Card) {
                const e = Effect.CreateEffect(c)
                e.SetType(EFFECT_TYPE_IGNITION)
                e.SetRange(LOCATION_MZONE)
                e.SetDescription(aux.Stringid(99004103, 1))
                e.SetOperation(operation)
                c.RegisterEffect(e)
            }
            function matches(c: Card, code: int): bool { return c.IsCode(code) }
            function visit(c: Card, code: int, n: int) {
                c.RegisterFlagEffect(code, RESET_EVENT, 0, 1, n)
            }
            function operation(e: Effect, tp: int) {
                if (Duel.IsExistingMatchingCard(matches, tp, LOCATION_MZONE, 0, 1, nil, 99004103)) {
                    const g = Duel.GetMatchingGroup(matches, tp, LOCATION_MZONE, 0, nil, 99004103)
                    g.ForEach(visit, 456, 789)
                }
            }
            """;
        string lua = Export(ers, EgoLuaApiTarget.YgoCompat);
        Assert.Contains(":ForEach(visit", lua);
        Assert.Contains("aux.Stringid(", lua);
        foreach (bool era in new[] { true, false })
        {
            using var duel = Create(era ? ers : lua, era);
            Activate(duel);
            Step<EgoIdlePrompt>(duel);
            Assert.Equal(789L, duel.Players[0].MonsterZones[0]!.TryGetFlagEffectLabel(456));
        }
    }

    [Fact]
    public void EveryBuiltInRegistersAndExportsAsStandaloneOcg()
    {
        var names = EgoV2ApiDeclarations.ComponentNames;
        var source = new System.Text.StringBuilder("card()\n");
        foreach (var name in names)
        {
            string options = name switch
            {
                "min_lp" or "max_lp" or "lp_deficit" or "min_turn" or "opp_monsters" or "pay_lp" or
                "boost_atk" or "boost_def" or "draw" or "damage" or "recover" or "mill" => ", 1",
                "grant_keyword" => ", {keyword: \"pierce\"}",
                "has_counter" or "remove_counter" or "add_counter" => ", {counter: 1}",
                "phase" => ", {phase: \"main1\"}",
                "previous_location" => ", {zone: \"hand\"}",
                "reason" => ", {reason: \"effect\"}",
                "summon_type" => ", {summon_type: \"fusion\"}",
                _ => ""
            };
            source.AppendLine($"effect(\"ignition\") add_component(\"{name}\"{options}) add_component(\"break_effect\") effect_end()");
        }
        string ers = source.AppendLine("card_end()").ToString();
        Check(ers.Replace(": ", "= "), false);
        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;
        Check(ers, true);
        foreach (var target in new[] { EgoLuaApiTarget.YgoCompat, EgoLuaApiTarget.EdoCompat, EgoLuaApiTarget.KcgCompat })
            Check(Export(ers, target), false);

        void Check(string script, bool era)
        {
            using var duel = Create(script, era);
            Assert.Empty(errors);
            Assert.Equal(names.Count, duel.Players[0].MonsterZones[0]!.Effects.Count);
            Step<EgoIdlePrompt>(duel);
        }
    }

    [Fact]
    public void PhaseTriggerAndNestedComponentsKeepTheirFlagsAndShareFilters()
    {
        const string ers = """
            component("needs_monster")
                add_condition("has_card", {type: TYPE_MONSTER, zone: LOCATION_MZONE})
            component_end()
            component("heal")
                add_component("needs_monster")
                add_component("recover", 300)
            component_end()
            card()
                effect("field_trigger")
                    set_phase("end")
                    set_property("delay")
                    set_forced(true)
                    add_component("heal")
                effect_end()
                effect("trigger")
                    set_event("to_hand")
                    add_component("heal")
                effect_end()
            card_end()
            """;
        Check(ers.Replace(": ", "= "), false);
        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;
        Check(ers, true);
        string lua = Export(ers);
        Assert.Contains("EVENT_PHASE+PHASE_END", lua);
        Assert.Contains("EVENT_TO_HAND", lua);
        Assert.Contains("function s.filter1(", lua);
        Assert.DoesNotContain("function s.filter2(", lua);
        Check(lua, false);

        void Check(string source, bool era)
        {
            using var duel = Create(source, era);
            Assert.Empty(errors);
            var effects = duel.Players[0].MonsterZones[0]!.Effects;
            Assert.Equal(2, effects.Count);
            Assert.True(effects[0].Property.HasFlag(EgoEffectFlag.Delay));
            Assert.True(effects[0].Type.HasFlag(EgoEffectType.TriggerForced));
            Assert.Equal((uint)EgoEffectCode.EventPhase + (uint)DuelPhase.End, (uint)effects[0].Code);
            Assert.Equal(EgoEffectCode.EventToHand, effects[1].Code);
        }
    }

    [Fact]
    public void OneTargetGroupCanChooseSeveralCards()
    {
        using var duel = Create("""
            card()
              effect("ignition")
                set_once(true)
                add_target("banish", {min=1, count=2})
              effect_end()
            card_end()
            """);
        for (int i = 0; i < 3; i++)
            duel.AddCard((uint)(11 + i), 1, 1, CardLocation.MonsterZone, i, CardPosition.FaceUpAttack);
        Activate(duel);
        var choice = Step<EgoCardSelectPrompt>(duel);
        Assert.Equal((1, 2, 3), (choice.MinCount, choice.MaxCount, choice.Candidates.Count));
        duel.SetResponse(EgoResponseDecoder.EncodeCardSelection(0, 2));
        Step<EgoIdlePrompt>(duel);
        Assert.Equal(CardLocation.Removed, choice.Candidates[0].Location);
        Assert.Equal(CardLocation.MonsterZone, choice.Candidates[1].Location);
        Assert.Equal(CardLocation.Removed, choice.Candidates[2].Location);
    }

    [Fact]
    public void SpecialSummonSelectsTheMonsterAndPosition()
    {
        using var duel = Create("""
            card()
              effect("ignition")
                set_once_per_duel(true)
                add_component("spsummon_zone", {zone="grave", level=4})
              effect_end()
            card_end()
            """);
        duel.AddCard(10, 0, 0, CardLocation.Grave);
        var one = duel.AddCard(11, 0, 0, CardLocation.Grave);
        var two = duel.AddCard(12, 0, 0, CardLocation.Grave);
        Activate(duel);
        Choose(duel, two, one, two);
        Assert.Same(two, Step<EgoPositionPrompt>(duel).Card);
        duel.SetResponse((int)CardPosition.FaceUpDefence);
        Assert.Empty(Step<EgoIdlePrompt>(duel).Activatable);
        Assert.Equal(CardLocation.MonsterZone, two.Location);
        Assert.Equal(CardPosition.FaceUpDefence, two.Position);
        Assert.Equal(CardLocation.Grave, one.Location);
    }

    [Fact]
    public void SummonFromExtraChecksLegalZonesForTheSelectedCard()
    {
        const string script = """
            card()
              effect("ignition")
                add_component("spsummon_zone", {zone="extra", type="fusion"})
              effect_end()
            card_end()
            """;
        foreach (bool full in new[] { false, true })
        {
            using var duel = Create(script);
            for (int i = 1; i < (full ? 7 : 5); i++)
                duel.AddCard((uint)(10 + i), 0, 0, CardLocation.MonsterZone, i, CardPosition.FaceUpAttack);
            duel.AddCard(30, 0, 0, CardLocation.Extra, 0, CardPosition.FaceDownDefence);
            var idle = Step<EgoIdlePrompt>(duel);
            Assert.Equal(full ? 0 : 1, idle.Activatable.Count);
        }
    }

    [Fact]
    public void HiddenCardsCannotSatisfyIdentityFilters()
    {
        using var duel = Create("""
            card()
              effect("ignition")
                add_condition("has_card", {player="opponent", type="monster"})
                add_component("draw", 1)
              effect_end()
              effect("ignition")
                add_target("destroy", {code=12})
              effect_end()
            card_end()
            """);
        duel.AddCard(11, 0, 0, CardLocation.Deck);
        duel.AddCard(12, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceDownDefence);
        Assert.Empty(Step<EgoIdlePrompt>(duel).Activatable);
    }

    [Theory]
    [InlineData("add_target('destroy') add_target('banish')")]
    [InlineData("set_cost_lp(300) add_cost('pay_lp', 200)")]
    [InlineData("add_cost('destroy')")]
    [InlineData("add_condition('has_card', {player: 'opponent', zone: 'deck', level: 4})")]
    [InlineData("add_target('to_hand', {zone: 'hand'})")]
    [InlineData("add_component('search_deck', {max_att: 2000})")]
    [InlineData("add_component('banish', {count: 1, min: 2})")]
    [InlineData("add_component('destroy', {type: 'monster) or true'})")]
    [InlineData("add_component('banish', {zone: 'deckbot', player: 'self'})")]
    [InlineData("set_count_limit(256)")]
    [InlineData("add_target('destroy', {ask: 1})")]
    [InlineData("add_cost('send_grave_cost', {zone: 'deck'})")]
    [InlineData("set_string_id(16)")]
    public void InvalidCombinationsCannotRegisterOrExport(string fragment)
    {
        string ers = $"card() effect(\"ignition\") {fragment.Replace('\'', '"')} add_component(\"draw\", 1) effect_end() card_end()";
        using var duel = Create(ers.Replace(": ", "= "));
        Assert.NotEmpty(errors);
        Assert.Empty(duel.Players[0].MonsterZones[0]!.Effects);
        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;
        var result = EgoScriptMigrator.ExportPureLua(ers, EgoLuaApiTarget.YgoCompat, new() { TargetCardCode = Code });
        Assert.False(result.Success, result.OutputCode);
        Assert.NotEmpty(result.Diagnostics);
        Assert.Empty(result.OutputCode);
    }

    [Fact]
    public void MissingTargetsOrCostsDoNotOfferActivationOrSpendLp()
    {
        const string script = """
            card()
              effect("ignition")
                add_cost("pay_lp", 400)
                add_cost("banish_grave_cost", {count=2})
                add_target("to_hand", {zone="monster", player="opponent"})
              effect_end()
            card_end()
            """;
        for (int i = 0; i < 2; i++)
        {
            using var duel = Create(script);
            duel.AddCard(11, 0, 0, CardLocation.Grave);
            if (i == 0) duel.AddCard(12, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
            else duel.AddCard(12, 0, 0, CardLocation.Grave);
            Assert.Empty(Step<EgoIdlePrompt>(duel).Activatable);
            Assert.Equal(8000, duel.Players[0].LifePoints);
            Assert.Empty(duel.Players[0].Removed);
        }
    }

    [Fact]
    public void LostTargetIsNotReplacedByAnotherCard()
    {
        using var duel = Create("""
            card()
              effect("ignition")
                set_once(true)
                add_component("to_hand", {player="self",zone="grave"})
                add_target("destroy")
              effect_end()
            card_end()
            """);
        var grave = duel.AddCard(11, 0, 0, CardLocation.Grave);
        var first = duel.AddCard(12, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var other = duel.AddCard(13, 1, 1, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        Activate(duel);
        Choose(duel, first, first, other);
        Choose(duel, grave, grave);
        Assert.Same(first, Assert.Single(duel.LuaBridge.DuelGetTargetCards(Assert.Single(duel.CurrentChain).Effect)));
        duel.SendToHand(first, EgoReason.Effect);
        Step<EgoIdlePrompt>(duel);
        Assert.Equal(CardLocation.Hand, first.Location);
        Assert.Equal(CardLocation.MonsterZone, other.Location);
        Assert.Equal(CardLocation.Hand, grave.Location);
    }

    [Fact]
    public void UnfilteredMassRemovalAndSignedBoostResolveInOrder()
    {
        using var duel = Create("""
            card()
              effect("ignition_mzone")
                add_condition("has_card", {player="opponent", zone=LOCATION_MZONE, type=TYPE_MONSTER, count=2})
                add_component("destroy_monsters")
                add_component("boost_atk", -400)
                add_component("damage", 100, "both")
              effect_end()
            card_end()
            """);
        duel.AddCard(13, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        duel.AddCard(14, 1, 1, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        Activate(duel);
        var idle = Step<EgoIdlePrompt>(duel);
        Assert.Empty(idle.Activatable);
        Assert.Equal(2, duel.Players[1].Grave.Count);
        Assert.Equal(1200, duel.Players[0].MonsterZones[0]!.GetAttack());
        Assert.All(duel.Players, p => Assert.Equal(7900, p.LifePoints));
    }
}
