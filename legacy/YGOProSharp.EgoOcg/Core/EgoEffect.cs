using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>临时实体的前态。单字段变更仅捕获已转换的值，重放时不调用脚本。</summary>
internal sealed record EgoEntityChange(
    EgoCard Subject,
    EgoCardData Before,
    EgoCard? BeforeRealCard,
    Action<EgoCardData>? ApplyField,
    bool ReplaceEffects);

/// <summary>
/// 效果回调上下文，贯穿 Condition / Cost / Target / Operation 全生命周期。
/// </summary>
public sealed class EgoEffectContext
{
    public required EgoDuel Duel { get; init; }
    public required EgoEffect Effect { get; init; }
    public required EgoCard Handler { get; init; }
    public required int TriggerPlayer { get; init; }
    internal object?[]? SummonArguments { get; init; }
    public EgoEffect? ReasonEffect { get; init; }
    public EgoReason Reason { get; init; }
    public EgoGroup? EventGroup { get; init; }
    public int EventPlayer { get; init; }
    public int EventValue { get; init; }
    public int ReasonPlayer { get; init; }
    public EgoGroup Targets { get; } = new();
    public int TargetPlayer { get; set; }
    public int TargetParam { get; set; }
    public int ChainLinkNumber { get; init; }
}

/// <summary>
/// EgoOcg 卡片效果对象（同时支持同步 C# 回调、真实 YGOPro/EDOPro chk=0/1 检查与零 <c>await</c> 协程挂起异步回调）。
/// </summary>
public sealed class EgoEffect
{
    public uint EffectId { get; }
    public uint FieldId { get; internal set; }
    public uint CopyId { get; internal set; }
    public EgoCard Owner { get; internal set; }
    public EgoCard Handler { get; internal set; }

    public uint Description { get; set; }
    /// <summary>64 位扩展效果描述编号（兼容 EDOPro <c>(code &lt;&lt; 20) | stringid</c> 编码）。</summary>
    public ulong ExtendedDescription { get; set; }
    public EgoEffectType Type { get; set; }
    public EgoEffectCode Code { get; set; }
    public EgoEffectFlag Property { get; set; }
    public EgoEffectFlag2 Property2 { get; set; }
    public ulong Category { get; set; }
    public CardLocation Range { get; set; }
    public uint TargetRangeSelf { get; set; }
    public uint TargetRangeOpp { get; set; }
    public uint HintTimingSelf { get; set; }
    public uint HintTimingOpp { get; set; }

    public int CountLimit { get; set; }
    public uint CountLimitCode { get; set; }
    /// <summary>分离式次数限制作用域标志（Oath / Duel / Single / Chain），避免高位卡密碰撞。</summary>
    public EgoEffectCountFlag CountLimitFlag { get; set; }
    /// <summary>EDOPro 同卡名多效果 HOPT 子索引（支持 <c>SetCountLimit(1, {id, hoptIdx}, flag)</c>）。</summary>
    public byte CountLimitHoptIndex { get; set; }
    public EgoResetFlags Reset { get; set; }
    public int ResetCount { get; set; } = 1;
    public int IntValue { get; set; }
    private long _label;
    public long Label
    {
        get => _label;
        set
        {
            _label = value;
            Labels.Clear();
            Labels.Add(value);
        }
    }
    /// <summary>支持官方变参 <c>Effect.SetLabel(a, b, ...)</c> 与多返回 <c>Effect.GetLabel()</c>。</summary>
    public List<long> Labels { get; } = [];
    public object? LabelObject { get; set; }
    public bool IsActive { get; set; } = true;
    internal EgoEntityChange? EntityChange { get; set; }
    /// <summary>官方 <c>Effect.IsCostChecked()</c> 状态位（默认为 true）。</summary>
    public bool IsCostChecked { get; set; } = true;
    /// <summary>持续效果条件/目标过滤器重入保护标记，防止自指场地光环（如无限泡影）递归栈溢出。</summary>
    internal bool IsEvaluatingConditionOrTarget { get; set; }

    /// <summary>是否通过 <c>Duel.RegisterEffect</c> 注册为全局/玩家场地效果。</summary>
    public bool IsFieldGlobal { get; internal set; }

    /// <summary>全局效果所属玩家编号（0 或 1）。</summary>
    public int FieldPlayer { get; internal set; }

