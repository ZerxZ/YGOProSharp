namespace YGOProSharp.Engines.Managed.State;

/// <summary>
/// 纯托管核标准 OCG 数值常量定义（与 ocgapi_constants.h / constant.lua 完全一致）。
/// </summary>
public static class OcgConstants
{
    // Locations
    public const byte LocationDeck = 0x01;
    public const byte LocationHand = 0x02;
    public const byte LocationMonsterZone = 0x04;
    public const byte LocationSpellZone = 0x08;
    public const byte LocationOnField = 0x0C;
    public const byte LocationGrave = 0x10;
    public const byte LocationRemoved = 0x20;
    public const byte LocationExtra = 0x40;
    public const byte LocationOverlay = 0x80;

    // Positions
    public const byte PosFaceUpAttack = 0x01;
    public const byte PosFaceDownAttack = 0x02;
    public const byte PosFaceUpDefense = 0x04;
    public const byte PosFaceDownDefense = 0x08;
    public const byte PosFaceUp = 0x05;
    public const byte PosFaceDown = 0x0A;
    public const byte PosAttack = 0x03;
    public const byte PosDefense = 0x0C;

    // Card Types
    public const uint TypeMonster = 0x1;
    public const uint TypeSpell = 0x2;
    public const uint TypeTrap = 0x4;
    public const uint TypeNormal = 0x10;
    public const uint TypeEffect = 0x20;
    public const uint TypeFusion = 0x40;
    public const uint TypeRitual = 0x80;
    public const uint TypeSynchro = 0x2000;
    public const uint TypeToken = 0x4000;
    public const uint TypeQuickPlay = 0x10000;
    public const uint TypeContinuous = 0x20000;
    public const uint TypeEquip = 0x40000;
    public const uint TypeField = 0x80000;
    public const uint TypeCounter = 0x100000;
    public const uint TypeXyz = 0x800000;
    public const uint TypePendulum = 0x1000000;
    public const uint TypeLink = 0x4000000;

    // Phases
    public const ushort PhaseDraw = 0x01;
    public const ushort PhaseStandby = 0x02;
    public const ushort PhaseMain1 = 0x04;
    public const ushort PhaseBattleStart = 0x08;
    public const ushort PhaseBattleStep = 0x10;
    public const ushort PhaseDamage = 0x20;
    public const ushort PhaseDamageCal = 0x40;
    public const ushort PhaseBattle = 0x80;
    public const ushort PhaseMain2 = 0x100;
    public const ushort PhaseEnd = 0x200;

    // Effect Types (aligned with ocgcore effect_constants.h)
    public const uint EffectTypeSingle = 0x0001;
    public const uint EffectTypeField = 0x0002;
    public const uint EffectTypeEquip = 0x0004;
    public const uint EffectTypeActions = 0x0008;
    public const uint EffectTypeActivate = 0x0010;
    public const uint EffectTypeFlip = 0x0020;
    public const uint EffectTypeIgnition = 0x0040;
    public const uint EffectTypeTriggerO = 0x0080;
    public const uint EffectTypeQuickO = 0x0100;
    public const uint EffectTypeTriggerF = 0x0200;
    public const uint EffectTypeQuickF = 0x0400;
    public const uint EffectTypeContinuous = 0x0800;
    public const uint EffectTypeTargetRange = 0x4000;

    // Effect Flags
    public const ulong EffectFlagCardTarget = 0x0010;
    public const ulong EffectFlagDamageStep = 0x4000;
    public const ulong EffectFlagDamageCal = 0x8000;
    public const ulong EffectFlagDelay = 0x10000;

    // Effect Codes
    public const uint EffectUpdateAttack = 100;
    public const uint EffectSetAttack = 101;
    public const uint EffectUpdateDefense = 102;
    public const uint EffectSetDefense = 103;
    public const uint EffectSetAttackFinal = 107;
    public const uint EffectChangeCode = 114;

    // Reset Flags (aligned with ocgcore effect_constants.h)
    public const uint ResetSelfTurn = 0x10000000;
    public const uint ResetOppoTurn = 0x20000000;
    public const uint ResetPhase = 0x40000000;
    public const uint ResetChain = 0x80000000;
    public const uint ResetEvent = 0x1000;
    public const uint ResetDisable = 0x00010000;
    public const uint ResetToGrave = 0x00040000;
    public const uint ResetLeave = 0x00800000;
    public const uint ResetStandard = 0x01FE0000;

    // Reasons
    public const uint ReasonDestroy = 0x01;
    public const uint ReasonRelease = 0x02;
    public const uint ReasonTemporary = 0x04;
    public const uint ReasonMaterial = 0x08;
    public const uint ReasonSummon = 0x10;
    public const uint ReasonBattle = 0x20;
    public const uint ReasonEffect = 0x40;
    public const uint ReasonCost = 0x80;
    public const uint ReasonRule = 0x400;
    public const uint ReasonSpSummon = 0x800;

    // Events
    public const uint EventStartup = 1000;
    public const uint EventSummonSuccess = 1100;
    public const uint EventFlipSummonSuccess = 1101;
    public const uint EventSpSummonSuccess = 1102;
    public const uint EventBattleDestroyed = 1016;
    public const uint EventFreeChain = 1002;

    // Queries
    public const uint QueryCode = 0x1;
    public const uint QueryPosition = 0x2;
    public const uint QueryAlias = 0x4;
    public const uint QueryType = 0x8;
    public const uint QueryLevel = 0x10;
    public const uint QueryRank = 0x20;
    public const uint QueryAttribute = 0x40;
    public const uint QueryRace = 0x80;
    public const uint QueryAttack = 0x100;
    public const uint QueryDefense = 0x200;
    public const uint QueryBaseAttack = 0x400;
    public const uint QueryBaseDefense = 0x800;
    public const uint QueryReason = 0x1000;
    public const uint QueryReasonCard = 0x2000;
    public const uint QueryEquipCard = 0x4000;
    public const uint QueryTargetCard = 0x8000;
    public const uint QueryOverlayCard = 0x10000;
    public const uint QueryCounters = 0x20000;
    public const uint QueryOwner = 0x40000;
    public const uint QueryStatus = 0x80000;
    public const uint QueryIsPublic = 0x100000;
    public const uint QueryLScale = 0x200000;
    public const uint QueryRScale = 0x400000;
    public const uint QueryLink = 0x800000;
    public const uint QueryIsHidden = 0x1000000;
    public const uint QueryCover = 0x2000000;
    public const uint QueryEnd = 0x80000000;

    // Win Reasons
    public const byte WinReasonLpZero = 0x01;
    public const byte WinReasonDeckOut = 0x02;
}
