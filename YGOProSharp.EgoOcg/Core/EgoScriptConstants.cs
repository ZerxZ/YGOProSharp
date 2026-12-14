using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.EgoOcg.Core;

// 保留已有 RESET_TO_* 写法，并让传统脚本能使用原生内核的紧凑名称。
[EgoLuaConstantGroup("ScriptConstant", "")]
internal enum EgoScriptConstant : uint
{
    [EgoLuaConstant("RESET_TOGRAVE")] ToGrave = EgoResetFlags.ToGrave,
    [EgoLuaConstant("RESET_TOHAND")] ToHand = EgoResetFlags.ToHand,
    [EgoLuaConstant("RESET_TODECK")] ToDeck = EgoResetFlags.ToDeck,
    [EgoLuaConstant("RESET_TOFIELD")] ToField = EgoResetFlags.ToField,
    ResetsRedirect = EgoResetFlags.TurnSet | EgoResetFlags.ToGrave | EgoResetFlags.Remove |
        EgoResetFlags.TempRemove | EgoResetFlags.ToHand | EgoResetFlags.ToDeck | EgoResetFlags.Overlay | EgoResetFlags.MsChange,
    ResetsWithoutTempRemove = (EgoResetFlags.Standard & ~(EgoResetFlags.TempRemove | EgoResetFlags.LeaveField)) | EgoResetFlags.Overlay,
    TimingsCheckMonster = EgoTiming.Summon | EgoTiming.SpSummon | EgoTiming.FlipSummon,
    TypesTokenMonster = CardType.Monster | CardType.Normal | CardType.Token,
    TypesNormalTrapMonster = CardType.Monster | CardType.Normal | CardType.TrapMonster,
    TypesEffectTrapMonster = CardType.Monster | CardType.Effect | CardType.TrapMonster,
    SummonValueSelf = 1,
    CounterWithoutPermit = 0x1000,
    CounterNeedEnable = 0x2000,
    NoFlipEffect = 0x10000,
    MinId = 128,
    MaxId = 0x0FFFFFFF,
    MaxCounter = ushort.MaxValue,
    MaxParameter = ushort.MaxValue,
    MaxXyzLevel = 0x0FFF
}
