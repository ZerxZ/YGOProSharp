using WindBot.Game.AI;

namespace WindBot.Game;

public partial class ClientField
{
    private static bool MeetsFilters(ClientCard card, bool notDisabled, bool hasXyzMaterial, bool faceUp) =>
        (!notDisabled || !card.IsDisabled()) && (!hasXyzMaterial || card.HasXyzMaterial())
        && (!faceUp || card.IsFaceup());

    private static bool HasInCards(IEnumerable<ClientCard> cards, int cardId,
        bool notDisabled = false, bool hasXyzMaterial = false, bool faceUp = false) =>
        cards.Any(card => CardContainer.MatchesCode(card, cardId)
            && MeetsFilters(card, notDisabled, hasXyzMaterial, faceUp));

    private static bool HasInCards(IEnumerable<ClientCard> cards, IList<int> cardId,
        bool notDisabled = false, bool hasXyzMaterial = false, bool faceUp = false) =>
        cards.Any(card => CardContainer.MatchesCode(card, cardId)
            && MeetsFilters(card, notDisabled, hasXyzMaterial, faceUp));

    public bool HasInHand(int cardId) => HasInCards(Hand, cardId);

    public bool HasInHand(IList<int> cardId) => HasInCards(Hand, cardId);

    public bool HasInGraveyard(int cardId) => HasInCards(Graveyard, cardId);

    public bool HasInGraveyard(IList<int> cardId) => HasInCards(Graveyard, cardId);

    public bool HasInBanished(int cardId) => HasInCards(Banished, cardId);

    public bool HasInBanished(IList<int> cardId) => HasInCards(Banished, cardId);

    public bool HasInExtra(int cardId) => HasInCards(ExtraDeck, cardId);

    public bool HasInExtra(IList<int> cardId) => HasInCards(ExtraDeck, cardId);

    public bool HasInMonstersZone(int cardId, bool notDisabled = false, bool hasXyzMaterial = false, bool faceUp = false) =>
        HasInCards(MonsterZone, cardId, notDisabled, hasXyzMaterial, faceUp);

    public bool HasInMonstersZone(IList<int> cardId, bool notDisabled = false, bool hasXyzMaterial = false, bool faceUp = false) =>
        HasInCards(MonsterZone, cardId, notDisabled, hasXyzMaterial, faceUp);

    public bool HasInSpellZone(int cardId, bool notDisabled = false, bool faceUp = false) =>
        HasInCards(SpellZone, cardId, notDisabled, false, faceUp);

    public bool HasInSpellZone(IList<int> cardId, bool notDisabled = false, bool faceUp = false) =>
        HasInCards(SpellZone, cardId, notDisabled, false, faceUp);

    public bool HasInPendulumZone(int cardId, bool notDisabled = false)
    {
        // 新布局的左右魔陷格和旧布局的独立灵摆格都需确认当前种类。
        bool Matches(ClientCard card) => CardContainer.MatchesCode(card, cardId)
            && card.HasType(CardType.Pendulum) && card.IsFaceup() && (!notDisabled || !card.IsDisabled());
        return Matches(SpellZone[0]) || Matches(SpellZone[4]) || Matches(SpellZone[6]) || Matches(SpellZone[7]);
    }

    public bool HasInHandOrInSpellZone(int cardId) => HasInHand(cardId) || HasInSpellZone(cardId);

    public bool HasInHandOrHasInMonstersZone(int cardId) => HasInHand(cardId) || HasInMonstersZone(cardId);

    public bool HasInHandOrInGraveyard(int cardId) => HasInHand(cardId) || HasInGraveyard(cardId);

    public bool HasInGraveyardOrInBanished(int cardId) => HasInBanished(cardId) || HasInGraveyard(cardId);

    public bool HasInMonstersZoneOrInGraveyard(int cardId) => HasInMonstersZone(cardId) || HasInGraveyard(cardId);

    public bool HasInSpellZoneOrInGraveyard(int cardId) => HasInSpellZone(cardId) || HasInGraveyard(cardId);

    public bool HasInHandOrInMonstersZoneOrInGraveyard(int cardId) =>
        HasInHand(cardId) || HasInMonstersZone(cardId) || HasInGraveyard(cardId);

    public bool HasInHandOrInSpellZoneOrInGraveyard(int cardId) =>
        HasInHand(cardId) || HasInSpellZone(cardId) || HasInGraveyard(cardId);

    public bool HasInHandOrInSpellZone(IList<int> cardId) => HasInHand(cardId) || HasInSpellZone(cardId);

    public bool HasInHandOrHasInMonstersZone(IList<int> cardId) => HasInHand(cardId) || HasInMonstersZone(cardId);

    public bool HasInHandOrInGraveyard(IList<int> cardId) => HasInHand(cardId) || HasInGraveyard(cardId);

    public bool HasInMonstersZoneOrInGraveyard(IList<int> cardId) =>
        HasInMonstersZone(cardId) || HasInGraveyard(cardId);

    public bool HasInSpellZoneOrInGraveyard(IList<int> cardId) =>
        HasInSpellZone(cardId) || HasInGraveyard(cardId);

    public bool HasInHandOrInMonstersZoneOrInGraveyard(IList<int> cardId) =>
        HasInHand(cardId) || HasInMonstersZone(cardId) || HasInGraveyard(cardId);

    public bool HasInHandOrInSpellZoneOrInGraveyard(IList<int> cardId) =>
        HasInHand(cardId) || HasInSpellZone(cardId) || HasInGraveyard(cardId);
}
