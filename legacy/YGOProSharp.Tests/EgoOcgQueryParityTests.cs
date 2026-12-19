using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Protocol;

namespace YGOProSharp.Tests;

public sealed class EgoOcgQueryParityTests
{
    [Fact]
    public void ClassicQueriesHaveExactMasksAndShareDeltasAcrossCardAndLocation()
    {
        using EgoDuelSession session = new(new EgoDuelOptions());
        EgoCard card = session.Duel.AddCard(0x11223344, 1, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        card.SetAssumeProperty(EgoAssumeProperty.Code, 0x55667788);
        card.SetAssumeProperty(EgoAssumeProperty.Race, 0x1122334455667788);
        card.SetAssumeProperty(EgoAssumeProperty.Attack, 3500);
        card.Status = EgoCardStatus.Disabled | EgoCardStatus.ProcComplete | EgoCardStatus.Chaining | EgoCardStatus.Forbidden;

        const Query requested = Query.Code | Query.Position | Query.Alias | Query.Race | Query.Attack |
            Query.ReasonCard | Query.Owner | Query.Status | Query.Link;
        const int reserved = 0x10100000;
        const int flags = (int)(requested | Query.EquipCard) | reserved;
        byte[] buffer = new byte[128];
        int length = session.QueryCard(0, (int)CardLocation.MonsterZone, 0, buffer, flags);
        Assert.Equal(48, length);
        Assert.Equal(length, BinaryPrimitives.ReadInt32LittleEndian(buffer));
        Assert.Equal((uint)requested | reserved, BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4)));
        Assert.Equal(Convert.FromHexString(
            "44332211" + "00040001" + "88776655" + "88776655" + "AC0D0000" +
            "00000000" + "01000000" + "09000004" + "0000000000000000"), buffer[8..length]);

