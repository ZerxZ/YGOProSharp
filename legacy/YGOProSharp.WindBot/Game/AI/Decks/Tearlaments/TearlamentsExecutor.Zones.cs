namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private bool IsAvailableZone(int seq)
    {
        ClientCard card = Bot.MonsterZone[seq];
        if (seq == 5 || seq == 6)
        {
            ClientCard card1 = Bot.MonsterZone[5];
            ClientCard card2 = Bot.MonsterZone[6];
            if (card1 != null && card1.Controller == 0 && avoidLinking.Contains(card1.Id)) return false;
            if (card2 != null && card2.Controller == 0 && avoidLinking.Contains(card2.Id)) return false;
        }
        if (card == null) return true;
        if (card.Controller != 0) return false;
        if (card.IsFacedown()) return false;
        if (card.IsDisabled()) return true;
        if (card.Id == CardId.SprightElf && summon_SprightElf) return false;
        if (avoidLinking.Contains(card.Id)) return false;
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
        link_card = null;
        if ((zones & Zones.z0) > 0 && IsAvailableZone(0)) return GetZoneLinkCards(0);
        if ((zones & Zones.z1) > 0 && IsAvailableZone(1)) return GetZoneLinkCards(1);
        if ((zones & Zones.z2) > 0 && IsAvailableZone(2)) return GetZoneLinkCards(2);
        if ((zones & Zones.z3) > 0 && IsAvailableZone(3)) return GetZoneLinkCards(3);
        if ((zones & Zones.z4) > 0 && IsAvailableZone(4)) return GetZoneLinkCards(4);
        if (IsAvailableZone(5)) return GetZoneLinkCards(5);
        if (IsAvailableZone(6)) return GetZoneLinkCards(6);
        return false;
    }

    private bool GetZoneLinkCards(int index)
    {
        if (index >= Bot.MonsterZone.Count()) index = 0;
        link_card = Bot.MonsterZone[index];
        return true;
    }
}
