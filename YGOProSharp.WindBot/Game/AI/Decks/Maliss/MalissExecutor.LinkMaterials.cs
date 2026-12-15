namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private List<ClientCard> PickLinkMatsMinCount(int targetLink,
                                                    Func<ClientCard, bool> isEligible,
                                                    int minCount,
                                                    int maxCount,
                                                    IEnumerable<int> avoidIds = null,
                                                    bool requireMaliss = false)
    {
        var all = Bot.GetMonsters()
                     .Where(m => m != null && m.IsFaceup() && isEligible(m))
                     .ToList();
        if (all.Count < minCount) return new List<ClientCard>();

        var avoid = new HashSet<int>(avoidIds ?? Enumerable.Empty<int>());

        Func<IEnumerable<ClientCard>, List<ClientCard>> OrderForFirst = (src) => src.OrderByDescending(LinkValOf)
                                                                          .ThenBy(m => avoid.Contains(m.Id) ? 1 : 0)
                                                                          .ThenBy(m => m.Attack)
                                                                          .ToList();

        Func<IEnumerable<ClientCard>, List<ClientCard>> OrderForLater = (src) => src.OrderBy(m => IsOneVal(m) ? 0 : 1)
                                                                           .ThenBy(m => m.HasType(CardType.Link) ? (Math.Max(1, m.LinkCount) == 1 ? 0 : 1) : -1)
                                                                           .ThenBy(LinkValOf)
                                                                           .ThenBy(m => avoid.Contains(m.Id) ? 1 : 0)
                                                                           .ThenBy(m => m.Attack)
                                                                           .ToList();

        var poolPreferred = all.Where(m => !avoid.Contains(m.Id)).ToList();
        var poolFallback = all.ToList();

        Func<List<ClientCard>, List<ClientCard>> TryPick = (pool) =>
        {
            var chosen = new List<ClientCard>();
            Func<List<ClientCard>, int, bool> Dfs = null;
            Dfs = (avail, sum) =>
            {
                if (sum > targetLink || chosen.Count > maxCount) return false;

                if (chosen.Count >= minCount && sum == targetLink)
                {
                    if (requireMaliss && !chosen.Any(IsMalissBody)) return false;
                    if (Util.GetBotAvailZonesFromExtraDeck(chosen) == 0) return false;
                    return true;
                }

                int need = Math.Max(0, minCount - chosen.Count);
                if (sum + need > targetLink) return false;

                var ordered = (chosen.Count == 0)
                    ? OrderForFirst(avail)
                    : OrderForLater(avail);

                for (int i = 0; i < ordered.Count; i++)
                {
                    var m = ordered[i];
                    var nextAvail = ordered.Where((x, idx) => idx != i).ToList();
                    int lv = LinkValOf(m);

                    int[] values = (chosen.Count == 0)
                        ? (lv > 1 ? new[] { lv, 1 } : new[] { 1 })
                        : (lv > 1 ? new[] { 1, lv } : new[] { 1 });

                    foreach (var v in values.Distinct())
                    {
                        int newSum = sum + v;
                        if (newSum > targetLink) continue;

                        int remMin = Math.Max(0, minCount - (chosen.Count + 1));
                        if (newSum + remMin > targetLink) continue;

                        chosen.Add(m);
                        if (Dfs(nextAvail, newSum)) return true;
                        chosen.RemoveAt(chosen.Count - 1);
                    }
                }
                return false;
            };

            if (Dfs(OrderForFirst(pool), 0)) return chosen;
            return null;
        };

        var pick = TryPick(poolPreferred);
        if (pick != null && pick.Count > 0) return pick;

        pick = TryPick(poolFallback);
        return pick ?? new List<ClientCard>();
    }

    private bool Link_Apo()
    {
        if (!(Bot.HasInMonstersZone(CardId.MalissQ_RedRansom) &&
              Bot.HasInMonstersZone(CardId.LinkDecoder))) return false;

        var mats = PickLinkMatsMinCount(
            targetLink: 4,
            isEligible: m => m.HasType(CardType.Monster),
            minCount: 2,
            maxCount: 2,
            avoidIds: new[] { CardId.TranscodeTalker, CardId.AlliedCodeTalkerIgnister, CardId.AccesscodeTalker }
        );
        if (mats.Count == 0) return false;
        AI.SelectMaterials(mats);
        blockWicckid = true;
        return true;
    }

    private bool Flow3_Link_Firewall()
    {
        if (Bot.HasInMonstersZone(CardId.MalissQ_HeartsCrypter) && Bot.HasInMonstersZone(CardId.LinkDecoder) && Bot.HasInMonstersZone(CardId.CyberseWicckid))
        {
            var mats = PickLinkMatsMinCount(
                targetLink: 4,
                isEligible: m => m.HasType(CardType.Monster),
                minCount: 2,
                maxCount: 2,
                avoidIds: new[] { CardId.CyberseWicckid, CardId.Apollousa, CardId.TranscodeTalker, CardId.AlliedCodeTalkerIgnister, CardId.AccesscodeTalker }
            );
            if (mats.Count == 0) return false;
            AI.SelectMaterials(mats);
            return true;
        }
        return false;
    }
}
