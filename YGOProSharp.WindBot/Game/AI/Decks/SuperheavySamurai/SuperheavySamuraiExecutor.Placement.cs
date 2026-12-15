namespace WindBot.Game.AI.Decks;

public partial class SuperheavySamuraiExecutor
{
    public override bool OnSelectHand()
    {
        return true;
    }

    private bool MonsterRepos() => Card.IsFacedown() ||
        (Card.IsFaceup() && Card.IsAttack() && AttacksInDefense(Card.Id));

    private static bool AttacksInDefense(int id) => id is CardId.Masurawo or CardId.Sarutobi;
    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions) =>
        AttacksInDefense(cardId) && positions.Contains(CardPosition.FaceUpDefence)
            ? CardPosition.FaceUpDefence : 0;

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player != 0 || location != CardLocation.MonsterZone)
            return base.OnSelectPlace(cardId, player, location, available);

        // 给案山子与路径灵保留箭头指向的主怪兽区。
        int preferred = cardId switch
        {
            CardId.Scarecrow => ChooseLinkZone(available, 2, preferRight: false),
            CardId.Genius => ChooseLinkZone(available, 4, preferRight: true),
            CardId.Unicorn or CardId.Elf or CardId.IP => FirstFreeZone(available, Zones.z6, Zones.z5),
            CardId.Regulus or CardId.GearGigant => available & Zones.z3,
            _ => FirstFreeZone(available, Zones.z1, Zones.z4, Zones.z2, Zones.z3, Zones.z0)
        };
        return preferred != 0 ? preferred : base.OnSelectPlace(cardId, player, location, available);
    }

    private static int FirstFreeZone(int available, params int[] order) =>
        order.FirstOrDefault(zone => (available & zone) != 0);

    private int ChooseLinkZone(int available, int rightArrow, bool preferRight)
    {
        if (HasMovableMonster(rightArrow)) available &= ~Zones.z6;
        if (HasMovableMonster(0)) available &= ~Zones.z5;
        return preferRight ? FirstFreeZone(available, Zones.z6, Zones.z5)
            : FirstFreeZone(available, Zones.z5, Zones.z6);
    }

    private bool HasMovableMonster(int zone) =>
        Bot.MonsterZone[zone] is { Controller: 0 } monster && !IsEndBoardMonster(monster.Id);
}
