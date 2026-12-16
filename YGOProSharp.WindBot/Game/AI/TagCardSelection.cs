namespace WindBot.Game.AI;

/// <summary>双打的选卡偏好。只对可能消耗或削弱队友场面的询问生效。</summary>
internal static class TagCardSelection
{
    internal static bool Protected(ClientCard card) =>
        card is { Controller: 0, IsTeammateCard: true } && card.IsOnField();

    // 从共享墓地支付代价或取融合素材时也给队友留资源。苏生、回收等用途仍可选它。
    internal static bool ConsumesResource(ClientCard card, int hint) =>
        Protected(card) || card is { Controller: 0, IsTeammateCard: true, Location: CardLocation.Grave }
            && hint is HintMsg.Remove or HintMsg.ToDeck or HintMsg.FusionMaterial;

    internal static bool CanHarm(int hint) => ResourceSelection.IsMaterial(hint) || hint is
        HintMsg.Destroy or HintMsg.Remove or HintMsg.ToGrave or HintMsg.ToDeck or HintMsg.ReturnToHand
        or HintMsg.Disable or HintMsg.Facedown or HintMsg.DestroyReplace;

    // 普通选卡、解放及选和都使用本次解析出的实体。相同卡号或同址候选仍各自保留下标。
    internal static int[] SafeIndices(ClientCard[] cards, int hint = 0)
    {
        if (!cards.Any(c => ConsumesResource(c, hint)))
            return null;
        return Enumerable.Range(0, cards.Length).Where(i => !ConsumesResource(cards[i], hint)).ToArray();
    }

    // 选卡提示不包含发动方的所有约束。保留已经安全的预选，只有会损失队友卡时才换目标。
    internal static IList<ClientCard> Protect(IList<ClientCard> cards, IList<ClientCard> selected,
        int min, bool cancelable, int hint)
    {
        bool Reserved(ClientCard card) => ConsumesResource(card, hint);
        if (!selected.Any(Reserved))
            return selected;

        var result = selected.Where(card => !Reserved(card)).ToList();
        if (result.Count >= min)
            return result;

        var available = cards.Where(card => !Reserved(card)).OrderByDescending(card => card.Controller);
        foreach (var card in available)
        {
            if (!result.Contains(card))
                result.Add(card);
            if (result.Count >= min)
                return result;
        }

        // 无法凑齐下限时，能取消就取消。强制选择只补足所需张数，尽量留下高打点怪兽。
        if (cancelable)
            return [];
        foreach (var card in cards.Where(Reserved).OrderBy(card => card.IsOnField()).ThenBy(card => card.Attack))
        {
            result.Add(card);
            if (result.Count >= min)
                break;
        }
        return result;
    }

    // 解放值与等级和不能用逐张替换。先在安全候选里求完整解，失败后才允许强制消耗。
    internal static IList<ClientCard> Sum(IList<ClientCard> cards, IList<ClientCard> mandatory,
        int sum, int min, int max, bool exact, IList<ClientCard> preferred)
    {
        var safe = SafeMaterials(cards, preferred);
        return CardSelectionRules.FindSumSelection(safe, mandatory, sum, min, max, exact);
    }

    internal static IList<ClientCard> Tribute(IList<ClientCard> cards, int min, int max,
        IList<ClientCard> preferred)
    {
        var safe = SafeMaterials(cards, preferred);
        return CardSelectionRules.FindTributeSelection(safe, min, max);
    }

    private static IList<ClientCard> SafeMaterials(IList<ClientCard> cards, IList<ClientCard> preferred) =>
        CardSelectionRules.Prefer(ResourceSelection.Order(cards.Where(c => !Protected(c)).ToList(), HintMsg.Release), preferred);
}
