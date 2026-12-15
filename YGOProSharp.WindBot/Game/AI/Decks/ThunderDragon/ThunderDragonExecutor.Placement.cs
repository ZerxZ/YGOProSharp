namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private bool IsAvailableZone(int seq)
    {
        ClientCard card = Bot.MonsterZone[seq];
        if (seq == 5 && Bot.MonsterZone[6] != null && Bot.MonsterZone[6].Controller == 0) return false;
        if (seq == 6 && Bot.MonsterZone[5] != null && Bot.MonsterZone[5].Controller == 0) return false;
        if (card == null) return true;
        if (card.Controller != 0) return false;
        if (card.IsFacedown()) return false;
        if (card.IsDisabled()) return true;
        if (card.Id == CardId.ThunderDragonColossus
            || card.Id == CardId.ThunderDragonTitan
            || card.Id == CardId.UnderworldGoddessoftheClosedWorld
            || card.Id == CardId.MekkKnightCrusadiaAvramax
            || card.Id == CardId.AccesscodeTalker
            || (card.Id == CardId.BowoftheGoddess && card.Attack > 800)
            || (card.Id == CardId.UnionCarrier && summon_UnionCarrier)) return false;
        return true;
    }

    private bool IsAvailableLinkZone()
    {
        int zones = 0;
        List<ClientCard> cards = Bot.GetMonstersInMainZone().Where(card => card != null && card.IsFaceup()).ToList();
        foreach (var card in cards)
        {
            zones |= card.GetLinkedZones();
        }
        ClientCard e_card = Bot.MonsterZone[5];
        if (e_card != null && e_card.IsFaceup() && e_card.HasType(CardType.Link))
        {
            if (e_card.Controller == 0)
            {
                if (e_card.HasLinkMarker(CardLinkMarker.BottomLeft))
                    zones |= 1 << 0;
                if (e_card.HasLinkMarker(CardLinkMarker.Bottom))
                    zones |= 1 << 1;
                if (e_card.HasLinkMarker(CardLinkMarker.BottomRight))
                    zones |= 1 << 2;
            }
            if (e_card.Controller == 1)
            {
                if (e_card.HasLinkMarker(CardLinkMarker.TopLeft))
                    zones |= 1 << 2;
                if (e_card.HasLinkMarker(CardLinkMarker.Top))
                    zones |= 1 << 1;
                if (e_card.HasLinkMarker(CardLinkMarker.TopRight))
                    zones |= 1 << 0;
            }
        }
        e_card = Bot.MonsterZone[6];
        if (e_card != null && e_card.IsFaceup() && e_card.HasType(CardType.Link))
        {
            if (e_card.Controller == 0)
            {
                if (e_card.HasLinkMarker(CardLinkMarker.BottomLeft))
                    zones |= 1 << 2;
                if (e_card.HasLinkMarker(CardLinkMarker.Bottom))
                    zones |= 1 << 3;
                if (e_card.HasLinkMarker(CardLinkMarker.BottomRight))
                    zones |= 1 << 4;
            }
            if (e_card.Controller == 1)
            {
                if (e_card.HasLinkMarker(CardLinkMarker.TopLeft))
                    zones |= 1 << 4;
                if (e_card.HasLinkMarker(CardLinkMarker.Top))
                    zones |= 1 << 3;
                if (e_card.HasLinkMarker(CardLinkMarker.TopRight))
                    zones |= 1 << 2;
            }
        }
        zones &= 0x7f;
        if ((zones & Zones.z0) > 0 && IsAvailableZone(0)) return true;
        if ((zones & Zones.z1) > 0 && IsAvailableZone(1)) return true;
        if ((zones & Zones.z2) > 0 && IsAvailableZone(2)) return true;
        if ((zones & Zones.z3) > 0 && IsAvailableZone(3)) return true;
        if ((zones & Zones.z4) > 0 && IsAvailableZone(4)) return true;
        if (IsAvailableZone(5)) return true;
        if (IsAvailableZone(6)) return true;
        return false;
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player == 0 && location == CardLocation.MonsterZone)
        {
            if (place_CrossSheep)
            {
                place_CrossSheep = false;
                if ((Zones.z5 & available) > 0) return Zones.z5;
                if ((Zones.z6 & available) > 0) return Zones.z6;
            }
            if (place_ThunderDragonColossus)
            {
                place_ThunderDragonColossus = false;
                if (Bot.MonsterZone[5] != null && Bot.MonsterZone[5].IsCode(CardId.CrossSheep))
                {
                    if ((Zones.z0 & available) > 0) return Zones.z0;
                    if ((Zones.z2 & available) > 0) return Zones.z2;
                }
                if (Bot.MonsterZone[6] != null && Bot.MonsterZone[6].IsCode(CardId.CrossSheep))
                {
                    if ((Zones.z2 & available) > 0) return Zones.z2;
                    if ((Zones.z4 & available) > 0) return Zones.z4;
                }
                if ((Zones.z2 & available) > 0) return Zones.z2;
                if ((Zones.z0 & available) > 0) return Zones.z0;
                if ((Zones.z4 & available) > 0) return Zones.z4;
            }
            if (place_Link_4)
            {
                place_Link_4 = false;
                if ((Zones.z5 & available) > 0) return Zones.z5;
                if ((Zones.z6 & available) > 0) return Zones.z6;
            }
            if (Bot.MonsterZone[5] != null && Bot.MonsterZone[5].IsCode(CardId.CrossSheep))
            {
                if ((Zones.z0 & available) > 0 && Bot.MonsterZone[2] != null && Bot.MonsterZone[2].HasType(CardType.Fusion) && Bot.MonsterZone[2].IsFaceup()) return Zones.z0;
                if ((Zones.z2 & available) > 0 && Bot.MonsterZone[0] != null && Bot.MonsterZone[0].HasType(CardType.Fusion) && Bot.MonsterZone[0].IsFaceup()) return Zones.z2;
            }
            if (Bot.MonsterZone[6] != null && Bot.MonsterZone[6].IsCode(CardId.CrossSheep))
            {
                if ((Zones.z2 & available) > 0 && Bot.MonsterZone[4] != null && Bot.MonsterZone[4].HasType(CardType.Fusion) && Bot.MonsterZone[4].IsFaceup()) return Zones.z2;
                if ((Zones.z4 & available) > 0 && Bot.MonsterZone[2] != null && Bot.MonsterZone[2].HasType(CardType.Fusion) && Bot.MonsterZone[2].IsFaceup()) return Zones.z4;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }
}
