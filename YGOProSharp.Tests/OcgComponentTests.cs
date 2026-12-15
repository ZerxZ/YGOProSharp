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
    [InlineData("add_condition('has_card', {player: 'opponent', zone: 'deck', level: 4})")]
    [InlineData("add_component('destroy', {type: 'monster) or true'})")]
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
}
