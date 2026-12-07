namespace YGOProSharp.NativeApi.Kcg;

public enum KcgLogType
{
    Error = 0,
    FromScript = 1,
    ForDebug = 2,
    Undefined = 3
}

public enum KcgDuelCreationStatus
{
    Success = 0,
    NoOutput = 1,
    NotCreated = 2,
    NullDataReader = 3,
    NullScriptReader = 4,
    IncompatibleLuaApi = 5,
    NullRngSeed = 6
}

public enum KcgDuelStatus
{
    End = 0,
    Awaiting = 1,
    Continue = 2
}

[Flags]
public enum KcgLocation : uint
{
    None = 0,
    Deck = 0x01,
    Hand = 0x02,
    MZone = 0x04,
    SZone = 0x08,
    Grave = 0x10,
    Removed = 0x20,
    Extra = 0x40,
    Overlay = 0x80,
    OnField = MZone | SZone
}

[Flags]
public enum KcgPosition : uint
{
    None = 0,
    FaceupAttack = 0x1,
    FacedownAttack = 0x2,
    FaceupDefense = 0x4,
    FacedownDefense = 0x8,
    Faceup = FaceupAttack | FaceupDefense,
    Facedown = FacedownAttack | FacedownDefense,
    Attack = FaceupAttack | FacedownAttack,
    Defense = FaceupDefense | FacedownDefense
}

[Flags]
public enum KcgCardType : uint
{
    None = 0,
    Monster = 0x1,
    Spell = 0x2,
    Trap = 0x4,
    Normal = 0x10,
    Effect = 0x20,
    Fusion = 0x40,
    Ritual = 0x80,
    TrapMonster = 0x100,
    Spirit = 0x200,
    Union = 0x400,
    Gemini = 0x800,
    Tuner = 0x1000,
    Synchro = 0x2000,
    Token = 0x4000,
    Maximum = 0x8000,
    QuickPlay = 0x10000,
    Continuous = 0x20000,
    Equip = 0x40000,
    Field = 0x80000,
    Counter = 0x100000,
    Flip = 0x200000,
    Toon = 0x400000,
    Xyz = 0x800000,
    Pendulum = 0x1000000,
    SpecialSummon = 0x2000000,
    Link = 0x4000000
}

[Flags]
public enum KcgAttribute : uint
{
    None = 0,
    Earth = 0x01,
    Water = 0x02,
    Fire = 0x04,
    Wind = 0x08,
    Light = 0x10,
    Dark = 0x20,
    Divine = 0x40,
    /// <summary>
    /// KCG / zdiy 扩展冥属性 (<c>ATTRIBUTE_HADES = 0x80</c>)。
    /// </summary>
    Hades = 0x80,
    All = Earth | Water | Fire | Wind | Light | Dark | Divine | Hades
}

/// <summary>
/// KCG 64 位怪兽种族位掩码（含 Rush Duel 扩展种族与 Yokai 64 位标志）。
/// </summary>
[Flags]
public enum KcgRace : ulong
{
    None = 0,
    Warrior = 0x1UL,
    Spellcaster = 0x2UL,
    Fairy = 0x4UL,
    Fiend = 0x8UL,
    Zombie = 0x10UL,
    Machine = 0x20UL,
    Aqua = 0x40UL,
    Pyro = 0x80UL,
    Rock = 0x100UL,
    WingedBeast = 0x200UL,
    Plant = 0x400UL,
    Insect = 0x800UL,
    Thunder = 0x1000UL,
    Dragon = 0x2000UL,
    Beast = 0x4000UL,
    BeastWarrior = 0x8000UL,
    Dinosaur = 0x10000UL,
    Fish = 0x20000UL,
    SeaSerpent = 0x40000UL,
    Reptile = 0x80000UL,
    Psychic = 0x100000UL,
    Divine = 0x200000UL,
    CreatorGod = 0x400000UL,
    Wyrm = 0x800000UL,
    Cyberse = 0x1000000UL,
    Illusion = 0x2000000UL,
    Cyborg = 0x4000000UL,
    MagicalKnight = 0x8000000UL,
    HighDragon = 0x10000000UL,
    OmegaPsychic = 0x20000000UL,
    CelestialWarrior = 0x40000000UL,
    Galaxy = 0x80000000UL,
    Yokai = 0x4000000000000000UL
}