    public Func<EgoEffectContext, bool>? Condition { get; set; }
    /// <summary>发动前预检（对应 Lua <c>cost(e,tp,...,chk=0)</c>）。</summary>
    public Func<EgoEffectContext, bool>? CostCheck { get; set; }
    public Func<EgoEffectContext, bool>? Cost { get; set; }
    /// <summary>发动前取对象预检（对应 Lua <c>target(e,tp,...,chk=0)</c>）。</summary>
    public Func<EgoEffectContext, bool>? TargetCheck { get; set; }
    public Func<EgoEffectContext, bool>? Target { get; set; }
    /// <summary>持续/场地/装备效果的适用对象过滤器（对应 Lua <c>SetTarget(function(e,c) ... end)</c>）。</summary>
    public Func<EgoEffect, EgoCard, bool>? TargetFilter { get; set; }
    /// <summary>动态数值求值回调（对应 Lua <c>SetValue(function(e,c) ... end)</c>）。</summary>
    public Func<EgoEffect, EgoCard?, int>? ValueFunc { get; set; }
    /// <summary>效果免疫判定回调（对应 <c>EFFECT_IMMUNE_EFFECT</c> 的 <c>SetValue(function(e,te) ... end)</c>）。</summary>
    public Func<EgoEffect, EgoEffect, bool>? ImmuneFilter { get; set; }
    public object? RawValue { get; set; }
    public object? RawCondition { get; set; }
    public object? RawCost { get; set; }
    public object? RawTarget { get; set; }
    public object? RawOperation { get; set; }
    public Action<EgoEffectContext>? Operation { get; set; }

    public Func<EgoEffectContext, CancellationToken, ValueTask<bool>>? AsyncCost { get; set; }
    public Func<EgoEffectContext, CancellationToken, ValueTask<bool>>? AsyncTarget { get; set; }
    public Func<EgoEffectContext, CancellationToken, ValueTask>? AsyncOperation { get; set; }

    public void SetLabels(ReadOnlySpan<long> values)
    {
        Labels.Clear();
        for (int i = 0; i < values.Length; i++)
            Labels.Add(values[i]);
        _label = values.Length > 0 ? values[0] : 0;
    }

    internal EgoEffect(uint effectId, EgoCard owner)
    {
        EffectId = effectId;
        FieldId = effectId;
        Owner = owner;
        Handler = owner;
    }

    public bool IsHasProperty(EgoEffectFlag flag) => (Property & flag) != 0;
    public bool IsHasProperty(EgoEffectFlag flag1, EgoEffectFlag2 flag2) =>
        (flag1 == EgoEffectFlag.None || (Property & flag1) != 0) &&
        (flag2 == EgoEffectFlag2.None || (Property2 & flag2) != 0);
    public bool IsHasCategory(ulong cat) => (Category & cat) != 0;
    public bool IsHasType(EgoEffectType type) => (Type & type) != 0;

    /// <summary>
    /// 设置效果次数上限，同时兼容经典 YGOPro 高位标志合并写法（<c>id + EFFECT_COUNT_CODE_OATH</c>）与
    /// EDOPro 分离式 <c>(count, {code, hoptIndex}, flag)</c> 写法。
    /// </summary>
    public void SetCountLimit(int count, uint code = 0, uint rawFlag = 0, byte hoptIndex = 0)
    {
        CountLimit = count <= 0 ? 1 : count;
        EgoEffectCountFlag normalizedFlag = NormalizeCountFlag(rawFlag) | ExtractClassicHighFlags(code);
        uint baseCode = code & 0x0FFFFFFFU;
        if ((normalizedFlag & EgoEffectCountFlag.Chain) != 0 && baseCode == 0)
            normalizedFlag |= EgoEffectCountFlag.Single;
        CountLimitCode = baseCode;
        CountLimitFlag = normalizedFlag;
        CountLimitHoptIndex = hoptIndex;
        Property |= EgoEffectFlag.CountLimit;
    }

