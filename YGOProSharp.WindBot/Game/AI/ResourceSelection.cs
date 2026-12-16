namespace WindBot.Game.AI;

/// <summary>仅为明确的弃牌和场上素材排列消耗顺序。卡组预选与素材合法性由调用方处理。</summary>
internal static class ResourceSelection
{
    internal static bool AppliesTo(int hint) => hint == HintMsg.Discard || IsMaterial(hint);

    internal static bool IsMaterial(int hint) => hint is HintMsg.Release or HintMsg.Tribute
        or HintMsg.FusionMaterial or HintMsg.SynchroMaterial or HintMsg.XyzMaterial or HintMsg.LinkMaterial;

    internal static IList<ClientCard> Order(IList<ClientCard> cards, int hint)
    {
        if (cards.Count < 2 || !AppliesTo(hint))
            return cards;
        if (hint == HintMsg.Discard)
        {
            if (cards.Any(c => c.Controller != 0 || c.Location != CardLocation.Hand || c.Id <= 0))
                return cards;

            // 每种卡留下一个副本参与正常排序，避免弃两张时把仅有的两张手坑一起丢掉。
            var last = new Dictionary<int, int>();
            for (int i = 0; i < cards.Count; i++)
                last[cards[i].GetNonAltartCode()] = i;
            return Enumerable.Range(0, cards.Count)
                .OrderBy(i => last[cards[i].GetNonAltartCode()] != i ? 0
                    : DefaultExecutor.IsCommonHandTrap(cards[i].GetNonAltartCode()) ? 2 : 1)
                .Select(i => cards[i]).ToList();
        }

        if (cards.Any(c => c.Location != CardLocation.MonsterZone))
            return cards;
        return cards.OrderBy(MaterialCost).ToList();
    }

    private static (int Side, int Value, int Power) MaterialCost(ClientCard card)
    {
        if (card.Controller == 1)
            return (0, 0, card.IsFaceup() ? -Math.Max(0, card.Attack) : 0);

        var (value, power) = KeepValue(card);
        return (TagCardSelection.Protected(card) ? 2 : 1, value, power);
    }

    // 同一方的场上卡必须消耗时，优先衍生物，尽量保留生效中的封锁卡和高攻击力怪兽。
    internal static (int Value, int Power) KeepValue(ClientCard card)
    {
        int value = card.HasType(CardType.Token) ? 0
            : card.IsFaceup() && !card.IsDisabled() && card.IsFloodgate() ? 2 : 1;
        return (value, card.Location == CardLocation.MonsterZone ? Math.Max(0, card.Attack) : 0);
    }
}