[Flags]
public enum KcgQueryFlags : uint
{
    None = 0,
    Code = 0x1,
    Position = 0x2,
    Alias = 0x4,
    Type = 0x8,
    Level = 0x10,
    Rank = 0x20,
    Attribute = 0x40,
    Race = 0x80,
    Attack = 0x100,
    Defense = 0x200,
    BaseAttack = 0x400,
    BaseDefense = 0x800,
    Reason = 0x1000,
    ReasonCard = 0x2000,
    EquipCard = 0x4000,
    TargetCard = 0x8000,
    OverlayCard = 0x10000,
    Counters = 0x20000,
    Owner = 0x40000,
    Status = 0x80000,
    IsPublic = 0x100000,
    LScale = 0x200000,
    RScale = 0x400000,
    Link = 0x800000,
    IsHidden = 0x1000000,
    Cover = 0x2000000,
    End = 0x80000000
}

/// <summary>
/// KCG 64 位对局规则标志（对应 knight00/ocgcore-KCG ocgapi_constants.h DUEL_*，含 <see cref="TagNoSwap"/>）。
/// </summary>
[Flags]
public enum KcgDuelFlags : ulong
{
    None = 0,
    TestMode = 0x01UL,
    AttackFirstTurn = 0x02UL,
    UseTrapsInNewChain = 0x04UL,
    SixStepBattleStep = 0x08UL,
    PseudoShuffle = 0x10UL,
    TriggerWhenPrivateKnowledge = 0x20UL,
    SimpleAi = 0x40UL,
    Relay = 0x80UL,
    OcgObsoleteIgnition = 0x100UL,
    FirstTurnDraw = 0x200UL,
    OneFaceupField = 0x400UL,
    PZone = 0x800UL,
    SeparatePZone = 0x1000UL,
    EmZone = 0x2000UL,
    FsxMmZone = 0x4000UL,
    TrapMonstersNotUseZone = 0x8000UL,
    ReturnToDeckTriggers = 0x10000UL,
    TriggerOnlyInLocation = 0x20000UL,
    SpSummonOnceOldNegate = 0x40000UL,
    CannotSummonOathOld = 0x80000UL,
    NoStandbyPhase = 0x100000UL,
    NoMainPhase2 = 0x200000UL,
    ThreeColumnsField = 0x400000UL,
    DrawUntil5 = 0x800000UL,
    NoHandLimit = 0x1000000UL,
    UnlimitedSummons = 0x2000000UL,
    InvertedQuickPriority = 0x4000000UL,
    EquipNotSentIfMissingTarget = 0x8000000UL,
    ZeroAtkDestroyed = 0x10000000UL,
    StoreAttackReplays = 0x20000000UL,
    SingleChainInDamageSubstep = 0x40000000UL,
    CanReposIfNonSumPlayer = 0x80000000UL,
    TcgSegocNonPublic = 0x100000000UL,
    TcgSegocFirstTrigger = 0x200000000UL,
    TcgFastEffectIgnition = 0x400000000UL,
    ExtraDeckRitual = 0x800000000UL,
    NormalSummonFaceupDef = 0x1000000000UL,
    /// <summary>
    /// KCG 扩展标志：双打不轮换手牌/场地 (<c>DUEL_TAG_NOSWAP = 0x2000000000</c>)。
    /// </summary>
    TagNoSwap = 0x2000000000UL,