    /// <summary>
    /// 对齐 YGOPro / EDOPro <c>libeffect.cpp:effect_set_type</c> 的官方隐式标志推导规则：
    /// - <c>EFFECT_TYPE_ACTIVATE</c> 自动补齐 <c>EFFECT_TYPE_FIELD</c> 并默认赋予 <c>SZONE + FZONE + HAND</c> 区域；
    /// - <c>EFFECT_TYPE_FLIP</c> 自动绑定 <c>EVENT_FLIP</c> 与 <c>SINGLE + TRIGGER_F/O</c>；
    /// - <c>IGNITION / QUICK_O / QUICK_F</c> 自动补齐 <c>EFFECT_TYPE_FIELD</c>；
    /// - 连锁与永续动作类（<c>0x0FF0</c>）自动同步维护 <c>EFFECT_TYPE_ACTIONS</c> 位。
    /// </summary>
    public void SetOfficialType(EgoEffectType rawType)
    {
        EgoEffectType v = rawType;
        if ((v & EgoEffectType.Activate) != 0)
        {
            v = EgoEffectType.Field | EgoEffectType.Activate;
            Range = CardLocation.SpellZone | CardLocation.FieldZone | CardLocation.Hand;
        }
        else if ((v & EgoEffectType.Flip) != 0)
        {
            Code = EgoEffectCode.EventFlip;
            if ((v & EgoEffectType.TriggerOptional) != 0)
            {
                v = EgoEffectType.Single | EgoEffectType.Flip | EgoEffectType.TriggerOptional;
                Property |= EgoEffectFlag.Delay;
            }
            else
            {
                v = EgoEffectType.Single | EgoEffectType.Flip | EgoEffectType.TriggerForced;
            }
        }
        else if ((v & (EgoEffectType.Ignition | EgoEffectType.QuickOptional | EgoEffectType.QuickForced)) != 0)
        {
            v |= EgoEffectType.Field;
        }

        if (((uint)v & 0x0FF0U) != 0)
            v |= EgoEffectType.Actions;
        else
            v &= ~EgoEffectType.Actions;

        Type = v;
    }

    /// <summary>
    /// 对齐 YGOPro / EDOPro <c>libeffect.cpp:effect_set_reset</c>：
    /// <c>count == 0</c> 归一化为 <c>1</c>；含 <c>RESET_PHASE</c> 且未指定单侧回合时自动补齐 <c>SELF_TURN | OPPO_TURN</c>。
    /// </summary>
    public void SetOfficialReset(EgoResetFlags reset, int resetCount = 1)
    {
        if ((reset & EgoResetFlags.Phase) != 0 && (reset & (EgoResetFlags.SelfTurn | EgoResetFlags.OppoTurn)) == 0)
            reset |= EgoResetFlags.SelfTurn | EgoResetFlags.OppoTurn;
        Reset = reset;
        ResetCount = resetCount <= 0 ? 1 : resetCount;
    }

    /// <summary>
    /// 对齐官方 <c>effect::get_active_type()</c>：灵摆发动返回 <c>TYPE_PENDULUM | TYPE_SPELL</c>，
    /// 魔陷卡发动返回其魔陷子类型，陷阱怪兽视同怪兽/陷阱规则处理。
    /// </summary>
    public uint GetActiveType()
    {
        if ((Type & EgoEffectType.Activate) != 0)
        {
            if ((Range & CardLocation.PendulumZone) != 0 || Handler.IsInPendulumZone || (Handler.Data.Type & (uint)CardType.Pendulum) != 0 && Handler.IsMonster)
                return (uint)(CardType.Pendulum | CardType.Spell);
            if ((Handler.Data.Type & (uint)CardType.Trap) != 0)
                return Handler.GetTypeFlags() & ~(uint)CardType.Monster;
            return (Handler.GetTypeFlags() & ~(uint)CardType.Monster) | (uint)CardType.Spell;
        }
        return Handler.GetTypeFlags();
    }

    /// <summary>返回 EDOPro <c>Effect.GetCountLimit</c> 第 4 返回值所需的低 4 位移位标志表示（1=OATH, 2=DUEL, 4=SINGLE, 8=CHAIN）。</summary>
    public uint ShiftedCountFlag => ((uint)EffectiveCountFlag >> 28) & 0xFU;

    public static EgoEffectCountFlag NormalizeCountFlag(uint rawFlag)
    {
        EgoEffectCountFlag flag = ExtractClassicHighFlags(rawFlag);
        // 兼容 EDOPro 低位分离常量（OATH=0x1, DUEL=0x2, SINGLE=0x4, CHAIN=0x8）
        if ((rawFlag & 0x1U) != 0) flag |= EgoEffectCountFlag.Oath;
        if ((rawFlag & 0x2U) != 0) flag |= EgoEffectCountFlag.Duel;
        if ((rawFlag & 0x4U) != 0) flag |= EgoEffectCountFlag.Single;
        if ((rawFlag & 0x8U) != 0) flag |= EgoEffectCountFlag.Chain;
        return flag;
    }

