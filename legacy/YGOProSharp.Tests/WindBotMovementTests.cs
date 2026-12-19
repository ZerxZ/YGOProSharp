using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotMovementTests
{
    private const byte Monster = (byte)CardLocation.MonsterZone;
    private const byte Material = Monster | (byte)CardLocation.Overlay;
    private const byte Up = (byte)CardPosition.FaceUpAttack;
    private const byte Down = (byte)CardPosition.FaceDownDefence;

    private static byte[] At(byte slot, byte position = Up) => [0, Monster, slot, position];

    private static void Move(WindBotTestMatch match, int code, byte[] from, byte[] to) =>
        match.Feed([(byte)GameMessage.Move, .. Code(code), .. from, .. to, .. Code(0)]);

    [Fact]
    public void SwapsKeepTheSameCardsAndRelationsForBothWireForms() =>
        Assert.All(new[] { GameMessage.Swap, GameMessage.Move }, CheckSwap);

    private static void CheckSwap(GameMessage form)
    {
        using var match = new WindBotTestMatch(null);
        var field = match.Legacy.Duel.Fields[0];
        Move(match, Source, new byte[4], At(0));
        Move(match, 0, new byte[4], At(2, Down));
        var first = field.MonsterZone[0];
        var second = field.MonsterZone[2];
        match.Feed([(byte)GameMessage.PosChange, .. Code(Target), .. At(2, Down), Up]);
        Assert.Equal(Target, second.Id);
        first.SetEquipTarget(second);
        first.AddCardTarget(second);
        if (form == GameMessage.Swap)
            match.Feed([(byte)form, .. Code(Source), .. At(0), .. Code(Target), .. At(2)]);
        else
        {
            // EgoOcg 交换两只怪兽时，后一条 MOVE 仍引用第二只怪兽原来的格位。
            Move(match, Source, At(0), At(2));
            match.Feed([(byte)GameMessage.UpdateCard, 0, Monster, 2, .. Code(12), .. Code((int)Query.Code), .. Code(Source)]);
            Move(match, Target, At(2), At(0));
        }

        Assert.Same(first, field.MonsterZone[2]);
        Assert.Same(second, field.MonsterZone[0]);
        Assert.Equal(2, first.Sequence);
        Assert.Equal(0, second.Sequence);
        Assert.Same(second, first.EquipTarget);
        Assert.Same(first, Assert.Single(second.OwnTargets));

        // 目的格越界不能先移除来源，也不能清除双方关联。
        Move(match, Source, At(2), [0, (byte)CardLocation.SpellZone, 8, Up]);
        Assert.Same(first, field.MonsterZone[2]);
        Assert.Same(second, first.EquipTarget);
        match.Feed([(byte)GameMessage.PosChange, .. Code(Target), .. At(0), Down]);
        Assert.Null(first.EquipTarget);
        Assert.Empty(first.TargetCards);

        // 实战有先清格再发离场消息的顺序，仍须按位置补入墓地。
        match.Feed([(byte)GameMessage.UpdateCard, 0, Monster, 2, .. Code(4)]);
        Assert.Null(field.MonsterZone[2]);
        Move(match, Source, At(2), [0, (byte)CardLocation.Grave, 0, Up]);
        var recovered = Assert.Single(field.Graveyard);
        Assert.Equal(Source, recovered.Id);
        Assert.Equal(CardLocation.MonsterZone, recovered.LastLocation);
    }

    [Fact]
    public void OverlayCopiesKeepIdentityThroughRefreshAndIndexedDetach()
    {
        using var match = new WindBotTestMatch(null);
        var duel = match.Legacy.Duel;
        var field = duel.Fields[0];
        Move(match, Source, new byte[4], At(0));
        Move(match, Target, new byte[4], At(1));
        Move(match, Target, new byte[4], At(2));
        var host = field.MonsterZone[0];
        var first = field.MonsterZone[1];
        var second = field.MonsterZone[2];
        Move(match, Target, At(1), [0, Material, 0, 0]);
        Move(match, Target, At(2), [0, Material, 0, 1]);
        match.Feed([(byte)GameMessage.UpdateCard, 0, Monster, 0, .. Code(20),
            .. Code((int)Query.OverlayCard), .. Code(2), .. Code(Target), .. Code(Target)]);
        Assert.Same(first, duel.GetCard(0, Material, 0, 0));
        Assert.Same(second, duel.GetCard(0, Material, 0, 1));

        Move(match, Target, [0, Material, 0, 0], [0, (byte)CardLocation.Grave, 0, Up]);
        Assert.Same(first, Assert.Single(field.Graveyard));
        Assert.Equal(CardLocation.Overlay, first.LastLocation);
        Assert.Same(second, duel.GetCard(0, Material, 0, 0));
        Assert.Equal(0, second.Sequence);
        Assert.Equal([Target], host.Overlays);

        Move(match, Source, At(0), [1, Monster, 3, Up]);
        Assert.Equal(1, second.Controller);
        Assert.Same(second, duel.GetCard(1, Material, 3, 0));
        Move(match, Target, [1, Material, 3, 0], [0, (byte)CardLocation.Grave, 1, Up]);
        Assert.Same(second, field.Graveyard[1]);
        Assert.Empty(host.Overlays);
        Move(match, Target, [0, (byte)CardLocation.Grave, 0, Up], At(0));
        Assert.Same(second, Assert.Single(field.Graveyard));
        Assert.Equal(0, second.Sequence);
    }
}