    ModeSpeed = ThreeColumnsField | NoMainPhase2 | TrapMonstersNotUseZone | TriggerOnlyInLocation,
    ModeRush = ThreeColumnsField | NoMainPhase2 | NoStandbyPhase | FirstTurnDraw | InvertedQuickPriority |
               DrawUntil5 | NoHandLimit | UnlimitedSummons | TrapMonstersNotUseZone | TriggerOnlyInLocation | ExtraDeckRitual,
    ModeMr1 = OcgObsoleteIgnition | FirstTurnDraw | OneFaceupField | SpSummonOnceOldNegate | ReturnToDeckTriggers | CannotSummonOathOld,
    ModeGoat = ModeMr1 | TcgFastEffectIgnition | UseTrapsInNewChain | SixStepBattleStep | TriggerWhenPrivateKnowledge |
               EquipNotSentIfMissingTarget | ZeroAtkDestroyed | StoreAttackReplays | SingleChainInDamageSubstep |
               CanReposIfNonSumPlayer | TcgSegocNonPublic | TcgSegocFirstTrigger,
    ModeMr2 = FirstTurnDraw | OneFaceupField | SpSummonOnceOldNegate | ReturnToDeckTriggers | CannotSummonOathOld,
    ModeMr3 = PZone | SeparatePZone | SpSummonOnceOldNegate | ReturnToDeckTriggers | CannotSummonOathOld,
    ModeMr4 = PZone | EmZone | SpSummonOnceOldNegate | ReturnToDeckTriggers | CannotSummonOathOld,
    ModeMr5 = PZone | EmZone | FsxMmZone | TrapMonstersNotUseZone | TriggerOnlyInLocation
}

public enum KcgMessageType : byte
{
    Retry = 1,
    Hint = 2,
    Waiting = 3,
    Start = 4,
    Win = 5,
    UpdateData = 6,
    UpdateCard = 7,
    RequestDeck = 8,
    SelectBattleCmd = 10,
    SelectIdleCmd = 11,
    SelectEffectYn = 12,
    SelectYesNo = 13,
    SelectOption = 14,
    SelectCard = 15,
    SelectChain = 16,
    SelectPlace = 18,
    SelectPosition = 19,
    SelectTribute = 20,
    SortChain = 21,
    SelectCounter = 22,
    SelectSum = 23,
    SelectDisfield = 24,
    SortCard = 25,
    SelectUnselectCard = 26,
    ConfirmDecktop = 30,
    ConfirmCards = 31,
    ShuffleDeck = 32,
    ShuffleHand = 33,
    RefreshDeck = 34,
    SwapGraveDeck = 35,
    ShuffleSetCard = 36,
    ReverseDeck = 37,
    DeckTop = 38,
    ShuffleExtra = 39,
    NewTurn = 40,
    NewPhase = 41,
    ConfirmExtratop = 42,
    Move = 50,
    PosChange = 53,
    Set = 54,
    Swap = 55,
    FieldDisabled = 56,
    Summoning = 60,
    Summoned = 61,
    SpSummoning = 62,
    SpSummoned = 63,
    FlipSummoning = 64,
    FlipSummoned = 65,
    Chaining = 70,
    Chained = 71,
    ChainSolving = 72,
    ChainSolved = 73,
    ChainEnd = 74,
    ChainNegated = 75,
    ChainDisabled = 76,
    CardSelected = 80,
    RandomSelected = 81,
    BecomeTarget = 83,
    Draw = 90,
    Damage = 91,
    Recover = 92,
    Equip = 93,
    LpUpdate = 94,
    Unequip = 95,
    CardTarget = 96,
    CancelTarget = 97,
    PayLpCost = 100,
    AddCounter = 101,
    RemoveCounter = 102,
    Attack = 110,
    Battle = 111,
    AttackDisabled = 112,
    DamageStepStart = 113,
    DamageStepEnd = 114,
    MissedEffect = 120,
    BeChainTarget = 121,
    CreateRelation = 122,
    ReleaseRelation = 123,
    TossCoin = 130,
    TossDice = 131,
    RockPaperScissors = 132,
    HandRes = 133,
    AnnounceRace = 140,
    AnnounceAttrib = 141,
    AnnounceCard = 142,
    AnnounceNumber = 143,
    CardHint = 160,
    TagSwap = 161,
    ReloadField = 162,
    AiName = 163,
    ShowHint = 164,
    PlayerHint = 165,
    MatchKill = 170,
    CustomMsg = 180,
    RemoveCards = 190,
    /// <summary>
    /// KCG 扩展消息：变身/改卡 (<c>MSG_CHANGE = 200</c>)。
    /// </summary>
    Change = 200,
    /// <summary>
    /// KCG 扩展消息：切换卡图 (<c>MSG_PICCHANGE = 201</c>)。
    /// </summary>
    PicChange = 201
}