        const Query always = Query.Code | Query.Position | Query.ReasonCard | Query.Owner;
        length = session.QueryFieldCard(0, CardLocation.MonsterZone, buffer, flags, useCache: true);
        Assert.Equal(24 + 6 * 4, length);
        Assert.Equal(24, BinaryPrimitives.ReadInt32LittleEndian(buffer));
        Assert.Equal((uint)always | reserved, BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4)));
        for (int i = 24; i < length; i += 4)
            Assert.Equal(4, BinaryPrimitives.ReadInt32LittleEndian(buffer.AsSpan(i)));

        card.SetAssumeProperty(EgoAssumeProperty.LinkMarker, 0x100);
        card.SetAssumeProperty(EgoAssumeProperty.Attack, 2300);
        length = session.QueryCard(0, (int)CardLocation.MonsterZone, 0, buffer, flags, useCache: true);
        Assert.Equal(36, length);
        Assert.Equal((uint)(always | Query.Link | Query.Attack) | reserved, BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4)));
        Assert.Equal(0x100U, BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(length - 4)));

        card.Position = CardPosition.FaceDownDefence;
        Assert.Equal(48, session.QueryCard(0, (int)CardLocation.MonsterZone, 0, buffer, flags, useCache: true));
        Assert.Equal((uint)requested | reserved, BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4)));
    }

    [Fact]
    public void OverlaySequenceSelectsMaterialWhileReferencesEncodeTheHostSlot()
    {
        using EgoDuel duel = new(new EgoDuelOptions());
        EgoCard host = duel.AddCard(0x11, 1, 1, CardLocation.MonsterZone, 3, CardPosition.FaceUpAttack);
        EgoCard first = duel.AddCard(0x22, 0, 0, CardLocation.Grave);
        EgoCard second = duel.AddCard(0x33, 1, 1, CardLocation.Hand);
        duel.Overlay(host, [first, second]);
        second.SetAssumeProperty(EgoAssumeProperty.Code, 0xCC);
        host.SetCardTarget(second);
        host.ReasonCard = second;
        host.Counters[0xAA] = 2;
        EgoQueryInfo material = new(EgoTlvQueryTag.Code | EgoTlvQueryTag.Position,
            1, CardLocation.MonsterZone | CardLocation.Overlay, 3, 1);
        var entries = EgoTlvQueryCodec.ParseCardTlv(duel.QueryCard(material));
        Assert.Equal(0x33U, BinaryPrimitives.ReadUInt32LittleEndian(entries[0].Payload));
        Assert.Equal(1U, BinaryPrimitives.ReadUInt32LittleEndian(entries[1].Payload));
        Assert.Empty(duel.QueryCard(material with { OverlaySequence = 2 }));

        const EgoTlvQueryTag flags = EgoTlvQueryTag.ReasonCard | EgoTlvQueryTag.TargetCard | EgoTlvQueryTag.OverlayCard | EgoTlvQueryTag.Counters;
        var refs = EgoTlvQueryCodec.ParseCardTlv(duel.QueryCard(new EgoQueryInfo(flags, 1, CardLocation.MonsterZone, 3)));
        Assert.Equal(Convert.FromHexString("01840300000001000000"), refs[0].Payload);
        Assert.Equal(Convert.FromHexString("0100000001840300000001000000"), refs[1].Payload);
        Assert.Equal(Convert.FromHexString("020000002200000033000000"), refs[2].Payload);
        Assert.Equal(Convert.FromHexString("01000000AA000200"), refs[3].Payload);

        byte[] buffer = new byte[64];
        int length = duel.QueryCard(1, material.Location, 3, buffer, (uint)flags | (uint)Query.Code);
        Assert.Equal(Convert.FromHexString("11000000" + "01840301" + "0100000001840301" +
            "020000002200000033000000" + "01000000AA000200"), buffer[8..length]);
    }

    [Fact]
    public void ViewerProjectionUsesActualStateEvenWithOnlyTheCodeRequested()
    {
        using EgoDuel duel = new(new EgoDuelOptions());
        EgoCard hand = duel.AddCard(0x78563412, 0, 0, CardLocation.Hand);
        EgoQueryInfo info = new(EgoTlvQueryTag.Code, 0, CardLocation.Hand);
        const EgoQueryViewer opponent = EgoQueryViewer.OpponentOrSpectator;
        Assert.True(HasCode(duel.QueryCard(info, EgoQueryViewer.Owner)));
        Assert.False(HasCode(duel.QueryCard(info, opponent)));
        EgoEffect hidden = duel.CreateEffect(hand);
        hidden.Type = EgoEffectType.Single;
        hidden.Code = EgoEffectCode.DarknessHide;
        hand.RegisterEffect(hidden);
        Assert.False(HasCode(duel.QueryCard(info, EgoQueryViewer.Owner)));
        Assert.False(HasCode(duel.QueryCardTlv(0, CardLocation.Hand, 0, info.Flags, EgoQueryViewer.Owner)));
        Assert.False(HasCode(EgoTlvQueryCodec.SanitizeCardTlv(EgoTlvQueryCodec.WriteCardTlv(hand, info.Flags), EgoQueryViewer.Owner)));
        Assert.True(HasCode(duel.QueryCard(info)));

        duel.AddCard(0x12345678, 0, 0, CardLocation.Deck, 0, CardPosition.FaceUp);
        var deck = info with { Location = CardLocation.Deck, Flags = EgoTlvQueryTag.All };
        var slots = EgoTlvQueryCodec.ParseLocationTlv(duel.QueryLocation(deck, EgoQueryViewer.Owner));
        Assert.Equal(EgoTlvQueryTag.IsPublic, Assert.Single(Assert.Single(slots)!).Tag);
        Assert.False(HasCode(duel.QueryCard(deck, opponent)));
        Assert.Throws<ArgumentOutOfRangeException>(() => duel.QueryCard(info, (EgoQueryViewer)255));

        static bool HasCode(byte[] data) =>
            EgoTlvQueryCodec.ParseCardTlv(data).Any(e => e.Tag == EgoTlvQueryTag.Code);
    }
}
