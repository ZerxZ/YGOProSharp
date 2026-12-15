using Id = WindBot.Game.AI.Decks.YubelExecutor.CardId;

namespace WindBot.Game.AI.Decks.Yubel;

/// <summary>七精的解门。发动前选择弃牌，结算时只响应同一张解门的苏生或回收询问。</summary>
internal sealed class SpiritGates
{
    private static readonly int[] RevivalOrder =
    [
        Id.SPIRIT_OF_YUBEL, Id.SAMSARA_D_LOTUS, Id.DARK_BECKONING_BEAST, Id.CHAOS_SUMMONING_BEAST, Id.YUBEL
    ];

    private ClientCard _source;
    private int _discard;
    private int _revive;

    public static int SearchTarget(ClientField field)
    {
        if (field.HasInSpellZone(Id.SPIRIT_GATES, notDisabled: true, faceUp: true))
            return 0;
        if (field.HasInMonstersZone(Id.DARK_BECKONING_BEAST, faceUp: true) && field.HasInDeck(Id.CHAOS_SUMMONING_BEAST))
            return Id.CHAOS_SUMMONING_BEAST;
        if (field.HasInDeck(Id.DARK_BECKONING_BEAST))
            return Id.DARK_BECKONING_BEAST;
        return field.HasInDeck(Id.CHAOS_SUMMONING_BEAST) ? Id.CHAOS_SUMMONING_BEAST : 0;
    }

    public bool TryRecycle(ClientCard source, ClientField field)
    {
        if (source.Location != CardLocation.SpellZone || !field.HasInGraveyard(Id.NIGHTMARE_PAIN)
            || !field.MonsterZone.Any(c => c != null && c.IsFaceup() && c.Level == 10))
            return false;

        Reset();
        _source = source;
        return true;
    }

    public bool TryRevive(ClientCard source, ClientField field, bool requiemSummoned)
    {
        if (source.Location != CardLocation.SpellZone || field.Hand.Count == 0)
            return false;

        int target = RevivalTarget(field, requiemSummoned);
        if (target == 0) return false;
        int cost = DiscardCost(field, target);
        if (cost == 0) return false;

        _source = source;
        _revive = target;
        _discard = cost;
        return true;
    }

    private static int RevivalTarget(ClientField field, bool requiemSummoned)
    {
        bool haveSpirit = field.HasInHandOrInGraveyard(Id.SPIRIT_OF_YUBEL);
        if (requiemSummoned) return haveSpirit ? Id.SPIRIT_OF_YUBEL : 0;
        if (field.HasInMonstersZone(Id.SALAMANGREAT_ALMIRAJ) && field.HasInGraveyard(Id.DARK_BECKONING_BEAST))
            return Id.DARK_BECKONING_BEAST;
        if (haveSpirit && !field.HasInMonstersZone(Id.SPIRIT_OF_YUBEL, notDisabled: true))
            return Id.SPIRIT_OF_YUBEL;
        if (!field.HasInMonstersZone(Id.SAMSARA_D_LOTUS, notDisabled: true) && field.HasInGraveyard(Id.SAMSARA_D_LOTUS))
            return Id.SAMSARA_D_LOTUS;
        if (field.HasInGraveyard(Id.DARK_BECKONING_BEAST)) return Id.DARK_BECKONING_BEAST;
        if (field.HasInGraveyard(Id.CHAOS_SUMMONING_BEAST)) return Id.CHAOS_SUMMONING_BEAST;
        return field.HasInGraveyard(Id.YUBEL) ? Id.YUBEL : 0;
    }

    private static int DiscardCost(ClientField field, int target)
    {
        // 精灵在手牌时先作为代价送墓，结算时再从墓地的合法候选中选回。
        if (target == Id.SPIRIT_OF_YUBEL && field.HasInHand(target)) return target;
        if (field.HasInHand(Id.FIENDSMITHS_PARADISE)) return Id.FIENDSMITHS_PARADISE;
        if (field.HasInHand(Id.CHAOS_SUMMONING_BEAST)) return Id.CHAOS_SUMMONING_BEAST;
        if (field.HasInHand(Id.YUBEL_TERROR_INCARNATE)) return Id.YUBEL_TERROR_INCARNATE;
        return field.Hand.MinBy(YubelMaterials.Cost)?.Id ?? 0;
    }

    public bool Matches(ChainInfo link) => link is { ActivatePlayer: 0, ActivateId: Id.SPIRIT_GATES }
        && ReferenceEquals(link.RelatedCard, _source);

    public ClientCard PickDiscard(IList<ClientCard> cards)
    {
        if (_discard == 0 || !cards.All(c => c is { Controller: 0, Location: CardLocation.Hand }))
            return null;

        var pick = cards.FirstOrDefault(c => c.Id == _discard) ?? cards.MinBy(YubelMaterials.Cost);
        _discard = 0;
        return pick;
    }

    public ClientCard PickFromGrave(IList<ClientCard> cards, bool moonSummoned)
    {
        if (!cards.All(c => c is { Controller: 0, Location: CardLocation.Grave }))
            return null;
        if (_revive == 0)
            return cards.FirstOrDefault(c => c.Id == Id.NIGHTMARE_PAIN)
                ?? cards.FirstOrDefault(c => c.IsSpell() && c.HasType(CardType.Continuous));

        var planned = cards.FirstOrDefault(c => c.Id == _revive);
        if (planned != null) return planned;
        if (moonSummoned)
            return cards.FirstOrDefault(c => c.Id == Id.SPIRIT_OF_YUBEL)
                ?? cards.FirstOrDefault(c => c.Id == Id.YUBEL)
                ?? cards.FirstOrDefault(c => RevivalOrder.Contains(c.Id));

        foreach (int id in RevivalOrder)
        {
            var pick = cards.FirstOrDefault(c => c.Id == id);
            if (pick != null) return pick;
        }
        return null;
    }

    public void Reset()
    {
        _source = null;
        _discard = _revive = 0;
    }
}
