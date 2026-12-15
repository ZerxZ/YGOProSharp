using YGOProSharp.Core;

namespace WindBot;

/// <summary>按张数偏好、候选顺序求解素材组合。必选组只贡献数值，不占可选张数。</summary>
internal static class MaterialSumSolver
{
    // 有限状态预算避免在异常大数值上长时间占用对局线程。
    private const int StateLimit = 131072;
    private sealed class Pick(int index, Pick next)
    {
        internal readonly int Index = index;
        internal readonly Pick Next = next;
    }
    private static readonly Pick Done = new(-1, null);

    // 要求去重时，同卡号的可选项已按优先级排到一起。保留各副本不同的贡献值。
    internal static int[] Find(SelectSumCandidate[] mandatory, SelectSumCandidate[] cards,
        int target, int min, int max, int preferred, bool distinct = false, bool atLeast = false)
    {
        max = Math.Min(max, Math.Min(cards.Length, 63 - mandatory.Length));
        if (target < 0 || min < 0 || min > max || cards.Length > byte.MaxValue)
            return null;

        var after = new int[cards.Length];
        for (int i = cards.Length - 1; i >= 0; i--)
            after[i] = distinct && i + 1 < cards.Length && cards[i].Id == cards[i + 1].Id ? after[i + 1] : i + 1;

        var memo = new Dictionary<(int Index, int Left, int Sum), Pick>();
        int budget = StateLimit;
        foreach (int count in Enumerable.Range(min, max - min + 1).OrderBy(n => Math.Abs(n - preferred)))
        {
            var path = Solve(-mandatory.Length, count, target);
            if (budget < 0)
                return null;
            if (path == null)
                continue;
            var result = new int[count];
            for (int i = 0; i < count; i++, path = path.Next)
                result[i] = path.Index;
            return result;
        }
        return null;

        Pick Solve(int index, int left, int sum)
        {
            // 解放只要求总权重达标，上限约束张数。普通选和要求恰好达到目标。
            if (atLeast && sum < 0)
                sum = 0;
            if (index >= 0 && left == 0)
                return sum == 0 ? Done : null;
            if (budget < 0 || !atLeast && sum <= 0 || cards.Length - index < left)
                return null;
            var key = (index, left, sum);
            if (memo.TryGetValue(key, out var cached))
                return cached;
            if (--budget < 0)
                return null;

            bool required = index < 0;
            var card = required ? mandatory[index + mandatory.Length] : cards[index];
            int next = required ? index + 1 : after[index];
            int remaining = required ? left : left - 1;
            var path = card.Value1 > 0 ? Solve(next, remaining, sum - card.Value1) : null;
            if (card.Value2 > 0 && card.Value2 != card.Value1)
                path = Earlier(path, Solve(next, remaining, sum - card.Value2));
            if (!required)
                path = path == null ? Solve(index + 1, left, sum) : new Pick(index, path);
            return memo[key] = path;
        }
    }

    // 仪式等至少模式沿用候选顺序。达到目标后，去掉最小项必须使最低贡献不足目标。
    internal static int[] FindMinimalOvershoot(SelectSumCandidate[] mandatory, SelectSumCandidate[] cards, int target)
    {
        if (target <= 0 || mandatory.Length > 63 || cards.Length > byte.MaxValue)
            return null;

        var suffix = new long[cards.Length + 1];
        for (int i = cards.Length - 1; i >= 0; i--)
            suffix[i] = suffix[i + 1] + cards[i].MaximumValue();

        long lower = 0, upper = 0;
        int smallest = int.MaxValue;
        foreach (var card in mandatory)
        {
            int value = card.MinimumValue();
            if (value <= 0)
                return null;
            lower += value;
            upper += card.MaximumValue();
            smallest = Math.Min(smallest, value);
        }

        var path = new List<int>();
        var seen = new HashSet<(int Index, int Taken, long Min, long Max, int Smallest)>();
        return Solve(0, lower, upper, smallest) ? [.. path] : null;

        bool Solve(int index, long min, long max, int least)
        {
            if (min - least >= target)
                return false;
            if (max >= target)
                return true;
            if (index >= cards.Length || mandatory.Length + path.Count >= 63 || max + suffix[index] < target
                || seen.Count >= StateLimit || !seen.Add((index, path.Count, min, max, least)))
                return false;

            var card = cards[index];
            int value = card.MinimumValue();
            if (value > 0)
            {
                path.Add(index);
                if (Solve(index + 1, min + value, max + card.MaximumValue(), Math.Min(least, value)))
                    return true;
                path.RemoveAt(path.Count - 1);
            }
            return Solve(index + 1, min, max, least);
        }
    }

    private static Pick Earlier(Pick first, Pick second)
    {
        if (first == null || second == null)
            return first ?? second;
        var a = first;
        var b = second;
        while (a != b && a.Index == b.Index)
        {
            a = a.Next;
            b = b.Next;
        }
        return a.Index <= b.Index ? first : second;
    }
}
