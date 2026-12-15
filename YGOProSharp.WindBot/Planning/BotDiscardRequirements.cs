using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>从墓地取对象和苏生各自还缺多少张。弃牌按优先级选，同时满足两项需求。</summary>
internal sealed class BotDiscardRequirements
{
    private sealed record Need(int Missing, bool DistinctCodes, HashSet<int> Codes)
    {
        internal static Need From(BotEffectStep step, ImmutableArray<int> grave)
        {
            var codes = step.Targets.ToHashSet();
            int present = step.DistinctCodes ? grave.Distinct().Count(codes.Contains) : grave.Count(codes.Contains);
            if (present >= step.MinCount)
                return null;
            if (step.DistinctCodes)
                codes.ExceptWith(grave);
            return new(step.MinCount - present, step.DistinctCodes, codes);
        }

        internal bool Contributes(int code, bool firstCopy) =>
            (firstCopy || !DistinctCodes) && Codes.Contains(code);
    }

    private readonly Need _target;
    private readonly Need _revive;

    private BotDiscardRequirements(Need target, Need revive) => (_target, _revive) = (target, revive);

    internal static BotDiscardRequirements Create(ImmutableArray<BotEffectStep> steps, ImmutableArray<int> grave)
    {
        Need target = null, revive = null;
        foreach (var step in steps)
        {
            if (step.Location != CardLocation.Grave)
                continue;
            if (step.Timing == BotEffectTiming.Target)
                target = Need.From(step, grave);
            else
                revive = Need.From(step, grave);
        }
        return target == null && revive == null ? null : new(target, revive);
    }

    internal bool CanPayAlone(int code) =>
        (_target == null || _target.Missing == 1 && _target.Codes.Contains(code))
        && (_revive == null || _revive.Missing == 1 && _revive.Codes.Contains(code));

    /// <summary>输入按优先级排列，同卡号相邻。返回该列表的下标，避免枚举全部弃牌组合。</summary>
    internal ImmutableArray<int>? Choose(IReadOnlyList<int> codes, BotSelectionSize size)
    {
        if (codes.Count < size.Min)
            return null;

        var contributions = new (int Target, int Revive)[codes.Count];
        int targets = 0, revives = 0, both = 0;
        for (int i = 0; i < codes.Count; i++)
        {
            // 同名卡中首张的贡献总是不小于后续副本，因此优先取首张不会丢失可行组合。
            bool first = i == 0 || codes[i] != codes[i - 1];
            int t = _target?.Contributes(codes[i], first) == true ? 1 : 0;
            int r = _revive?.Contributes(codes[i], first) == true ? 1 : 0;
            contributions[i] = (t, r);
            targets += t;
            revives += r;
            both += t & r;
        }

        int needTarget = _target?.Missing ?? 0;
        int needRevive = _revive?.Missing ?? 0;
        // 两类需求可由同一张弃牌满足。只在现有偏好太少时增加代价。
        int minimum = Math.Max(Math.Max(needTarget, needRevive), needTarget + needRevive - both);
        int count = Math.Max(minimum, Math.Min(size.Preferred, codes.Count));
        if (count > size.Max || targets < needTarget || revives < needRevive)
            return null;

        var chosen = ImmutableArray.CreateBuilder<int>(count);
        for (int i = 0; i < codes.Count && chosen.Count < count; ++i)
        {
            var (t, r) = contributions[i];
            targets -= t;
            revives -= r;
            both -= t & r;
            int slots = count - chosen.Count - 1;
            int remainingTarget = Math.Max(0, needTarget - t);
            int remainingRevive = Math.Max(0, needRevive - r);

            // 选中此卡后，两类目标都要够。超过剩余格数的部分必须由同一张卡同时满足。
            if (remainingTarget > Math.Min(targets, slots) || remainingRevive > Math.Min(revives, slots)
                || remainingTarget + remainingRevive > slots + both)
                continue;

            chosen.Add(i);
            needTarget = remainingTarget;
            needRevive = remainingRevive;
        }
        return chosen.Count == count ? chosen.MoveToImmutable() : null;
    }
}
