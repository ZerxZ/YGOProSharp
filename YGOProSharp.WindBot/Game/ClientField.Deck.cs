using System.Collections.Immutable;

namespace WindBot.Game;

public partial class ClientField
{
    public bool DeckTrackingActive;
    private DeckTracker _tracker;
    private DeckTracker ActiveDeck => DeckTrackingActive ? _tracker : null;

    // Tag 非执子席位、对方牌堆和失去同步的牌堆均不提供剩余张数。
    private DeckTracker KnownDeck =>
        ActiveDeck is { } tracker && tracker.IsSynchronized(Deck?.Count ?? tracker.Total) ? tracker : null;

    public void SetInitialDeck(IEnumerable<NamedCard> cards)
    {
        _tracker = new DeckTracker(cards);
        DeckTrackingActive = true;
    }

    internal ImmutableDictionary<int, int> SnapshotDeckCounts() =>
        KnownDeck?.Snapshot() ?? ImmutableDictionary<int, int>.Empty;

    internal void TrackAddToDeck(int cardId) =>
        ActiveDeck?.Add(cardId, cardId > 0 ? CardDatabase.Get(cardId) : null);

    internal void TrackRemoveFromDeck(int cardId) => ActiveDeck?.Remove(cardId);

    internal void TrackReplaceDeck(IEnumerable<ClientCard> cards) => ActiveDeck?.Replace(cards);

    internal void ValidateTrackedDeckCount(int actualCount) => ActiveDeck?.ValidateCount(actualCount);

    public bool HasInDeck(int cardId) => GetCardCountInDeck(cardId) > 0;

    public bool HasInDeck(params int[] cardIds) => GetCardCountInDeck(cardIds) > 0;

    [Obsolete("Use GetCardCountInDeck instead.")]
    public int GetRemainingCount(int cardId, int initialCount = 0) => GetCardCountInDeck(cardId);

    public int GetCardCountInDeck(int cardId) => KnownDeck?.Count(cardId) ?? 0;

    public int GetCardCountInDeck(IList<int> cardIds) => KnownDeck?.Count(cardIds) ?? 0;
}
