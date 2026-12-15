using WindBot;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotMaterialPromptTests
{
    private const int Boss = 1004;
    private static readonly YdkDeckData Deck = new("test", [Source, Other, Target, Source, Other], [Boss, 1005], [], []);

    private static byte[] Card(int code, byte slot, CardLocation zone = CardLocation.MonsterZone) =>
        [.. Code(code), 0, (byte)zone, slot, (byte)CardPosition.FaceUpAttack];

    private static void Hint(WindBotTestMatch match, int hint) =>
        match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(hint)]);

    private static WindBotPlayer Strategy(BotMaterialPlan materials) =>
        new WindBotPlayer().WithSummonPlans(new BotSummonPlan(Boss, 100, kind: BotActionKind.SpecialSummon,
            from: CardLocation.Extra, materials: materials));

    private static int ChooseBoss(WindBotTestMatch match)
    {
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
        return BinaryPrimitives.ReadInt32LittleEndian(match.Ask([(byte)GameMessage.SelectIdleCmd, 0, 0, 1,
            .. Code(Boss), 0, (byte)CardLocation.Extra, 0, 0, 0, 0, 0, 0, 1, 0]));
    }

    private static byte[] Batch(WindBotTestMatch match, int hint)
    {
        Hint(match, hint);
        return match.Ask([(byte)GameMessage.SelectCard, 0, 0, 2, 2, 3,
            .. Card(Other, 0), .. Card(Source, 1), .. Card(Target, 2)]);
    }

    [Theory]
    [InlineData(BotMaterialKind.Fusion, HintMsg.FusionMaterial)]
    [InlineData(BotMaterialKind.Xyz, HintMsg.XyzMaterial)]
    [InlineData(BotMaterialKind.Link, HintMsg.LinkMaterial)]
    [InlineData(BotMaterialKind.Synchro, HintMsg.SynchroMaterial)]
    public void ProcedureUsesTheRankedCardsOnlyBeforeSummonAnnouncement(BotMaterialKind kind, int hint)
    {
        using var match = new WindBotTestMatch(Strategy(new(kind, Target, Source)), deck: Deck);
        Assert.Equal((int)ClassicIdleCommand.SpecialSummon, ChooseBoss(match));
        Assert.Equal([2, 2, 1], Batch(match, hint));
        Assert.Equal(0, match.Legacy.Selections);
        match.Feed([(byte)GameMessage.SpSummoning, .. Card(Boss, 3)]);
        Assert.Equal([2, 0, 1], Batch(match, hint));
        Assert.Equal(1, match.Legacy.Selections);
    }

    [Fact]
    public void LinkUsesEachNewLegalGroupAndFinishesWithoutUndo()
    {
        var plan = new BotMaterialPlan(BotMaterialKind.Link, Target, Source)
            { PreferredCount = 2, DistinctCodes = true };
        using var match = new WindBotTestMatch(Strategy(plan), deck: Deck);
        ChooseBoss(match);
        Hint(match, HintMsg.LinkMaterial);
        Assert.Equal([1, 1], match.Ask([(byte)GameMessage.SelectUnselect, 0, 0, 1, 1, 3, 2,
            .. Card(Other, 0), .. Card(Target, 1), 0]));
        Assert.Equal([1, 1], match.Ask([(byte)GameMessage.SelectUnselect, 0, 1, 1, 1, 3, 2,
            .. Card(Target, 2), .. Card(Source, 3), 1, .. Card(Target, 1)]));
        var finish = match.Ask([(byte)GameMessage.SelectUnselect, 0, 1, 1, 1, 3, 1,
            .. Card(Other, 0), 2, .. Card(Source, 3), .. Card(Target, 1)]);
        Assert.Equal(-1, BinaryPrimitives.ReadInt32LittleEndian(finish));
        Assert.Equal(0, match.Legacy.Selections);
        Assert.Equal([2, 0, 1], Batch(match, HintMsg.LinkMaterial));
    }

    [Fact]
    public void PendulumUsesScaleActionAndChoosesFromHandAndExtraOnly()
    {
        var materials = new BotMaterialPlan(BotMaterialKind.Pendulum, Boss, Target, Other);
        var plan = new BotSummonPlan(Source, 100, kind: BotActionKind.SpecialSummon,
            from: CardLocation.SpellZone, materials: materials);
        using var match = new WindBotTestMatch(new WindBotPlayer().WithSummonPlans(plan), deck: Deck);
        Open(match, Source, Other, Target);
        MoveFromHand(match, Source, 0, CardLocation.SpellZone, 0);
        var select = match.Ask([(byte)GameMessage.SelectIdleCmd, 0, 0, 1,
            .. Code(Source), 0, (byte)CardLocation.SpellZone, 0, 0, 0, 0, 0, 0, 1, 0]);
        Assert.Equal((int)ClassicIdleCommand.SpecialSummon, BinaryPrimitives.ReadInt32LittleEndian(select));
        Hint(match, HintMsg.SpSummon);
        var result = match.Ask([(byte)GameMessage.SelectCard, 0, 0, 1, 3, 4,
            .. Card(Other, 0, CardLocation.Hand), .. Card(Boss, 3),
            .. Card(Target, 1, CardLocation.Hand), .. Card(Boss, 0, CardLocation.Extra)]);
        Assert.Equal([3, 3, 2, 0], result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FusionSpellWaitsForItsOwnResolutionAndOptionalBossPrompt(bool chooseBoss)
    {
        var materials = new BotMaterialPlan(BotMaterialKind.Fusion, Target, Source);
        var step = chooseBoss ? BotEffectStep.Fusion(materials, Boss) : BotEffectStep.Fusion(materials);
        var plan = new BotEffectPlan(Source, CardLocation.Hand, 123, 80, step);
        using var match = new WindBotTestMatch(new WindBotPlayer().WithEffectPlans(plan), deck: Deck);
        Assert.Equal((int)ClassicIdleCommand.Activate, Open(match));
        MoveFromHand(match, Source, 0, CardLocation.SpellZone, 0);
        Activate(match, trigger: CardLocation.SpellZone);
        match.Feed([(byte)GameMessage.Chained, 1]);
        Activate(match, Other, side: 1, link: 2);
        match.Feed([(byte)GameMessage.ChainSolving, 2]);
        Assert.Equal([2, 0, 1], Batch(match, HintMsg.FusionMaterial));
        match.Feed([(byte)GameMessage.ChainSolved, 2]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        if (chooseBoss)
            Assert.Equal(1, Select(match, CardLocation.Extra, HintMsg.SpSummon, 1005, Boss));
        Assert.Equal([2, 2, 1], Batch(match, HintMsg.FusionMaterial));
        match.Feed([(byte)GameMessage.ChainSolved, 1]);
        Assert.Equal([2, 0, 1], Batch(match, HintMsg.FusionMaterial));
    }

    [Theory]
    [InlineData("retry")]
    [InlineData("wrong hint")]
    [InlineData("preselected")]
    [InlineData("preview")]
    [InlineData("new phase")]
    public void OldSelectionsAndInterruptedPlansNeverReuseMaterials(string reason)
    {
        var strategy = Strategy(new(BotMaterialKind.Xyz, Target, Source));
        var previews = new List<BotSuggestion>();
        using var match = new WindBotTestMatch(strategy, reason == "preview" ? previews.Add : null, deck: Deck);
        ChooseBoss(match);
        switch (reason)
        {
            case "retry": match.Ask([(byte)GameMessage.Retry]); break;
            case "wrong hint": Assert.Equal([2, 0, 1], Batch(match, HintMsg.FusionMaterial)); break;
            case "preselected":
                match.Legacy.AI.SelectCard(Other);
                Batch(match, HintMsg.XyzMaterial);
                break;
            case "preview": Assert.NotNull(Assert.Single(previews).Summon.Materials); break;
            case "new phase": match.Feed([(byte)GameMessage.NewPhase, 0, 1]); break;
        }
        Assert.Equal([2, 0, 1], Batch(match, HintMsg.XyzMaterial));
    }

    [Fact]
    public void TributeLimitsCardCountButAllowsWeightAboveTheMinimum()
    {
        using var match = new WindBotTestMatch(null, deck: Deck);
        var answer = match.Ask([(byte)GameMessage.SelectTribute, 0, 0, 2, 2, 2,
            .. Code(Other), 0, (byte)CardLocation.MonsterZone, 0, 1,
            .. Code(Source), 0, (byte)CardLocation.MonsterZone, 1, 3]);
        Assert.Equal([1, 1], answer);
    }

    [Fact]
    public void RepeatedSumLocationKeepsItsOriginalIndicesAndValues()
    {
        using var match = new WindBotTestMatch(null, deck: Deck);
        Open(match, Source, Other, Target);
        var answer = match.Ask([(byte)GameMessage.SelectSum, 0, 0, .. Code(7), 2, 2, 0, 2,
            .. Code(Source), 0, (byte)CardLocation.Hand, 0, .. Code(3),
            .. Code(Source), 0, (byte)CardLocation.Hand, 0, .. Code(4)]);
        Assert.Equal([2, 0, 1], answer);
    }

    [Fact]
    public void GreaterSumBacktracksBeforeExceedingResponseCapacity()
    {
        using var match = new WindBotTestMatch(null, deck: Deck);
        var packet = new List<byte> { (byte)GameMessage.SelectSum, 1, 0 };
        packet.AddRange(Code(64));
        packet.AddRange([0, 0, 0, 65]);
        for (byte i = 0; i < 65; i++)
            packet.AddRange([.. Code(Source), 0, (byte)CardLocation.Deck, i, .. Code(i == 64 ? 2 : 1)]);
        var answer = match.Ask([.. packet]);
        Assert.Equal(64, answer.Length);
        Assert.Equal(63, answer[0]);
        Assert.Equal(64, answer[^1]);
        Assert.Equal(63, answer.Skip(1).Distinct().Count());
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
