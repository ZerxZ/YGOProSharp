using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed partial class WindBotFieldTests
{
    private static void VerifyDestructionTargets()
    {
        foreach (byte side in new byte[] { 0, 1 })
        {
            byte enemy = (byte)(1 - side);
            using var match = new WindBotTestMatch(null, tag: true, seat: (byte)(side == 0 ? 1 : 2));
            if (side == 1)
                match.Feed([(byte)GameMessage.Start, side, 5, .. Code(8000), .. Code(8000), 2, 0, 0, 0, 2, 0, 0, 0]);
            Put(match, Source, side, 0, Spell);
            match.Feed(TagSwap(side));
            Put(match, Target, side, 1);
            Put(match, Target, enemy, 0);
            Put(match, Other, enemy, 1, Spell);
            var me = match.Legacy.Duel.Fields[0];
            var opponent = match.Legacy.Duel.Fields[1];
            byte[] friendly = [.. Code(Source), side, Spell, 0, Up, .. Code(Target), side, Monster, 1, Up];
            byte[] opposing = [.. Code(Target), enemy, Monster, 0, Up, .. Code(Other), enemy, Spell, 1, Up,
                .. Code(0), enemy, Spell, 2, (byte)CardPosition.FaceDownDefence];
            byte[] Pick(byte min, byte max, int take, byte cancel = 0)
            {
                Hint(match, HintMsg.Destroy, side);
                return match.Ask([(byte)GameMessage.SelectCard, side, cancel, min, max, (byte)(2 + take),
                    .. friendly, .. opposing[..(take * 8)]]);
            }

            // 同名怪兽、表侧魔法、未知盖卡都按控制方处理，预选不能让己方卡排在前面。
            match.Legacy.AI.SelectCard(me.MonsterZone[1]);
            Assert.Equal([1, 2], Pick(1, 1, 3));
            Assert.Equal([1, 3], match.Ask([(byte)GameMessage.Retry]));
            Assert.Equal([1, 4], match.Ask([(byte)GameMessage.Retry]));
            match.Legacy.AI.SelectCard(opponent.SpellZone[1]);
            Assert.Equal([1, 3], Pick(1, 1, 3));
            Assert.Equal([1, 2], Pick(0, 1, 1));
            Assert.Equal([0], Pick(0, 1, 0));
            Assert.Equal([2, 2, 3], Pick(2, 3, 3));
            Assert.Equal([3, 2, 3, 1], Pick(3, 3, 2));
            Assert.Equal([3, 2, 3, 0], match.Ask([(byte)GameMessage.Retry]));
            Assert.Equal([1, 1], Pick(1, 1, 0));
            Assert.Equal(Code(-1), Pick(1, 2, 0, cancel: 1));
            Assert.Equal(Code(-1), Pick(2, 2, 1, cancel: 1));
            match.Legacy.AI.SelectCard(new[] { me.MonsterZone[1], me.SpellZone[0] });
            Assert.Equal([1, 2], Pick(1, 2, 1));

            Hint(match, HintMsg.Destroy, side);
            Assert.Equal([1, 2], match.Ask([(byte)GameMessage.SelectUnselect, side, 0, 0, 1, 3, 3,
                .. friendly, .. opposing[..8], 0]));
            Assert.Equal(Code(-1), match.Ask([(byte)GameMessage.SelectUnselect, side, 1, 0, 1, 3, 2,
                .. friendly, 1, .. opposing[..8]]));
            Hint(match, HintMsg.Destroy, side);
            Assert.Equal([1, 1], match.Ask([(byte)GameMessage.SelectCard, side, 0, 1, 1, 2,
                .. friendly[8..], .. opposing[16..]]));
            Assert.Null(opponent.SpellZone[2]);
        }
    }

    private static void VerifySafeWipes()
    {
        const int dark = 53129443, raigeki = 12580477, heavy = 19613556, duster = 18144506;
        foreach (bool tag in new[] { false, true })
        {
            using var match = new WindBotTestMatch(null, tag: tag, seat: 0);
            var ai = match.Legacy.AI;
            foreach (int id in new[] { dark, raigeki, heavy, duster })
                ai.Executor.AddExecutor(ExecutorType.Activate, id, () => true);

            Put(match, Source, 0, 0);
            Put(match, Target, 1, 0);
            Put(match, Source, 0, 0, Spell);
            Put(match, Target, 1, 0, Spell);
            MainPhaseAction Pick(int first, int second)
            {
                var menu = new MainPhase { CanEndPhase = true };
                foreach (var id in new[] { first, second })
                {
                    menu.ActivableCards.Add(new WindBot.Game.ClientCard(id, CardLocation.Hand, menu.ActivableCards.Count));
                    menu.ActivableDescs.Add(0);
                }
                return ai.OnSelectIdleCmd(menu);
            }

            Assert.Equal(1, Pick(dark, raigeki).Index);
            Assert.Equal(1, Pick(heavy, duster).Index);
            if (tag)
            {
                Assert.Equal(MainPhaseAction.MainAction.ToEndPhase, Pick(dark, Other).Action);
                Assert.Equal(MainPhaseAction.MainAction.ToEndPhase, Pick(heavy, Other).Action);
            }
            // 不会误伤时恢复卡组原本的顺序。
            match.Feed([(byte)GameMessage.Move, .. Code(Source), 0, Monster, 0, Up, 0, (byte)CardLocation.Grave, 0, Up, .. Code(0)]);
            Assert.Equal(0, Pick(dark, raigeki).Index);
        }
    }

    private static void VerifyDestructionOverrides()
    {
        // 1v1、本地战术和 Lua 也要遵守破坏对象优先级，普通支援仍沿用原选择。
        using var regular = new WindBotTestMatch(null);
        using var skill = new WindBotTestMatch(new WindBotPlayer((_, action) =>
            action.Kind == BotActionKind.SelectCard ? (action.IsOpponent == true ? 1 : 90) : null));
        using var lua = new WindBotTestMatch(null, executor: "Friendly.lua", script: """
            on_select_card(function(self, cards) return { cards[0] } end)
            """);
        foreach (var match in new[] { regular, skill, lua })
        {
            Put(match, Source, 0, 0, Spell);
            Put(match, Target, 1, 0);
            byte[] prompt = [(byte)GameMessage.SelectCard, 0, 0, 1, 1, 2,
                .. Code(Source), 0, Spell, 0, Up, .. Code(Target), 1, Monster, 0, Up];
            Hint(match, HintMsg.Destroy);
            Assert.Equal([1, 1], match.Ask(prompt));
            Hint(match, HintMsg.Equip);
            Assert.Equal([1, 0], match.Ask(prompt));
            Hint(match, HintMsg.Destroy);
            Assert.Equal([1, 0], match.Ask([(byte)GameMessage.SelectCard, 0, 0, 1, 1, 1, .. prompt[6..14]]));
        }
    }
}
