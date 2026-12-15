using WindBot;
using WindBot.Game;
using ClientCard = WindBot.Game.ClientCard;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotMaterialPromptTests
{
    private const int Boss = 1004;
    private static readonly YdkDeckData Deck = new("test", [Source, Other, Target, Source, Other], [Boss, 1005], [], []);

    private static void Hint(WindBotTestMatch match, int hint) =>
        match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(hint)]);

    private static WindBotPlayer Strategy(BotMaterialPlan materials) =>
        new WindBotPlayer().WithSummonPlans(new BotSummonPlan(Boss, 100, kind: BotActionKind.SpecialSummon,
            from: CardLocation.Extra, materials: materials));

    private static void ChooseBoss(WindBotTestMatch match)
    {
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
        var response = match.Ask([(byte)GameMessage.SelectIdleCmd, 0, 0, 1,
            .. Code(Boss), 0, (byte)CardLocation.Extra, 0, 0, 0, 0, 0, 0, 1, 0]);
        Assert.Equal((int)ClassicIdleCommand.SpecialSummon, BinaryPrimitives.ReadInt32LittleEndian(response));
    }

    private static byte[] SumPrompt() =>
        [(byte)GameMessage.SelectSum, 0, 0, .. Code(8), 1, 1, 1,
            .. Code(Source), 0, (byte)CardLocation.MonsterZone, 0, .. Code(2 | (4 << 16)), 3,
            .. Code(Other), 0, (byte)CardLocation.MonsterZone, 1, .. Code(6),
            .. Code(Target), 0, (byte)CardLocation.MonsterZone, 2, .. Code(3),
            .. Code(Target), 0, (byte)CardLocation.MonsterZone, 3, .. Code(1 | (4 << 16))];

    [Fact]
    public void SynchroCanSelectATunerThenFindAnExactCombinationAndRestoreWireIndices()
    {
        using var match = new WindBotTestMatch(Strategy(new(BotMaterialKind.Synchro, Source, Target, Other)), deck: Deck);
        ChooseBoss(match);
        Assert.Equal(1, Select(match, CardLocation.MonsterZone, HintMsg.SynchroMaterial, Other, Source));
        Hint(match, HintMsg.SynchroMaterial);
        Assert.Equal([2, 0, 2], match.Ask(SumPrompt()));
        Assert.Equal([2, 0, 0], match.Ask(SumPrompt()));
        VerifyExecutorIndices();
    }

    private sealed class ReorderingExecutor(GameAI ai) : DefaultExecutor(ai, ai.Duel)
    {
        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            var selected = cards[1];
            cards.RemoveAt(0);
            if (hint == HintMsg.Target)
                cards.Clear();
            return [selected];
        }

        public override IList<ClientCard> OnSelectSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
            int sum, int min, int max, int hint, bool exactEqual)
        {
            cards[0].SelectSeq = 2;
            return [cards[0]];
        }
    }

    private static void VerifyExecutorIndices()
    {
        using var match = new WindBotTestMatch(null, deck: Deck);
        var ai = match.Legacy.AI;
        using var original = ai.Executor as IDisposable;
        ai.Executor = new ReorderingExecutor(ai);
        const byte zone = (byte)CardLocation.MonsterZone;
        var card = new ClientCard(Other, CardLocation.MonsterZone, 1) { OpParam1 = 7, SelectSeq = 8 };
        ai.Duel.Fields[0].MonsterZone[1] = card;

        byte[] choose = [(byte)GameMessage.SelectCard, 0, 0, 1, 1, 2,
            .. Code(Source), 0, zone, 0, 1, .. Code(Other), 0, zone, 1, 1];
        Assert.Equal([1, 1], match.Ask(choose));
        Hint(match, HintMsg.Target);
        Assert.Equal([1, 1], match.Ask(choose));
        Assert.Equal([2, 0, 0], match.Ask(SumPrompt()));
        // 同址的两种解放权重不能相互覆盖。第一项一张就足够。
        Assert.Equal([1, 0], match.Ask([(byte)GameMessage.SelectTribute, 0, 0, 2, 1, 2,
            .. Code(Other), 0, zone, 1, 2, .. Code(Other), 0, zone, 1, 1]));
        Assert.Equal((7, 0, 8), (card.OpParam1, card.OpParam2, card.SelectSeq));

        // 换用同贡献候选时，保留必选占位，跳过不足值的条目。
        var duplicate = SumPrompt();
        Code(6).CopyTo(duplicate, duplicate.Length - 4);
        Assert.Equal([2, 0, 0], match.Ask(duplicate));
        Assert.Equal([2, 0, 2], match.Ask([(byte)GameMessage.Retry]));
        Assert.Equal([1, 0], match.Ask([(byte)GameMessage.SelectTribute, 0, 0, 2, 2, 3,
            .. Code(Other), 0, zone, 1, 2, .. Code(Source), 0, zone, 0, 1, .. Code(Other), 0, zone, 1, 2]));
        Assert.Equal([1, 2], match.Ask([(byte)GameMessage.Retry]));
        Assert.True(match.Bot.IsConnected);
    }

    [Fact]
    public void TruncatedSumDoesNotSubmitOrKeepThePlan()
    {
        using var match = new WindBotTestMatch(Strategy(new(BotMaterialKind.Synchro, Target)), deck: Deck);
        ChooseBoss(match);
        Hint(match, HintMsg.SynchroMaterial);
        match.Feed(SumPrompt()[..^1]);
        Assert.Empty(match.Bot.DrainCtosPackets());
        match.Feed([(byte)GameMessage.SelectSum, 0, 0, .. Code(0), 0, 1, 0, 0]);
        match.Feed([(byte)GameMessage.Retry]);
        Assert.Empty(match.Bot.DrainCtosPackets());
        Hint(match, HintMsg.SynchroMaterial);
        Assert.Equal([2, 0, 0], match.Ask(SumPrompt()));
    }
}
