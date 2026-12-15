using WindBot;
using Match = YGOProSharp.Tests.TestSupport.WindBotTestMatch;

namespace YGOProSharp.Tests;

public sealed class WindBotPromptSkillTests
{
    private static byte[] Chain(bool forced = false) => [
        (byte)GameMessage.SelectChain, 0, 2, 0, 1, 0, 0, 0, 4, 0, 0, 0,
        0, forced ? (byte)1 : (byte)0, 0xe9, 3, 0, 0, 0, (byte)CardLocation.Hand, 0, 0, 123, 0, 0, 0,
        0, 0, 0xe9, 3, 0, 0, 0, (byte)CardLocation.Hand, 0, 0, 0xc8, 1, 0, 0
    ];

    private static byte[] Cards(byte min = 1, bool cancel = false) => [
        (byte)GameMessage.SelectCard, 0, cancel ? (byte)1 : (byte)0, min, 2, 2,
        0xea, 3, 0, 0, 0, (byte)CardLocation.Deck, 0, 0,
        0xe9, 3, 0, 0, 0, (byte)CardLocation.Deck, 1, 0
    ];

    [Fact]
    public void CancelAndFinishAreDistinctAndRequirePermission()
    {
        var kinds = new List<BotActionKind>();
        using var match = new Match(new WindBotPlayer((_, action) =>
        {
            kinds.Add(action.Kind);
            return action.Kind == BotActionKind.SelectCard ? null : 1;
        }));
        Assert.Equal(new byte[] { 1, 0 }, match.Ask(Cards()));
        Assert.DoesNotContain(BotActionKind.CancelSelection, kinds);
        Assert.Equal(-1, BinaryPrimitives.ReadInt32LittleEndian(match.Ask(Cards(cancel: true))));
        Assert.Equal(BotActionKind.CancelSelection, kinds[^1]);

        byte[] step = [(byte)GameMessage.SelectUnselect, 0, 1, 0, 1, 2, 1,
            0xe9, 3, 0, 0, 0, (byte)CardLocation.Hand, 0, 0,
            1, 0xea, 3, 0, 0, 0, (byte)CardLocation.Hand, 1, 0];
        Assert.Equal(-1, BinaryPrimitives.ReadInt32LittleEndian(match.Ask(step)));
        Assert.Equal(BotActionKind.FinishSelection, kinds[^1]);
        step[2] = 0;
        Assert.Equal(new byte[] { 1, 0 }, match.Ask(step));

        // 逐步选择只能回一张或 -1。没有已选卡也可以完成，普通允许零张则回 [0]。
        using var legacy = new Match(null);
        Assert.Equal([0], legacy.Ask(Cards(min: 0)));
        Assert.Equal([1, 0], legacy.Ask(step));
        Assert.Equal([1, 1], legacy.Ask([(byte)GameMessage.Retry]));
        Assert.True(legacy.Bot.IsConnected);
        step[2] = 1;
        Assert.Equal(-1, BinaryPrimitives.ReadInt32LittleEndian(legacy.Ask([.. step[..15], 0])));
        Assert.Equal([1, 0], legacy.Ask([(byte)GameMessage.Retry]));
        Assert.Equal([1, 0], legacy.Ask([(byte)GameMessage.SelectUnselect, 0, 0, 0, 1, 2, 0, .. step[15..]]));
        legacy.Feed([(byte)GameMessage.SelectUnselect, 0, 0, 0, 1, 2, 0, 0]);
        legacy.Feed([(byte)GameMessage.Retry]);
        Assert.Empty(legacy.Bot.DrainCtosPackets());
        VerifyStepHintLifetime(legacy);
    }

    private static void VerifyStepHintLifetime(Match match)
    {
        const int link = WindBot.Game.AI.HintMsg.LinkMaterial;
        match.Legacy.AI.SelectMaterials(1001, link);
        match.Feed([(byte)GameMessage.Hint, 3, 0, .. WindBotEffectFrames.Code(link)]);
        byte[] pick = [(byte)GameMessage.SelectUnselect, 0, 0, 0, 1, 2, .. Cards()[5..], 0];
        byte[] finish = [(byte)GameMessage.SelectUnselect, 0, 1, 0, 1, 2, 0, 1, .. Cards()[14..]];
        Assert.Equal([1, 1], match.Ask(pick));
        Assert.Equal(WindBotEffectFrames.Code(-1), match.Ask(finish));
        Assert.Equal([1, 0], match.Ask([(byte)GameMessage.Retry]));
        Assert.Equal([1, 1], match.Ask(pick));
        Assert.Equal(WindBotEffectFrames.Code(-1), match.Ask(finish));
        Assert.Equal([1, 0], match.Ask(Cards()));
    }

