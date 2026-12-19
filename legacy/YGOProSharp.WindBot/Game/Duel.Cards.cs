namespace WindBot.Game;

public partial class Duel
{
    private IList<ClientCard> CardsAt(int player, CardLocation location) =>
        (uint)player < Fields.Length ? Fields[player].CardsAt(location) : null;

    public ClientCard GetCard(int player, CardLocation loc, int seq) => GetCard(player, (int)loc, seq, 0);

    public ClientCard GetCard(int player, int loc, int seq, int subSeq)
    {
        var location = (CardLocation)loc;
        var cards = CardsAt(player, location & ~CardLocation.Overlay);
        if (cards == null || (uint)seq >= cards.Count)
            return null;

        var card = cards[seq];
        return (location & CardLocation.Overlay) != 0 ? card?.MaterialAt(subSeq) : card;
    }

    public void AddCard(CardLocation loc, int cardId, int player, int seq, int pos) =>
        AddCard(loc, new ClientCard(cardId, loc, seq, pos), player, seq, pos, cardId);

    public void AddCard(CardLocation loc, ClientCard card, int player, int seq, int pos, int id)
    {
        if (card == null || CardsAt(player, loc) is not { } cards)
            return;

        if (loc is CardLocation.MonsterZone or CardLocation.SpellZone)
        {
            if ((uint)seq >= cards.Count)
                return;
            cards[seq] = card;
        }
        else
        {
            // 协议给出移动后的下标。抽卡等没有指定下标的本地调用使用 -1 追加。
            if ((uint)seq > cards.Count)
                seq = cards.Count;
            cards.Insert(seq, card);
            Reindex(cards, seq + 1);
        }

        Place(card, new CardAddress(player, loc, seq, pos), id);
    }

    public void RemoveCard(CardLocation loc, ClientCard card, int player, int seq)
    {
        if (CardsAt(player, loc) is not { } cards)
            return;

        if (loc is CardLocation.MonsterZone or CardLocation.SpellZone)
        {
            if ((uint)seq < cards.Count && (card == null || cards[seq] == card))
                cards[seq] = null;
            return;
        }

        if (card == null)
            return;
        if ((uint)seq >= cards.Count || cards[seq] != card)
            seq = cards.IndexOf(card);
        if (seq < 0)
            return;
        cards.RemoveAt(seq);
        Reindex(cards, seq);
    }

    private static void Reindex(IList<ClientCard> cards, int start)
    {
        for (int i = start; i < cards.Count; i++)
            cards[i].Sequence = i;
    }

    private static void Place(ClientCard card, CardAddress address, int code)
    {
        card.Location = address.Location;
        card.Controller = address.Player;
        card.Sequence = address.Sequence;
        card.Position = address.Position;
        card.SetId(code);
    }

    internal static void PrepareMove(ClientCard card, CardLocation from, CardLocation to)
    {
        card.LastLocation = from;
        if (from == to)
            return;
        card.ClearEquipRelations();
        card.ClearCardTargets();
        card.IsSpecialSummoned = false;
    }

    internal void PlaceMovedCard(ClientCard card, int code, CardAddress to, ClientCard host)
    {
        if (host != null)
        {
            card.SetId(code);
            host.AttachMaterial(card, to.Position);
        }
        else if (to.Location == 0)
        {
            // 衍生物消失后，执行器持有的引用也要离场。
            card.Location = 0;
            card.Sequence = card.Position = 0;
        }
        else
            AddCard(to.Location, card, to.Player, to.Sequence, to.Position, code);
    }

    internal void SwapCards(CardAddress a, ClientCard first, int firstCode, CardAddress b, ClientCard second, int secondCode)
    {
        // 两端都已解析，直接交换可避免同一列表先删后插引起的下标漂移。
        PrepareMove(first, a.Location, b.Location);
        PrepareMove(second, b.Location, a.Location);
        Fields[a.Player].CardsAt(a.Location)[a.Sequence] = second;
        Fields[b.Player].CardsAt(b.Location)[b.Sequence] = first;
        Place(first, b with { Position = first.Position }, firstCode);
        Place(second, a with { Position = second.Position }, secondCode);
    }
}
