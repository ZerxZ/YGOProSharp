using ClientCard = WindBot.Game.ClientCard;
using WindBot.Game;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed partial class WindBotFieldTests
{
    private const byte Spell = (byte)CardLocation.SpellZone;
    private static byte[] TagSwap(byte side) => [(byte)GameMessage.TagSwap, side, 2, 0, 0, 0, .. Code(0)];

    private static void Put(WindBotTestMatch match, int code, byte side, byte slot, byte zone = Monster) =>
        match.Feed([(byte)GameMessage.Move, .. Code(code), 0, 0, 0, 0, side, zone, slot, Up, .. Code(0)]);

    private static void Hint(WindBotTestMatch match, int hint, byte side = 0) =>
        match.Feed([(byte)GameMessage.Hint, 3, side, .. Code(hint)]);

    private static void VerifyTagTargets()
    {
        // 两队先后攻各有两个座位。用同名卡证明判断依据是卡片实例，不能靠卡号猜测。
        for (byte seat = 0; seat < 4; seat++)
        {
            byte side = (byte)(seat / 2);
            byte opponent = (byte)(1 - side);
            using var match = new WindBotTestMatch(null, tag: true, seat: seat);
            if (side == 1)
                match.Feed([(byte)GameMessage.Start, side, 5, .. Code(8000), .. Code(8000), 2, 0, 0, 0, 2, 0, 0, 0]);
            var own = match.Legacy.Duel.Fields[0];
            if (own.DeckTrackingActive)
                match.Feed(TagSwap(side));
            match.Feed([(byte)GameMessage.Draw, side, 1, .. Code(Source)]);
            Assert.Equal(0, Assert.Single(own.Hand).Id);
            match.Feed([(byte)GameMessage.Move, .. Code(Source), side, (byte)CardLocation.Hand, 0, 0,
                side, Monster, 0, Up, .. Code(0)]);
            match.Feed(TagSwap(opponent));
            match.Feed(TagSwap(side));
            match.Feed([(byte)GameMessage.UpdateCard, side, Monster, 0, .. Code(12), .. Code((int)Query.Code), .. Code(Source)]);
            Put(match, Source, side, 1);
            Put(match, Target, opponent, 0);
            byte[] choices = [(byte)GameMessage.SelectCard, side, 0, 1, 1, 3,
                .. Code(Source), side, Monster, 0, Up, .. Code(Source), side, Monster, 1, Up,
                .. Code(Target), opponent, Monster, 0, Up];

            match.Legacy.AI.SelectCard(own.MonsterZone[0]);
            Hint(match, HintMsg.Destroy, side);
            Assert.Equal([1, 2], match.Ask(choices));
            Assert.Equal([1, 1], match.Ask([(byte)GameMessage.Retry]));
            Hint(match, HintMsg.Equip, side);
            Assert.Equal([1, 0], match.Ask(choices));

            // 换格之后再换回执牌者。旧格中的新卡不能继承队友标记。
            match.Feed([(byte)GameMessage.Swap, .. Code(Source), side, Monster, 0, Up,
                .. Code(Source), side, Monster, 1, Up]);
            match.Feed(TagSwap(side));
            match.Feed(TagSwap(side));
            match.Legacy.AI.SelectCard(own.MonsterZone[1]);
            Hint(match, HintMsg.Remove, side);
            Assert.Equal([1, 0], match.Ask([(byte)GameMessage.SelectCard, side, 0, 1, 1, 2, .. choices[6..22]]));
        }
    }

    private static void VerifyTagMaterials()
    {
        using var match = new WindBotTestMatch(null, tag: true, seat: 1);
        Put(match, Source, 0, 0);
        match.Feed(TagSwap(0));
        Put(match, Target, 0, 1);
        Put(match, Other, 0, 2);
        var partner = match.Legacy.Duel.Fields[0].MonsterZone[0];
        match.Legacy.AI.SelectMaterials(partner);
        Assert.Equal(1, Select(match, CardLocation.MonsterZone, HintMsg.LinkMaterial, Source, Target));
        Hint(match, HintMsg.LinkMaterial);
        Assert.Equal(Code(-1), match.Ask([(byte)GameMessage.SelectUnselect, 0, 1, 0, 1, 2, 1,
            .. Code(Source), 0, Monster, 0, Up, 0]));
        Assert.Equal([1, 0], match.Ask([(byte)GameMessage.SelectUnselect, 0, 0, 0, 1, 2, 1,
            .. Code(Source), 0, Monster, 0, Up, 0]));

        // 一张双解放的队友怪与两张自己的怪，同样满足二星解放值。
        byte[] tributes = [(byte)GameMessage.SelectTribute, 0, 0, 2, 2, 3,
            .. Code(Source), 0, Monster, 0, 2, .. Code(Target), 0, Monster, 1, 1,
            .. Code(Other), 0, Monster, 2, 1];
        Assert.Equal([2, 1, 2], match.Ask(tributes));
        tributes[4] = 1;
        tributes[2] = 1;
        Assert.Equal(Code(-1), match.Ask(tributes));
        tributes[2] = 0;
        Assert.Equal([1, 0], match.Ask(tributes));

        byte[] sum = [(byte)GameMessage.SelectSum, 0, 0, .. Code(8), 1, 2, 0, 3,
            .. Code(Source), 0, Monster, 0, .. Code(8),
            .. Code(Target), 0, Monster, 1, .. Code(3),
            .. Code(Other), 0, Monster, 2, .. Code(5)];
        Hint(match, HintMsg.SynchroMaterial);
        Assert.Equal([2, 1, 2], match.Ask(sum));
        sum[8] = 1;
        Assert.Equal([1, 0], match.Ask(sum));

        // 三张等价素材，重试仍应先选另一张自己的卡。
        byte[] alternatives = [(byte)GameMessage.SelectSum, 0, 0, .. Code(4), 1, 1, 0, 3,
            .. Code(Source), 0, Monster, 0, .. Code(4),
            .. Code(Target), 0, Monster, 1, .. Code(4),
            .. Code(Other), 0, Monster, 2, .. Code(4)];
        Assert.Equal([1, 1], match.Ask(alternatives));
        Assert.Equal([1, 2], match.Ask([(byte)GameMessage.Retry]));

        // 显式指定队友怪作为唯一素材的自选特召，应该在进入不可取消的选材前放弃。
        match.Legacy.AI.CleanSelectMaterials();
        match.Legacy.AI.Executor.AddExecutor(ExecutorType.SpSummon, Other, () =>
        {
            match.Legacy.AI.SelectMaterials(partner);
            return true;
        });
        var main = new MainPhase { CanEndPhase = true };
        main.SpecialSummonableCards.Add(new ClientCard(Other, CardLocation.Extra, 0));
        Assert.Equal(MainPhaseAction.MainAction.ToEndPhase, match.Legacy.AI.OnSelectIdleCmd(main).Action);
        Assert.Equal(0, Select(match, CardLocation.MonsterZone, HintMsg.Equip, Source, Target));
    }

    private static void VerifyCanceledTagSummons()
    {
        using var match = new WindBotTestMatch(null, tag: true, seat: 1);
        Put(match, Source, 0, 0);
        match.Feed(TagSwap(0));
        match.Feed([(byte)GameMessage.Draw, 0, 2, .. Code(Target), .. Code(Target)]);
        var ai = match.Legacy.AI;
        int calls = 0;
        ai.Executor.AddExecutor(ExecutorType.SummonOrSet, Target, () =>
        {
            calls++;
            ai.SelectPosition(CardPosition.FaceUpAttack);
            return true;
        });
        ai.Executor.AddExecutor(ExecutorType.MonsterSet, Target);
        ai.Executor.AddExecutor(ExecutorType.SpSummon, Target);
        byte[] first = [.. Code(Target), 0, (byte)CardLocation.Hand, 0];
        byte[] second = [.. Code(Target), 0, (byte)CardLocation.Hand, 1];
        byte[] tribute = [(byte)GameMessage.SelectTribute, 0, 1, 1, 1, 1, .. Code(Source), 0, Monster, 0, 1];
        byte[] both = [(byte)GameMessage.SelectIdleCmd, 0, 2, .. first, .. second, 0, 0, 0, 0, 0, 0, 1, 0];
        byte[] single = [(byte)GameMessage.SelectIdleCmd, 0, 1, .. first, 0, 0, 1, .. first, 0, 0, 0, 1, 0];
        var end = Code((int)ClassicIdleCommand.EndPhase);
        Assert.Equal(Code((int)ClassicIdleCommand.Summon), match.Ask(both));
        Assert.Equal(Code(-1), match.Ask(tribute));
        Assert.False(ai.HaveSelectedPosition());
        // 同一张卡也不能改为盖放绕过保护，另一张同名卡仍可选。
        Assert.Equal(end, match.Ask(single));
        Assert.Equal(Code((1 << 16) | (int)ClassicIdleCommand.Summon), match.Ask(both));
        Assert.Equal(Code(-1), match.Ask(tribute));
        Assert.Equal(end, match.Ask(both));
        Assert.Equal(2, calls);

        // 完成逐张选材与取消都回 -1，完成不应阻止下次特召，取消则要停止重复。
        byte[] special = [(byte)GameMessage.SelectIdleCmd, 0, 0, 1, .. first, 0, 0, 0, 0, 0, 1, 0];
        foreach (byte finish in new byte[] { 1, 0 })
        {
            Assert.Equal(Code((int)ClassicIdleCommand.SpecialSummon), match.Ask(special));
            Hint(match, HintMsg.LinkMaterial);
            Assert.Equal(Code(-1), match.Ask([(byte)GameMessage.SelectUnselect, 0, finish, 1, 1, 2, 1,
                .. Code(Source), 0, Monster, 0, Up, 0]));
        }
        Assert.Equal(end, match.Ask(special));

        // 没有其他动作也不能结束阶段时按最低需求解放。自己有新怪兽后重新考虑原召唤。
        single[^2] = 0;
        Assert.Equal(Code((int)ClassicIdleCommand.Summon), match.Ask(single));
        Assert.Equal([1, 0], match.Ask(tribute));
        Put(match, Other, 0, 1);
        // 第一次重试改召第二张卡，随后取消。第一张仍能使用自己的怪兽。
        both[^2] = 0;
        Assert.Equal(Code((int)ClassicIdleCommand.Summon), match.Ask(both));
        Assert.Equal(Code((1 << 16) | (int)ClassicIdleCommand.Summon), match.Ask([(byte)GameMessage.Retry]));
        Assert.Equal(Code(-1), match.Ask(tribute));
        both[^2] = 1;
        Assert.Equal(Code((int)ClassicIdleCommand.Summon), match.Ask(both));
        Assert.Equal([1, 1], match.Ask([.. tribute[..5], 2, .. tribute[6..], .. Code(Other), 0, Monster, 1, 1]));
        // 安全组合被内核拒绝，重试回退到取消，也要记住这一次取消。
        Assert.Equal(Code(-1), match.Ask([(byte)GameMessage.Retry]));
        Assert.Equal(end, match.Ask(both));
        match.Feed([(byte)GameMessage.NewPhase, .. Code((int)DuelPhase.Main2)[..2]]);
        Assert.Equal(Code((int)ClassicIdleCommand.Summon), match.Ask(both));
        Assert.Equal(Code(-1), match.Ask(tribute));
        match.Feed([(byte)GameMessage.ShuffleHand, 0, 2, .. Code(Target), .. Code(Target)]);
        Assert.Equal(Code((int)ClassicIdleCommand.Summon), match.Ask(both));
    }

    private static void VerifyTagActivations()
    {
        const int darkHole = 53129443, raigeki = 12580477, storm = 19613556;
        using var match = new WindBotTestMatch(null, tag: true, seat: 1);
        Put(match, Source, 0, 0);
        match.Feed(TagSwap(0));
        var ai = match.Legacy.AI;
        int calls = 0;
        ai.Executor.AddExecutor(ExecutorType.Activate, darkHole, () => { calls++; return true; });
        ai.Executor.AddExecutor(ExecutorType.Activate, storm, () => true);
        ai.Executor.AddExecutor(ExecutorType.Activate, raigeki, () => true);
        var wipe = new ClientCard(darkHole, CardLocation.Hand, 0);
        var spellWipe = new ClientCard(storm, CardLocation.Hand, 1);
        Assert.False(ai.OnSelectEffectYn(wipe, 0));
        Assert.True(ai.OnSelectEffectYn(spellWipe, 0));
        Assert.Equal(-1, ai.OnSelectChain([wipe], [0], [false]));
        Assert.Equal(0, ai.OnSelectChain([wipe], [0], [true]));
        Assert.Equal(0, calls);
        var main = new MainPhase { CanEndPhase = true };
        main.ActivableCards.Add(wipe);
        main.ActivableCards.Add(new ClientCard(raigeki, CardLocation.Hand, 2));
        main.ActivableDescs.Add(0);
        main.ActivableDescs.Add(0);
        Assert.Equal((int)ClassicIdleCommand.Activate | 1 << 16, ai.OnSelectIdleCmd(main).ToValue());
        // 即使没有卡组规则也不应在有安全命令时兜底黑洞。
        main.CanEndPhase = false;
        main.ActivableCards[1] = new ClientCard(Other, CardLocation.Hand, 2);
        Assert.Equal(1, ai.OnSelectIdleCmd(main).Index);
        match.Feed([(byte)GameMessage.Move, .. Code(Source), 0, Monster, 0, Up, 0, (byte)CardLocation.Grave, 0, Up, .. Code(0)]);
        Assert.True(ai.OnSelectEffectYn(wipe, 0));

        // 区域更新补出的队友后场也受保护，自己回合新放的卡则不会被错误保护。
        match.Feed(TagSwap(0));
        match.Feed([(byte)GameMessage.UpdateCard, 0, Spell, 5, .. Code(12), .. Code((int)Query.Code), .. Code(Source)]);
        match.Feed(TagSwap(0));
        Assert.False(ai.OnSelectEffectYn(spellWipe, 0));
        Assert.True(ai.OnSelectEffectYn(wipe, 0));
        const int typhoon = 5318639;
        ai.Executor.AddExecutor(ExecutorType.Activate, typhoon, () => true);
        var removal = new ClientCard(typhoon, CardLocation.Hand, 0);
        Assert.False(ai.OnSelectEffectYn(removal, 0));
        const int raigekiBreak = 4178474;
        var discardTrap = new ClientCard(raigekiBreak, CardLocation.SpellZone, 0);
        ai.Executor.AddExecutor(ExecutorType.Activate, raigekiBreak, () => true);
        Assert.False(ai.OnSelectEffectYn(discardTrap, 0));
        Assert.Equal(0, ai.OnSelectChain([discardTrap], [0], [true]));
        Put(match, Target, 1, 0, Spell);
        Assert.True(ai.OnSelectEffectYn(discardTrap, 0));
        Assert.True(ai.OnSelectEffectYn(removal, 0));
        Hint(match, HintMsg.Target);
        Assert.Equal([1, 1], match.Ask([(byte)GameMessage.SelectCard, 0, 0, 1, 1, 2,
            .. Code(Source), 0, Spell, 5, Up, .. Code(Target), 1, Spell, 0, Up]));

        // 银河旋风从手牌只能破坏盖卡，从墓地则只能破坏表侧卡。不能仅凭对方有后场就发动。
        const int galaxy = 5133471;
        ai.Executor.AddExecutor(ExecutorType.Activate, galaxy, () => true);
        match.Feed([(byte)GameMessage.Move, .. Code(Source), 0, 0, 0, 0,
            0, Spell, 2, (byte)CardPosition.FaceDownDefence, .. Code(0)]);
        var cyclone = new ClientCard(galaxy, CardLocation.Hand, 0);
        var grave = new ClientCard(galaxy, CardLocation.Grave, 0);
        Assert.False(ai.OnSelectEffectYn(cyclone, 0));
        Assert.True(ai.OnSelectEffectYn(grave, 0));
        match.Feed([(byte)GameMessage.PosChange, .. Code(Target), 1, Spell, 0, Up, (byte)CardPosition.FaceDownDefence]);
        Assert.True(ai.OnSelectEffectYn(cyclone, 0));
        Assert.False(ai.OnSelectEffectYn(grave, 0));

        using var single = new WindBotTestMatch(null);
        Put(single, Source, 0, 0);
        single.Legacy.AI.Executor.AddExecutor(ExecutorType.Activate, darkHole, () => true);
        Assert.True(single.Legacy.AI.OnSelectEffectYn(wipe, 0));

        // 脚本可以识别队友卡并主动强化。即使脚本选错了破坏对象，最终仍由统一选卡逻辑保护。
        using var scripted = new WindBotTestMatch(null, tag: true, seat: 1, executor: "Partner.lua", script: """
            on_select_card(function(self, cards)
                if AI.IsTag and cards[1].IsTeammateCard then
                    return { cards[1] }
                end
                return { cards[0] }
            end)
            """);
        Put(scripted, Target, 0, 1);
        scripted.Feed(TagSwap(0));
        Put(scripted, Source, 0, 0);
        Assert.Equal(1, Select(scripted, CardLocation.MonsterZone, HintMsg.Equip, Source, Target));
        Assert.Equal(0, Select(scripted, CardLocation.MonsterZone, HintMsg.Destroy, Source, Target));
    }
}
