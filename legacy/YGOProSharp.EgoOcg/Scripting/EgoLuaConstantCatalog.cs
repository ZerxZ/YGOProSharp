using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

/// <summary>
/// 由 Roslyn 增量源生成器填充的零反射 Lua / EraScript 全局常量目录与位掩码格式化器。
/// 统一涵盖 EgoOcg 自有枚举与 <c>YGOProSharp.Abstractions.Ocg.Enums</c> 外部枚举，杜绝手写重复常量表。
/// </summary>
[EgoLuaExternalEnum(typeof(CardLocation), "Location", "LOCATION_")]
[EgoLuaExternalEnumAlias(typeof(CardLocation), nameof(CardLocation.MonsterZone), "LOCATION_MZONE")]
[EgoLuaExternalEnumAlias(typeof(CardLocation), nameof(CardLocation.SpellZone), "LOCATION_SZONE")]
[EgoLuaExternalEnumAlias(typeof(CardLocation), nameof(CardLocation.FieldZone), "LOCATION_FZONE")]
[EgoLuaExternalEnumAlias(typeof(CardLocation), nameof(CardLocation.PendulumZone), "LOCATION_PZONE")]
[EgoLuaExternalEnum(typeof(CardPosition), "Position", "POS_")]
[EgoLuaExternalEnumAlias(typeof(CardPosition), nameof(CardPosition.FaceUpAttack), "POS_FACEUP_ATTACK")]
[EgoLuaExternalEnumAlias(typeof(CardPosition), nameof(CardPosition.FaceDownAttack), "POS_FACEDOWN_ATTACK")]
[EgoLuaExternalEnumAlias(typeof(CardPosition), nameof(CardPosition.FaceUpDefence), "POS_FACEUP_DEFENSE")]
[EgoLuaExternalEnumAlias(typeof(CardPosition), nameof(CardPosition.FaceDownDefence), "POS_FACEDOWN_DEFENSE")]
[EgoLuaExternalEnumAlias(typeof(CardPosition), nameof(CardPosition.FaceUp), "POS_FACEUP")]
[EgoLuaExternalEnumAlias(typeof(CardPosition), nameof(CardPosition.FaceDown), "POS_FACEDOWN")]
[EgoLuaExternalEnumAlias(typeof(CardPosition), nameof(CardPosition.Defence), "POS_DEFENSE")]
[EgoLuaExternalEnum(typeof(CardType), "Type", "TYPE_")]
[EgoLuaExternalEnumAlias(typeof(CardType), nameof(CardType.QuickPlay), "TYPE_QUICKPLAY")]
[EgoLuaExternalEnumAlias(typeof(CardType), nameof(CardType.SpSummon), "TYPE_SPSUMMON")]
[EgoLuaExternalEnumAlias(typeof(CardType), nameof(CardType.TrapMonster), "TYPE_TRAPMONSTER")]
[EgoLuaExternalEnum(typeof(CardAttribute), "Attribute", "ATTRIBUTE_")]
[EgoLuaExternalEnum(typeof(DuelPhase), "Phase", "PHASE_")]
public static partial class EgoLuaConstantCatalog
{
    // 托管引擎内部的计次位与各原生内核的 Lua 约定不同，声明和虚拟机共用同一个转换入口。
    internal static ulong ScriptValue(EgoLuaConstantSpec spec, EgoLuaApiTarget target)
    {
        bool modern = target is EgoLuaApiTarget.EdoCompat or EgoLuaApiTarget.KcgCompat;
        if (spec.GroupName == "DeclareOpcode")
            return EgoDeclaration.WireValue(spec.Value, modern);
        if (spec.LuaName == "ATTRIBUTE_ALL" && target is EgoLuaApiTarget.YgoCompat or EgoLuaApiTarget.EdoCompat)
            return 0x7f;
        if (spec.GroupName == "EffectCountCode")
        {
            if (modern)
                return spec.Value >> 28;
            return (EgoEffectCountFlag)spec.Value switch
            {
                EgoEffectCountFlag.Chain => 0x40000000,
                EgoEffectCountFlag.Single => 1,
                _ => spec.Value
            };
        }
        return spec.Value;
    }

    public static IEnumerable<EgoLuaConstantSpec> FilterByTarget(EgoLuaApiTarget target)
    {
        return target switch
        {
            EgoLuaApiTarget.YgoCompat => All.Where(static c => (c.Compat & EgoLuaApiCompat.Ygo) != 0),
            EgoLuaApiTarget.EdoCompat => All.Where(static c => (c.Compat & EgoLuaApiCompat.Edo) != 0),
            EgoLuaApiTarget.KcgCompat => All.Where(static c => (c.Compat & EgoLuaApiGenerator.KcgMask) != 0),
            _ => All
        };
    }

    public static string FormatBitmask(string groupName, ulong value, string fallback)
    {
        if (value == 0)
            return fallback;

        // 优先匹配精确组合常量（如 LOCATION_ONFIELD / POS_FACEUP）
        foreach (EgoLuaConstantSpec spec in All)
        {
            if (spec.GroupName == groupName && spec.Value == value)
                return spec.LuaName;
        }

        List<string> parts = [];
        ulong remaining = value;
        foreach (EgoLuaConstantSpec spec in All)
        {
            if (spec.GroupName != groupName || spec.Value == 0)
                continue;
            // 仅按单比特分解，避免组合掩码重复拼接
            if ((spec.Value & (spec.Value - 1UL)) != 0)
                continue;
            if ((remaining & spec.Value) == spec.Value)
            {
                parts.Add(spec.LuaName);
                remaining &= ~spec.Value;
            }
        }

        return parts.Count > 0 ? string.Join("+", parts) : fallback;
    }

    public static string FormatValue(string groupName, ulong value, string fallback)
    {
        foreach (EgoLuaConstantSpec spec in All)
        {
            if (spec.GroupName == groupName && spec.Value == value)
                return spec.LuaName;
        }
        return fallback;
    }

    public static string FormatEffectType(EgoEffectType type) =>
        FormatBitmask("EffectType", (ulong)type, "EFFECT_TYPE_ACTIVATE");

    public static string FormatEffectCode(EgoEffectCode code)
    {
        uint phase = (uint)code & 0xFFF;
        if (phase > 0 && ((uint)code & ~0xFFFu) == (uint)EgoEffectCode.EventPhase)
            return "EVENT_PHASE+" + FormatValue("Phase", phase, phase.ToString());
        return FormatValue("EffectCode", (ulong)code, "EVENT_FREE_CHAIN");
    }

    public static string FormatLocation(CardLocation location) =>
        FormatBitmask("Location", (ulong)location, "LOCATION_ONFIELD");
}
