using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>客户端提示和脚本 CheckTiming 共用的时点位。</summary>
[Flags]
[EgoLuaConstantGroup("Timing", "TIMING_")]
public enum EgoTiming : uint
{
    DrawPhase = 0x1,
    StandbyPhase = 0x2,
    MainEnd = 0x4,
    BattleStart = 0x8,
    BattleEnd = 0x10,
    EndPhase = 0x20,
    Summon = 0x40,
    [EgoLuaConstant("TIMING_SPSUMMON")] SpSummon = 0x80,
    [EgoLuaConstant("TIMING_FLIPSUMMON")] FlipSummon = 0x100,
    [EgoLuaConstant("TIMING_MSET")] MSet = 0x200,
    [EgoLuaConstant("TIMING_SSET")] SSet = 0x400,
    PosChange = 0x800,
    Attack = 0x1000,
    DamageStep = 0x2000,
    DamageCal = 0x4000,
    ChainEnd = 0x8000,
    Draw = 0x10000,
    Damage = 0x20000,
    Recover = 0x40000,
    Destroy = 0x80000,
    Remove = 0x100000,
    [EgoLuaConstant("TIMING_TOHAND")] ToHand = 0x200000,
    [EgoLuaConstant("TIMING_TODECK")] ToDeck = 0x400000,
    [EgoLuaConstant("TIMING_TOGRAVE")] ToGrave = 0x800000,
    BattlePhase = 0x1000000,
    Equip = 0x2000000,
    BattleStepEnd = 0x4000000,
    Battled = 0x8000000
}