    [Fact]
    public void HiddenCardDataAndEffectDescriptionAreNotOfferedEvenWithKnownCodes()
    {
        var actions = new List<BotAction>();
        using var match = new Match(new WindBotPlayer((_, action) => { actions.Add(action); return null; }));
        byte[] chain = Chain();
        chain[18] = 1; // 第一项控制方
        match.Ask(chain);
        Assert.Null(actions[0].Description);
        Assert.Null(actions[0].CardCode);
        Assert.Null(actions[0].Attack);
        actions.Clear();
        match.Ask([(byte)GameMessage.SelectCard, 0, 0, 1, 1, 2,
            0xe9, 3, 0, 0, 1, (byte)CardLocation.Hand, 0, 0,
            0xea, 3, 0, 0, 1, (byte)CardLocation.MonsterZone, 0, (byte)CardPosition.FaceDownAttack]);
        Assert.All(actions, a =>
        {
            Assert.True(a.IsOpponent);
            Assert.Null(a.CardCode);
            Assert.Null(a.Attack);
        });

        // 即使旧对象还带有卡号，匿名候选也不能命中卡号预选或把新卡号写到对方的暗牌上。
        using var legacy = new Match(null);
        legacy.Feed([(byte)GameMessage.Draw, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0]);
        var hand = legacy.Legacy.Duel.Fields[1].Hand;
        hand[1].SetId(1002);
        legacy.Legacy.AI.SelectCard(1002);
        Assert.Equal([1, 0], legacy.Ask([(byte)GameMessage.SelectCard, 0, 0, 1, 1, 2,
            0xe9, 3, 0, 0, 1, (byte)CardLocation.Hand, 0, 0,
            0, 0, 0, 0, 1, (byte)CardLocation.Hand, 1, 0]));
        Assert.Equal(0, hand[0].Id);
        Assert.Equal(1002, hand[1].Id);

        // 临时排序可以看到牌堆候选，但后续决策不应获得牌堆顺序。
        Assert.Equal([0, 1], match.Ask([(byte)GameMessage.SortCard, 0, 2,
            0xe9, 3, 0, 0, 1, (byte)CardLocation.Deck, 0,
            0xea, 3, 0, 0, 1, (byte)CardLocation.Deck, 1]));
        Assert.All(match.Legacy.Duel.Fields[1].Deck, card => Assert.Equal(0, card.Id));
    }

    [Fact]
    public void TruncatedPromptsCannotEmitResponsesOrReuseCandidates()
    {
        using var match = new Match(new WindBotPlayer(BotSkills.ChainEffect(1001)));
        byte[] option = [(byte)GameMessage.SelectOption, 0, 1, 123, 0, 0, 0];
        byte[] position = [(byte)GameMessage.SelectPosition, 0, 0xe9, 3, 0, 0, 1];
        byte[] counters = [(byte)GameMessage.SelectCounter, 0, 1, 0, 1, 0, 1,
            0xe9, 3, 0, 0, 0, (byte)CardLocation.MonsterZone, 0, 2, 0];
        Assert.Equal([1, 0], match.Ask(counters));
        foreach (var packet in new[] { Chain(), Cards(), option, position, counters })
        {
            match.Legacy.AI.SelectMaterials(1002);
            match.Feed(packet[..^1]);
            Assert.False(match.Legacy.AI.HaveSelectedCards());
            match.Feed([(byte)GameMessage.Retry]);
            Assert.Empty(match.Bot.DrainCtosPackets());
        }
        Assert.Equal(0, match.Legacy.Chains + match.Legacy.Selections);

        // 必选三张却只给两个候选，不能返回不完整组合，也不能在重试时复用旧答案。
        match.Feed(Cards(min: 3));
        match.Feed([(byte)GameMessage.Retry]);
        Assert.Empty(match.Bot.DrainCtosPackets());
    }
}
