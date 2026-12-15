using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>只向前看一次自由行动。比较相同张数的可行组合，平分保留原优先级。</summary>
internal sealed class BotResourcePlanner(BotFollowUps next, BotEffectStep resolution, int handSource, int sourceCopies)
{
    private const int Budget = 512;

    internal ImmutableArray<int> Choose(BotObservation board, BotEffectTiming timing, int[] codes,
        ImmutableArray<int> fallback, BotDiscardRequirements requirements)
    {
        int count = fallback.Length;
        var fixedSize = new BotSelectionSize(count, count, count);
        int? best = null;
        var result = fallback;
        int budget = Budget;
        var current = board with { Selection = null, Chain = null };
        if (handSource > 0 && current.Hand.Count(id => id == handSource) >= sourceCopies)
            current = current with { Hand = current.Hand.Remove(handSource) };

        foreach (var indices in Combinations(codes, count))
        {
            if (--budget < 0)
                break;
            int[] selected = [.. indices.Select(i => codes[i])];
            if (timing == BotEffectTiming.Resolution)
            {
                Evaluate(ApplyResult(current, selected), indices);
                continue;
            }

            // 保留原有效果的弃牌、取对象和苏生约束，再比较后续收益。
            if (requirements != null && requirements.Choose(selected, fixedSize) == null)
                continue;
            var hand = current.Hand.ToBuilder();
            if (!selected.All(hand.Remove))
                continue;
            var paid = current with { Hand = hand.ToImmutable(), Graveyard = current.Graveyard.AddRange(selected) };
            int[] pool = PredictCandidates(paid);
            int take = Math.Min(resolution.Count, pool.Length);
            if (take < resolution.MinCount)
                continue;
            foreach (var picks in Combinations(pool, take))
            {
                if (--budget < 0)
                    break;
                Evaluate(ApplyResult(paid, [.. picks.Select(i => pool[i])]), indices);
            }
        }
        return result;

        void Evaluate(BotObservation after, int[] selection)
        {
            foreach (var plan in next.Effects)
            {
                int score = plan.Risk?.Adjust(after, plan.Score) ?? plan.Score;
                if ((best == null || score > best) && plan.HasResources(after))
                {
                    best = score;
                    result = [.. selection];
                }
            }
            foreach (var plan in next.Summons)
            {
                // 不推测额外卡组的出场条件，也不把刻度当作登场怪兽。
                bool available = plan.From switch
                {
                    CardLocation.Hand => after.Hand.Contains(plan.Code),
                    CardLocation.Grave => after.Graveyard.Contains(plan.Code),
                    _ => false
                };
                int score = plan.Risk?.Adjust(after, plan.Score) ?? plan.Score;
                if (available && (best == null || score > best))
                {
                    best = score;
                    result = [.. selection];
                }
            }
        }
    }

    private int[] PredictCandidates(BotObservation paid)
    {
        var pool = new List<int>();
        foreach (int code in resolution.Targets)
        {
            int available = resolution.Location == CardLocation.Deck
                ? paid.RemainingDeck.GetValueOrDefault(code)
                : paid.Graveyard.Count(id => id == code);
            int copies = Math.Min(available, resolution.DistinctCodes ? 1 : resolution.Count);
            for (int i = 0; i < copies; i++)
                pool.Add(code);
        }
        return [.. pool];
    }

    private BotObservation ApplyResult(BotObservation board, int[] codes)
    {
        if (resolution.Location == CardLocation.Deck)
        {
            var deck = board.RemainingDeck.ToBuilder();
            foreach (int code in codes)
            {
                if (deck.TryGetValue(code, out var copies))
                    deck[code] = Math.Max(0, copies - 1);
            }
            return board with { Hand = board.Hand.AddRange(codes), RemainingDeck = deck.ToImmutable() };
        }
        var grave = board.Graveyard.ToBuilder();
        foreach (int code in codes)
            grave.Remove(code);
        return board with
        {
            Graveyard = grave.ToImmutable(),
            Monsters = board.Monsters.AddRange(codes.Select(code => new BotMonster(code, null, null, CardPosition.FaceUp)))
        };
    }

    // 同卡号相邻，跳过只改变副本下标的等价组合。按需生成，不构造候选集合的幂集。
    private static IEnumerable<int[]> Combinations(int[] codes, int count)
    {
        int[] path = new int[count];
        return Visit(0, 0);

        IEnumerable<int[]> Visit(int start, int depth)
        {
            if (depth == count)
            {
                yield return [.. path];
                yield break;
            }
            for (int i = start; i <= codes.Length - count + depth; i++)
            {
                if (i > start && codes[i] == codes[i - 1])
                    continue;
                path[depth] = i;
                foreach (var pick in Visit(i + 1, depth + 1))
                    yield return pick;
            }
        }
    }
}
