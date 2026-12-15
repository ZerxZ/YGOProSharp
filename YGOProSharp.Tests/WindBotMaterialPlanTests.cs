using WindBot;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotMaterialPlanTests
{
    private static BotAction Card(int code, CardLocation from = CardLocation.MonsterZone) =>
        new(BotActionKind.SelectCard, code) { IsOpponent = false, Location = from };

    [Fact]
    public void BatchSelectionHonorsOrderQuantityDistinctnessAndOwnership()
    {
        var plan = new BotMaterialPlan(BotMaterialKind.Xyz, Other, Target)
            { PreferredCount = 3, DistinctCodes = true };
        var prompt = new BotCardSelection(HintMsg.XyzMaterial, 2, 4);
        BotAction[] cards = [Card(Target), Card(Other) with { IsOpponent = true },
            Card(Other, CardLocation.Extra), Card(Other), Card(Target), Card(Source)];
        Assert.Equal([3, 0], plan.Pick(prompt, cards)!.Value);
        Assert.Null(plan.Pick(prompt with { Min = 3 }, cards));
        Assert.Null(plan.Pick(prompt with { Hint = HintMsg.LinkMaterial }, cards));
        var copies = new BotMaterialPlan(BotMaterialKind.Xyz, Target, Other);
        Assert.Equal([0, 4], copies.Pick(prompt, cards)!.Value);
    }

    [Fact]
    public void StepwiseSelectionUsesCurrentGroupAndOnlyFinishesWhenAllowed()
    {
        var plan = new BotMaterialPlan(BotMaterialKind.Link, Target, Other)
            { PreferredCount = 2, DistinctCodes = true };
        var prompt = new BotCardSelection(HintMsg.LinkMaterial, 1, 3, Stepwise: true, CanFinish: true, SelectedCount: 1);
        Assert.Equal([1], plan.Pick(prompt, [Card(Target), Card(Other)], [Card(Target)])!.Value);
        Assert.Empty(plan.Pick(prompt, [Card(Source)], [Card(Target)])!.Value);
        Assert.Null(plan.Pick(prompt with { CanFinish = false }, [Card(Source)], [Card(Target)]));
        Assert.Null(plan.Pick(prompt, [Card(Other)], [Card(Source)]));
        Assert.Null(plan.Pick(prompt, [Card(Other)]));
    }

    [Fact]
    public void ExactSumPreservesPriorityAcrossBothValuesAndDoesNotChargeMandatoryCount()
    {
        var plan = new BotMaterialPlan(BotMaterialKind.Synchro, Other, Target, Source)
            { DistinctCodes = true };
        BotSumMaterial[] mandatory = [new(Card(1004), 2, 4)];
        BotSumMaterial[] cards = [new(Card(Source), 7), new(Card(Target), 2), new(Card(Other), 1, 4),
            new(Card(Other), 3), new(Card(Source) with { IsOpponent = true }, 4)];
        Assert.Equal([2, 1], plan.PickSum(8, 2, 2, mandatory, cards)!.Value);
        Assert.Equal([3, 1], plan.PickSum(9, 2, 2, mandatory, cards)!.Value);
        Assert.Null(plan.PickSum(30, 2, 2, mandatory, cards));
        Assert.Empty(plan.PickSum(4, 0, 2, mandatory, cards)!.Value);
        Assert.Null(plan.PickSum(4, 2, 2, [new(Card(Other), 1)], cards));
    }

    [Fact]
    public void ExactSumAgreesWithExhaustiveSmallPools()
    {
        var random = new Random(582);
        for (int trial = 0; trial < 100; trial++)
        {
            int target = random.Next(3, 18);
            int preferred = random.Next(1, 5);
            var priorities = Enumerable.Range(1001, 6).ToArray();
            var plan = new BotMaterialPlan(BotMaterialKind.Synchro, priorities) { PreferredCount = preferred };
            var pool = priorities.Select(id => new BotSumMaterial(Card(id), random.Next(1, 6), random.Next(0, 6))).ToArray();
            int[]? best = null;
            int distance = int.MaxValue;
            // 枚举所有子集和贡献值，不依赖被测求解器。
            for (int mask = 1; mask < 64; mask++)
            {
                int[] selected = Enumerable.Range(0, 6).Where(i => (mask & (1 << i)) != 0).ToArray();
                if (selected.Length > 4)
                    continue;
                HashSet<int> sums = [0];
                foreach (int i in selected)
                    sums = [.. sums.SelectMany(n => new[] { pool[i].Value, pool[i].Alternate }
                        .Where(v => v > 0).Select(v => n + v))];
                if (!sums.Contains(target))
                    continue;
                int delta = Math.Abs(selected.Length - preferred);
                if (best == null || delta < distance || delta == distance && (selected.Length < best.Length
                    || selected.Length == best.Length && selected.AsSpan().SequenceCompareTo(best) < 0))
                {
                    best = selected;
                    distance = delta;
                }
            }
            Assert.Equal(best, plan.PickSum(target, 1, 4, [], pool)?.ToArray());
        }
    }

    [Fact]
    public void InvalidBindingsAreRejected()
    {
        var link = new BotMaterialPlan(BotMaterialKind.Link, Source);
        var pendulum = new BotMaterialPlan(BotMaterialKind.Pendulum, Source);
        Assert.Throws<ArgumentException>(() => new BotSummonPlan(Source, 1, materials: link));
        Assert.Throws<ArgumentException>(() => new BotSummonPlan(Source, 1, kind: BotActionKind.SpecialSummon,
            from: CardLocation.Extra, materials: pendulum));
        Assert.Throws<ArgumentException>(() => BotEffectStep.Fusion(link));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new BotMaterialPlan(BotMaterialKind.Link, Source) { PreferredCount = 64 });
        var fusion = BotEffectStep.Fusion(new(BotMaterialKind.Fusion, Source));
        Assert.Throws<InvalidOperationException>(() => fusion.Take(2));
        Assert.Throws<InvalidOperationException>(() =>
            new BotEffectPlan(Other, CardLocation.Hand, 123, 80, fusion).ThenSummon(new BotSummonPlan(Source, 1)));
    }
}
