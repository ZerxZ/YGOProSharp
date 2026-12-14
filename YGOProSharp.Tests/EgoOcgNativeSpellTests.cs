using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Protocol;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class EgoOcgNativeSpellTests
{
    private const uint Spell = 98501012;
    private const byte Sequence = 3;
    private static string Script(bool damage) => $$"""
        local ACTIVATE, FREE_CHAIN, REASON_EFFECT = 0x10, 1002, 0x40
        function c98501012.initial_effect(c)
            local e = Effect.CreateEffect(c)
            e:SetType(ACTIVATE)
            e:SetCode(FREE_CHAIN)
            e:SetOperation(function(e, tp)
                {{(damage ? "Duel.Damage(1-tp, 725, REASON_EFFECT)" : "Duel.Recover(tp, 725, REASON_EFFECT)")}}
            end)
            c:RegisterEffect(e)
        end
        """;

    [Theory]
    [InlineData(EgoApiProfile.Edo, "hook")]
    [InlineData(EgoApiProfile.Kcg, "hook")]
    [InlineData(EgoApiProfile.Edo, "typed")]
    [InlineData(EgoApiProfile.Kcg, "typed")]
    [InlineData(EgoApiProfile.Edo, "component")]
    [InlineData(EgoApiProfile.Kcg, "component")]
    public void ExportedEraSpellResolvesOnNativeCore(EgoApiProfile profile, string style)
    {
        Assert.SkipUnless(EraScriptEgoRuntimeFactory.IsAvailable, "未启用 EraScript 编译器。");
        var target = profile == EgoApiProfile.Edo ? EgoLuaApiTarget.EdoCompat : EgoLuaApiTarget.KcgCompat;
        string source = style switch
        {
            "typed" => File.ReadAllText(Path.Combine(FindRepositoryRoot(), "examples", "scripts", "c99004102.ers")),
            "component" => """
                component("opening")
                    add_condition("phase", {phase: "main1"})
                    add_condition("has_card", {zone: "hand", type: "monster", count: 4})
                    add_component("damage", 725)
                component_end()
                card()
                    effect("activate")
                        set_once_per_duel(true)
                        add_component("opening")
                    effect_end()
                card_end()
                """,
            _ => """
                @Activate()
                function apply(ctx: EffectContext) { ctx.opponent.damage(725) }
                """
        };
        var result = EgoScriptMigrator.ExportPureLua(source, target, new() { TargetCardCode = Spell });
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        // 测试内核没有加载标准 constant.lua 和 utility.lua，只提供该卡用到的 OCG 定义。
        const string standard = """
            local EFFECT_TYPE_ACTIVATE, EVENT_FREE_CHAIN, REASON_EFFECT = 0x10, 1002, 0x40
            local CATEGORY_DAMAGE = 0x80000
            local PHASE_MAIN1, TYPE_MONSTER, LOCATION_HAND, EFFECT_COUNT_CODE_DUEL = 4, 1, 2, 2
            local function GetID() return c98501012, 98501012 end
            """;
        NativeLuaDuel.Run(profile, EgoCardData.CreateSimpleSpell(Spell), standard + "\n" + result.OutputCode,
            [CardLocation.Hand, CardLocation.SpellZone, CardLocation.Grave], duel => Play(duel, damage: true));
    }

    [Theory]
    [InlineData(EgoApiProfile.Edo, false)]
    [InlineData(EgoApiProfile.Edo, true)]
    [InlineData(EgoApiProfile.Kcg, false)]
    [InlineData(EgoApiProfile.Kcg, true)]
    public void NormalSpellChainMatchesNative(EgoApiProfile profile, bool damage)
    {
        NativeLuaDuel.Run(profile, EgoCardData.CreateSimpleSpell(Spell), Script(damage),
            [CardLocation.Hand, CardLocation.SpellZone, CardLocation.Grave], duel => Play(duel, damage));
    }

    [Theory]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void SetAndActivateNormalSpellMatchesNative(EgoApiProfile profile)
    {
        NativeLuaDuel.Run(profile, EgoCardData.CreateSimpleSpell(Spell), Script(false),
            [CardLocation.Hand, CardLocation.SpellZone, CardLocation.Grave], duel => Play(duel, damage: false, setFirst: true));
    }

    private static void Play(NativeLuaDuel duel, bool damage, bool setFirst = false)
    {
        var side = duel.Managed.Players[0];
        var opponent = duel.Managed.Players[1];
        var spell = side.Hand[0];
        var command = setFirst ? EgoIdleCommand.SpellTrapSet : EgoIdleCommand.Activate;
        duel.Send(EgoResponseDecoder.EncodeIdleCommand(command));
        duel.Expect(GameMessage.Hint);
        duel.Expect(GameMessage.SelectPlace, EgoDuelStatus.Awaiting);
        Assert.Same(spell, side.Hand[0]);
        duel.Send([0, (byte)CardLocation.SpellZone, Sequence]);
        duel.Expect(GameMessage.Move);
        Assert.Same(spell, side.SpellZones[Sequence]);
        Assert.Equal(4, side.Hand.Count);
        if (setFirst)
        {
            duel.Expect(GameMessage.Set);
            Assert.True(spell.IsFaceDown);
            // 对手尚未行动，仍保留初始抽卡及加入手牌的时点。
            const EgoTiming opening = EgoTiming.Draw | EgoTiming.ToHand;
            duel.PassChain(0, EgoTiming.SSet, opening);
            duel.PassChain(1, opening, EgoTiming.SSet);
            duel.Expect(GameMessage.SelectIdleCmd, EgoDuelStatus.Awaiting);
            Assert.Equal(1, duel.Managed.TurnCount);
            duel.Send(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate));
            duel.Expect(GameMessage.PosChange);
            Assert.Same(spell, side.SpellZones[Sequence]);
        }
        Assert.True(spell.IsFaceUp);
        duel.Expect(GameMessage.Chaining);
        duel.Expect(GameMessage.Chained);
        duel.PassChain(1);
        duel.PassChain(0);
        duel.Expect(GameMessage.ChainSolving);
        Assert.Equal(8000, side.LifePoints);
        Assert.Equal(8000, opponent.LifePoints);
        duel.Expect(damage ? GameMessage.Damage : GameMessage.Recover);
        Assert.Equal(damage ? 8000 : 8725, side.LifePoints);
        Assert.Equal(damage ? 7275 : 8000, opponent.LifePoints);
        duel.Expect(GameMessage.ChainSolved);
        Assert.Same(spell, side.SpellZones[Sequence]);
        Assert.Empty(side.Grave);

        // 通常魔法在效果结算后才送墓，连锁结束后再询问双方是否响应。
        duel.Expect(GameMessage.Move);
        Assert.Null(side.SpellZones[Sequence]);
        Assert.Same(spell, Assert.Single(side.Grave));
        duel.Expect(GameMessage.ChainEnd);
        EgoTiming own = EgoTiming.ChainEnd | EgoTiming.ToGrave | (damage ? 0 : EgoTiming.Recover);
        EgoTiming other = EgoTiming.ChainEnd | (damage ? EgoTiming.Damage : 0);
        duel.PassChain(0, own, other);
        duel.PassChain(1, other, own);
        duel.Expect(GameMessage.SelectIdleCmd, EgoDuelStatus.Awaiting);
        Assert.Empty(duel.Managed.CurrentChain);
        Assert.Equal(DuelPhase.Main1, duel.Managed.CurrentPhase);
    }
}
