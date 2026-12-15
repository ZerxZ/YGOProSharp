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
    }

    [Fact]
    public void TruncatedPromptsCannotEmitResponsesOrReuseCandidates()
    {
        using var match = new Match(new WindBotPlayer(BotSkills.ChainEffect(1001)));
        byte[] option = [(byte)GameMessage.SelectOption, 0, 1, 123, 0, 0, 0];
        byte[] position = [(byte)GameMessage.SelectPosition, 0, 0xe9, 3, 0, 0, 1];
        foreach (var packet in new[] { Chain(), Cards(), option, position })
        {
            match.Feed(packet[..^1]);
            match.Feed([(byte)GameMessage.Retry]);
            Assert.Empty(match.Bot.DrainCtosPackets());
        }
        Assert.Equal(0, match.Legacy.Chains + match.Legacy.Selections);
    }
}
