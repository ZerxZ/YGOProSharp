using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// EgoOcg 64 位对局规则标志：兼容 YGOPro 经典 32 位 options 与 EDOPro 64 位 DUEL_* 规则标志。
/// </summary>
[Flags]
[EgoLuaConstantGroup("DuelFlags", "DUEL_", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
public enum EgoDuelFlags : ulong
{
    [EgoLuaIgnore] None = 0,
    [EgoLuaConstant("DUEL_TEST_MODE", Compat = EgoLuaApiCompat.All)] TestMode = 0x01UL,
    [EgoLuaConstant("DUEL_ATTACK_FIRST_TURN", Compat = EgoLuaApiCompat.All)] AttackFirstTurn = 0x02UL,
    UseTrapsInNewChain = 0x04UL,
    SixStepBattleStep = 0x08UL,
    [EgoLuaConstant("DUEL_PSEUDO_SHUFFLE", Compat = EgoLuaApiCompat.All)] PseudoShuffle = 0x10UL,
    TriggerWhenPrivateKnowledge = 0x20UL,
    [EgoLuaConstant("DUEL_SIMPLE_AI", Compat = EgoLuaApiCompat.All)] SimpleAi = 0x40UL,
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

    // YGOPro 经典 Tag 模式位（通过经典 Start(int options) 传入时识别）
    [EgoLuaIgnore] ClassicTagMode = 0x4000000000UL,
    [EgoLuaConstant("DUEL_TAG_NOSWAP", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego)] TagNoSwap = 0x2000000000UL,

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

/// <summary>
/// 经典 YGOPro <c>start_duel(options)</c> 低 16 位规则位掩码。
/// </summary>
[Flags]
[EgoLuaConstantGroup("ClassicStartFlags", "DUEL_", Compat = EgoLuaApiCompat.Ygo | EgoLuaApiCompat.Ego)]
public enum EgoClassicStartFlags : uint
{
    [EgoLuaIgnore] None = 0,
    [EgoLuaIgnore] TestMode = 0x01U,
    [EgoLuaIgnore] AttackFirstTurn = 0x02U,
    ObsoleteRuling = 0x08U,
    [EgoLuaIgnore] PseudoShuffle = 0x10U,
    TagMode = 0x20U,
    [EgoLuaIgnore] SimpleAi = 0x40U,
    ReturnDeckTop = 0x80U,
    [EgoLuaConstant("DUEL_REVEAL_DECK_SEQ")] RevealDeckSequence = 0x100U
}

/// <summary>
/// EgoOcg 64 位怪兽种族位掩码（兼容 YGOPro 32 位与 EDOPro 64 位扩展种族）。
/// </summary>
[Flags]
[EgoLuaConstantGroup("Race", "RACE_")]
public enum EgoRace : ulong
{
    [EgoLuaIgnore] None = 0,
    Warrior = 0x1UL,
    Spellcaster = 0x2UL,
    Fairy = 0x4UL,
    Fiend = 0x8UL,
    Zombie = 0x10UL,
    Machine = 0x20UL,
    Aqua = 0x40UL,
    Pyro = 0x80UL,
    Rock = 0x100UL,
    [EgoLuaConstant("RACE_WINDBEAST")] WingedBeast = 0x200UL,
    Plant = 0x400UL,
    Insect = 0x800UL,
    Thunder = 0x1000UL,
    Dragon = 0x2000UL,
    Beast = 0x4000UL,
    [EgoLuaConstant("RACE_BEASTWARRIOR")] BeastWarrior = 0x8000UL,
    Dinosaur = 0x10000UL,
    Fish = 0x20000UL,
    [EgoLuaConstant("RACE_SEASERPENT")] SeaSerpent = 0x40000UL,
    Reptile = 0x80000UL,
    [EgoLuaConstant("RACE_PSYCHO")] Psychic = 0x100000UL,
    [EgoLuaConstant("RACE_DIVINE")] DivineBeast = 0x200000UL,
    [EgoLuaConstant("RACE_CREATORGOD")] CreatorGod = 0x400000UL,
    Wyrm = 0x800000UL,
    Cyberse = 0x1000000UL,
    Illusion = 0x2000000UL,
    [EgoLuaConstant(Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] Cyborg = 0x4000000UL,
    [EgoLuaConstant(Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] MagicalKnight = 0x8000000UL,
    [EgoLuaConstant(Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] HighDragon = 0x10000000UL,
    [EgoLuaConstant(Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] OmegaPsychic = 0x20000000UL,
    [EgoLuaConstant(Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] CelestialWarrior = 0x40000000UL,
    [EgoLuaConstant(Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] Galaxy = 0x80000000UL,
    [EgoLuaConstant(Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] Yokai = 0x4000000000000000UL
}

/// <summary>
/// 效果类型位掩码（与 YGOPro / EDOPro 官方 <c>constant.lua</c> 数值 100% 一致）。
/// </summary>
[Flags]
[EgoLuaConstantGroup("EffectType", "EFFECT_TYPE_")]
public enum EgoEffectType : uint
{
    [EgoLuaIgnore] None = 0,
    Single = 0x0001,
    Field = 0x0002,
    Equip = 0x0004,
    Actions = 0x0008,
    Activate = 0x0010,
    Flip = 0x0020,
    Ignition = 0x0040,
    [EgoLuaConstant("EFFECT_TYPE_TRIGGER_O")] TriggerOptional = 0x0080,
    [EgoLuaConstant("EFFECT_TYPE_QUICK_O")] QuickOptional = 0x0100,
    [EgoLuaConstant("EFFECT_TYPE_TRIGGER_F")] TriggerForced = 0x0200,
    [EgoLuaConstant("EFFECT_TYPE_QUICK_F")] QuickForced = 0x0400,
    Continuous = 0x0800,
    [EgoLuaConstant("EFFECT_TYPE_XMATERIAL")] XMaterial = 0x1000,
    Grant = 0x2000,
    Target = 0x4000
}

/// <summary>
/// 效果特殊性质标志位（与官方 <c>EFFECT_FLAG_*</c> 100% 一致）。
/// </summary>
[Flags]
[EgoLuaConstantGroup("EffectFlag", "EFFECT_FLAG_")]
public enum EgoEffectFlag : ulong
{
    [EgoLuaIgnore] None = 0,
    Initial = 0x0001UL,
    FuncValue = 0x0002UL,
    CountLimit = 0x0004UL,
    FieldOnly = 0x0008UL,
    CardTarget = 0x0010UL,
    IgnoreRange = 0x0020UL,
    AbsoluteTarget = 0x0040UL,
    IgnoreImmune = 0x0080UL,
    SetAvailable = 0x0100UL,
    CanForbidden = 0x0200UL,
    CannotDisable = 0x0400UL,
    PlayerTarget = 0x0800UL,
    BothSide = 0x1000UL,
    Copy = 0x2000UL,
    DamageStep = 0x4000UL,
    DamageCal = 0x8000UL,
    Delay = 0x10000UL,
    SingleRange = 0x20000UL,
    Uncopyable = 0x40000UL,
    Oath = 0x80000UL,
    [EgoLuaConstant("EFFECT_FLAG_SPSUM_PARAM")] SpSumParam = 0x100000UL,
    Repeat = 0x200000UL,
    NoTurnReset = 0x400000UL,
    EventPlayer = 0x800000UL,
    OwnerRelate = 0x1000000UL,
    CannotInactivate = 0x2000000UL,
    ClientHint = 0x4000000UL,
    ContinuousTarget = 0x8000000UL,
    LimitZone = 0x10000000UL,
    ActivateCondition = 0x20000000UL,
    CvalCheck = 0x40000000UL,
    ImmediatelyApply = 0x80000000UL
}

/// <summary>
/// 扩展效果标志位（对齐 EDOPro <c>EFFECT_FLAG2_*</c>）。
/// </summary>
[Flags]
[EgoLuaConstantGroup("EffectFlag2", "EFFECT_FLAG2_", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
public enum EgoEffectFlag2 : ulong
{
    [EgoLuaIgnore] None = 0,
    ContinuousEquip = 0x0001UL,
    [EgoLuaConstant("EFFECT_FLAG2_COF")] Cof = 0x0002UL,
    CheckSimultaneous = 0x0004UL,
    ForceActivateLocation = 0x40000000UL,
    MajesticMustCopy = 0x80000000UL
}

/// <summary>
/// 效果次数限制作用域标志（同时支持 EDOPro 分离式低位标志与经典 YGOPro 高位位掩码）。
/// </summary>
[Flags]
[EgoLuaConstantGroup("EffectCountCode", "EFFECT_COUNT_CODE_", Compat = EgoLuaApiCompat.All)]
public enum EgoEffectCountFlag : uint
{
    [EgoLuaIgnore] None = 0,
    Oath = 0x10000000U,
    Duel = 0x20000000U,
    Single = 0x40000000U,
    Chain = 0x80000000U
}

/// <summary>
/// 卡片临时假定属性键（对应 <c>Card.AssumeProperty</c>，含 EDOPro 扩展的 <c>ASSUME_LINK</c> 与 <c>ASSUME_LINKMARKER</c>）。
/// </summary>
[EgoLuaConstantGroup("Assume", "ASSUME_", Compat = EgoLuaApiCompat.All)]
public enum EgoAssumeProperty : uint
{
    Code = 1,
    Type = 2,
    Level = 3,
    Rank = 4,
    Attribute = 5,
    Race = 6,
    Attack = 7,
    Defense = 8,
    [EgoLuaConstant("ASSUME_LINK", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] Link = 9,
    [EgoLuaConstant("ASSUME_LINKMARKER", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] LinkMarker = 10
}

/// <summary>
/// 连接怪兽箭头位掩码（<c>LINK_MARKER_*</c>）。
/// </summary>
[Flags]
[EgoLuaConstantGroup("LinkMarker", "LINK_MARKER_", Compat = EgoLuaApiCompat.All)]
public enum EgoLinkMarker : uint
{
    [EgoLuaIgnore] None = 0,
    BottomLeft = 0x001U,
    Bottom = 0x002U,
    BottomRight = 0x004U,
    Left = 0x008U,
    Right = 0x020U,
    TopLeft = 0x040U,
    Top = 0x080U,
    TopRight = 0x100U
}

/// <summary>
/// 效果分类位掩码（与官方 <c>CATEGORY_*</c> 100% 一致，脱离 <c>constant.lua</c> 也可直接使用）。
/// </summary>
[Flags]
[EgoLuaConstantGroup("Category", "CATEGORY_")]
public enum EgoEffectCategory : ulong
{
    [EgoLuaIgnore] None = 0,
    Destroy = 0x1UL,
    Release = 0x2UL,
    Remove = 0x4UL,
    [EgoLuaConstant("CATEGORY_TOHAND")] ToHand = 0x8UL,
    [EgoLuaConstant("CATEGORY_TODECK")] ToDeck = 0x10UL,
    [EgoLuaConstant("CATEGORY_TOGRAVE")] ToGrave = 0x20UL,
    [EgoLuaConstant("CATEGORY_DECKDES")] DeckDes = 0x40UL,
    [EgoLuaConstant("CATEGORY_HANDES")] HandDes = 0x80UL,
    Summon = 0x100UL,
    SpecialSummon = 0x200UL,
    Token = 0x400UL,
    GraveAction = 0x800UL,
    Position = 0x1000UL,
    Control = 0x2000UL,
    Disable = 0x4000UL,
    DisableSummon = 0x8000UL,
    Draw = 0x10000UL,
    Search = 0x20000UL,
    Equip = 0x40000UL,
    Damage = 0x80000UL,
    Recover = 0x100000UL,
    [EgoLuaConstant("CATEGORY_ATKCHANGE")] AtkChange = 0x200000UL,
    [EgoLuaConstant("CATEGORY_DEFCHANGE")] DefChange = 0x400000UL,
    Counter = 0x800000UL,
    Coin = 0x1000000UL,
    Dice = 0x2000000UL,
    LeaveGrave = 0x4000000UL,
    [EgoLuaConstant("CATEGORY_GRAVE_SPSUMMON")] GraveSpSummon = 0x8000000UL,
    Negate = 0x10000000UL,
    Announce = 0x20000000UL,
    FusionSummon = 0x40000000UL,
    [EgoLuaConstant("CATEGORY_TOEXTRA")] ToExtra = 0x80000000UL
}

/// <summary>
/// 效果代码与诱发事件代码（与官方 <c>constant.lua</c> 的 <c>EFFECT_*</c> 与 <c>EVENT_*</c> 数值 100% 一致）。
/// </summary>
[EgoLuaConstantGroup("EffectCode", "EFFECT_")]
public enum EgoEffectCode : uint
{
    [EgoLuaIgnore] None = 0,

    // 持续/规则效果代码 (EFFECT_*)
    ImmuneEffect = 1,
    Disable = 2,
    CannotDisable = 3,
    SetControl = 4,
    CannotChangeControl = 5,
    CannotActivate = 6,
    CannotTrigger = 7,
    DisableEffect = 8,
    DisableChain = 9,
    DisableTrapmonster = 10,
    CannotInactivate = 12,
    CannotDiseffect = 13,
    CannotChangePosition = 14,
    TrapActInHand = 15,
    TrapActInSetTurn = 16,
    RemainField = 17,
    MonsterSSet = 18,
    CannotSummon = 20,
    CannotFlipSummon = 21,
    CannotSpecialSummon = 22,
    CannotMSet = 23,
    CannotSSet = 24,
    CannotDraw = 25,
    CannotDisableSummon = 26,
    CannotDisableSpSummon = 27,
    SetSummonCountLimit = 28,
    ExtraSummonCount = 29,
    [EgoLuaConstant("EFFECT_SPSUMMON_CONDITION")] SpSummonCondition = 30,
    ReviveLimit = 31,
    SummonProc = 32,
    LimitSummonProc = 33,
    [EgoLuaConstant("EFFECT_SPSUMMON_PROC")] SpSummonProc = 34,
    ExtraSetCount = 35,
    SetProc = 36,
    LimitSetProc = 37,
    CannotDisableFlipSummon = 39,
    Indestructable = 40,
    [EgoLuaConstant("EFFECT_INDESTRUCTABLE_EFFECT")] IndestructibleEffect = 41,
    [EgoLuaConstant("EFFECT_INDESTRUCTABLE_BATTLE")] IndestructibleBattle = 42,
    UnreleasableSum = 43,
    UnreleasableNonsum = 44,
    CannotRelease = 46,
    IndestructableCount = 47,
    DestroyReplace = 50,
    ReleaseReplace = 51,
    SendReplace = 52,
    CannotUseAsCost = 57,
    CannotPlaceCounter = 58,
    LeaveFieldRedirect = 60,
    ToHandRedirect = 61,
    ToDeckRedirect = 62,
    ToGraveRedirect = 63,
    RemoveRedirect = 64,
    CannotToHand = 65,
    CannotToDeck = 66,
    CannotRemove = 67,
    CannotToGrave = 68,
    CannotTurnSet = 69,
    CannotBeBattleTarget = 70,
    CannotBeEffectTarget = 71,
    IgnoreBattleTarget = 72,
    CannotDirectAttack = 73,
    DirectAttack = 74,
    DualStatus = 75,
    EquipLimit = 76,
    UnionLimit = 78,
    ReverseDamage = 80,
    ReverseRecover = 81,
    ChangeDamage = 82,
    ReflectDamage = 83,
    CannotAttack = 85,
    CannotAttackAnnounce = 86,
    UpdateAttack = 100,
    SetAttack = 101,
    SetAttackFinal = 102,
    SetBaseAttack = 103,
    UpdateDefense = 104,
    SetDefense = 105,
    SetDefenseFinal = 106,
    SetBaseDefense = 107,
    ReverseUpdate = 108,
    SwapAd = 109,
    SwapBaseAd = 110,
    AddCode = 113,
    ChangeCode = 114,
    AddType = 115,
    RemoveType = 116,
    ChangeType = 117,
    RemoveCode = 118,
    AddRace = 120,
    RemoveRace = 121,
    ChangeRace = 122,
    AddAttribute = 125,
    RemoveAttribute = 126,
    ChangeAttribute = 127,
    UpdateLevel = 130,
    ChangeLevel = 131,
    UpdateRank = 132,
    ChangeRank = 133,
    [EgoLuaConstant("EFFECT_UPDATE_LSCALE")] UpdateLScale = 134,
    [EgoLuaConstant("EFFECT_CHANGE_LSCALE")] ChangeLScale = 135,
    [EgoLuaConstant("EFFECT_UPDATE_RSCALE")] UpdateRScale = 136,
    [EgoLuaConstant("EFFECT_CHANGE_RSCALE")] ChangeRScale = 137,
    SelfDestroy = 141,
    [EgoLuaConstant("EFFECT_SELF_TOGRAVE")] SelfToGrave = 142,
    DoubleTribute = 150,
    DecreaseTribute = 151,
    DecreaseTributeSet = 152,
    TripleTribute = 156,
    Public = 160,
    SkipDp = 180,
    SkipSp = 181,
    SkipM1 = 182,
    SkipBp = 183,
    SkipM2 = 184,
    CannotBp = 185,
    CannotM2 = 186,
    CannotEp = 187,
    SkipTurn = 188,
    SkipEp = 189,
    DefenseAttack = 190,
    MustAttack = 191,
    AttackAll = 193,
    ExtraAttack = 194,
    AttackDisabled = 197,
    NoBattleDamage = 200,
    AvoidBattleDamage = 201,
    ReflectBattleDamage = 202,
    Pierce = 203,
    ChangeBattleDamage = 208,
    FusionMaterial = 230,
    ChainMaterial = 231,
    XyzMaterial = 233,
    FusionSubstitute = 234,
    CannotBeFusionMaterial = 235,
    CannotBeSynchroMaterial = 236,
    SynchroMaterialCustom = 237,
    CannotBeXyzMaterial = 238,
    CannotBeLinkMaterial = 239,
    SynchroLevel = 240,
    RitualLevel = 241,
    XyzLevel = 242,
    CannotBeMaterial = 248,
    PreMonster = 250,
    MaterialCheck = 251,
    DisableField = 260,
    BecomeLinkedZone = 266,
    HandLimit = 270,
    DrawCount = 271,
    ChangeEnvironment = 290,
    UniqueCheck = 297,
    QpActInNtpHand = 311,
    [EgoLuaConstant("EFFECT_MUST_BE_SMATERIAL")] MustBeSMaterial = 312,
    [EgoLuaConstant("EFFECT_MUST_BE_FMATERIAL")] MustBeFMaterial = 316,
    [EgoLuaConstant("EFFECT_MUST_BE_XMATERIAL")] MustBeXMaterial = 317,
    [EgoLuaConstant("EFFECT_MUST_BE_LMATERIAL")] MustBeLMaterial = 318,
    [EgoLuaConstant("EFFECT_SPSUMMON_PROC_G")] SpSummonProcG = 320,
    AddSetcode = 334,
    UnsummonableCard = 336,
    HandSynchro = 339,
    AddFusionCode = 340,
    ExtraAttackMonster = 346,
    UnionStatus = 347,
    [EgoLuaConstant("EFFECT_OLDUNION_STATUS")] OldUnionStatus = 348,
    RemoveSetcode = 349,
    ChangeSetcode = 350,
    TunerMaterialLimit = 353,
    AddLinkCode = 354,
    QpActInSetTurn = 359,
    RevealOnfield = 376,
    [EgoLuaConstant("EFFECT_CANNOT_LOSE_DECK", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] CannotLoseDeck = 400,
    [EgoLuaConstant("EFFECT_CANNOT_LOSE_LP", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] CannotLoseLp = 401,
    [EgoLuaConstant("EFFECT_CANNOT_LOSE_EFFECT", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] CannotLoseEffect = 402,
    [EgoLuaConstant("EFFECT_BP_FIRST_TURN", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] BpFirstTurn = 403,
    [EgoLuaConstant("EFFECT_UNSTOPPABLE_ATTACK", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] UnstoppableAttack = 404,
    [EgoLuaConstant("EFFECT_ALLOW_NEGATIVE", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] AllowNegative = 405,
    [EgoLuaConstant("EFFECT_SELF_ATTACK", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] SelfAttack = 406,
    [EgoLuaConstant("EFFECT_BECOME_QUICK", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] BecomeQuick = 407,
    [EgoLuaConstant("EFFECT_UPDATE_LINK", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] UpdateLink = 420,
    [EgoLuaConstant("EFFECT_CHANGE_LINK", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] ChangeLink = 421,
    [EgoLuaConstant("EFFECT_CHANGE_LINK_FINAL", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] ChangeLinkFinal = 422,
    [EgoLuaConstant("EFFECT_ADD_LINKMARKER", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] AddLinkMarker = 423,
    [EgoLuaConstant("EFFECT_REMOVE_LINKMARKER", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] RemoveLinkMarker = 424,
    [EgoLuaConstant("EFFECT_CHANGE_LINKMARKER", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] ChangeLinkMarker = 425,
    [EgoLuaConstant("EFFECT_FORCE_NORMAL_SUMMON_POSITION", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] ForceNormalSummonPosition = 426,
    [EgoLuaConstant("EFFECT_FORCE_SPSUMMON_POSITION", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] ForceSpSummonPosition = 427,
    [EgoLuaConstant("EFFECT_DARKNESS_HIDE", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] DarknessHide = 428,
    [EgoLuaConstant("EFFECT_NORMAL_SUMMON_FACEUP_DEFENSE", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] NormalSummonFaceupDefense = 429,
    CounterLimit = 0x20000,
    FlagEffect = 0x20000000,

    // 诱发事件代码 (EVENT_*)
    [EgoLuaConstant("EVENT_STARTUP")] EventStartup = 1000,
    [EgoLuaConstant("EVENT_FLIP")] EventFlip = 1001,
    [EgoLuaConstant("EVENT_FREE_CHAIN")] FreeChain = 1002,
    [EgoLuaConstant("EVENT_DESTROY")] EventDestroy = 1010,
    [EgoLuaConstant("EVENT_REMOVE")] EventRemove = 1011,
    [EgoLuaConstant("EVENT_TO_HAND")] EventToHand = 1012,
    [EgoLuaConstant("EVENT_TO_DECK")] EventToDeck = 1013,
    [EgoLuaConstant("EVENT_TO_GRAVE")] EventToGrave = 1014,
    [EgoLuaConstant("EVENT_LEAVE_FIELD")] EventLeaveField = 1015,
    [EgoLuaConstant("EVENT_CHANGE_POS")] EventChangePos = 1016,
    [EgoLuaConstant("EVENT_RELEASE")] EventRelease = 1017,
    [EgoLuaConstant("EVENT_DISCARD")] EventDiscard = 1018,
    [EgoLuaConstant("EVENT_LEAVE_FIELD_P")] EventLeaveFieldP = 1019,
    [EgoLuaConstant("EVENT_CHAIN_SOLVING")] EventChainSolving = 1020,
    [EgoLuaConstant("EVENT_CHAIN_ACTIVATING")] EventChainActivating = 1021,
    [EgoLuaConstant("EVENT_CHAIN_SOLVED")] EventChainSolved = 1022,
    [EgoLuaConstant("EVENT_CHAIN_NEGATED")] EventChainNegated = 1024,
    [EgoLuaConstant("EVENT_CHAIN_DISABLED")] EventChainDisabled = 1025,
    [EgoLuaConstant("EVENT_CHAIN_END")] EventChainEnd = 1026,
    [EgoLuaConstant("EVENT_CHAINING")] EventChainActivated = 1027,
    [EgoLuaConstant("EVENT_BECOME_TARGET")] EventBecomeTarget = 1028,
    [EgoLuaConstant("EVENT_DESTROYED")] EventDestroyed = 1029,
    [EgoLuaConstant("EVENT_MOVE")] EventMove = 1030,
    [EgoLuaConstant("EVENT_LEAVE_GRAVE")] EventLeaveGrave = 1031,
    [EgoLuaConstant("EVENT_LEAVE_DECK")] EventLeaveDeck = 1032,
    [EgoLuaConstant("EVENT_ADJUST")] EventAdjust = 1040,
    [EgoLuaConstant("EVENT_BREAK_EFFECT")] EventBreakEffect = 1050,
    [EgoLuaConstant("EVENT_SUMMON_SUCCESS")] EventSummonSuccess = 1100,
    [EgoLuaConstant("EVENT_FLIP_SUMMON_SUCCESS")] EventFlipSummonSuccess = 1101,
    [EgoLuaConstant("EVENT_SPSUMMON_SUCCESS")] EventSpSummonSuccess = 1102,
    [EgoLuaConstant("EVENT_SUMMON")] EventSummon = 1103,
    [EgoLuaConstant("EVENT_FLIP_SUMMON")] EventFlipSummon = 1104,
    [EgoLuaConstant("EVENT_SPSUMMON")] EventSpSummon = 1105,
    [EgoLuaConstant("EVENT_MSET")] EventMSet = 1106,
    [EgoLuaConstant("EVENT_SSET")] EventSSet = 1107,
    [EgoLuaConstant("EVENT_BE_MATERIAL")] EventBeMaterial = 1108,
    [EgoLuaConstant("EVENT_BE_PRE_MATERIAL")] EventBePreMaterial = 1109,
    [EgoLuaConstant("EVENT_DRAW")] EventDraw = 1110,
    [EgoLuaConstant("EVENT_DAMAGE")] EventDamage = 1111,
    [EgoLuaConstant("EVENT_RECOVER")] EventRecover = 1112,
    [EgoLuaConstant("EVENT_PREDRAW")] EventPreDraw = 1113,
    [EgoLuaConstant("EVENT_SUMMON_NEGATED")] EventSummonNegated = 1114,
    [EgoLuaConstant("EVENT_FLIP_SUMMON_NEGATED")] EventFlipSummonNegated = 1115,
    [EgoLuaConstant("EVENT_SPSUMMON_NEGATED")] EventSpSummonNegated = 1116,
    [EgoLuaConstant("EVENT_CONTROL_CHANGED")] EventControlChanged = 1120,
    [EgoLuaConstant("EVENT_EQUIP")] EventEquip = 1121,
    [EgoLuaConstant("EVENT_ATTACK_ANNOUNCE")] EventAttackAnnounce = 1130,
    [EgoLuaConstant("EVENT_BE_BATTLE_TARGET")] EventBeBattleTarget = 1131,
    [EgoLuaConstant("EVENT_BATTLE_START")] EventBattleStart = 1132,
    [EgoLuaConstant("EVENT_BATTLE_CONFIRM")] EventBattleConfirm = 1133,
    [EgoLuaConstant("EVENT_PRE_DAMAGE_CALCULATE")] EventPreDamageCalculate = 1134,
    [EgoLuaConstant("EVENT_BATTLED")] EventBattled = 1138,
    [EgoLuaConstant("EVENT_BATTLE_DESTROYING")] EventBattleDestroying = 1139,
    [EgoLuaConstant("EVENT_BATTLE_DESTROYED")] EventBattleDestroyed = 1140,
    [EgoLuaConstant("EVENT_DAMAGE_STEP_END")] EventDamageStepEnd = 1141,
    [EgoLuaConstant("EVENT_ATTACK_DISABLED")] EventAttackDisabled = 1142,
    [EgoLuaConstant("EVENT_BATTLE_DAMAGE")] EventBattleDamage = 1143,
    [EgoLuaConstant("EVENT_PAY_LPCOST")] EventPayLpCost = 1201,
    [EgoLuaConstant("EVENT_TURN_END")] EventTurnEnd = 1210,
    [EgoLuaConstant("EVENT_PHASE")] EventPhase = 0x1000,
    [EgoLuaConstant("EVENT_PHASE_START")] EventPhaseStart = 0x2000,
    [EgoLuaConstant("EFFECT_SET_ENTITY", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego)] SetEntity = 2032,
    [EgoLuaConstant("EVENT_ENTITY_RESET", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego)] EventEntityReset = 2033,
    [EgoLuaConstant("EVENT_CUSTOM")] EventCustom = 0x10000000
}

[Flags]
[EgoLuaConstantGroup("Reason", "REASON_")]
public enum EgoReason : uint
{
    [EgoLuaIgnore] None = 0,
    Destroy = 0x1,
    Release = 0x2,
    Temporary = 0x4,
    Material = 0x8,
    Summon = 0x10,
    Battle = 0x20,
    Effect = 0x40,
    Cost = 0x80,
    Adjust = 0x100,
    LostTarget = 0x200,
    Rule = 0x400,
    [EgoLuaConstant("REASON_SPSUMMON")] SpSummon = 0x800,
    [EgoLuaConstant("REASON_DISSUMMON")] DisSummon = 0x1000,
    Flip = 0x2000,
    Discard = 0x4000,
    [EgoLuaConstant("REASON_RDAMAGE")] RDamage = 0x8000,
    [EgoLuaConstant("REASON_RRECOVER")] RRecover = 0x10000,
    Return = 0x20000,
    Fusion = 0x40000,
    Synchro = 0x80000,
    Ritual = 0x100000,
    Xyz = 0x200000,
    Replace = 0x1000000,
    Draw = 0x2000000,
    Redirect = 0x4000000,
    Reveal = 0x8000000,
    Link = 0x10000000,
    LostOverlay = 0x20000000,
    Maintenance = 0x40000000,
    Action = 0x80000000
}

[Flags]
[EgoLuaConstantGroup("CardStatus", "STATUS_")]
public enum EgoCardStatus : uint
{
    [EgoLuaIgnore] None = 0,
    Disabled = 0x0001,
    ToEnable = 0x0002,
    ToDisable = 0x0004,
    ProcComplete = 0x0008,
    SetTurn = 0x0010,
    NoLevel = 0x0020,
    BattleResult = 0x0040,
    [EgoLuaConstant("STATUS_SPSUMMON_STEP")] SpSummonStep = 0x0080,
    CannotChangeForm = 0x0100,
    Summoning = 0x0200,
    EffectEnabled = 0x0400,
    SummonTurn = 0x0800,
    DestroyConfirmed = 0x1000,
    LeaveConfirmed = 0x2000,
    BattleDestroyed = 0x4000,
    CopyingEffect = 0x8000,
    Chaining = 0x10000,
    SummonDisabled = 0x20000,
    ActivateDisabled = 0x40000,
    EffectReplaced = 0x80000,
    FlipSummoning = 0x100000,
    AttackCanceled = 0x200000,
    Initializing = 0x400000,
    ToHandWithoutConfirm = 0x800000,
    JustPos = 0x1000000,
    ContinuousPos = 0x2000000,
    Forbidden = 0x4000000,
    ActFromHand = 0x8000000,
    OppoBattle = 0x10000000,
    FlipSummonTurn = 0x20000000,
    [EgoLuaConstant("STATUS_SPSUMMON_TURN")] SpSummonTurn = 0x40000000,
    FlipSummonDisabled = 0x80000000
}

[Flags]
[EgoLuaConstantGroup("Reset", "RESET_")]
public enum EgoResetFlags : uint
{
    [EgoLuaIgnore] None = 0,
    Event = 0x1000,
    Card = 0x2000,
    Code = 0x4000,
    Copy = 0x8000,
    Disable = 0x00010000,
    TurnSet = 0x00020000,
    ToGrave = 0x00040000,
    Remove = 0x00080000,
    TempRemove = 0x00100000,
    ToHand = 0x00200000,
    ToDeck = 0x00400000,
    [EgoLuaConstant("RESET_LEAVE")] LeaveField = 0x00800000,
    ToField = 0x01000000,
    Control = 0x02000000,
    Overlay = 0x04000000,
    [EgoLuaConstant("RESET_MSCHANGE")] MsChange = 0x08000000,
    [EgoLuaConstant("RESETS_STANDARD")] Standard = 0x01FE0000,
    SelfTurn = 0x10000000,
    OppoTurn = 0x20000000,
    Phase = 0x40000000,
    Chain = 0x80000000,
    /// <summary>等同于官方 <c>RESET_PHASE + PHASE_END</c>（0x40000200）。</summary>
    [EgoLuaIgnore] PhaseEnd = Phase | 0x0200
}

[Flags]
[EgoLuaConstantGroup("SummonType", "SUMMON_TYPE_")]
public enum EgoSummonType : uint
{
    [EgoLuaIgnore] None = 0,
    Normal = 0x10000000,
    Advance = 0x11000000,
    Dual = 0x12000000,
    Flip = 0x20000000,
    Special = 0x40000000,
    Fusion = 0x43000000,
    Ritual = 0x45000000,
    Synchro = 0x46000000,
    Xyz = 0x49000000,
    Pendulum = 0x4A000000,
    Link = 0x4C000000
}

[Flags]
[EgoLuaConstantGroup("ChainInfo", "CHAININFO_")]
public enum EgoChainInfo : ulong
{
    [EgoLuaIgnore] None = 0,
    ChainCount = 0x01UL,
    TriggeringEffect = 0x02UL,
    TriggeringPlayer = 0x04UL,
    [EgoLuaConstant("CHAININFO_TRIGGERING_CONTROLER")] TriggeringController = 0x08UL,
    TriggeringLocation = 0x10UL,
    TriggeringSequence = 0x20UL,
    TargetCards = 0x40UL,
    TargetPlayer = 0x80UL,
    TargetParam = 0x100UL,
    DisableReason = 0x200UL,
    DisablePlayer = 0x400UL,
    ChainId = 0x800UL,
    Type = 0x1000UL,
    [EgoLuaConstant("CHAININFO_EXTTYPE")] ExtType = 0x2000UL,
    TriggeringPosition = 0x4000UL,
    TriggeringCode = 0x8000UL,
    TriggeringCode2 = 0x10000UL,
    [EgoLuaConstant("CHAININFO_TRIGGERING_TYPE", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] TriggeringType = 0x20000UL,
    TriggeringLevel = 0x40000UL,
    TriggeringRank = 0x80000UL,
    TriggeringAttribute = 0x100000UL,
    TriggeringRace = 0x200000UL,
    TriggeringAttack = 0x400000UL,
    TriggeringDefense = 0x800000UL,
    [EgoLuaConstant("CHAININFO_TRIGGERING_LOCATION_SYMBOLIC", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] TriggeringLocationSymbolic = 0x1000000UL,
    [EgoLuaConstant("CHAININFO_TRIGGERING_SEQUENCE_SYMBOLIC", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] TriggeringSequenceSymbolic = 0x2000000UL,
    [EgoLuaConstant("CHAININFO_TRIGGERING_STATUS", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] TriggeringStatus = 0x4000000UL,
    [EgoLuaConstant("CHAININFO_TRIGGERING_SUMMON_LOCATION", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] TriggeringSummonLocation = 0x8000000UL,
    [EgoLuaConstant("CHAININFO_TRIGGERING_SUMMON_TYPE", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] TriggeringSummonType = 0x10000000UL,
    [EgoLuaConstant("CHAININFO_TRIGGERING_SUMMON_PROC_COMPLETE", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] TriggeringSummonProcComplete = 0x20000000UL,
    [EgoLuaConstant("CHAININFO_TRIGGERING_SETCODES", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] TriggeringSetcodes = 0x40000000UL,
    [EgoLuaConstant("CHAININFO_TRIGGERING_LINK", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] TriggeringLink = 0x80000000UL,
    [EgoLuaConstant("CHAININFO_TRIGGERING_LSCALE", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] TriggeringLScale = 0x100000000UL,
    [EgoLuaConstant("CHAININFO_TRIGGERING_RSCALE", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)] TriggeringRScale = 0x200000000UL
}

[EgoLuaConstantGroup("Activity", "ACTIVITY_", Compat = EgoLuaApiCompat.All)]
public enum EgoActivityType : uint
{
    [EgoLuaIgnore] None = 0,
    Summon = 1,
    [EgoLuaConstant("ACTIVITY_NORMALSUMMON")] NormalSummon = 2,
    [EgoLuaConstant("ACTIVITY_SPSUMMON")] SpSummon = 3,
    [EgoLuaConstant("ACTIVITY_FLIPSUMMON")] FlipSummon = 4,
    Attack = 5,
    BattlePhase = 6,
    Chain = 7
}

[Flags]
[EgoLuaConstantGroup("SymbolicLocation", "LOCATION_", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
public enum EgoSymbolicLocation : uint
{
    [EgoLuaIgnore] None = 0,
    [EgoLuaConstant("LOCATION_STZONE")] STZone = 0x400U,
    [EgoLuaConstant("LOCATION_MMZONE")] MMZone = 0x800U,
    [EgoLuaConstant("LOCATION_EMZONE")] EMZone = 0x1000U,
    [EgoLuaConstant("LOCATION_DECKBOT")] DeckBot = 0x10001U,
    [EgoLuaConstant("LOCATION_DECKSHF")] DeckShf = 0x20001U
}

/// <summary>
/// 主要阶段空闲命令动作编码（与 YGOPro / EDOPro <c>MSG_SELECT_IDLECMD</c> 线协议一一对应）。
/// </summary>
public enum EgoIdleCommand : ushort
{
    Summon = 0,
    SpecialSummon = 1,
    Reposition = 2,
    MonsterSet = 3,
    SpellTrapSet = 4,
    Activate = 5,
    ToBattlePhase = 6,
    ToEndPhase = 7,
    ShuffleHand = 8,
    // 8 为原生洗手牌命令，技能使用独立扩展值。
    ActivateSkill = 9
}

/// <summary>
/// 战斗阶段命令动作编码（与 YGOPro / EDOPro <c>MSG_SELECT_BATTLECMD</c> 线协议一一对应）。
/// </summary>
public enum EgoBattleCommand : ushort
{
    Activate = 0,
    Attack = 1,
    ToMainPhase2 = 2,
    ToEndPhase = 3
}

/// <summary>
/// 对局胜负原因编码。
/// </summary>
public enum EgoWinReason : byte
{
    LpZero = 0x01,
    DeckOut = 0x02,
    Effect = 0x04
}

public enum EgoDuelStatus
{
    End = 0,
    Awaiting = 1,
    Continue = 2
}

public enum EgoLogType
{
    Error = 0,
    FromScript = 1,
    ForDebug = 2,
    Info = 3
}

/// <summary>
/// 标记某个 Lua API 或常量在 YGO OCG、EDO OCG 与 EgoOcg 中的兼容范围，供自动文档与 LuaLS 声明生成器使用。
/// </summary>
[Flags]
public enum EgoLuaApiCompat
{
    None = 0,
    Ygo = 1 << 0,
    Edo = 1 << 1,
    Ego = 1 << 2,
    Kcg = 1 << 3,
    All = Ygo | Edo | Ego | Kcg
}

[EgoLuaConstantGroup("Attribute", "ATTRIBUTE_", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego)]
public enum EgoKcgAttribute : uint
{
    Hades = 0x80,
    [EgoLuaConstant(Compat = EgoLuaApiCompat.All)] All = 0xFF
}

[EgoLuaConstantGroup("Hint", "HINT_", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego)]
public enum EgoKcgHint : byte
{
    Music = 21,
    Anime = 22,
    Bgm = 23,
    Avatar = 24
}

public enum EgoLuaApiTarget
{
    EgoUnified = 0,
    YgoCompat = 1,
    EdoCompat = 2,
    KcgCompat = 3
}
