using WindBot;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotSummonTriggerTests
{
    private static readonly YdkDeckData Deck = new("test", [Source, Other, Source, Target, Other], [], [], []);
    private static readonly BotEffectPlan Trigger = new(Source, CardLocation.MonsterZone, 456, 80,
        BotEffectStep.Search(Target));

    private static WindBotPlayer Strategy(bool generic = false, bool special = false, int pass = 1) =>
        new WindBotPlayer((_, action) => action.Kind == BotActionKind.PassChain ? pass : null)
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

    private static void Place(WindBotTestMatch match, bool special = false, byte index = 1, bool confirm = true)
    {
        MoveFromHand(match, Source, index, CardLocation.MonsterZone, 2);
        match.Feed([(byte)(special ? GameMessage.SpSummoning : GameMessage.Summoning), .. Code(Source),
            0, (byte)CardLocation.MonsterZone, 2, (byte)CardPosition.FaceUpAttack]);
        if (confirm)
            match.Feed([(byte)(special ? GameMessage.SpSummoned : GameMessage.Summoned)]);
    }

    private static int AskTrigger(WindBotTestMatch match, int description = 221) =>
        BinaryPrimitives.ReadInt32LittleEndian(match.Ask([(byte)GameMessage.SelectEffectYn, 0, .. Code(Source),
            0, (byte)CardLocation.MonsterZone, 2, (byte)CardPosition.FaceUpAttack, .. Code(description)]));

    private static int Chain(WindBotTestMatch match) =>
        BinaryPrimitives.ReadInt32LittleEndian(match.Ask([(byte)GameMessage.SelectChain, 0, 3, 0, .. Code(0), .. Code(0),
            0, 0, .. Code(Source), 0, (byte)CardLocation.MonsterZone, 2, 1, .. Code(123),
            0, 0, .. Code(Source), 0, (byte)CardLocation.MonsterZone, 1, 1, .. Code(456),
            0, 0, .. Code(Source), 0, (byte)CardLocation.MonsterZone, 2, 1, .. Code(456)]));

    private static void ActivateTrigger(WindBotTestMatch match, byte slot = 2, int desc = 456, byte link = 1) =>
        match.Feed([(byte)GameMessage.Chaining, .. Code(Source), 0, (byte)CardLocation.MonsterZone, slot, 1,
            0, (byte)CardLocation.MonsterZone, slot, .. Code(desc), link]);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TriggerBindsOnlyTheChosenMonsterAndOriginalEffectIndex(bool special)
    {
        using var match = new WindBotTestMatch(Strategy(special: special), deck: Deck);
        Start(match, special);
        Place(match, special);
        Assert.Equal(2, Chain(match));
        ActivateTrigger(match);
        match.Feed([(byte)GameMessage.Chained, 1]);
        Activate(match, Other, side: 1, link: 2);
        match.Feed([(byte)GameMessage.ChainSolving, 2]);
        Assert.Equal(0, Search(match));
        match.Feed([(byte)GameMessage.ChainSolved, 2]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Search(match));
        Assert.Equal(0, Search(match));
    }

    [Theory]
    [InlineData(221, false, 0)]
    [InlineData(221, true, 1)]
    [InlineData(456, false, 1)]
    [InlineData(123, true, 0)]
    public void GenericEffectQuestionIsOptInAndSingleUse(int description, bool generic, int expected)
    {
        using var match = new WindBotTestMatch(Strategy(generic), deck: Deck);
        Start(match);
        Place(match);
        Assert.Equal(expected, AskTrigger(match, description));
        Assert.Equal(0, AskTrigger(match, description));
    }

    [Theory]
    [InlineData(2, 123, false)]
    [InlineData(1, 456, false)]
    [InlineData(2, 456, true)]
    public void GenericConsentDoesNotReplaceConfirmationOrResolution(byte slot, int desc, bool disabled)
    {
        using var match = new WindBotTestMatch(Strategy(true), deck: Deck);
        Start(match);
        Place(match);
        Assert.Equal(1, AskTrigger(match));
        ActivateTrigger(match, slot, desc);
        if (disabled)
            match.Feed([(byte)GameMessage.ChainDisabled, 1]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(match));
    }

    [Theory]
    [InlineData(GameMessage.Summoned)]
    [InlineData(GameMessage.SpSummoned)]
    [InlineData(GameMessage.NewPhase)]
    [InlineData(GameMessage.Retry)]
    [InlineData(GameMessage.Move)]
    [InlineData(GameMessage.ChainEnd)]
    public void InterruptionOrMissingConfirmationCannotArmTheTrigger(GameMessage message)
    {
        using var match = new WindBotTestMatch(Strategy(true), deck: Deck);
        Start(match);
        Place(match, confirm: message is not (GameMessage.Summoned or GameMessage.SpSummoned));
        switch (message)
        {
            case GameMessage.Summoned: // 召唤成功前询问
                break;
            case GameMessage.NewPhase:
                match.Feed([(byte)message, .. Code((int)DuelPhase.Main2)[..2]]);
                break;
            case GameMessage.Retry:
                match.Feed([(byte)message]);
                Assert.Empty(match.Bot.DrainCtosPackets());
                break;
            case GameMessage.Move: // 离场后另一张同名卡进入相同格位
                match.Feed([(byte)message, .. Code(Source), 0, (byte)CardLocation.MonsterZone, 2, 1,
                    0, (byte)CardLocation.Grave, 0, 1, .. Code(0)]);
                MoveFromHand(match, Source, 1, CardLocation.MonsterZone, 2);
                break;
            default:
                match.Feed([(byte)message]);
                break;
        }
        Assert.Equal(0, AskTrigger(match));
        Assert.Equal(-1, Chain(match));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void RepeatedSummonProceduresKeepOriginalIndicesAfterMissingCard(bool special, bool planned)
    {
        using var match = new WindBotTestMatch(planned ? Strategy(special: special) : null, deck: Deck);
        Open(match);
        byte[] response = match.Ask([(byte)GameMessage.SelectIdleCmd, 0,
            .. (special ? new byte[] { 0, 3 } : new byte[] { 3 }),
            .. Code(Other), 0, (byte)CardLocation.Hand, 9,
            .. Code(Source), 0, (byte)CardLocation.Hand, 0,
            .. Code(Source), 0, (byte)CardLocation.Hand, 0,
            .. (special ? Array.Empty<byte>() : new byte[] { 0 }), 0, 0, 0, 0, 0, 0, 0]);
        var command = special ? ClassicIdleCommand.SpecialSummon : ClassicIdleCommand.Summon;
        Assert.Equal((1 << 16) | (int)command, BinaryPrimitives.ReadInt32LittleEndian(response));
    }

    [Fact]
    public void AnotherCopyMovingFromTheHandCannotCompleteThePlan()
    {
        using var match = new WindBotTestMatch(Strategy(true), deck: Deck);
        Start(match);
        Place(match, index: 2);
        Assert.Equal(-1, Chain(match));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnotherForcedLinkCanPrecedeTheTriggerButResolutionClosesTheWindow(bool resolving)
    {
        using var match = new WindBotTestMatch(Strategy(), deck: Deck);
        Start(match);
        Place(match);
        Activate(match, Other, side: 1, link: 1);
        match.Feed([(byte)GameMessage.Chained, 1]);
        if (resolving)
            match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(resolving ? -1 : 2, Chain(match));
        if (!resolving)
        {
            ActivateTrigger(match, link: 2);
            match.Feed([(byte)GameMessage.ChainSolving, 2]);
            Assert.Equal(1, Search(match));
        }
    }

    [Fact]
    public void PassingOutscoresTriggerAndNoAutomaticPlanIsLeftBehind()
    {
        using var match = new WindBotTestMatch(Strategy(pass: 100), deck: Deck);
        Start(match);
        Place(match);
        Assert.Equal(-1, Chain(match));
        ActivateTrigger(match);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(0, Search(match));
    }

    [Fact]
    public void PreviewShowsTheSummonWithoutArmingItsTrigger()
    {
        var previews = new List<BotSuggestion>();
        using var match = new WindBotTestMatch(Strategy(true), previews.Add, deck: Deck);
        Open(match);
        match.Ask([(byte)GameMessage.SelectIdleCmd, 0, 1, .. Code(Source), 0, (byte)CardLocation.Hand,
            0, 0, 0, 0, 0, 0, 0, 1, 0]);
        Assert.Same(Trigger, Assert.Single(previews).Summon.Trigger);
        Place(match, index: 0);
        Assert.Equal(0, AskTrigger(match));
        Assert.Single(previews);
    }
}
