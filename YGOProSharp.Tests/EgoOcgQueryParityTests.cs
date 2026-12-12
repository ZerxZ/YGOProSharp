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
    public void ClassicEmptySlotsInvalidCoordinatesAndFailedWritesAreDistinct()
    {
        using EgoDuel duel = new(new EgoDuelOptions());
        byte[] buffer = new byte[64];
        Assert.Equal(0, duel.QueryCard(2, CardLocation.MonsterZone, 0, buffer, 1));
        Assert.Equal(0, duel.QueryCard(0, CardLocation.Deck, 0, buffer, 1));
        Assert.Equal(0, duel.QueryCard(0, CardLocation.Hand, -1, buffer, 1));
        Assert.Equal(0, duel.QueryCard(0, CardLocation.Onfield, 0, buffer, 1));
        Assert.Equal(4, duel.QueryCard(0, CardLocation.SpellZone, 0, buffer, 1));
        Assert.Equal(4, BinaryPrimitives.ReadInt32LittleEndian(buffer));

        EgoCard card = duel.AddCard(321, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceDownDefence);
        EgoEffect reveal = duel.CreateEffect(card);
        reveal.Type = EgoEffectType.Single;
        reveal.Code = EgoEffectCode.RevealOnfield;
        card.RegisterEffect(reveal);
        const uint flags = (uint)(Query.Position | Query.Attack);
        byte[] shortBuffer = Enumerable.Repeat((byte)0xBB, 16).ToArray();
        Assert.Throws<ArgumentException>(() => duel.QueryFieldCard(0, CardLocation.MonsterZone, shortBuffer, flags, true));
        Assert.All(shortBuffer, value => Assert.Equal(0xBB, value));
        Assert.Equal(16, duel.QueryCard(0, CardLocation.MonsterZone, 0, buffer, flags, true));
        Assert.Equal(0x88000400U, BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(8)));
        Assert.Equal(12, duel.QueryCard(0, CardLocation.MonsterZone, 0, buffer, flags, true));
        Assert.Throws<ArgumentException>(() => duel.QueryFieldInfo(shortBuffer));
        Assert.Throws<ArgumentException>(() => duel.QueryCard(0, CardLocation.MonsterZone, 0, new byte[8], flags));
    }

    [Theory]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void ModernSingleCardHasNativeWidthsAndKeepsLegacyEgoLayout(EgoApiProfile profile)
    {
        using EgoDuelSession session = new(new EgoDuelOptions { Profile = profile });
        EgoCard card = session.Duel.AddCard(0x11223344, 1, 0, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack);
        card.SetAssumeProperty(EgoAssumeProperty.Code, 0x55667788);
        card.SetAssumeProperty(EgoAssumeProperty.Race, 0x1122334455667788);
        card.Status = EgoCardStatus.ProcComplete | EgoCardStatus.Chaining;
        const EgoTlvQueryTag flags = EgoTlvQueryTag.Code | EgoTlvQueryTag.Position | EgoTlvQueryTag.Alias |
            EgoTlvQueryTag.Race | EgoTlvQueryTag.Owner | EgoTlvQueryTag.Status;
        EgoQueryInfo info = new(flags, 0, CardLocation.MonsterZone, 2);

        // 独立的线协议样本，覆盖不在请求掩码中的 QUERY_IS_PUBLIC。
        byte[] expected = Convert.FromHexString(
            "08000100000044332211" + "08000200000001000000" + "08000400000088776655" +
            "0C00800000008877665544332211" + "05000000040001" + "08000000080008000100" +
            "05000000100001" + "040000000080");
        Assert.Equal(expected, session.QueryCard(info));
        Assert.Equal(expected, session.QueryCard(info with { Location = (CardLocation)EgoSymbolicLocation.MMZone }));
        Assert.Empty(session.QueryCard(info with { Sequence = uint.MaxValue }));
        Assert.Empty(session.QueryCard(info with { Controller = 3 }));
        Assert.Empty(session.QueryCard(info with { Location = CardLocation.Onfield }));

        var legacy = EgoTlvQueryCodec.ParseCardTlv(session.QueryCardTlv(0, CardLocation.MonsterZone, 2, flags));
        Assert.Equal(Convert.FromHexString("88776655"), legacy[0].Payload);
        Assert.Equal(Convert.FromHexString("00040200000001000000"), legacy[1].Payload);
        Assert.Equal(4, legacy.Single(e => e.Tag == EgoTlvQueryTag.Owner).Payload.Length);
        Assert.DoesNotContain(legacy, e => e.Tag == EgoTlvQueryTag.IsPublic);
    }

    [Fact]
    public void ModernLocationContainsEmptySlotsNullReferencesAndEmptyLists()
    {
        using EgoDuel duel = new(new EgoDuelOptions());
        duel.AddCard(113, 1, 1, CardLocation.MonsterZone, 6, CardPosition.FaceUpAttack);
        const EgoTlvQueryTag flags = EgoTlvQueryTag.ReasonCard | EgoTlvQueryTag.EquipCard | EgoTlvQueryTag.TargetCard |
            EgoTlvQueryTag.OverlayCard | EgoTlvQueryTag.Counters | EgoTlvQueryTag.Link | EgoTlvQueryTag.Cover;
        EgoQueryInfo info = new(flags, 1, CardLocation.MonsterZone);
        byte[] bytes = duel.QueryLocation(info);
        Assert.Equal(bytes.Length - 4, BinaryPrimitives.ReadInt32LittleEndian(bytes));
        Assert.Equal(new byte[12], bytes[4..16]);
        Assert.Equal(duel.QueryCard(info with { Location = (CardLocation)EgoSymbolicLocation.EMZone, Sequence = 1 }), bytes[16..]);
        var slots = EgoTlvQueryCodec.ParseLocationTlv(bytes);
        Assert.Equal(7, slots.Count);
        Assert.All(slots.Take(6), slot => Assert.Null(slot));
        Assert.Collection(slots[6]!,
            e => Check(e, EgoTlvQueryTag.Cover, 4),
            e => Check(e, EgoTlvQueryTag.ReasonCard, 10),
            e => Check(e, EgoTlvQueryTag.EquipCard, 10),
            e => Check(e, EgoTlvQueryTag.TargetCard, 4),
            e => Check(e, EgoTlvQueryTag.OverlayCard, 4),
            e => Check(e, EgoTlvQueryTag.Counters, 4),
            e => Assert.Equal(EgoTlvQueryTag.IsPublic, e.Tag),
            e => Check(e, EgoTlvQueryTag.Link, 8));
        Assert.Empty(duel.QueryLocation(info with { Location = CardLocation.Onfield }));
        Assert.Equal(new byte[4], duel.QueryLocation(info with { Location = CardLocation.Hand }));
        Assert.Equal(Convert.FromHexString("020000000000"), duel.QueryLocation(info with { Location = CardLocation.MonsterZone | CardLocation.Overlay }));
        Assert.Throws<FormatException>(() => EgoTlvQueryCodec.ParseLocationTlv(bytes[..^1]));
        Assert.Throws<FormatException>(() => EgoTlvQueryCodec.ParseCardTlv(bytes[16..^1]));

        static void Check(EgoTlvQueryEntry entry, EgoTlvQueryTag tag, int width)
        {
            Assert.Equal(tag, entry.Tag);
            Assert.Equal(new byte[width], entry.Payload);
        }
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
    public void QueryReferencesUseFullSequencesAndNativeCollectionOrder()
    {
        using EgoDuel duel = new(new EgoDuelOptions());
        EgoCard source = duel.AddCard(2000, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        EgoCard first = duel.AddCard(2001, 1, 1, CardLocation.Grave);
        for (uint i = 0; i < 257; i++)
            duel.AddCard(3000 + i, 1, 1, CardLocation.Removed);
        EgoCard last = duel.AddCard(4000, 1, 1, CardLocation.Removed, 0, CardPosition.FaceUp);
        source.SetCardTarget(last);
        source.SetCardTarget(first);
        source.Counters[0xC0] = 2;
        source.Counters[0x10] = 3;

        const EgoTlvQueryTag flags = EgoTlvQueryTag.TargetCard | EgoTlvQueryTag.Counters;
        var entries = EgoTlvQueryCodec.ParseCardTlv(duel.QueryCard(new EgoQueryInfo(flags, 0, CardLocation.MonsterZone)));
        Assert.Equal(Convert.FromHexString("02000000" + "01100000000005000000" + "01200101000005000000"), entries[0].Payload);
        Assert.Equal(Convert.FromHexString("0200000010000300C0000200"), entries[1].Payload);
        var removed = EgoTlvQueryCodec.ParseCardTlv(duel.QueryCard(new EgoQueryInfo(EgoTlvQueryTag.Code, 1, CardLocation.Removed, 257)));
        Assert.Equal(4000U, BinaryPrimitives.ReadUInt32LittleEndian(removed[0].Payload));

        byte[] classic = new byte[32];
        Assert.Equal(32, duel.QueryCard(0, CardLocation.MonsterZone, 0, classic, (uint)flags));
        Assert.Equal(Convert.FromHexString("0200000001100005012001050200000010000300C0000200"), classic[8..]);
        Assert.Same(last, source.TargetCards[0]);
    }

    [Fact]
    public void SymbolicQueriesMapMainZonesAccordingToTheRuleset()
    {
        using EgoDuel duel = new(new EgoDuelOptions { Flags = EgoDuelFlags.ModeSpeed });
        duel.AddCard(11, 0, 0, CardLocation.MonsterZone, 1);
        duel.AddCard(12, 0, 0, CardLocation.SpellZone, 3);
        duel.AddCard(13, 0, 0, CardLocation.FieldZone);
        EgoQueryInfo main = new(EgoTlvQueryTag.Code, 0, (CardLocation)EgoSymbolicLocation.MMZone);
        Assert.Equal(duel.QueryCard(main with { Location = CardLocation.MonsterZone, Sequence = 1 }), duel.QueryCard(main));
        Assert.Equal(duel.QueryCard(main with { Location = CardLocation.SpellZone, Sequence = 3 }),
            duel.QueryCard(main with { Location = (CardLocation)EgoSymbolicLocation.STZone, Sequence = 2 }));
        Assert.NotEmpty(duel.QueryCard(main with { Location = CardLocation.FieldZone }));
        Assert.Empty(duel.QueryCard(main with { Location = CardLocation.FieldZone, Sequence = 1 }));
        Assert.Empty(duel.QueryCard(main with { Sequence = 3 }));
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

    [Fact]
    public void FieldSnapshotsUseDifferentWidthsAndPreserveChainDescription()
    {
        using EgoDuelSession session = new(new EgoDuelOptions { Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.ExtraDeckRitual });
        EgoDuel duel = session.Duel;
        EgoCard monster = duel.AddCard(0x11223344, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        EgoCard spell = duel.AddCard(2, 0, 0, CardLocation.SpellZone, 0, CardPosition.FaceUp);
        duel.Overlay(monster, [duel.AddCard(3, 0, 0, CardLocation.Hand)]);
        duel.Overlay(spell, [duel.AddCard(4, 0, 0, CardLocation.Hand)]);
        duel.AddCard(5, 0, 0, CardLocation.Extra, 0, CardPosition.FaceUp).Data.Type |= (uint)CardType.Pendulum;
        duel.AddCard(6, 0, 0, CardLocation.Extra, 0, CardPosition.FaceUp);

        byte[] modern = session.QueryField();
        Assert.Equal(104, modern.Length);
        Assert.Equal((uint)EgoDuelFlags.ModeMr5, BinaryPrimitives.ReadUInt32LittleEndian(modern));
        Assert.Equal(Convert.FromHexString("010101000000"), modern[8..14]);
        Assert.Equal(Convert.FromHexString("010501000000"), modern[20..26]);
        Assert.Equal(Convert.FromHexString("0200000001000000"), modern[49..57]);
        byte[] classic = new byte[128];
        Assert.Equal(56, session.QueryFieldInfo(classic));
        Assert.Equal((byte)GameMessage.ReloadField, classic[0]);
        Assert.Equal((byte)duel.MasterRule, classic[1]);
        Assert.Equal(Convert.FromHexString("010101"), classic[6..9]);

        EgoEffect effect = duel.CreateEffect(monster);
        effect.Type = EgoEffectType.Ignition;
        effect.Description = 0x12345678;
        effect.ExtendedDescription = 0x1234567887654321;
        monster.SetAssumeProperty(EgoAssumeProperty.Code, 123);
        byte[]? chainSnapshot = null;
        int classicLength = 0;
        duel.EventEmitted += e =>
        {
            if (e is EgoChainLinkAddedEvent)
            {
                chainSnapshot = session.QueryField();
                classicLength = session.QueryFieldInfo(classic);
            }
        };
        duel.ActivateEffectNow(effect);
        Assert.NotNull(chainSnapshot);
        Assert.Equal(Convert.FromHexString("01000000" + "44332211" + "00040000000001000000" +
            "000400000000" + "2143658778563412"), chainSnapshot[^32..]);
        Assert.Equal(Convert.FromHexString("01" + "44332211" + "00040001" + "000400" + "78563412"),
            classic[(classicLength - 16)..classicLength]);
    }
}
