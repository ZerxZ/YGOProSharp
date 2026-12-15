namespace WindBot.Game;

/// <summary>经典协议的四字节卡片地址。超量素材借用宿主的格位，最后一字节为素材下标。</summary>
internal readonly record struct CardAddress(int Player, CardLocation Location, int Sequence, int Position)
{
    internal static CardAddress Decode(Duel duel, int address) =>
        new(duel.GetLocalPlayer((byte)address), (CardLocation)(byte)(address >> 8),
            (byte)(address >> 16), (byte)(address >> 24));

    internal bool IsMaterial => (Location & CardLocation.Overlay) != 0;
    internal bool IsFixed => Location is CardLocation.MonsterZone or CardLocation.SpellZone;
    internal CardLocation LogicalLocation => IsMaterial ? CardLocation.Overlay : Location;
    internal ClientCard Resolve(Duel duel) => duel.GetCard(Player, (int)Location, Sequence, Position);
    internal ClientCard Host(Duel duel) => duel.GetCard(Player, Location & ~CardLocation.Overlay, Sequence);

    internal bool IsValid(Duel duel)
    {
        if (Location is 0 or CardLocation.Overlay)
            return true;
        if ((uint)Player >= duel.Fields.Length)
            return false;
        var zone = Location & ~CardLocation.Overlay;
        var cards = duel.Fields[Player].CardsAt(zone);
        return cards != null && (zone is not (CardLocation.MonsterZone or CardLocation.SpellZone)
            || (uint)Sequence < cards.Count);
    }

    internal bool Matches(ClientCard card) =>
        card != null && card.Controller == Player && card.Location == Location && card.Sequence == Sequence;
}
