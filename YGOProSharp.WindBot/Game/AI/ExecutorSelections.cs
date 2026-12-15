using System.Collections.Immutable;

namespace WindBot.Game.AI;

/// <summary>
/// 单个执行器的预选。规则试算只复制这个值，队列写入时才创建新的序列，不复制局面或卡片。
/// </summary>
internal struct ExecutorSelections
{
    private ImmutableArray<CardSelector> _cards;
    private ImmutableQueue<CardPosition> _positions;
    private int _groupStart;
    private ImmutableArray<CardAttribute> _attributes;
    private ImmutableArray<CardRace> _races;

    private CardSelector _materials;
    private int _materialHint;
    internal int Place;
    internal int? Option;
    internal int? Number;
    internal int Announcement;
    internal bool? YesNo;

    internal readonly bool HasCards => !_cards.IsDefaultOrEmpty || _materials != null;
    internal readonly bool HasPosition => _positions is { IsEmpty: false };

    // 后登记的组先处理。同组内按 SelectCard、SelectNextCard、SelectThirdCard 的登记顺序消费。
    internal void Start(CardSelector selector)
    {
        _groupStart = _cards.IsDefault ? 0 : _cards.Length;
        _cards = _cards.IsDefaultOrEmpty ? [selector] : _cards.Add(selector);
    }

    internal void Append(CardSelector selector) =>
        _cards = _cards.IsDefaultOrEmpty ? [selector] : _cards.Insert(_groupStart, selector);

    internal CardSelector TakeCard()
    {
        if (_cards.IsDefaultOrEmpty)
            return null;
        var last = _cards[^1];
        _cards = _cards.RemoveAt(_cards.Length - 1);
        _groupStart = Math.Min(_groupStart, _cards.Length);
        return last;
    }

    internal readonly CardSelector MaterialsFor(int hint)
    {
        if (_materialHint != 0)
            return hint == _materialHint ? _materials : null;
        return hint is 0 or HintMsg.FusionMaterial or HintMsg.SynchroMaterial or HintMsg.XyzMaterial
            or HintMsg.LinkMaterial or HintMsg.Release or HintMsg.Tribute ? _materials : null;
    }

    internal readonly bool HasCardsFor(int hint) => !_cards.IsDefaultOrEmpty || MaterialsFor(hint) != null;

    internal readonly bool CommitsTeammateMaterials(ExecutorSelections previous) =>
        _materials != previous._materials && _materials is { OnlyTeammateCards: true };

    internal void SetMaterials(CardSelector selector, int hint)
    {
        _materials = selector;
        _materialHint = hint;
    }

    internal void Enqueue(CardPosition position) =>
        _positions = (_positions ?? ImmutableQueue<CardPosition>.Empty).Enqueue(position);

    internal CardPosition TakePosition()
    {
        if (!HasPosition)
            return CardPosition.FaceUpAttack;
        _positions = _positions.Dequeue(out var position);
        return position;
    }

    internal void SetAttributes(ImmutableArray<CardAttribute> values) => _attributes = values;
    internal void SetRaces(ImmutableArray<CardRace> values) => _races = values;

    internal IList<CardAttribute> TakeAttributes(int count, IList<CardAttribute> available) =>
        ChooseFlags(count, available, ref _attributes);

    internal IList<CardRace> TakeRaces(int count, IList<CardRace> available) =>
        ChooseFlags(count, available, ref _races);

    private static IList<T> ChooseFlags<T>(int count, IList<T> available, ref ImmutableArray<T> preferred)
    {
        var values = preferred.IsDefault ? ImmutableArray<T>.Empty : preferred;
        preferred = default;
        return values.Where(available.Contains).Concat(available).Distinct().Take(count).ToList();
    }
}
