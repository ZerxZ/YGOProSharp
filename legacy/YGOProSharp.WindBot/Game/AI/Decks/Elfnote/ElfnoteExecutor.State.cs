namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    const int SetcodeElvenotes = 0x1d8;
    const int SetcodeJailGod = 0x1ce;
    const int SetcodeTimeLord = 0x4a;
    const int SetcodeOrcust = 0x11b;
    const int SetcodePhantomKnight = 0xdb;
    const int SetcodeHorus = 0x19d;
    const int HintTimingMainEnd = 0x4;

    List<int> NotToNegateIdList = new List<int>
    {
        58699500, 20343502, 25451383, 19403423
    };
    List<int> NotToDestroySpellTrap = new List<int> { 50005218, 6767771 };

    List<int> targetNegateIdList = new List<int>
    {
        _CardId.EffectVeiler, _CardId.InfiniteImpermanence, _CardId.GhostMournerMoonlitChill, _CardId.BreakthroughSkill, 74003290, 67037924,
        9753964, 66192538, 23204029, 73445448, 35103106, 30286474, 45002991, 5795980, 38511382, 53742162, 30430448
    };
    int summonCount = 1;

    // Innocent Art search is once per copy. Track it for cost / Gate wait only; OnMove
    // resets when our copy relocates. InnocentArtActivate must not gate on this flag.
    bool artSearched = false;
    private readonly ElfnoteWhite10Plan _white10 = new();

    // Red Field negate is chosen at resolution. Keep the intended target here, not in
    // currentNegateCardList, so Ancient Fish can skip it without Red Field YesNo/Disable skipping it too.
    ClientCard redFieldPendingNegateTarget = null;

    // Veiler: remember the intended target at activation, commit to currentNegateCardList only after select.
    ClientCard preferNegateCard = null;

    // Rule 1: this-turn NS chicken stays off z2 so Red/Blue/Yellow can take center.
    bool nsChickenOffCenterForWhite10 = false;

    // Rule 2: this chain, chicken +3 is eating a targeted center Elvenotes.
    bool chickenDodgeSynchroThisChain = false;
    int chickenDodgeSynchroCardId = 0;

    // Accel ② picked Formula/White7: synchro materials must be chicken+Wind from the live candidate list.
    bool accel2PreferWindChicken = false;

    // Jail Gate spell resolved in Main Phase (not negated). Attack lock; activation still uses activatedCardIdList.
    bool jailGateResolvedThisTurn = false;
    List<ClientCard> currentNegateCardList = new List<ClientCard>();
    List<ClientCard> currentDestroyCardList = new List<ClientCard>();
    List<int> activatedCardIdList = new List<int>();

    // Red/Blue/Yellow inherent hand SS is once per name (oath). Not a full this-turn SS log.
    List<int> spSummonedCardIdList = new List<int>();
    List<ClientCard> enemyPlaceThisTurn = new List<ClientCard>();

    // Medius SS'd by its own GY ② leaves the field to banish unless Iron Wall / Lancea.
    List<ClientCard> mediusSsByOwnGyEffect = new List<ClientCard>();
}
