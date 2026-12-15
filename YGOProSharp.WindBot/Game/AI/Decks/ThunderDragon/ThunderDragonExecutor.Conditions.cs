namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private int GetRemainingThunderCount(bool isOnlyTunder = false)
    {
        int remaining = THUNDER_COUNTD - (isOnlyTunder ? 4 : 0);
        var known = Bot.Hand.Concat(Bot.SpellZone).Concat(Bot.MonsterZone).Concat(Bot.Graveyard).Concat(Bot.Banished);
        int seen = known.Count(c => c != null && c.HasRace(CardRace.Thunder) && !c.IsExtraCard()
            && (!isOnlyTunder || c.HasSetcode(0x11c)));
        return Math.Max(remaining - seen, 0);
    }

    private bool HasInZoneNoActivate(int cardId, CardLocation location, bool isFaceUp = false)
    {
        switch (location)
        {
            case CardLocation.Deck: if (!Bot.HasInDeck(cardId)) return false; break;
            case CardLocation.Hand: if (!Bot.HasInHand(cardId)) return false; break;
            case CardLocation.Grave: if (!Bot.HasInGraveyard(cardId)) return false; break;
            case CardLocation.Removed: if (!Bot.HasInBanished(cardId)) return false; break;
            case CardLocation.MonsterZone: if (!Bot.HasInMonstersZone(cardId, false, false, isFaceUp)) return false; break;
            default: return false;
        }
        switch (cardId)
        {
            case CardId.ThunderDragonroar: return !activate_ThunderDragonroar;
            case CardId.ThunderDragondark: return !activate_ThunderDragondark;
            case CardId.ThunderDragonhawk: return !activate_ThunderDragonhawk;
            case CardId.ThunderDragonmatrix: return !activate_ThunderDragonmatrix;
            case CardId.BystialDruiswurm: return !activate_BystialDruiswurm_hand;
            case CardId.BystialMagnamhut: return !activate_BystialMagnamhut_hand;
            case CardId.TheBystialLubellion: return !activate_TheBystialLubellion_hand;
            case CardId.BlackDragonCollapserpent: return !summon_BlackDragonCollapserpent;
            case CardId.WhiteDragonWyverburster: return !summon_WhiteDragonWyverburster;
            default: return false;
        }
    }

    private bool CheckHandThunder()
    {
        if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Hand)) return true;
        if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.Hand)) return true;
        if (HasInZoneNoActivate(CardId.ThunderDragonhawk, CardLocation.Hand)) return true;
        if (Bot.HasInHand(CardId.NormalThunderDragon)) return true;
        return false;
    }

    private IList<int> GetZoneRepeatCardsId(int att, IList<ClientCard> zoneCards, bool isFaceUp = false)
    {
        if (zoneCards.Count <= 0) return new List<int>() { -1 };
        IList<ClientCard> cards = zoneCards;
        if (att > 0) cards = cards.Where(card => card != null && card.HasAttribute((CardAttribute)att)).ToList();
        if (cards.Count <= 0) return new List<int>() { -1 };
        IList<int> cardsid = new List<int>();
        IList<int> res = new List<int>();
        foreach (var card in cards)
            if (card != null && !(!card.IsFaceup() & isFaceUp))
                cardsid.Add(card.Id);
        for (int i = 0; i < cardsid.Count; i++)
        {
            if (res.Contains(cardsid[i])) continue;
            int times = 0;
            for (int j = 0; j < cardsid.Count; j++)
            {
                if (times > 1) { res.Add(cardsid[i]); break; }
                if (cardsid[i] == cardsid[j]) ++times;
            }
        }
        if (res.Count <= 0) return new List<int>() { -1 };
        return res;
    }
}
