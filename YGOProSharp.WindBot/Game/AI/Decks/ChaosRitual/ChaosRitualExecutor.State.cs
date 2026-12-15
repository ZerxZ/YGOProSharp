namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private bool _selectingGallantThiefTributes;
    private bool _ownMonsterReleasedToGraveThisTurn;
    private bool _mindShufflePriorityOverrideApplied;
    private int _pendingMindShuffleSummonId;
    private readonly HashSet<ClientCard> _pendingMindShuffleReturnCards =
        new HashSet<ClientCard>();
    private bool _performedRitualSummonThisTurn;
    private readonly HashSet<ClientCard> _pendingReleaseCards =
        new HashSet<ClientCard>();
    private bool _enemyMaxxCResolved;
    private int _ritualSummonCountThisTurn;

    // Optional trigger prompts can arrive with a generic description. Keep
    // the successful normal-summon window separate from Celtic Mystic's
    // later ignition effect so the two effects cannot borrow each other's
    // strategic conditions.
    private bool _celticMysticDrawTriggerPending;

    // When Celtic Mystic is Special Summoned while another chain is
    // resolving, its summon-success trigger is offered only after that
    // chain ends. Preserve the pending flag across exactly that one chain
    // end; later stale windows may still clear it normally.
    private bool _preserveCelticMysticDrawTriggerAtChainEnd;

    // SelectUnselect asks for one material at a time. Once the current
    // selection is finishable, returning an empty selection confirms it;
    // without this state the executor can keep adding Graveyard monsters
    // after Kuriboh Guardian has already fulfilled the entire requirement.
    private bool _selectingLightAndDarknessRitualMaterials;

    // Black Chaos's Special Summon procedure is chainless. Restrict its
    // ToDeck selector to the action which actually armed it, otherwise an
    // unrelated chainless return-to-Deck prompt can consume this policy.
    private bool _selectingBlackChaosSpecialSummonReturn;

    // Spell Shattering Sword must directly follow the opponent's latest
    // chain link. Preserve that exact field monster through its option and
    // target prompts instead of scanning backwards through older links.
    private ClientCard _pendingSpellShatteringSwordMonsterTarget;
    private bool _pendingSpellShatteringSwordSpellDestroy;

    // Fydraulis reveals first and sends one of those revealed Synchros
    // later. Keep the intended payload name stable across both prompts.
    private int _pendingFydraulisSynchroToGraveId;

    // Fydraulis chooses the monster only while its non-targeting effect is
    // resolving. Reserve its best current target strategically when the
    // activation is accepted, so a later copy of The Fallen in the same
    // chain does not destroy the only useful monster first.
    private ClientCard _pendingFydraulisDestructionTarget;

    // Light and Darkness Ritual's Graveyard effect selects its second
    // return card while the card is still in the Graveyard. Keep that
    // selection reserved until the chain ends so Skull Archfiend cannot
    // activate its Graveyard effect in response and Special Summon itself
    // before the return resolves.
    private readonly HashSet<ClientCard> _pendingLightAndDarknessReturnCards =
        new HashSet<ClientCard>();
    private readonly HashSet<ClientCard> _reservedOpponentTargets =
        new HashSet<ClientCard>();

    // A search/set selection is made before the selected card necessarily
    // reaches the Hand or Spell Zone. Keep the card name reserved until the
    // current chain ends so another resolving effect cannot select the same
    // support card from the stale deck view.
    private readonly HashSet<int> _pendingDeckSearchIds =
        new HashSet<int>();
    private bool _pendingBlackChaosSupportSearch;

    // Keep a local count for Mind Shuffle copies that have entered our
    // Spell Zone. A few server/client message sequences leave the local
    // SpellZone card object temporarily stale after the card resolves;
    // the count prevents a later search effect from selecting a second
    // copy during that window.
    private int _mindShuffleFieldCount;
    private readonly HashSet<int> _activatedFirstEffectCardIdsThisTurn =
        new HashSet<int>();

    private readonly List<int> _mindShuffleSummonOrder = new List<int>
    {
        CardId.MagicianOfDarkChaosBlackChaos,
        CardId.BlackSkullDragonTheArchfiendDragonOfUnity,
        CardId.BlackLusterSoldierSoldierOfLightAndDarkness,
        CardId.BlackChaos
    };

    private readonly List<int> _mindShuffleReturnOrder = new List<int>
    {
        CardId.FydraulisHarmonia,
        CardId.BlackSkullDragonTheArchfiendDragonOfUnity,
        CardId.BlackLusterSoldierSoldierOfLightAndDarkness,
        CardId.MagicianOfDarkChaosBlackChaos,
        CardId.BlackChaos
    };
}
