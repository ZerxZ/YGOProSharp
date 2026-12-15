namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    const int SetcodeTimeLord = 0x4a;
    const int SetcodeSacredBeast = 0x1144;
    List<int> notToNegateIdList = new List<int> { 58699500, 20343502, 19403423 };
    List<int> notToDestroySpellTrap = new List<int> { 50005218, 6767771 };
    List<ClientCard> currentNegateCardList = new List<ClientCard>();
    List<ClientCard> currentDestroyCardList = new List<ClientCard>();
    List<ClientCard> enemyPlaceThisTurn = new List<ClientCard>();
    int myTurnCount = 0;
    bool useHamonSearchEffectAlready = false;
    bool useLightningCrash = false;
    int paradise = 3;
    bool normalSummon = false;
    bool useRaviel = false;
    bool useOchestFromField = false;

    //bool useOchestFromGY = false;
    bool Martyrx3 = false;
    bool unleashingHamonLinePlan = false;
    int fallenParadiseCostCode = 0;
    int fallenParadiseTarget = 0;
    bool resolvingColossusSummon = false;
    bool resolvingSPLittleKnightSummon = false;
    List<ClientCard> spLittleKnightMaterialPlan = new List<ClientCard>();
    bool resolvingRank10Summon = false;
    List<ClientCard> rank10MaterialPlan = new List<ClientCard>();
    bool resolvingGustavRocketSummon = false;
    ClientCard gustavRocketDiscardPlan = null;
    bool gustavRocketDiscardSelected = false;
    bool gustavRocketMaxSelected = false;
}
