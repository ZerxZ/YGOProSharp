using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Protocol;

namespace YGOProSharp.Tests;

/// <summary>通过同一份手牌特召手续，比对原生内核与托管内核每次 Process 的消息和同步查询。</summary>
public sealed class EgoOcgNativeProcedureTests
{
    private const uint Monster = 98500012;
    private const byte Sequence = 3;
    private const string Script = """
        local FIELD, SPSUMMON_PROC, UNCOPYABLE, HAND = 2, 34, 0x40000, 2
        function c98500012.initial_effect(c)
            local e = Effect.CreateEffect(c)
            e:SetType(FIELD)
            e:SetCode(SPSUMMON_PROC)
            e:SetProperty(UNCOPYABLE)
            e:SetRange(HAND)
            c:RegisterEffect(e)
        end
        """;

    [Theory]
    [InlineData(EgoApiProfile.Edo, CardPosition.FaceUpAttack)]
    [InlineData(EgoApiProfile.Edo, CardPosition.FaceUpDefence)]
    [InlineData(EgoApiProfile.Kcg, CardPosition.FaceUpAttack)]
    [InlineData(EgoApiProfile.Kcg, CardPosition.FaceUpDefence)]
    public void SpecialSummonMatchesNative(EgoApiProfile profile, CardPosition position)
    {
        var card = EgoCardData.CreateSimpleMonster(Monster, 1700, 1100, isEffect: true);
        NativeLuaDuel.Run(profile, card, Script, [CardLocation.Hand, CardLocation.MonsterZone], duel =>
        {
            duel.Send(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.SpecialSummon));
            duel.Expect(GameMessage.Hint);
            duel.Expect(GameMessage.SelectPlace, EgoDuelStatus.Awaiting);
            duel.Send([0, (byte)CardLocation.MonsterZone, Sequence]);
            var choice = duel.Expect(GameMessage.SelectPosition, EgoDuelStatus.Awaiting);
            Assert.Equal((byte)CardPosition.FaceUp, choice[6]);
            duel.Send((int)position);
            duel.Expect(GameMessage.Move);
            duel.Expect(GameMessage.SpSummoning);
            duel.PassChain(0);
            duel.PassChain(1);
            duel.Expect(GameMessage.SpSummoned);
            duel.PassChain(0, EgoTiming.SpSummon);
            duel.PassChain(1, 0, EgoTiming.SpSummon);
            duel.Expect(GameMessage.SelectIdleCmd, EgoDuelStatus.Awaiting);

            Assert.Equal(DuelPhase.Main1, duel.Managed.CurrentPhase);
            var side = duel.Managed.Players[0];
            Assert.Equal(4, side.Hand.Count);
            var monster = Assert.Single(side.MonsterZones.OfType<EgoCard>());
            Assert.Same(monster, side.MonsterZones[Sequence]);
            Assert.Equal(Monster, monster.OriginalCode);
            Assert.Equal(position, monster.Position);
        });
    }
}
