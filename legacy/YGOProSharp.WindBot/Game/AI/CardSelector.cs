namespace WindBot.Game.AI;

public class CardSelector
{
    private readonly ClientCard _card;
    // 预选登记后，卡组可以清空或复用原列表。保留卡片引用，以便后续仍能和场上实体匹配。
    private readonly ClientCard[] _cards;
    private readonly int? _id;
    private readonly int[] _ids;
    private readonly CardLocation? _location;

    public CardSelector(ClientCard card) => _card = card;
    public CardSelector(IList<ClientCard> cards) => _cards = cards?.ToArray();
    public CardSelector(int cardId) => _id = cardId;
    public CardSelector(IList<int> ids) => _ids = ids?.ToArray();
    public CardSelector(CardLocation location) => _location = location;

    // 仅看显式指定的实体。按卡号或区域预选时可能还有其他副本可用。
    internal bool OnlyTeammateCards => TagCardSelection.Protected(_card)
        || _cards is { Length: > 0 } && _cards.All(TagCardSelection.Protected);

    public IList<ClientCard> Select(IList<ClientCard> cards, int min, int max)
    {
        var result = CardSelectionRules.Match(cards, Preferred(cards), max);
        if (result.Count < min)
            CardSelectionRules.Fill(result, cards, Math.Min(min, max));
        return result;
    }

    private IEnumerable<ClientCard> Preferred(IList<ClientCard> cards)
    {
        if (_cards != null)
            return _cards;
        if (_ids != null)
            return _ids.SelectMany(id => cards.Where(card => card != null && card.IsCode(id)));
        if (_id is int code)
            return cards.Where(card => card != null && card.IsCode(code));
        if (_location is CardLocation zone)
            return cards.Where(card => card?.Location == zone);
        return _card == null ? [] : [_card];
    }
}