    public static EgoEffectCountFlag ExtractClassicHighFlags(uint rawCode)
    {
        EgoEffectCountFlag flag = EgoEffectCountFlag.None;
        if ((rawCode & (uint)EgoEffectCountFlag.Oath) != 0) flag |= EgoEffectCountFlag.Oath;
        if ((rawCode & (uint)EgoEffectCountFlag.Duel) != 0) flag |= EgoEffectCountFlag.Duel;
        if ((rawCode & (uint)EgoEffectCountFlag.Single) != 0) flag |= EgoEffectCountFlag.Single;
        if ((rawCode & (uint)EgoEffectCountFlag.Chain) != 0) flag |= EgoEffectCountFlag.Chain;
        return flag;
    }

    /// <summary>
    /// 生成无碰撞 64 位计数键（参考 EDOPro <c>generate_count_map_key</c>）：
    /// - 携带 <c>SINGLE</c> 或未指定共享码时，绑定至具体卡片实例 <see cref="EgoCard.CardId"/>；
    /// - 指定共享卡密时，将 <see cref="CountLimitHoptIndex"/> 打包至高 32 位，避免多效果 HOPT 冲突。
    /// </summary>
    public ulong GenerateCountMapKey()
    {
        EgoEffectCountFlag effectiveFlag = CountLimitFlag | ExtractClassicHighFlags(CountLimitCode);
        uint baseCode = CountLimitCode & 0x0FFFFFFFU;

        if ((effectiveFlag & EgoEffectCountFlag.Single) != 0)
        {
            uint scopeTag = baseCode != 0 ? baseCode : 0xFFFFFFFFU;
            return ((ulong)Handler.CardId << 32) | scopeTag;
        }

        if (baseCode == 0)
            return (1UL << 63) | ((ulong)Handler.CardId << 32) | EffectId;

        return ((ulong)CountLimitHoptIndex << 32) | baseCode;
    }

    public EgoEffectCountFlag EffectiveCountFlag => CountLimitFlag | ExtractClassicHighFlags(CountLimitCode);

    public bool IsTriggerType =>
        (Type & (EgoEffectType.TriggerOptional | EgoEffectType.TriggerForced | EgoEffectType.Flip)) != 0;

    public bool IsManualActivatableType =>
        (Type & (EgoEffectType.Activate | EgoEffectType.Ignition | EgoEffectType.QuickOptional | EgoEffectType.QuickForced)) != 0;

    public bool IsActivatableType => IsManualActivatableType || IsTriggerType;

    /// <summary>是否为动作/事件型效果（Activate / Flip / Ignition / Trigger / Quick / Continuous），非静态持续状态效果。</summary>
    public bool IsActionType =>
        (Type & (EgoEffectType.Actions | EgoEffectType.Activate | EgoEffectType.Flip | EgoEffectType.Ignition |
                 EgoEffectType.TriggerOptional | EgoEffectType.QuickOptional | EgoEffectType.TriggerForced |
                 EgoEffectType.QuickForced | EgoEffectType.Continuous)) != 0;

    /// <summary>是否为召唤/素材手续类特殊效果（其 Condition 签名非标准 (e,tp,...)，严禁在通用状态枚举中直接调用）。</summary>
    public bool IsProcedureCode =>
        Code is EgoEffectCode.FusionMaterial or EgoEffectCode.SpSummonProc or EgoEffectCode.SummonProc or
                EgoEffectCode.LimitSummonProc or EgoEffectCode.SetProc or EgoEffectCode.LimitSetProc or
                EgoEffectCode.SpSummonProcG;

    public bool IsQuickEffect =>
        (Type & (EgoEffectType.QuickOptional | EgoEffectType.QuickForced)) != 0
        || ((Type & EgoEffectType.Activate) != 0 && (Handler.IsTrap || Handler.IsType(CardType.QuickPlay)))
        || ((Type & EgoEffectType.Ignition) != 0 && Handler.HasActiveEffect(EgoEffectCode.BecomeQuick));

    public bool IsSpellSpeed2OrHigher =>
        IsQuickEffect || (Handler.IsTrap && (Type & EgoEffectType.Activate) != 0);

