using ClientCard = WindBot.Game.ClientCard;
using WindBot.Game;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed partial class WindBotFieldTests
{
    private static void VerifyTagInterruptions()
    {
        const int impermanence = 10045474, veiler = 97268402, ash = 14558127;
        using var match = new WindBotTestMatch(null, tag: true, seat: 1);
        Put(match, impermanence, 0, 0, Spell);
        match.Feed(TagSwap(0));
        Put(match, Target, 1, 0);
        var ai = match.Legacy.AI;
        var counter = new ClientCard(veiler, CardLocation.Hand, 0);
        var response = new ClientCard(ash, CardLocation.Hand, 1);
        ai.Executor.AddExecutor(ExecutorType.Activate, veiler, () => true);
        ai.Executor.AddExecutor(ExecutorType.Activate, ash, () => true);

        Activate(match, Target, 1, 1, location: CardLocation.MonsterZone, trigger: CardLocation.MonsterZone);
        Assert.True(ai.OnSelectEffectYn(response, 0));
        Activate(match, impermanence, 0, 2, trigger: CardLocation.SpellZone);
        match.Feed([(byte)GameMessage.BecomeTarget, 1, 1, Monster, 0, Up]);
        Assert.False(ai.OnSelectEffectYn(response, 0));
        Assert.False(ai.OnSelectEffectYn(counter, 0));
        Assert.Equal(-1, ai.OnSelectChain([counter], [0], [false]));
        Assert.Equal(0, ai.OnSelectChain([counter], [0], [true]));

        // 同名不同实体继续允许响应，连锁里的卡被无效后，原目标也应重新可选。
        Put(match, Target, 1, 1);
        Assert.True(ai.OnSelectEffectYn(counter, 0));
        byte[] prompt = [(byte)GameMessage.SelectCard, 0, 0, 1, 1, 2,
            .. Code(Target), 1, Monster, 0, Up, .. Code(Target), 1, Monster, 1, Up];
        Hint(match, HintMsg.Disable);
        Assert.Equal([1, 1], match.Ask(prompt));
        match.Feed([(byte)GameMessage.ChainNegated, 2]);
        Hint(match, HintMsg.Disable);
        Assert.Equal([1, 0], match.Ask(prompt));
        match.Feed([(byte)GameMessage.ChainEnd]);
        Assert.True(ai.OnSelectEffectYn(counter, 0));
        // 对手取过对象、我方使用非无效效果，都不能当成已经交康。
        Activate(match, impermanence, 1, 1);
        match.Feed([(byte)GameMessage.BecomeTarget, 1, 1, Monster, 0, Up]);
        Hint(match, HintMsg.Disable);
        Assert.Equal([1, 0], match.Ask(prompt));
        match.Feed([(byte)GameMessage.ChainEnd]);
        Activate(match, Source, 0, 1, location: CardLocation.Grave);
        match.Feed([(byte)GameMessage.BecomeTarget, 1, 1, Monster, 0, Up]);
        Hint(match, HintMsg.Disable);
        Assert.Equal([1, 0], match.Ask(prompt));
    }

    private static void VerifyTagPlacement()
    {
        using var match = new WindBotTestMatch(null, tag: true, seat: 1);
        Put(match, Source, 0, 5);
        match.Feed([(byte)GameMessage.UpdateCard, 0, Monster, 5, .. Code(20),
            .. Code((int)(Query.Type | Query.Link)), .. Code((int)(CardType.Link | CardType.Monster)),
            .. Code(2), .. Code((int)CardLinkMarker.BottomRight)]);
        Put(match, Target, 0, 4, Spell);
        match.Feed([(byte)GameMessage.UpdateCard, 0, Spell, 4, .. Code(12),
            .. Code((int)Query.Type), .. Code((int)(CardType.Monster | CardType.Pendulum))]);
        match.Feed(TagSwap(0));
        byte[] Place(int allowed) => match.Ask([(byte)GameMessage.SelectPlace, 0, 1, .. Code(~allowed)]);
        // 5 号额外怪兽区的右下箭头指向中间。保留该格和另一端灵摆刻度。
        Assert.Equal([0, Monster, 1], Place(0x1f));
        Assert.Equal([0, Monster, 0], match.Ask([(byte)GameMessage.Retry]));
        Assert.Equal([0, Monster, 2], Place(Zones.z2));
        match.Legacy.AI.SelectPlace(Zones.z2);
        Assert.Equal([0, Monster, 2], Place(0x1f));
        Assert.Equal([0, Spell, 1], Place((Zones.z0 | Zones.z1 | Zones.z3) << 8));
        Assert.Equal([0, Spell, 3], match.Ask([(byte)GameMessage.Retry]));
        Assert.Equal([0, Spell, 0], Place(Zones.z0 << 8));

        // 对方 6 和我方 5 是同一个共享格。对方还有普通区域时，禁区不必堵住共享格。
        Hint(match, HintMsg.DisableZone);
        Assert.Equal([1, Spell, 1], match.Ask([(byte)GameMessage.SelectDisfield, 0, 1,
            .. Code(~((1 << 22) | (1 << 25) | (1 << 2)))]));
        match.Feed([(byte)GameMessage.Move, .. Code(Source), 0, Monster, 5, Up,
            0, (byte)CardLocation.Grave, 0, Up, .. Code(0)]);
        Assert.Equal([0, Monster, 2], Place(0x1f));
        Put(match, Target, 0, 1, (byte)CardLocation.Grave);
        Assert.Equal(1, Select(match, CardLocation.Grave, HintMsg.Remove, Source, Target));
        Assert.Equal(0, Select(match, CardLocation.Grave, HintMsg.SpSummon, Source, Target));
    }
}
