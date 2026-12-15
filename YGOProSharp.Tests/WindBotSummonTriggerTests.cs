using WindBot;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotSummonTriggerTests
{
    private static readonly YdkDeckData Deck = new("test", [Source, Other, Source, Target, Other], [], [], []);
    private static readonly BotEffectPlan Trigger = new(Source, CardLocation.MonsterZone, 456, 80,
        BotEffectStep.Search(Target));

    private static WindBotPlayer Strategy(bool generic = false, bool special = false) =>
        new WindBotPlayer((_, action) => action.Kind == BotActionKind.PassChain ? 1 : null)
            .WithSummonPlans(new BotSummonPlan(Source, 90, Trigger,
                special ? BotActionKind.SpecialSummon : BotActionKind.Summon) { AcceptGenericPrompt = generic });

    private static void Start(WindBotTestMatch match, bool special = false)
    {
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
        match.Feed([(byte)GameMessage.Draw, 0, 3, .. Code(Other), .. Code(Source), .. Code(Source)]);
        byte[] response = match.Ask([(byte)GameMessage.SelectIdleCmd, 0,
            .. (special ? new byte[] { 0, 2 } : new byte[] { 2 }),
            .. Code(Other), 0, (byte)CardLocation.Hand, 0, .. Code(Source), 0, (byte)CardLocation.Hand, 1,
            .. (special ? Array.Empty<byte>() : new byte[] { 0 }), 0, 0, 0, 0, 0, 1, 0]);
        var command = special ? ClassicIdleCommand.SpecialSummon : ClassicIdleCommand.Summon;
        Assert.Equal((1 << 16) | (int)command, BinaryPrimitives.ReadInt32LittleEndian(response));
    }

    private static void Place(WindBotTestMatch match, bool special = false, byte index = 1)
    {
        MoveFromHand(match, Source, index, CardLocation.MonsterZone, 2);
        match.Feed([(byte)(special ? GameMessage.SpSummoning : GameMessage.Summoning), .. Code(Source),
            0, (byte)CardLocation.MonsterZone, 2, (byte)CardPosition.FaceUpAttack]);
        match.Feed([(byte)(special ? GameMessage.SpSummoned : GameMessage.Summoned)]);
    }

    private static int Chain(WindBotTestMatch match) =>
        BinaryPrimitives.ReadInt32LittleEndian(match.Ask([(byte)GameMessage.SelectChain, 0, 3, 0, .. Code(0), .. Code(0),
            0, 0, .. Code(Source), 0, (byte)CardLocation.MonsterZone, 2, 1, .. Code(123),
            0, 0, .. Code(Source), 0, (byte)CardLocation.MonsterZone, 1, 1, .. Code(456),
            0, 0, .. Code(Source), 0, (byte)CardLocation.MonsterZone, 2, 1, .. Code(456)]));

    [Fact]
    public void TriggerBindsOnlyTheChosenMonsterAndOriginalEffectIndex() =>
        Assert.All(new[] { true, false }, CheckTrigger);

    private static void CheckTrigger(bool special)
    {
        using var match = new WindBotTestMatch(Strategy(special: special), deck: Deck);
        Start(match, special);
        Place(match, special);
        Assert.Equal(2, Chain(match));
        match.Feed([(byte)GameMessage.Chaining, .. Code(Source), 0, (byte)CardLocation.MonsterZone, 2, 1,
            0, (byte)CardLocation.MonsterZone, 2, .. Code(456), 1]);
        match.Feed([(byte)GameMessage.Chained, 1]);
        Activate(match, Other, side: 1, link: 2);
        match.Feed([(byte)GameMessage.ChainSolving, 2]);
        Assert.Equal(0, Search(match));
        match.Feed([(byte)GameMessage.ChainSolved, 2]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Search(match));
        Assert.Equal(0, Search(match));
    }

    [Fact]
    public void AnotherCopyMovingFromTheHandCannotCompleteThePlan()
    {
        using var match = new WindBotTestMatch(Strategy(true), deck: Deck);
        Start(match);
        Place(match, index: 2);
        Assert.Equal(-1, Chain(match));
    }
}
