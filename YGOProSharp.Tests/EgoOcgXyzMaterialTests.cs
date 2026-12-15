using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.Tests;

public sealed class EgoOcgXyzMaterialTests
{
    private static EgoDuel CreateDuel() => new(new EgoDuelOptions
    {
        CardReader = id => EgoCardData.CreateSimpleMonster(id, 1000, 1000, 4, isEffect: true)
    });

    private static EgoEffect Register(EgoDuel duel, EgoCard card, EgoEffectCode code, int value)
    {
        var effect = duel.CreateEffect(card);
        effect.Type = EgoEffectType.Single;
        effect.Code = code;
        effect.IntValue = value;
        card.RegisterEffect(effect);
        return effect;
    }

    [Fact]
    public void OverlayDoesNotChangeTheRecordedSummonMaterials()
    {
        using var duel = CreateDuel();
        var host = duel.AddCard(1, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        host.Data.Type |= (uint)CardType.Xyz;
        var attached = duel.AddCard(2, 0, 0, CardLocation.Hand);
        var material = duel.AddCard(3, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        var api = duel.LuaBridge;
        duel.Overlay(host, [attached]);
        Assert.Empty(api.CardGetMaterial(host));
        Assert.Equal(0, api.CardGetMaterialCount(host));
        Assert.Equal(1, api.CardGetOverlayCount(host));

        api.CardSetMaterial(host, material);
        duel.Overlay(host, [material]);
        Assert.Same(material, Assert.Single(api.CardGetMaterial(host)));
        Assert.Equal(1, api.CardGetMaterialCount(host));
        Assert.Equal(2, api.CardGetOverlayCount(host));
    }

    [Theory]
    [InlineData(CardType.Xyz)]
    [InlineData(CardType.Link)]
    public void MaterialEligibilityDoesNotAssignALevelToRankOrLinkRating(CardType type)
    {
        using var duel = CreateDuel();
        var material = duel.AddCard(1, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        material.Data.Type |= (uint)type;
        var target = duel.AddCard(2, 0, 0, CardLocation.Extra);
        target.Data.Type |= (uint)CardType.Xyz;
        var api = duel.LuaBridge;
        Assert.True(api.CardIsCanBeXyzMaterial(material, target));
        Assert.False(api.DuelCheckXyzMaterial(target, null, 4, 1, 1));
        Register(duel, material, EgoEffectCode.XyzLevel, 4);
        Assert.True(api.DuelCheckXyzMaterial(target, null, 4, 1, 1));
        Assert.Same(material, Assert.Single(api.DuelSelectXyzMaterial(0, target, null, 4, 1, 1)));
    }

    [Fact]
    public void MaterialChecksRejectTokensForbiddenCardsAndTargetSpecificRestrictions()
    {
        using var duel = CreateDuel();
        var material = duel.AddCard(1, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var target = duel.AddCard(2, 0, 0, CardLocation.Extra);
        var other = duel.AddCard(3, 0, 0, CardLocation.Extra);
        var api = duel.LuaBridge;
        var restriction = Register(duel, material, EgoEffectCode.CannotBeXyzMaterial, 0);
        restriction.ValueFunc = (_, card) => card == target ? 1 : 0;
        Assert.False(api.CardIsCanBeXyzMaterial(material, target));
        Assert.True(api.CardIsCanBeXyzMaterial(material, other));
        material.Status |= EgoCardStatus.Forbidden;
        Assert.True(api.CardIsForbidden(material));
        Assert.False(api.CardIsCanBeXyzMaterial(material, other));
        material.Status &= ~EgoCardStatus.Forbidden;
        material.Data.Type |= (uint)CardType.Token;
        Assert.False(api.CardIsCanBeXyzMaterial(material, other));
    }

    [Fact]
    public void DefaultPoolRequiresFaceupCompletedSummonsAndPermissionForOpponentCards()
    {
        using var duel = CreateDuel();
        var target = duel.AddCard(1, 0, 0, CardLocation.Extra);
        var own = duel.AddCard(2, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        var enemy = duel.AddCard(3, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        duel.AddCard(4, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceDownDefence);
        var api = duel.LuaBridge;
        Assert.False(api.DuelCheckXyzMaterial(target, null, 4));
        Assert.Empty(api.DuelSelectXyzMaterial(0, target, null, 4));
        Register(duel, enemy, EgoEffectCode.XyzMaterial, 1);
        Assert.Equal([own, enemy], api.DuelSelectXyzMaterial(0, target, null, 4));
        Assert.False(api.DuelCheckXyzMaterial(target, null, 4, 2, 1));
        Assert.False(api.DuelCheckXyzMaterial(target, (Func<EgoCard, bool>)(c => c == own), 4));
        own.Status |= EgoCardStatus.SpSummonStep;
        Assert.False(api.DuelCheckXyzMaterial(target, null, 4));
    }
}
