using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>Classic 选卡顺序与临时牌堆序号。只排列候选副本，不改变卡片的实际位置。</summary>
internal static class EgoClassicSelection
{
    internal static bool HideSequence(EgoCard card, int player) =>
        card.Location == CardLocation.Deck &&
        (card.Controller != player || card.Duel is not { } duel ||
         !duel.IsRevealSelectDeckSequenceEnabled && (duel.ClassicOptions & EgoClassicStartFlags.RevealDeckSequence) == 0);

    internal static IReadOnlyList<EgoCard> Order(IReadOnlyList<EgoCard> cards, int player, int turnPlayer)
    {
        if (cards.Count < 2) return cards;
        // 先按回合方和区域分组。超量素材按宿主格位排列，墓地等堆叠区从最新的一张开始。
        return cards.OrderBy(c => (c.OverlayTarget ?? c).Controller == turnPlayer ? 0 : 1)
            .ThenBy(c => c.Location)
            .ThenBy(c => Position(c, player))
            .Take(byte.MaxValue).ToArray();
    }

    private static (int Group, long Level, uint Code, int Slot) Position(EgoCard card, int player)
    {
        if (card.OverlayTarget is { } host)
            return (host.Sequence, 0, 0, card.Sequence);
        if (HideSequence(card, player) && !card.IsFaceUp)
        {
            // 隐藏的牌堆不能按实际序号展示。Classic 按陷阱、魔法、怪兽分组，怪兽等级低的在前。
            var kind = (CardType)card.Data.Type & (CardType.Monster | CardType.Spell | CardType.Trap);
            return (-(int)kind, kind == CardType.Monster ? card.Data.Level : 0, uint.MaxValue - card.Data.Code, -card.Sequence);
        }
        bool stack = card.Location is CardLocation.Deck or CardLocation.Grave or CardLocation.Extra or CardLocation.Removed;
        return (0, 0, 0, stack ? -card.Sequence : card.Sequence);
    }
}
