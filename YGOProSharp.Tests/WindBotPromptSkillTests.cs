using WindBot;
using WindBot.Game.AI;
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
    public void ForcedChainPreservesOtherChoicesButDoesNotOfferPass()
    {
        var seen = new List<BotAction>();
        BotChainWindow? window = null;
        using var match = new Match(new WindBotPlayer((board, action) =>
        {
            window = board.Chain;
            seen.Add(action);
            return action.Kind == BotActionKind.PassChain ? 200 : null;
        }, BotSkills.ChainEffect(1001, 456)));
        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(match.Ask(Chain(true))));
        Assert.Equal(new BotChainWindow(5, false, 0, null), window);
        Assert.Equal(2, seen.Count);
        Assert.True(seen[0].IsForced);
        Assert.False(seen[1].IsForced);
        Assert.Equal(-1, BinaryPrimitives.ReadInt32LittleEndian(match.Ask(Chain())));
        Assert.True(window!.Value.CanPass);
        Assert.Equal(0, match.Legacy.Chains);
    }

    [Fact]
    public void DeckSearchExposesOnlyCandidatesAndRestoresProtocolIndices()
    {
        var seen = new List<int?>();
        using var match = new Match(new WindBotPlayer((_, action) =>
        {
            seen.Add(action.CardCode);
            return null;
        }, BotSkills.PreferCard(1001, HintMsg.AddToHand)));
        match.Feed([(byte)GameMessage.Hint, 3, 0, 0xfa, 1, 0, 0]);
        Assert.Equal(new byte[] { 1, 1 }, match.Ask(Cards()));
        Assert.Equal([1001, 1002], seen);
        Assert.All(match.Legacy.Duel.Fields[0].Deck, card => Assert.Equal(0, card.Id));
        Assert.Equal(0, match.Legacy.Selections);
        // 提示只消费一次。没有建议时按旧执行器的顺序选第一张。
        Assert.Equal(new byte[] { 1, 0 }, match.Ask(Cards()));
        Assert.Equal(1, match.Legacy.Selections);
    }

    [Fact]
    public void MultipleSelectionRequiresEnoughScoredCardsAndPreservesTies()
    {
        using var ranked = new Match(new WindBotPlayer((_, action) => action.CardCode.HasValue ? 100 : null));
        Assert.Equal(new byte[] { 2, 1, 0 }, ranked.Ask(Cards(2)));
        using var incomplete = new Match(new WindBotPlayer(BotSkills.PreferCard(1001, 0)));
        Assert.Equal(new byte[] { 2, 0, 1 }, incomplete.Ask(Cards(2)));
        Assert.Equal(1, incomplete.Legacy.Selections);
    }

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
    public void PreviewLeavesLegacyResponseAndQueuedSelectionUntouched()
    {
        var previews = new List<BotSuggestion>();
        using var original = new Match(null);
        using var preview = new Match(new WindBotPlayer(BotSkills.ChainEffect(1001, 456),
            BotSkills.PreferCard(1001, 0)), previews.Add);
        Assert.Equal(original.Ask(Chain()), preview.Ask(Chain()));
        Assert.Equal(1, preview.Legacy.Chains);
        Assert.Equal(456, Assert.Single(Assert.Single(previews).Actions).Description);
        Assert.Equal(original.Ask(Cards()), preview.Ask(Cards()));
        Assert.Equal(1, preview.Legacy.Selections);
        Assert.Equal(1001, Assert.Single(previews[1].Actions).CardCode);

        preview.Legacy.AI.SelectCard(1001);
        Assert.Equal(new byte[] { 1, 1 }, preview.Ask(Cards()));
        Assert.False(preview.Legacy.AI.HaveSelectedCards());
        Assert.Equal(2, previews.Count);
        Assert.Equal(2, preview.Legacy.Selections);
    }

    [Fact]
    public void FailedPreviewFallsBackOnceAndTagBypassesSkills()
    {
        int calls = 0;
        var player = new WindBotPlayer((_, _) => { calls++; return 1; });
        using var broken = new Match(player, _ => throw new InvalidOperationException("test"));
        Assert.Equal(-1, BinaryPrimitives.ReadInt32LittleEndian(broken.Ask(Chain())));
        Assert.Equal(1, broken.Legacy.Chains);
        int before = calls;
        Assert.True(before > 0);
        using var tag = new Match(player, tag: true);
        Assert.Equal(-1, BinaryPrimitives.ReadInt32LittleEndian(tag.Ask(Chain())));
        Assert.Equal(new byte[] { 1, 0 }, tag.Ask(Cards()));
        Assert.Equal(before, calls);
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
    public void LuaReceivesSelectionLimitsAndChainTiming()
    {
        using var script = new LuaBotSkill(NLuaRuntime.Instance, """
            function score_card(kind, code, hint, min, max, cancel)
                if kind == "SelectCard" and code == 1001 and min == 1 and max == 2 and not cancel then return 99 end
            end
            function score_chain(kind, code, desc, forced, timing, pass)
                if kind == "Chain" and desc == 456 and timing == 5 and not pass and not forced then return 90 end
            end
            """);
        using var match = new Match(new WindBotPlayer(script.Score));
        Assert.Equal(new byte[] { 1, 1 }, match.Ask(Cards()));
        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(match.Ask(Chain(true))));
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
