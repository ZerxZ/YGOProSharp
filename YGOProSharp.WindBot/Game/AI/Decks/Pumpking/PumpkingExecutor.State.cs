namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private readonly HashSet<int> activatedThisTurn = new HashSet<int>();
    private readonly List<ClientCard> currentNegateCardList = new List<ClientCard>();
    private bool dominusImpulseHandLock = false;
    private const int PumpkingHandMarker = CardId.PumpkingTheKingOfGraveGhosts + 1000;

    private enum PumpkingComboState
    {
        None,
        PreparingPumpking,
        HublotSummoned,
        HublotResolved,
        PumpkingReady,
        CallReady,
        PumpkingRevived,
        ChangshiSummoned,
        SamuelSummoned,
        SamuelRevived,
        GreatPumpkingSummoned,
        UndyingSummoned
    }

    private enum StrategicGoal
    {
        None,
        SecurePumpking,
        ProduceLevel6Bodies,
        CompleteNormalPumpkingRoute,
        CompleteUraraRoute,
        CompleteEldlichRoute,
        NegateImmediateThreat,
        RemoveImmediateThreat,
        BuildVarudras,
        EnableEldlichWithNormalZombie,
        PreserveEndboard
    }

    private enum ComboRoute
    {
        None,
        NormalPumpking,
        UraraRecovery,
        EldlichRank10,
        VarudrasExtension,
        BrickEldlich,
        PumpkingRecoveryLoop
    }

    private enum InterruptMode
    {
        Hold,
        SamuelReactiveNegate,
        SamuelReactiveReviveBeforeControl,
        SamuelPreemptNegate,
        SamuelPreemptSnakehair,
        SamuelPreemptMammoth,
        VarudrasHardNegate
    }

    private enum VarudrasDestroyMode
    {
        None,
        TriggeredEnemyRemoval,
        PostNegateRemoval
    }

    private enum SurplusRank6Plan
    {
        None,
        SheridanRemoval,
        LarsNegate,
        WollowPower
    }

    private sealed class InterruptPlan
    {
        public InterruptMode Mode;
        public ClientCard ChainSource;

        public ClientCard EnemyTarget;
        public ClientCard SamuelReviveTarget;
        public ClientCard SamuelDisableTarget;
        public ClientCard FollowUpTarget;
        public string Reason;
    }

    private PumpkingComboState pumpkingComboState = PumpkingComboState.None;
    private StrategicGoal currentStrategicGoal = StrategicGoal.None;
    private ComboRoute currentComboRoute = ComboRoute.None;
    private InterruptMode pendingInterruptMode = InterruptMode.Hold;
    private int plannedSamuelReviveId = 0;
    private bool plannedSamuelReviveResolved = false;
    private ClientCard freshEnemyMonster = null;
    private ClientCard freshEnemyFaceupCard = null;
    private bool enemyCommitmentWindow = false;
    private int enemyCommitmentTurn = -1;
    private ClientCard pendingSnakehairDisableTarget = null;
    private ClientCard pendingMammothDestroyTarget = null;
    private bool ectoplasmicSearchUsed = false;
    private bool pumpkingSearchSucceeded = false;
    private bool callSetByPumpking = false;
    private bool pumpkingHandEffectAttempted = false;
    private readonly PumpkingHandPlan _pumpkingHand = new();
    private bool pumpkingSummonEffectAttempted = false;
    private bool pumpkingSummonEffectResolved = false;
    private bool changshiMillAttempted = false;
    private bool changshiMillResolved = false;
    private bool samuelReviveResolved = false;
    private bool greatPumpkingSearchAttempted = false;
    private bool greatPumpkingSearchResolved = false;
    private bool greatPumpkingSearchWindowPending = false;
    private int selectedGreatPumpkingSearchId = 0;
    private bool greatPumpkingBounceAttempted = false;
    private bool greatPumpkingBounceResolved = false;
    private bool sheridanRemovalAttemptedThisTurn = false;
    private bool vampireGraceRouteActive = false;
    private bool vampireGraceReviveCommittedThisTurn = false;
    private bool zombieLockedThisTurn = false;
    private bool doomkingOptionPending = false;
    private bool doomkingPreferNegate = false;
    private VarudrasDestroyMode pendingVarudrasDestroyMode = VarudrasDestroyMode.None;
    private ClientCard pendingVarudrasDestroyTarget = null;
    private ClientCard varudrasNegatedChainSource = null;
    private bool varudrasNegatedSourceWasAlreadyFaceup = false;
    private readonly List<ClientCard> opponentFaceupBeforeCurrentChain =
        new List<ClientCard>();
    private bool samuelReviveSelectionPending = false;
    private bool samuelOwnTurnValueRevivePending = false;
    private bool reverieOverlaySelectionPending = false;
    private bool samuelFieldEffectCommittedThisTurn = false;
    private bool samuelOpponentNegatePending = false;
    private ClientCard samuelNegateTarget = null;
    private bool mezukiReviveSelectionPending = false;
    private bool mezukiLevel6ExtensionPending = false;
    private bool armySpecialSummonEffectCommittedThisTurn = false;
    private bool eldlichHandSelectionPending = false;
    private bool eldlichHandCostPromptCompleted = false;
    private ClientCard pendingEldlichGraveFieldCost = null;
    private ClientCard freshSetCallByPumpkingInstance = null;
    private ClientCard spentDeltaFieldInstance = null;
    private ClientCard pendingDeltaTokenFieldInstance = null;
    private bool changshiHandRescueRouteActive = false;
    private bool changshiHandRescueEldlichLoaded = false;
    private bool ashReplayLineActive = false;
    private bool eldlichRouteActive = false;
    private bool eldlichRouteMarySummoned = false;
    private bool eldlichRouteRank10CommitPending = false;
    private bool flyingMaryEldlichReviveSelectionPending = false;
    private bool flyingMaryComebackPumpkingPending = false;
    private bool callReviveSelectionPending = false;
    private int plannedCallReviveId = 0;
    private ClientCard pendingInfiniteImpermanenceTarget = null;
    private bool samuelGraveRecycleSelectionPending = false;
    private ClientCard pendingUndyingTarget = null;
    private string lastSuckerMaterialPlanLog = null;
    private bool pumpkingStarterSeenThisDuel = false;
    private int selectedHublotSendId = 0;
    private int selectedHublotRecoverId = 0;
    private bool selectedHublotRecover = false;
    private int selectedHublotXyzId = 0;
    private int selectedChangshiMillId = 0;
    private int selectedDeltaSendId = 0;
    private int selectedFoolishBurialSendId = 0;
    private int selectedSamuelReviveId = 0;
    private int samuelRevivedCardId = 0;
    private int summonCount = 1;
}
