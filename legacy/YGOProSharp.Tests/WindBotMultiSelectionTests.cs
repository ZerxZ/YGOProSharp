using WindBot;
using WindBot.Game.AI;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotMultiSelectionTests
{
    private const int Cost = 1004;
    private static readonly BotObservation Board = new(1, DuelPhase.Main1, 8000, 8000,
        [Source], 5, [], []) { IsMyTurn = true };
    private static readonly BotAction ActivateSpell = new(BotActionKind.Activate, Source, Description: 123)
        { Location = CardLocation.Hand, IsOpponent = false };

    private static BotAction Card(int code, CardLocation location) =>
        new(BotActionKind.SelectCard, code) { Location = location, IsOpponent = false };

    private static WindBotPlayer Plan(params BotEffectStep[] steps) =>
        new WindBotPlayer().WithEffectPlans(new BotEffectPlan(Source, CardLocation.Hand, 123, 100, steps));

    [Fact]
    public void PriorityChoiceMatchesExhaustivePairsForDuplicateAndOverlappingCodes()
    {
        // 小手牌直接枚举合法组合，独立校验正式算法的可行性判断和优先级。
        int[] hand = [Other, Other, Cost, Cost, Target, Target];
        var cards = hand.Select(code => Card(code, CardLocation.Hand)).ToArray();
        for (int mask = 0; mask < 8; mask++)
        {
            bool distinctCost = (mask & 1) != 0;
            bool distinctTarget = (mask & 2) != 0;
            bool distinctRevive = (mask & 4) != 0;
            var player = Plan(BotEffectStep.Discard(Other, Cost, Target).Take(2, distinctCost),
                BotEffectStep.TargetInGrave(Other, Cost).Take(2, distinctTarget),
                BotEffectStep.Revive(Cost, Target).Take(2, distinctRevive));

            foreach (int[] grave in new int[][] { [], [Other], [Cost], [Target], [Cost, Cost], [Other, Target] })
            {
                var board = Board with { Hand = [Source, .. hand], Graveyard = [.. grave] };
                int[]? expected = (from i in Enumerable.Range(0, hand.Length)
                                   from j in Enumerable.Range(i + 1, hand.Length - i - 1)
                                   where !distinctCost || hand[i] != hand[j]
                                   let after = grave.Append(hand[i]).Append(hand[j])
                                   where (distinctTarget ? after.Distinct() : after).Count(id => id != Target) >= 2
                                   where (distinctRevive ? after.Distinct() : after).Count(id => id != Other) >= 2
                                   select new[] { i, j }).FirstOrDefault();
                var result = player.Decide(board, [ActivateSpell]);
                if (expected == null)
                {
                    Assert.Null(result);
                    continue;
                }
                var step = result!.Value.Effect.Steps[0];
                var paying = board with { Selection = new(HintMsg.Discard, 2, 2) };
                Assert.Equal(expected, step.PickMany(paying, cards)!.Value);
            }
        }
    }
}