    public bool IsCounterTrap =>
        Handler.IsTrap && Handler.IsType(CardType.Counter) && (Type & EgoEffectType.Activate) != 0;

    public int EvaluateIntValue(EgoCard? target = null) =>
        ValueFunc is not null ? ValueFunc(this, target) : IntValue;

    public bool IsInRange(EgoCard card)
    {
        if (Range == 0)
            return IsInRange(card.Location);

        if ((Range & card.Location) != 0)
            return true;

        if (card.Location == CardLocation.SpellZone)
        {
            if ((Range & CardLocation.FieldZone) != 0 && card.Sequence == EgoPlayerField.FieldSpellSlot)
                return true;
            if ((Range & CardLocation.PendulumZone) != 0 && card.IsInPendulumZone)
                return true;
        }

        return false;
    }

    public bool IsInRange(CardLocation location)
    {
        if (Range == 0)
        {
            if ((Type & EgoEffectType.Activate) != 0)
                return location == CardLocation.Hand || location == CardLocation.SpellZone;
            if ((Type & EgoEffectType.Single) != 0 && !IsHasProperty(EgoEffectFlag.SingleRange))
                return true;
            return location == CardLocation.MonsterZone || location == CardLocation.SpellZone;
        }

        if ((Range & location) != 0)
            return true;

        // 场地区 / 灵摆区在底层物理上位于 SpellZone 槽位
        if (location == CardLocation.SpellZone && (Range & (CardLocation.FieldZone | CardLocation.PendulumZone)) != 0)
            return true;

        return false;
    }

    public bool MatchesFieldTargetRange(int effectController, EgoCard candidate)
    {
        if (IsHasProperty(EgoEffectFlag.IgnoreRange))
            return true;

        uint locMask = IsHasProperty(EgoEffectFlag.AbsoluteTarget)
            ? (candidate.Controller == 0 ? TargetRangeSelf : TargetRangeOpp)
            : (candidate.Controller == effectController ? TargetRangeSelf : TargetRangeOpp);
        if (locMask == 0)
            return false;

        if (((uint)candidate.Location & locMask) != 0)
            return true;

        if (candidate.Location == CardLocation.SpellZone &&
            ((locMask & (uint)CardLocation.FieldZone) != 0 && candidate.Sequence == EgoPlayerField.FieldSpellSlot))
            return true;

        return false;
    }

    public EgoEffect Clone(uint newEffectId)
    {
        EgoEffect clone = new(newEffectId, Owner)
        {
            Handler = Handler,
            Description = Description,
            ExtendedDescription = ExtendedDescription,
            Type = Type,
            Code = Code,
            Property = Property,
            Property2 = Property2,
            Category = Category,
            Range = Range,
            TargetRangeSelf = TargetRangeSelf,
            TargetRangeOpp = TargetRangeOpp,
            HintTimingSelf = HintTimingSelf,
            HintTimingOpp = HintTimingOpp,
            CountLimit = CountLimit,
            CountLimitCode = CountLimitCode,
            CountLimitFlag = CountLimitFlag,
            CountLimitHoptIndex = CountLimitHoptIndex,
            Reset = Reset,
            ResetCount = ResetCount,
            IntValue = IntValue,
            LabelObject = LabelObject,
            IsActive = IsActive,
            IsCostChecked = IsCostChecked,
            Condition = Condition,
            CostCheck = CostCheck,
            Cost = Cost,
            TargetCheck = TargetCheck,
            Target = Target,
            TargetFilter = TargetFilter,
            ValueFunc = ValueFunc,
            ImmuneFilter = ImmuneFilter,
            RawValue = RawValue,
            RawCondition = RawCondition,
            RawCost = RawCost,
            RawTarget = RawTarget,
            RawOperation = RawOperation,
            Operation = Operation,
            AsyncCost = AsyncCost,
            AsyncTarget = AsyncTarget,
            AsyncOperation = AsyncOperation
        };
        if (Labels.Count > 0)
            clone.SetLabels(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(Labels));
        else
            clone.Label = Label;
        return clone;
    }

    public void ResetEffect()
    {
        IsActive = false;
        EgoCard registration = EntityChange?.Subject ?? Handler;
        int index = registration.Effects.IndexOf(this);
        if (index >= 0)
            registration.RemoveEffectAt(index);
        registration.Duel?.RemoveFieldEffect(this);
    }
}
