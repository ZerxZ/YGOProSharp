namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    const int SetcodeTimeLord = 0x4a;
    const int SetcodePhantom = 0xdb;
    const int SetcodeOrcust = 0x11b;
    const int SetcodeDogmatika = 0x145;
    const int hintTimingMainEnd = 0x4;
    const int hintDamageStep = 0x2000;
    private readonly List<int> notToNegateIdList = new List<int>{
        58699500, 20343502
    };
    private readonly List<int> discardEnemyExtraIdList = new List<int>{
        _CardId.DivineArsenalAAZEUS_SkyThunder, CardId.SPLittleKnight, CardId.Number41BagooskatheTerriblyTiredTapir,
        70534340, 60465049, 24094258, 86066372
    };
    private readonly List<int> currentNegatingIdList = new List<int>();
    bool summoned = false;
    private readonly List<int> activatedCardIdList = new List<int>();
    private readonly List<ClientCard> currentNegateMonsterList = new List<ClientCard>();
    private readonly List<ClientCard> currentDestroyCardList = new List<ClientCard>();
    private readonly List<int> discardExtraThisTurn = new List<int>();
    int banSpSummonFromExTurn = 0;
    private readonly List<ClientCard> activatedMatrixList = new List<ClientCard>();
    private readonly List<int> maximusDiscardExtraIdList = new List<int>();
    bool checkedEnemyExtra = false;
    bool matrixActivating = false;
    bool avoid2Monster = true;
    bool confirmLink2 = false;
    int omegaActivateCount = 0;
    int enemySpSummonFromExLastTurn = 0;
    int enemySpSummonFromExThisTurn = 0;
    bool enemySpSummonFromDeck = false;
    bool enemySpSummonFromExtra = false;
}
