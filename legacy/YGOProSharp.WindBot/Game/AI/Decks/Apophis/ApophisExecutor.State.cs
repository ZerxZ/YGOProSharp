namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    List<int> NotToNegateIdList = new List<int>
    {
        58699500, 20343502, 25451383, 19403423
    };
    List<int> solemnReportBanishIdList = new List<int> {
        _CardId.MysticalSpaceTyphoon, 63166095, 9726840, 5380979, 92714517, 6153210, 32548318, 30271097, 45171524, 81560239
    };
    const int hintTimingMainEnd = 0x4;
    const int hintToHand = 0x200000;
    int maxSummonCount = 1;
    int summonCount = 1;
    bool enemyActivateMonsterEffectFromHandGrave = false;
    int songsOfTheDominatorsResolvedCount = 0;
    bool activatingLodeSpSummonEffect = false;
    bool lodeSpSummonEffectResolved = false;
    bool songsOfTheDominatorsActivatedFromHand = false;
    List<ClientCard> currentNegateCardList = new List<ClientCard>();
    List<int> activatedCardIdList = new List<int>();
    List<ClientCard> enemyPlaceThisTurn = new List<ClientCard>();
    List<ClientCard> summonThisTurn = new List<ClientCard>();
    List<ClientCard> placedThisTurn = new List<ClientCard>();
    List<ClientCard> activatedDivineSerpent1stList = new List<ClientCard>();
    List<ClientCard> activatedDivineSerpent2ndList = new List<ClientCard>();
    int anubisTheLastJudgeSpSummoningStep = 0;
    int SPLittleKnightRemoveStep = 0;
    int currentSummoningCount = 0;
}
