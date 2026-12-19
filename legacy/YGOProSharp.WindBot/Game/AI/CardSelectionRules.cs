using YGOProSharp.Core;

namespace WindBot.Game.AI;

/// <summary>执行器返回的选择与协议回包共用同一套候选、解放值和选和校验。</summary>
internal static class CardSelectionRules
{
    internal static bool IsValid(IList<ClientCard> selected, IList<ClientCard> candidates,
        int min, int max, bool cancelable, bool tribute = false)
    {
        if (selected == null)
            return false;
        if (cancelable && selected.Count == 0)
            return true;
        bool validCount = tribute
            ? IsValidTributeSelection(selected, min, max)
            : selected.Count >= min && selected.Count <= max;
        return validCount && IsSubset(selected, candidates);
    }

    private static bool IsSubset(IList<ClientCard> selected, IList<ClientCard> candidates)
    {
        if (selected == null || selected.Count > candidates.Count)
            return false;
        HashSet<ClientCard> seen = selected.Count > 1 ? new(ReferenceEqualityComparer.Instance) : null;
        foreach (var card in selected)
            if (card == null || !candidates.Contains(card) || seen?.Add(card) == false)
                return false;
        return true;
    }

    // 只接受本次候选里的卡片。同卡号不同实例保留，重复引用只取一次。
    internal static List<ClientCard> Match(IList<ClientCard> candidates, IEnumerable<ClientCard> preferred, int max)
    {
        List<ClientCard> selected = [];
        if (preferred == null || max <= 0)
            return selected;
        foreach (var card in preferred)
        {
            if (card == null || !candidates.Contains(card) || selected.Contains(card))
                continue;
            selected.Add(card);
            if (selected.Count == max)
                break;
        }
        return selected;
    }

    internal static void Fill(List<ClientCard> selected, IList<ClientCard> candidates, int count)
    {
        foreach (var card in candidates)
        {
            if (selected.Count >= count)
                break;
            if (card != null && !selected.Contains(card))
                selected.Add(card);
        }
    }

    // 求解完整组合时保留仍合法的偏好，其余候选保持协议顺序。
    internal static List<ClientCard> Prefer(IList<ClientCard> candidates, IList<ClientCard> selected)
    {
        var ordered = Match(candidates, selected, candidates.Count);
        Fill(ordered, candidates, candidates.Count);
        return ordered;
    }

    private static SelectSumCandidate Contribution(ClientCard card) =>
        new(card.Id, card.OpParam1, card.OpParam2);

    internal static bool IsValidSumSelection(IList<ClientCard> selected, IList<ClientCard> cards,
        IList<ClientCard> mandatoryCards, int sum, int min, int max, bool exactEqual)
    {
        if (!IsSubset(selected, cards) || mandatoryCards.Count + selected.Count > 63)
            return false;
        if (exactEqual && (selected.Count < min || selected.Count > max))
            return false;

        var allSelected = mandatoryCards.Concat(selected).Select(Contribution).ToArray();
        var mode = exactEqual ? SelectSumMode.Exact : SelectSumMode.MinimalOvershoot;
        return SelectSumSolver.MatchesTarget(allSelected, sum, mode);
    }

    internal static IList<ClientCard> FindSumSelection(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
        int sum, int min, int max, bool exactEqual)
    {
        SelectSumCandidate[] required = [.. mandatoryCards.Select(Contribution)];
        SelectSumCandidate[] optional = [.. cards.Select(Contribution)];
        var indices = exactEqual
            ? MaterialSumSolver.Find(required, optional, sum, min, max, min)
            : MaterialSumSolver.FindMinimalOvershoot(required, optional, sum);
        return indices?.Select(i => cards[i]).ToList();
    }

    internal static bool IsValidTributeSelection(IList<ClientCard> selected, int min, int max)
    {
        return selected != null && selected.Count <= max && selected.All(card => card != null)
            && selected.Sum(card => (long)Math.Max(card.OpParam1, card.OpParam2)) >= min;
    }

    internal static IList<ClientCard> FindTributeSelection(IList<ClientCard> cards, int min, int max, bool preferMaximumCount = false)
    {
        var indices = MaterialSumSolver.Find([], [.. cards.Select(Contribution)], min,
            0, max, preferMaximumCount ? max : 0, atLeast: true);
        return indices?.Select(i => cards[i]).ToList();
    }
}
