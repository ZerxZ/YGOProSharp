using WindBot;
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
    }

    [Fact]
    public void TruncatedSumDoesNotSubmitOrKeepThePlan()
    {
        using var match = new WindBotTestMatch(Strategy(new(BotMaterialKind.Synchro, Target)), deck: Deck);
        ChooseBoss(match);
        Hint(match, HintMsg.SynchroMaterial);
        match.Feed(SumPrompt()[..^1]);
        Assert.Empty(match.Bot.DrainCtosPackets());
        Hint(match, HintMsg.SynchroMaterial);
        Assert.Equal([2, 0, 0], match.Ask(SumPrompt()));
    }
}
