using WindBot.Game;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed partial class WindBotFieldTests
{
    private const byte Monster = (byte)CardLocation.MonsterZone;
    private const byte Up = (byte)CardPosition.FaceUpAttack;

    [Fact]
    public void CardUpdatesRespectBlockBoundariesAndPreserveBothEndsOfRelations()
    {
        using var match = new WindBotTestMatch(null);
        var field = match.Legacy.Duel.Fields[0];
        void Put(int id, byte slot) => match.Feed([(byte)GameMessage.Move, .. Code(id),
            0, 0, 0, 0, 0, Monster, slot, Up, .. Code(0)]);
        Put(Source, 0);
        Put(Target, 1);
        var source = field.MonsterZone[0];
        var target = field.MonsterZone[1];

        // 第一块少一个防御力字段。下一块的长度不能当成防御力，第二格仍需正常更新。
        match.Feed([(byte)GameMessage.UpdateData, 0, Monster,
            .. Code(12), .. Code((int)(Query.Attack | Query.Defence)), .. Code(777),
            .. Code(12), .. Code((int)Query.Attack), .. Code(2300)]);
        Assert.Equal(0, source.Attack);
        Assert.Equal(0, source.Defense);
        Assert.Equal(2300, target.Attack);

        void Update(int length, Query flags, params int[] values) =>
            match.Feed([(byte)GameMessage.UpdateCard, 0, Monster, 0, .. Code(length),
                .. Code((int)flags), .. values.SelectMany(Code)]);
        Update(16, Query.Code, Other);
        Assert.Equal(Source, source.Id);
        int address = Monster << 8 | 1 << 16 | Up << 24;
        Update(48, Query.EquipCard | Query.TargetCard | Query.OverlayCard | Query.Counters | Query.Status | Query.Link,
            address, 1, address, 1, Target, 1, 0x10001, 9, 2, (int)CardLinkMarker.Right);
        Assert.True(source.IsDisabled());
        Assert.Equal(2, source.LinkCount);
        Assert.Same(source, Assert.Single(target.EquipCards));
        Assert.Same(source, Assert.Single(target.OwnTargets));

        // 计数超界时整块作废，先前的装备、取对象和素材记录均保留。
        Update(24, Query.EquipCard | Query.TargetCard | Query.OverlayCard, 0, 0, -1, 0);
        Update(12, Query.OverlayCard, int.MaxValue);
        Update(12, Query.TargetCard, int.MaxValue);
        Assert.Same(target, source.EquipTarget);
        Assert.Same(target, Assert.Single(source.TargetCards));
        Assert.Equal([Target], source.Overlays);

        // 掩码记录不改变占位，空格记录需同时解除双向关联。
        match.Feed([(byte)GameMessage.UpdateData, 0, Monster, .. Code(8), .. Code(0), .. Code(4)]);
        Assert.Same(source, field.MonsterZone[0]);
        Assert.Null(field.MonsterZone[1]);
        Assert.Null(source.EquipTarget);
        Assert.Empty(source.TargetCards);
        Assert.Empty(target.OwnTargets);
        Assert.Empty(target.EquipCards);

        // 重建场面时，前一格指向的卡可能在后一格才出现。
        match.Feed([(byte)GameMessage.UpdateData, 0, Monster,
            .. Code(20), .. Code((int)(Query.EquipCard | Query.TargetCard)), .. Code(address), .. Code(1), .. Code(address),
            .. Code(12), .. Code((int)Query.Code), .. Code(Target)]);
        var replacement = field.MonsterZone[1];
        Assert.NotNull(replacement);
        Assert.NotSame(target, replacement);
        Assert.Same(replacement, source.EquipTarget);
        Assert.Same(replacement, Assert.Single(source.TargetCards));
        Assert.Same(source, Assert.Single(replacement.OwnTargets));
        Assert.Same(source, Assert.Single(replacement.EquipCards));
    }

    [Fact]
    public void DeckCountsAndVisibleIdentitiesFollowTheActiveSeat()
    {
        var original = TestNamedCard(Source);
        var variant = TestNamedCard(Target, alias: Source, setcode: unchecked((long)0x8123000000000042UL));
        using var match = new WindBotTestMatch(null, cards: TestNamedRepository(original, variant));
        var field = match.Legacy.Duel.Fields[0];
        Assert.Equal(2, field.GetCardCountInDeck(Source));
        Assert.Equal(2, field.GetCardCountInDeck([Source, Target, Source]));
        field.DeckTrackingActive = false;
        Assert.False(field.HasInDeck(Source));
        field.DeckTrackingActive = true;
        // 整批抽卡未收全时不能先扣第一张。
        match.Feed([(byte)GameMessage.Draw, 0, 2, .. Code(Target)]);
        Assert.Empty(field.Hand);
        Assert.Equal(2, field.Deck.Count);
        match.Feed([(byte)GameMessage.Draw, 0, 1, .. Code(Target)]);
        var card = Assert.Single(field.Hand);
        Assert.Equal(CardLocation.Deck, card.LastLocation);
        Assert.True(card.HasSetcode(0x8123));
        Assert.True(card.HasSetcode(0x42));
        Assert.True(field.Hand.ContainsCardWithId(Source));
        Assert.Equal(1, field.GetCardCountInDeck(Source));
        Assert.False(field.HasInDeck(Target));

        match.Feed([(byte)GameMessage.Draw, 0, 1, .. Code(0)]);
        Assert.False(field.HasInDeck(Source));
        Assert.Equal(0, field.GetCardCountInDeck(Source));
        Assert.False(field.HasInHand(0));
        Assert.False(field.Hand.ContainsCardWithId(0));
        field.Init(2, 0, 0);
        var unlisted = new WindBot.Game.ClientCard(98765431, CardLocation.Hand, 0);
        field.Hand.Add(unlisted);
        Assert.Null(unlisted.Data);
        Assert.True(field.Hand.ContainsCardWithId(unlisted.Id));
        Assert.True(field.HasInHand(unlisted.Id));
        Assert.Equal(1, field.Hand.GetCardCount([0, unlisted.Id, unlisted.Id]));
        Assert.False(field.DeckTrackingActive);
        Assert.False(field.HasInDeck(Source));

        using var tag = new WindBotTestMatch(null, tag: true, seat: 1);
        var team = tag.Legacy.Duel.Fields[0];
        Assert.False(team.DeckTrackingActive);
        byte[] swap = [(byte)GameMessage.TagSwap, 0, 1, 2, 1, 1, .. Code(0),
            .. Code(Target), .. Code(Other), .. Code(Source)];
        tag.Feed(swap[..^1]);
        Assert.False(team.DeckTrackingActive);
        Assert.Empty(team.Hand);
        tag.Feed(swap);
        Assert.True(team.DeckTrackingActive);
        Assert.Equal(Target, Assert.Single(team.Hand).Id);
        Assert.Equal(1, team.GetCardCountInDeck(Source));
        Assert.False(team.HasInDeck(Target));

        // 切至队友时，只保留占位和公开的表侧额外卡。
        tag.Feed(swap);
        Assert.False(team.DeckTrackingActive);
        Assert.Equal(0, Assert.Single(team.Hand).Id);
        Assert.Equal(0, team.ExtraDeck[0].Id);
        Assert.Equal(Source, team.ExtraDeck[1].Id);
        tag.Feed(swap);
        Assert.Equal(1, team.GetCardCountInDeck(Source));

        VerifyDestructionTargets();
        VerifyDestructionOverrides();
        VerifyEffectIntent();
        VerifyThreatPriority();
        VerifySafeWipes();
        VerifyTagTargets();
        VerifyTagMaterials();
        VerifyCanceledTagSummons();
        VerifyTagActivations();
        VerifyInterruptions(tag: true);
        VerifyInterruptions(tag: false);
        VerifyHandTrapWindows();
        VerifyTagPlacement();
    }
}
