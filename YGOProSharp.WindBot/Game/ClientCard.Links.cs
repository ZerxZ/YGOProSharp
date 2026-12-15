namespace WindBot.Game;

public partial class ClientCard
{
    public bool HasLinkMarker(int dir) => (LinkMarker & dir) != 0;

    public bool HasLinkMarker(CardLinkMarker dir) => HasLinkMarker((int)dir);

    public int GetLinkedZones()
    {
        if (!HasType(CardType.Link) || Location != CardLocation.MonsterZone || !IsFaceup() || (uint)Sequence >= 7)
            return 0;

        int zones = 0;
        if (Sequence < 5)
        {
            if (Sequence > 0 && HasLinkMarker(CardLinkMarker.Left)) zones |= 1 << (Sequence - 1);
            if (Sequence < 4 && HasLinkMarker(CardLinkMarker.Right)) zones |= 1 << (Sequence + 1);
            // 共享格在双方视角分别是 5、6 号和 6、5 号。
            if (PointsUpTo(1)) zones |= (1 << 5) | (1 << 22);
            if (PointsUpTo(3)) zones |= (1 << 6) | (1 << 21);
            return zones;
        }

        // 额外怪兽区位于第 1、3 列。对方从右往左计数，存入高 16 位。
        int column = Sequence == 5 ? 1 : 3;
        int opposite = 16 + 4 - column;
        if (HasLinkMarker(CardLinkMarker.BottomLeft)) zones |= 1 << (column - 1);
        if (HasLinkMarker(CardLinkMarker.Bottom)) zones |= 1 << column;
        if (HasLinkMarker(CardLinkMarker.BottomRight)) zones |= 1 << (column + 1);
        if (HasLinkMarker(CardLinkMarker.TopLeft)) zones |= 1 << (opposite + 1);
        if (HasLinkMarker(CardLinkMarker.Top)) zones |= 1 << opposite;
        if (HasLinkMarker(CardLinkMarker.TopRight)) zones |= 1 << (opposite - 1);
        return zones;
    }

    private bool PointsUpTo(int column) => (column - Sequence) switch
    {
        -1 => HasLinkMarker(CardLinkMarker.TopLeft),
        0 => HasLinkMarker(CardLinkMarker.Top),
        1 => HasLinkMarker(CardLinkMarker.TopRight),
        _ => false
    };
}
