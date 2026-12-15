namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    const int attrbuteLightDark = (int)CardAttribute.Light | (int)CardAttribute.Dark;
    const int SetcodeTimeLord = 0x4a;
    const int SetcodeAtlantean = 0x77;
    const int SetcodeInfernoid = 0xbb;
    const int SetcodeMajespecter = 0xd0;
    const int SetcodePhantomKnight = 0x10db;
    const int SetcodeSkyStriker = 0x115;
    const int SetcodeOrcust = 0x11b;
    const int SetcodeSangen = 0x1a9;
    const int SetcodeTenpaiDragon = 0x1aa;
    const int SetcodeBranded = 0x15d;
    const int SetcodeFloowandereeze = 0x16d;
    const int SetcodeLabrynth = 0x17e;
    const int SetcodeTearlaments = 0x181;
    const int SetcodeKashtira = 0x189;
    const int SetcodeHorus = 0x19d;
    const int SetcodeRyzeal = 0x1be;
    const int hintTimingMainEnd = 0x4;

    List<int> NotToNegateIdList = new List<int>
    {
        58699500, 20343502, 25451383, 19403423
    };

    List<int> AlbazFusionList = new List<int>
    {
        // Don't add Fusion monsters commonly used outside Branded, such as Albion.
        1906812, 38811586, 44146295, 51409648, 70534340
    };
    List<int> NotToDestroySpellTrap = new List<int> { 50005218, 6767771 };
    List<int> targetNegateIdList = new List<int> {
        _CardId.EffectVeiler, _CardId.InfiniteImpermanence, _CardId.GhostMournerMoonlitChill, _CardId.BreakthroughSkill, CardId.MereologicAggregator, 74003290, 67037924,
        9753964, 66192538, 23204029, 73445448, 35103106, 30286474, 45002991, 5795980, 38511382, 53742162, 30430448
    };
    List<int> NeedIceToSolveIdList = new List<int> { 80978111, 87170768 };
    List<ClientCard> currentCanActivateEffect = new List<ClientCard>();
    int maxSummonCount = 1;
    int summonCount = 1;
    bool botActivateMulcharmy = false;
    bool botSolvingCross = false;

    // Do not scan Branded setcode directly: cards such as Fallen & Ecclesia also belong to other strategies.
    List<int> CheckSetcodeList = new List<int> { SetcodePhantomKnight, SetcodeOrcust, SetcodeAtlantean, SetcodeRyzeal, SetcodeTenpaiDragon, SetcodeSangen,
        SetcodeInfernoid, SetcodeSkyStriker, SetcodeLabrynth, SetcodeTearlaments, SetcodeKashtira };
    List<int> CheckBotSolvedList = new List<int> { _CardId.MaxxC, _CardId.MulcharmyPurulia, _CardId.MulcharmyFuwalos, _CardId.MulcharmyNyalus,
        CardId.AbyssDweller, _CardId.EvilswarmExcitonKnight, CardId.RyzealPlugIn };
    ClientCard deadnaderDestroySelf = null;
    List<ClientCard> currentNegateCardList = new List<ClientCard>();
    List<ClientCard> currentDestroyCardList = new List<ClientCard>();
    List<int> activatedCardIdList = new List<int>();
    List<int> spSummonedCardIdList = new List<int>();
    List<int> botSolvedCardIdList = new List<int>();
    List<ClientCard> enemyPlaceThisTurn = new List<ClientCard>();
    List<ClientCard> summonThisTurn = new List<ClientCard>();
    List<ClientCard> hardToDestroyCardList = new List<ClientCard>();
    List<ClientCard> cannotDestroyCardList = new List<ClientCard>();
    Dictionary<int, HashSet<int>> enemyDeckTypeRecord = new Dictionary<int, HashSet<int>>();
}
