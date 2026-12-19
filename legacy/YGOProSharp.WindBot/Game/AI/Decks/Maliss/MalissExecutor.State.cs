namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    const int SetcodeMaliss = 0x1bf;
    const int SetcodeTimeLord = 0x4a;
    const int SetcodePhantom = 0xdb;
    const int SetcodeOrcust = 0x11b;
    const int SetcodeHorus = 0x19d;
    const int SetcodeDarkWorld = 0x6;
    const int SetcodeSkyStriker = 0x115;
    List<int> notToNegateIdList = new List<int> { 58699500, 20343502, 19403423 };
    List<int> notToDestroySpellTrap = new List<int> { 50005218, 6767771 };
    List<int> targetNegateIdList = new List<int> {
        _CardId.EffectVeiler, _CardId.InfiniteImpermanence, CardId.GhostMournerMoonlitChill, _CardId.BreakthroughSkill, 74003290, 67037924,
        9753964, 66192538, 23204029, 73445448, 35103106, 30286474, 45002991, 5795980, 38511382, 53742162, 30430448
    };

    // Maliss Flags
    bool usedNormalSummon = false;
    bool ssDormouse = false;
    bool ssWhiteRabbit = false;
    bool ssChessyCat = false;
    bool ssMarchHare = false;
    bool ActiveMarchHare = false;
    bool ssRRThisTurn = false;
    bool ssWBThisTurn = false;
    bool ssHCThisTurn = false;
    bool enemyActivateLancea = false;
    bool enemyActivateFuwalos = false;
    bool ActiveUnderground = false;
    bool blockWicckid = false;
    bool mtp07SetThisTurn = false;
    bool gwc06SetThisTurn = false;
    bool splashNegatedThisTurn = false;
    bool Allied_End = false;
    bool goldstart = false;
    bool undergroundstart = false;
    bool nsplan = false;
    bool nsBackupplan = false;
    bool NSDorMouse = false;
    int myTurnCount = 0;
    bool avoidLinkedZones = false;
    const int MZ0 = 1 << 0;
    const int MZ1 = 1 << 1;
    const int MZ2 = 1 << 2;
    const int MZ3 = 1 << 3;
    const int MZ4 = 1 << 4;
    const int EMZ_L = (1 << 5);
    const int EMZ_R = (1 << 6);
    const int EMZ_ALL = EMZ_L | EMZ_R;

    // Step Flag
    bool step1Done = false;
    bool step2Done = false;
    int lastRevivedIdBySplash = 0;
    bool madeIt3 = false;
    bool resultSuccessFlag = false;
    private bool _didSplashToRR;
    private bool _didRRtoWicckid;
    private bool _didSummonToWicckidArrow;

    private bool _preferWicckidArrows;
    private bool _rrSelfSSPlacing = false;
    private bool _oppJustActivatedPersistentSpell;
    private bool _oppJustSummoned;
    private bool _oppJustSet;
    private int _prefWindowTTL;
    private int _enemyMonsterCountSnap;
    private int _enemyFacedownSTSnap;

    //==================== Default code ====================
    bool enemyActivateMaxxC = false;
    int dimensionShifterCount = 0;
    List<ClientCard> currentNegateCardList = new List<ClientCard>();
    List<ClientCard> currentDestroyCardList = new List<ClientCard>();
    List<ClientCard> sendToGYThisTurn = new List<ClientCard>();
    List<int> activatedCardIdList = new List<int>();
    List<ClientCard> enemyPlaceThisTurn = new List<ClientCard>();
    List<ClientCard> escapeTargetList = new List<ClientCard>();
    List<ClientCard> summonThisTurn = new List<ClientCard>();
}
