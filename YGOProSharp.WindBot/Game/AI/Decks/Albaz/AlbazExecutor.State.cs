namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    const int SetcodeTimeLord = 0x4a;
    const int SetcodePhantom = 0xdb;
    const int SetcodeOrcust = 0x11b;
    const int SetcodeBranded = 0x15d;
    const int SetcodeDespain = 0x164;
    const int SetcodeBystial = 0x188;
    const int SetcodeHorus = 0x19d;
    const int hintTimingMainEnd = 0x4;
    const int hintBattleStart = 0x8;
    List<int> notToNegateIdList = new List<int>{
        58699500, 20343502, CardId.AlbionTheShroudedDragon, 19403423
    };

    List<int> cannotBeFusionMaterialIdList = new List<int>
    {
        CardId.AlbaLenatusTheAbyssDragon, CardId.AlbionTheSanctifireDragon, 79229522, 65029288, 30864377, 33964637, 87116928, 13735899, 28226490, 80453041,
        _CardId.EaterOfMillions, 2992467, 16366810, 40217358, 47346782, 50893987, 71459017, 84433295, 85101097
    };

    List<int> albazFusionMonster = new List<int>
    {
        CardId.TitanikladTheAshDragon, CardId.SprindTheIrondashDragon, CardId.AlbionTheBrandedDragon, CardId.LubellionTheSearingDragon, CardId.AlbaLenatusTheAbyssDragon,
        CardId.MirrorjadeTheIcebladeDragon, CardId.RindbrummTheStrikingDragon, CardId.AlbionTheSanctifireDragon
    };
    List<int> dangerousDragonIdList = new List<int> { 27548199, 92892239, 98630720, 9753964, 99585850, 24361622, 27572350, 69120785, 96402918, 74294676, 42752141, 18511599, 35103106, 26268488 };
    List<int> notToDestroySpellTrap = new List<int> { 50005218, 6767771 };
    List<int> targetNegateIdList = new List<int> {
        _CardId.EffectVeiler, _CardId.InfiniteImpermanence, CardId.GhostMournerMoonlitChill, _CardId.BreakthroughSkill, 74003290, 67037924,
        9753964, 66192538, 23204029, 73445448, 35103106, 30286474, 45002991, 5795980, 38511382, 53742162, 30430448
    };
    bool summoned = false;
    bool enemyActivateInfiniteImpermanenceFromHand = false;
    bool theBystialLubellionSelecting = false;
    bool albionTheShroudedDragonSelecting = false;
    bool nadirActivated = false;
    bool fusionToGYFlag = false;
    bool spSummoningAlbaz = false;
    int cartesiaSummonGoal = 0;
    int sanctifireSelectPositionCount = 0;
    int quemSummonFlag = 0;
    List<ClientCard> cartesiaMaterialList = new List<ClientCard>();
    List<ClientCard> brandedInRedMaterialList = new List<ClientCard>();
    List<int> infiniteImpermanenceList = new List<int>();
    List<ClientCard> currentNegateCardList = new List<ClientCard>();
    List<ClientCard> currentDestroyCardList = new List<ClientCard>();
    List<ClientCard> sendToGYThisTurn = new List<ClientCard>();
    List<int> activatedCardIdList = new List<int>();
    ClientCard fusionTarget = null;
    List<ClientCard> selectedFusionMaterial = new List<ClientCard>();
    List<ClientCard> enemyPlaceThisTurn = new List<ClientCard>();
}
