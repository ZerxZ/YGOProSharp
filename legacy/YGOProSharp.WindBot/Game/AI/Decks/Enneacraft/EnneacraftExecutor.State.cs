namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private enum TurnPlanStep
    {
        None,
        OpeningPreSearch,
        OpeningPreScale,
        OpeningFieldAccess,
        OpeningPolisReturn,
        OpeningPolisReturnPending,
        OpeningPostSearch,
        OpeningReverth,
        OpeningBoard,
        OpeningFinalScales,
        RecoverySearch,
        RecoveryReverth,
        RecoveryFieldAccess,
        RecoveryScale,
        RecoveryFlip,
        RecoveryPolisReturn,
        RecoveryBoard,
        RecoveryFinalScales,
        Complete
    }

    private enum SelectionMode
    {
        None,
        RevealThree,
        SearchOne,
        ScaleFromDeck,
        RecoverFromExtra,
        SpecialSet,
        ReverthShuffle,
        EnneapolisOpeningReturn,
        EnneapolisRecoveryReturn,
        EnneapolisFromDeckOrGrave,
        ResetSetFaceup,
        ReverthFlip,
        EnemyMonster,
        EnemySpellTrap,
        EnemyGraveOrBanished,
        AizaReturn
    }

    private enum OptionMode
    {
        None,
        ReverthGrave,
        EnneapolisDestination
    }

    private enum EnneapolisDestination
    {
        Hand,
        PendulumZone
    }

    private int ownTurnCount;
    private readonly HashSet<int> pendulumSearchAttempted = new HashSet<int>();
    private bool resetMainAttempted;
    private bool enneapolisReturnAttempted;
    private bool openingPairReturned;
    private int postReturnSearchAttempts;
    private bool reverthMainAttempted;
    private bool releaseMainAttempted;
    private bool releaseGravePending;
    private bool releaseGraveSelectionMade;
    private bool recoveryFlipStarted;
    private bool recoveryHadFacedownAtTurnStart;
    private bool recoveryReturnPending;
    private bool recoveryReturnResolved;
    private bool openingReturnPending;
    private int scaleRouteInterruptions;
    private bool scaleRouteAborted;
    private bool searchResolutionPending;
    private int searchResolutionSourceId;
    private int searchResolutionMovedId;
    private ClientCard searchResolutionSourceCard;
    private SelectionMode selectionMode;
    private OptionMode optionMode;
    private EnneapolisDestination enneapolisDestination;
    private int desiredSearchId;
    private bool pendingAstaOptionalBanish;
    private bool pendingTritoSpecialSet;
    private bool reverthGravePending;
    private readonly HashSet<ClientCard> monstersSetThisTurn = new HashSet<ClientCard>();
    private readonly HashSet<ClientCard> unresolvedRouteScalePlacements = new HashSet<ClientCard>();
    private readonly Dictionary<int, int> openingReturnExpected = new Dictionary<int, int>();
    private int openingReturnMovedCount;
    private readonly Dictionary<int, int> recoveryReturnExpected = new Dictionary<int, int>();
    private int recoveryReturnMovedCount;
    private readonly Dictionary<int, int> enemyGraveBehaviorScores = new Dictionary<int, int>();
    private readonly Dictionary<int, int> enemyGraveLastActivityTurn = new Dictionary<int, int>();
}
