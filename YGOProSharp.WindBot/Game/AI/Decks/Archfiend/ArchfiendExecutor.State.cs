namespace WindBot.Game.AI.Decks;

public partial class ArchfiendExecutor
{
    //Setcode
    const int SetcodeArchfiend = 0x45;
    const int SetcodeMaliss = 0x1bf;
    const int SetcodeTimeLord = 0x4a;
    List<int> notToNegateIdList = new List<int> { 58699500, 20343502, 19403423 };
    List<int> notToDestroySpellTrap = new List<int> { 50005218, 6767771 };

    private static readonly int[] PreferDiscard =
    {
        CardId.Playtime,
        CardId.Highness,
        CardId.Makourai,
        CardId.Usurpation,
        CardId.Royal,
        CardId.Strategy,
        CardId.RegenArch,
        CardId.Origin,
        CardId.SMSkull
    };

    //Flags
    int myTurnCount = 0;
    int summonCount = 1;
    const int hintTimingMainEnd = 0x4;
    const int hintToHand = 0x200000;
    List<ClientCard> currentNegateCardList = new List<ClientCard>();
    List<ClientCard> currentDestroyCardList = new List<ClientCard>();
    List<ClientCard> enemyPlaceThisTurn = new List<ClientCard>();
    List<int> activatedCardIdList = new List<int>();
}
