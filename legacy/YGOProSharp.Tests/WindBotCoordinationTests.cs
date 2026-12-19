using ClientCard = WindBot.Game.ClientCard;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed partial class WindBotFieldTests
{
    private static void VerifyInterruptions(bool tag)
    {
        const int impermanence = 10045474, veiler = 97268402, ash = 14558127;
        using var match = new WindBotTestMatch(null, tag: tag, seat: tag ? (byte)1 : (byte)0);
        Put(match, impermanence, 0, 0, Spell);
        if (tag)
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

        // 连锁逆序结算。第三环的新效果先于第二环泡影，不能再视为已经处理。
        Activate(match, Target, 1, 3, location: CardLocation.MonsterZone, trigger: CardLocation.MonsterZone);
        Assert.True(ai.OnSelectEffectYn(counter, 0));
        match.Feed([(byte)GameMessage.ChainDisabled, 3]);
        Assert.False(ai.OnSelectEffectYn(response, 0));
        Assert.False(ai.OnSelectEffectYn(counter, 0));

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

        // 两只同名怪兽，发动者在候选的第二位。幽鬼兔的破坏不能代替效果无效。
        match.Feed([(byte)GameMessage.ChainEnd]);
        Activate(match, Target, 1, 1, location: CardLocation.MonsterZone, trigger: CardLocation.MonsterZone);
        Activate(match, 59438930, 0, 2, location: CardLocation.Grave);
        Activate(match, veiler, 0, 3, location: CardLocation.Hand);
        Hint(match, HintMsg.Disable);
        Assert.Equal([1, 1], match.Ask([.. prompt[..6], .. prompt[14..], .. prompt[6..14]]));
        Assert.Equal([1, 0], match.Ask([(byte)GameMessage.Retry]));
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

        // 灰流丽只处理紧邻的对方效果。另一只同名怪兽仍可选，无效灰流丽后原目标也可选。
        match.Feed([(byte)GameMessage.ChainEnd]);
        Activate(match, Target, 1, 1, location: CardLocation.MonsterZone, trigger: CardLocation.MonsterZone);
        Activate(match, ash, 0, 2, location: CardLocation.Grave);
        Assert.True(ai.OnSelectEffectYn(counter, 0));
        Hint(match, HintMsg.Disable);
        Assert.Equal([1, 1], match.Ask(prompt));
        match.Feed([(byte)GameMessage.ChainNegated, 2]);
        Hint(match, HintMsg.Disable);
        Assert.Equal([1, 0], match.Ask(prompt));
    }

    private static void VerifyHandTrapWindows()
    {
        const int ash = 14558127, ogre = 59438930, maxx = 23434538, droll = 94145021;
        using var match = new WindBotTestMatch(new WindBotPlayer((_, action) =>
            action.Kind != BotActionKind.Chain ? null : action.CardCode == ash ? 100 : 10));
        byte[] Entry(int code, byte slot, byte forced = 0) =>
            [0, forced, .. Code(code), 0, (byte)CardLocation.Hand, slot, 0, .. Code(0)];
        byte[] Chain(params byte[][] options) => match.Ask([(byte)GameMessage.SelectChain, 0,
            (byte)options.Length, 0, .. Code(0), .. Code(0), .. options.SelectMany(e => e)]);

        // 本地战术即使给灰流丽最高分，也不能康自己的效果。过滤后还要用原菜单下标。
        Activate(match);
        Assert.Equal(Code(2), Chain(Entry(ash, 0), Entry(ogre, 1), Entry(Other, 2), Entry(Target, 3)));
        Assert.Equal(Code(-1), match.Ask([(byte)GameMessage.Retry]));
        Assert.Equal(Code(3), match.Ask([(byte)GameMessage.Retry]));
        Assert.Equal(Code(-1), Chain(Entry(ash, 0), Entry(ogre, 1)));
        Assert.Equal(Code(1), Chain(Entry(ash, 0), Entry(Other, 1, forced: 1)));
        Activate(match, Target, 1, 2);
        Assert.Equal(Code(0), Chain(Entry(ash, 0)));
        match.Feed([(byte)GameMessage.ChainEnd]);

        // 双打 Lua 规则也只对对方交灰，跳过的规则不能挤掉后续合法响应。
        using var scripted = new WindBotTestMatch(null, tag: true, seat: 0, executor: "Chain.lua",
            script: $"on_activate({ash}) on_activate({Other})");
        byte[] actions = [(byte)GameMessage.SelectChain, 0, 2, 0, .. Code(0), .. Code(0),
            .. Entry(ash, 0), .. Entry(Other, 1)];
        Activate(scripted);
        Assert.Equal(Code(1), scripted.Ask(actions));
        Activate(scripted, Target, 1, 2);
        Assert.Equal(Code(0), scripted.Ask(actions));

        // 锁鸟结算后双方都不能抽卡。被无效的锁鸟和上一回合的锁鸟不影响当前决策。
        foreach (bool negated in new[] { true, false })
        {
            match.Feed([(byte)GameMessage.NewTurn, 1]);
            Activate(match, droll, 1, location: CardLocation.Grave);
            if (negated)
                match.Feed([(byte)GameMessage.ChainDisabled, 1]);
            match.Feed([(byte)GameMessage.ChainSolved, 1]);
            match.Feed([(byte)GameMessage.ChainEnd]);
            Assert.Equal(Code(negated ? 0 : -1), Chain(Entry(maxx, 0)));
        }
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        Assert.Equal(Code(0), Chain(Entry(maxx, 0)));

        // 墓穴的指名者实际除外灰流丽后，两回合内跳过同名手坑，到期恢复。
        Put(match, ash, 1, 0, (byte)CardLocation.Grave);
        Activate(match, 24224830, 0);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        match.Feed([(byte)GameMessage.Move, .. Code(ash), 1, (byte)CardLocation.Grave, 0, Up,
            1, (byte)CardLocation.Removed, 0, Up, .. Code(0)]);
        match.Feed([(byte)GameMessage.ChainSolved, 1]);
        match.Feed([(byte)GameMessage.ChainEnd]);
        for (byte turn = 0; turn <= 2; turn++)
        {
            if (turn > 0)
                match.Feed([(byte)GameMessage.NewTurn, (byte)(turn % 2)]);
            Activate(match, Target, 1);
            Assert.Equal(Code(turn == 2 ? 0 : 1), Chain(Entry(ash, 0), Entry(Other, 1)));
            match.Feed([(byte)GameMessage.ChainEnd]);
        }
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
