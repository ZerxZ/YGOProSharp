using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// 效果回调上下文，贯穿 Condition / Cost / Target / Operation 全生命周期。
/// </summary>
public sealed class EgoEffectContext
{
    public required EgoDuel Duel { get; init; }
    public required EgoEffect Effect { get; init; }
    public required EgoCard Handler { get; init; }
    public required int TriggerPlayer { get; init; }
    public EgoEffect? ReasonEffect { get; init; }
    public EgoReason Reason { get; init; }
    public EgoGroup? EventGroup { get; init; }
    public EgoGroup Targets { get; } = new();
    public int ChainLinkNumber { get; init; }
}

/// <summary>
/// EgoOcg 卡片效果对象（同时支持同步 C# 回调与零 <c>await</c> 协程挂起异步回调）。
/// </summary>
public sealed class EgoEffect
{
    public uint EffectId { get; }
    public EgoCard Owner { get; }
    public EgoCard Handler { get; internal set; }

    public uint Description { get; set; }
    public EgoEffectType Type { get; set; }
    public EgoEffectCode Code { get; set; }
    public CardLocation Range { get; set; }
    public int CountLimit { get; set; }
    public uint CountLimitCode { get; set; }
    public EgoResetFlags Reset { get; set; }
    public int IntValue { get; set; }
    public bool IsActive { get; set; } = true;

    public Func<EgoEffectContext, bool>? Condition { get; set; }
    public Func<EgoEffectContext, bool>? Cost { get; set; }
    public Func<EgoEffectContext, bool>? Target { get; set; }
    public Action<EgoEffectContext>? Operation { get; set; }

    public Func<EgoEffectContext, CancellationToken, ValueTask<bool>>? AsyncCost { get; set; }
    public Func<EgoEffectContext, CancellationToken, ValueTask<bool>>? AsyncTarget { get; set; }
    public Func<EgoEffectContext, CancellationToken, ValueTask>? AsyncOperation { get; set; }

    internal EgoEffect(uint effectId, EgoCard owner)
    {
        EffectId = effectId;
        Owner = owner;
        Handler = owner;
    }

    public bool IsTriggerType =>
        (Type & (EgoEffectType.TriggerOptional | EgoEffectType.TriggerForced)) != 0;

    public bool IsManualActivatableType =>
        (Type & (EgoEffectType.Activate | EgoEffectType.Ignition | EgoEffectType.QuickOptional | EgoEffectType.QuickForced)) != 0;

    public bool IsActivatableType => IsManualActivatableType || IsTriggerType;

    public bool IsQuickEffect =>
        (Type & (EgoEffectType.QuickOptional | EgoEffectType.QuickForced)) != 0
        || ((Type & EgoEffectType.Activate) != 0 && (Handler.IsTrap || Handler.IsType(CardType.QuickPlay)));

    public bool IsSpellSpeed2OrHigher =>
        IsQuickEffect || (Handler.IsTrap && (Type & EgoEffectType.Activate) != 0);

    public bool IsCounterTrap =>
        Handler.IsTrap && Handler.IsType(CardType.Counter) && (Type & EgoEffectType.Activate) != 0;

    public bool IsInRange(CardLocation location)
    {
        if (Range == 0)
        {
            if ((Type & EgoEffectType.Activate) != 0)
                return location == CardLocation.Hand || location == CardLocation.SpellZone;
            return location == CardLocation.MonsterZone || location == CardLocation.SpellZone;
        }
        return (Range & location) != 0;
    }
}
