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

    // YGOPro 经典 Tag 模式位（通过经典 Start(int options) 传入时识别）
    [EgoLuaConstant("DUEL_TAG_MODE", Compat = EgoLuaApiCompat.All)] ClassicTagMode = 0x2000000000UL,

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
public enum EgoClassicStartFlags : uint
{
    None = 0,
    TestMode = 0x01U,
    AttackFirstTurn = 0x02U,
    PseudoShuffle = 0x10U,
    TagMode = 0x20U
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
    DivineBeast = 0x200000UL,
    CreatorGod = 0x400000UL,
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
    Continuous = 0x0200,
    [EgoLuaConstant("EFFECT_TYPE_TRIGGER_F")] TriggerForced = 0x0400,
    [EgoLuaConstant("EFFECT_TYPE_QUICK_F")] QuickForced = 0x0800,
    Uncopyable = 0x1000,
    Grant = 0x2000,
    Target = 0x4000
}

[EgoLuaConstantGroup("EffectCode", "EFFECT_")]
public enum EgoEffectCode : uint
{
    [EgoLuaIgnore] None = 0,
    [EgoLuaConstant("EVENT_FREE_CHAIN")] FreeChain = 0x00001000,
    UpdateAttack = 100,
    UpdateDefense = 101,
    SetAttack = 102,
    SetDefense = 103,
    Disable = 1,
    CannotAttack = 50,
    DirectAttack = 51,
    IndestructibleBattle = 52,
    IndestructibleEffect = 53,
    [EgoLuaConstant("EVENT_SUMMON_SUCCESS")] EventSummonSuccess = 0x10000001,
    [EgoLuaConstant("EVENT_SPSUMMON_SUCCESS")] EventSpSummonSuccess = 0x10000002,
    [EgoLuaConstant("EVENT_FLIP_SUMMON_SUCCESS")] EventFlipSummonSuccess = 0x10000003,
    [EgoLuaConstant("EVENT_ATTACK_ANNOUNCE")] EventAttackAnnounce = 0x10000010,
    [EgoLuaConstant("EVENT_TO_GRAVE")] EventToGrave = 0x10000020,
    [EgoLuaConstant("EVENT_DESTROYED")] EventDestroyed = 0x10000021,
    [EgoLuaConstant("EVENT_CHAINING")] EventChainActivated = 0x10000030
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
    Redirect = 0x4000000
}

[Flags]
public enum EgoCardStatus : uint
{
    None = 0,
    Disabled = 0x1,
    ProcComplete = 0x8,
    SetTurn = 0x10,
    BattleDestroyed = 0x4000,
    SummonTurn = 0x800,
    FlipSummonTurn = 0x20000000,
    SpSummonTurn = 0x40000000,
    Forbidden = 0x4000000
}

[Flags]
[EgoLuaConstantGroup("Reset", "RESET_")]
public enum EgoResetFlags : uint
{
    [EgoLuaIgnore] None = 0,
    Event = 0x1000,
    PhaseEnd = 0x0200,
    [EgoLuaConstant("RESETS_STANDARD")] Standard = 0x01FE0000,
    LeaveField = 0x00010000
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
    ToEndPhase = 7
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
    All = Ygo | Edo | Ego
}

public enum EgoLuaApiTarget
{
    EgoUnified = 0,
    YgoCompat = 1,
    EdoCompat = 2
}
