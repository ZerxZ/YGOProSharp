namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private const int SetcodeRadiantTyphoon = 0x1d1;
    private bool _usedMeghalaDeckSummon;
    private bool _usedMeghalaHandSummon;
    private bool _usedFonixHandSummon;
    private bool _usedVortexHandSummon;
    private bool _usedFonixFieldEffect;
    private bool _usedVortexFieldEffect;
    private bool _usedSwenHandSummon;
    private bool _usedDachsHandSummon;
    private bool _usedDachsSearch;
    private bool _usedSwenSearch;
    private bool _usedKroseaSearch;
    private readonly RadiantQuickPlayChoices _quickPlay = new();
    private bool _seaSpiritSummoned;
    private bool _marineQuickPlayTriggerPending;
    private bool _marineTrapPlacementPending;
    private bool _marineTrapPlacementResolvedThisTurn;
    private bool _marineMandatePayoffSecured;
    private bool _fonixMstTriggerPending;
    private bool _vortexMstTriggerPending;
    private bool _enemyDrollResolved;
    private bool _botDrawHandTrapResolved;
    private bool _enemyPuruliaResolved;
    private bool _enemyMaxxCResolved;
    private bool _enemyFuwalosResolved;
    private bool _botSummonedFromHandAfterPurulia;
    private bool _mustStartMain1WithMonsterSummon;
    private bool _mstOfferedInCurrentChainSelection;
    private bool _radiantQuickPlayOfferedInCurrentChainSelection;
    private bool _selectingGallantThiefTributes;
    private bool _skipGallantThiefSummonThisTurn;
    private ClientCard _fallenDodgeTarget;
    private ClientCard _mysticalSpaceTyphoonTarget;
    private ClientCard _mandateNegationTarget;
    private int _dropletCostCount;
    private int _favoriteHEROFusionTargetId;
    private readonly HashSet<int> _activatedRadiantCardsThisTurn = new HashSet<int>();
    private readonly HashSet<ClientCard> _botFacedownSpellsSetFromGrave =
        new HashSet<ClientCard>();
}
