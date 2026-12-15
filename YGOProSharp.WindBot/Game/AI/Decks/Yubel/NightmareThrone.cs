using Id = WindBot.Game.AI.Decks.YubelExecutor.CardId;

namespace WindBot.Game.AI.Decks.Yubel;

/// <summary>梦魇王座只在本方同一连锁环中接受检索，选卡后拒绝破坏。</summary>
internal sealed class NightmareThrone
{
    private enum Stage { Idle, Activated, Searching, Searched }

    private Stage _stage;
    private ChainInfo _searchLink;
    private int _preferred;

    public bool IsActive => _stage != Stage.Idle;

    public bool TryActivate(ClientField field, CardLocation location)
    {
        if (location == CardLocation.Hand && field.HasInSpellZone(Id.NIGHTMARE_THRONE))
            return false;

        _stage = Stage.Activated;
        _searchLink = null;
        _preferred = PreferredTarget(field);
        return true;
    }

    private static int PreferredTarget(ClientField field)
    {
        // 按手牌中尚缺的第一张展开件规划，卡组中的剩余数量只使用己方记录。
        if (!field.HasInHand(Id.SAMSARA_D_LOTUS))
            return field.HasInDeck(Id.SAMSARA_D_LOTUS) ? Id.SAMSARA_D_LOTUS : 0;
        if (!field.HasInHand(Id.DARK_BECKONING_BEAST))
            return field.HasInDeck(Id.DARK_BECKONING_BEAST) ? Id.DARK_BECKONING_BEAST : 0;
        return !field.HasInHand(Id.CHAOS_SUMMONING_BEAST) && field.HasInDeck(Id.CHAOS_SUMMONING_BEAST)
            ? Id.CHAOS_SUMMONING_BEAST : 0;
    }

    public bool ConfirmSearch(ChainInfo link)
    {
        // 同一环可能在给出候选前重复询问。检索后再询问的是是否破坏。
        if (ReferenceEquals(link, _searchLink))
            return _stage == Stage.Searching;

        _searchLink = link;
        _stage = Stage.Searching;
        return true;
    }

    public ClientCard Pick(ChainInfo link, IList<ClientCard> cards)
    {
        if (_stage != Stage.Searching || !ReferenceEquals(link, _searchLink))
            return null;

        var preferred = _preferred == 0 ? null : cards.FirstOrDefault(c => c.Id == _preferred);
        _stage = Stage.Searched;
        return preferred ?? cards.FirstOrDefault(c => YubelMaterials.IsYubel(c.Id)) ?? cards[0];
    }

    public void Reset()
    {
        _stage = Stage.Idle;
        _searchLink = null;
        _preferred = 0;
    }
}
