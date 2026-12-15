namespace WindBot.Game.AI.Decks;

internal partial class BE2025Executor
{
    private static readonly int[] PreferDiscard =
    {
        CardId.TrueLight,
        CardId.MulcharmyFuwalos,
        CardId.NibiruThePrimalBeing,
        CardId.BlueEyesChaosMAXDragon,
        CardId.BlueEyesJetDragon,
        CardId.Gogo,
        CardId.BlueEyesWhiteDragon,
        CardId.MaidenOfWhite,
        CardId.DeepEyes,
        _CardId.InfiniteImpermanence,
        CardId.EffectVeiler,
        _CardId.AshBlossom,
        _CardId.CrossoutDesignator,
        _CardId.CalledByTheGrave,
        _CardId.MaxxC
    };
    const int SetcodeMaliss = 0x1bf;
    const int SetcodeTimeLord = 0x4a;
    List<int> notToNegateIdList = new List<int> { 58699500, 20343502, 19403423 };
    List<int> notToDestroySpellTrap = new List<int> { 50005218, 6767771 };

    //Flags
    int myTurnCount = 0;
    int normalSummon = 0;
    bool useDeepEyes = false;
    bool useMaidenSearch = false;
    bool useWishes = false;
    bool needBE = false;
    bool nsSage = false;
    bool ActivateSpiritWithEyesOfBlue = false;
    bool SSMaiden = false;
    bool maidenRebornThisTurn = false;
    List<ClientCard> currentNegateCardList = new List<ClientCard>();
    List<ClientCard> currentDestroyCardList = new List<ClientCard>();
    List<ClientCard> enemyPlaceThisTurn = new List<ClientCard>();
}
