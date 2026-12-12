using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

public sealed partial class EgoLuaBridge
{
    // ==================== Effect 库 ====================

    [EgoLuaMethod("Effect", "CreateEffect", Summary = "创建归属于指定卡片的新效果对象", Compat = EgoLuaApiCompat.All, IsInstanceMethod = false)]
    public EgoEffect EffectCreateEffect(EgoCard owner) => _duel.CreateEffect(owner);

    [EgoLuaMethod("Effect", "GlobalEffect", Summary = "创建不归属单卡的全局规则效果对象", Compat = EgoLuaApiCompat.All, IsInstanceMethod = false)]
    public EgoEffect EffectGlobalEffect() => _duel.CreateGlobalEffect();

    [EgoLuaMethod("Effect", "Clone", Summary = "深拷贝当前效果对象（生成新 EffectId）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoEffect EffectClone(EgoEffect e) => _duel.CloneEffect(e);

    [EgoLuaMethod("Effect", "Reset", Summary = "立即停用并卸载该效果对象", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectReset(EgoEffect e) => e.ResetEffect();

    [EgoLuaMethod("Effect", "SetType", Summary = "设置效果类型（严格对齐 C++ effect_set_type 自动补齐区域与触发标志）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetType(EgoEffect e, EgoEffectType type) => e.SetOfficialType(type);

    [EgoLuaMethod("Effect", "SetCode", Summary = "设置效果代码/触发事件（EFFECT_* / EVENT_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetCode(EgoEffect e, EgoEffectCode code) => e.Code = code;

    [EgoLuaMethod("Effect", "SetProperty", Summary = "设置效果特殊标志位（保留内部标志位 0x4F，支持 EFFECT_FLAG_* 与 EDOPro EFFECT_FLAG2_* 双槽）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetProperty(EgoEffect e, ulong flag1, ulong flag2 = 0)
    {
        const EgoEffectFlag internalMask = EgoEffectFlag.Initial | EgoEffectFlag.FuncValue | EgoEffectFlag.CountLimit | EgoEffectFlag.FieldOnly | EgoEffectFlag.AbsoluteTarget;
        e.Property = (e.Property & internalMask) | ((EgoEffectFlag)flag1 & ~internalMask);
        e.Property2 = (EgoEffectFlag2)flag2;
    }

    [EgoLuaMethod("Effect", "SetCategory", Summary = "设置效果分类位掩码（CATEGORY_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetCategory(EgoEffect e, ulong category) => e.Category = category;

    [EgoLuaMethod("Effect", "SetRange", Summary = "设置效果有效区域（LOCATION_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetRange(EgoEffect e, CardLocation range) => e.Range = range;

    [EgoLuaMethod("Effect", "SetTargetRange", Summary = "设置场地持续效果影响双方区域或玩家范围", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetTargetRange(EgoEffect e, uint selfRange, uint oppRange = 0)
    {
        e.TargetRangeSelf = selfRange;
        e.TargetRangeOpp = oppRange;
        e.Property &= ~EgoEffectFlag.AbsoluteTarget;
    }

    [EgoLuaMethod("Effect", "SetAbsoluteRange", Summary = "以绝对玩家视角设置场地持续效果的影响范围（playerid=1 时自动翻转 s/o 槽位）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetAbsoluteRange(EgoEffect e, int player, uint selfRange, uint oppRange = 0)
    {
        e.Property |= EgoEffectFlag.AbsoluteTarget;
        e.FieldPlayer = (uint)player <= 1U ? player : 0;
        if (player == 0)
        {
            e.TargetRangeSelf = selfRange;
            e.TargetRangeOpp = oppRange;
        }
        else
        {
            e.TargetRangeSelf = oppRange;
            e.TargetRangeOpp = selfRange;
        }
    }

    [EgoLuaMethod("Effect", "SetCountLimit", Summary = "设置发动次数上限及共享卡名/作用域标志（同时支持经典高位码与 EDOPro 分离式标志）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetCountLimit(EgoEffect e, int count, uint code = 0, uint flag = 0, int hoptIndex = 0)
    {
        e.SetCountLimit(count, code, flag, unchecked((byte)hoptIndex));
    }

    [EgoLuaMethod("Effect", "CheckCountLimit", Summary = "检查指定玩家当前是否仍保有该效果的剩余可用次数", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool EffectCheckCountLimit(EgoEffect e, int player) => _duel.Chains.CanUseEffectCountLimit(player, e);

    [EgoLuaMethod("Effect", "RestoreCountLimit", Summary = "返还指定玩家该效果的可用次数", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public void EffectRestoreCountLimit(EgoEffect e, int player, int count = 1, bool oathOnly = false)
    {
        if (oathOnly && (e.EffectiveCountFlag & EgoEffectCountFlag.Oath) == 0)
            return;
        _duel.Chains.RestoreEffectCountLimit(player, e, count);
    }

    [EgoLuaMethod("Effect", "SetDescription", Summary = "设置效果提示文本编号（支持 64 位 EDOPro 描述码）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetDescription(EgoEffect e, ulong desc)
    {
        e.ExtendedDescription = desc;
        e.Description = unchecked((uint)desc);
    }

    [EgoLuaMethod("Effect", "SetHintTiming", Summary = "设置自动提示时点（单参调用时双方提示时点均设为 selfTiming，对齐 C++ effect_set_hint_timing）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetHintTiming(EgoEffect e, uint selfTiming, long oppTiming = -1)
    {
        e.HintTimingSelf = selfTiming;
        e.HintTimingOpp = oppTiming < 0 ? selfTiming : unchecked((uint)oppTiming);
    }

    [EgoLuaMethod("Effect", "SetValue", Summary = "设置持续效果的数值修正量、免疫过滤器或动态求值回调", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetValue(EgoEffect e, object? value)
    {
        e.RawValue = value;
        if (value is null)
        {
            e.IntValue = 0;
            e.ValueFunc = null;
            e.ImmuneFilter = null;
            return;
        }
        if (value is Func<EgoEffect, EgoEffect, bool> immuneFn)
        {
            e.ImmuneFilter = immuneFn;
            e.Property |= EgoEffectFlag.FuncValue;
            return;
        }
        if (value is int or uint or long or ulong or double or float or short or ushort or byte or sbyte or decimal)
        {
            e.IntValue = ToInt32Unchecked(value);
            e.ValueFunc = null;
            e.ImmuneFilter = null;
            return;
        }
        if (value is bool b)
        {
            e.IntValue = b ? 1 : 0;
            e.ValueFunc = null;
            e.ImmuneFilter = null;
            return;
        }
        if (_callbackBinder is not null)
        {
            if (_callbackBinder.BindValueInt(value) is { } fn)
            {
                e.ValueFunc = fn;
                e.Property |= EgoEffectFlag.FuncValue;
            }
            if (_callbackBinder.BindImmuneFilter(value) is { } imFn)
            {
                e.ImmuneFilter = imFn;
                e.Property |= EgoEffectFlag.FuncValue;
            }
        }
    }

    [EgoLuaMethod("Effect", "SetReset", Summary = "设置效果重置时机标志（RESET_*）及重置计数（含 RESET_PHASE 自动补齐双侧回合位）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetReset(EgoEffect e, EgoResetFlags reset, int resetCount = 1) =>
        e.SetOfficialReset(reset, resetCount);

    [EgoLuaMethod("Effect", "SetLabel", Summary = "设置效果整数标签", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetLabel(EgoEffect e, long label) => e.Label = label;

    [EgoLuaMethod("Effect", "GetLabel", Summary = "读取效果整数标签", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public long EffectGetLabel(EgoEffect e) => e.Label;

    [EgoLuaMethod("Effect", "SetLabelObject", Summary = "设置效果关联对象（Card / Group / Effect）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetLabelObject(EgoEffect e, object? obj) => e.LabelObject = obj;

    [EgoLuaMethod("Effect", "GetLabelObject", Summary = "读取效果关联对象", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public object? EffectGetLabelObject(EgoEffect e) => e.LabelObject;

    [EgoLuaMethod("Effect", "SetCondition", Summary = "绑定效果发动条件回调", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetCondition(EgoEffect e, object? callback)
    {
        e.RawCondition = callback;
        e.Condition = callback switch
        {
            null => null,
            Func<EgoEffectContext, bool> fn => fn,
            _ when _callbackBinder is not null => _callbackBinder.BindPredicate(callback, passCheckFlag: false),
            _ => e.Condition
        };
    }

    [EgoLuaMethod("Effect", "SetCost", Summary = "绑定效果发动代价回调（自动拆接 chk=0 预检与 chk=1 执行）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetCost(EgoEffect e, object? callback)
    {
        e.RawCost = callback;
        if (callback is null)
        {
            e.CostCheck = null;
            e.Cost = null;
            e.AsyncCost = null;
            return;
        }
        if (callback is Func<EgoEffectContext, bool> fn)
        {
            e.CostCheck = null;
            e.Cost = fn;
            e.AsyncCost = null;
            return;
        }
        if (_callbackBinder is not null)
        {
            e.CostCheck = _callbackBinder.BindCheckPredicate(callback);
            if (_callbackBinder.BindAsyncExecPredicate(callback) is { } asyncExec)
            {
                e.AsyncCost = asyncExec;
                e.Cost = null;
                return;
            }
            if (_callbackBinder.BindAsyncPredicate(callback, passCheckFlag: true) is { } asyncFn)
            {
                e.AsyncCost = asyncFn;
                e.Cost = null;
                return;
            }
            e.Cost = _callbackBinder.BindPredicate(callback, passCheckFlag: true);
        }
    }

    [EgoLuaMethod("Effect", "SetTarget", Summary = "绑定效果取对象/校验回调或持续场地效果目标过滤器", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetTarget(EgoEffect e, object? callback)
    {
        e.RawTarget = callback;
        if (callback is null)
        {
            e.TargetCheck = null;
            e.Target = null;
            e.AsyncTarget = null;
            e.TargetFilter = null;
            return;
        }
        if (callback is Func<EgoEffectContext, bool> fn)
        {
            e.TargetCheck = null;
            e.Target = fn;
            e.AsyncTarget = null;
            return;
        }
        if (_callbackBinder is not null)
        {
            // 同时绑定持续效果过滤器 TargetFilter(e, c) 与发动效果 TargetCheck(chk=0) / AsyncTarget(chk=1)
            e.TargetFilter = _callbackBinder.BindTargetFilter(callback);
            e.TargetCheck = _callbackBinder.BindCheckPredicate(callback);
            if (_callbackBinder.BindAsyncExecPredicate(callback) is { } asyncExec)
            {
                e.AsyncTarget = asyncExec;
                e.Target = null;
                return;
            }
            if (_callbackBinder.BindAsyncPredicate(callback, passCheckFlag: true) is { } asyncFn)
            {
                e.AsyncTarget = asyncFn;
                e.Target = null;
                return;
            }
            e.Target = _callbackBinder.BindPredicate(callback, passCheckFlag: true);
        }
    }

    [EgoLuaMethod("Effect", "SetOperation", Summary = "绑定效果处理执行回调", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetOperation(EgoEffect e, object? callback)
    {
        e.RawOperation = callback;
        if (callback is null)
        {
            e.Operation = null;
            e.AsyncOperation = null;
            return;
        }
        if (callback is Action<EgoEffectContext> act)
        {
            e.Operation = act;
            e.AsyncOperation = null;
            return;
        }
        if (_callbackBinder?.BindAsyncOperation(callback) is { } asyncOp)
        {
            e.AsyncOperation = asyncOp;
            e.Operation = null;
            return;
        }
        if (_callbackBinder is not null)
            e.Operation = _callbackBinder.BindOperation(callback);
    }

    [EgoLuaMethod("Effect", "SetOwnerPlayer", Summary = "设置效果归属玩家", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetOwnerPlayer(EgoEffect e, int player) => e.FieldPlayer = player;

    [EgoLuaMethod("Effect", "GetHandler", Summary = "获取效果当前挂载的卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard EffectGetHandler(EgoEffect e) => e.Handler;

    [EgoLuaMethod("Effect", "SetHandler", Summary = "更换效果的处理卡片，保留其注册状态", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public void EffectSetHandler(EgoEffect e, EgoCard handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        if (e.Handler == handler)
            return;
        // KCG 临时实体的快照属于被改写的卡片，修改处理卡不能把还原数据转嫁给另一张卡。
        if (e.EntityChange is null && e.Handler.Effects.Remove(e))
            handler.RegisterEffect(e);
        else
            e.Handler = handler;
    }

    [EgoLuaMethod("Effect", "GetHandlerPlayer", Summary = "获取效果当前挂载卡片的控制者编号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int EffectGetHandlerPlayer(EgoEffect e) => e.IsFieldGlobal ? e.FieldPlayer : e.Handler.Controller;

    [EgoLuaMethod("Effect", "GetOwner", Summary = "获取效果原始创建卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard EffectGetOwner(EgoEffect e) => e.Owner;

    [EgoLuaMethod("Effect", "SetOwner", Summary = "更换效果的来源卡片，保留处理卡片", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public void EffectSetOwner(EgoEffect e, EgoCard owner) =>
        e.Owner = owner ?? throw new ArgumentNullException(nameof(owner));

    [EgoLuaMethod("Effect", "GetOwnerPlayer", Summary = "获取效果原始创建卡片的控制者编号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int EffectGetOwnerPlayer(EgoEffect e) => e.IsFieldGlobal ? e.FieldPlayer : e.Owner.Controller;

    [EgoLuaMethod("Effect", "GetType", Summary = "获取效果类型掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint EffectGetType(EgoEffect e) => (uint)e.Type;

    [EgoLuaMethod("Effect", "GetCode", Summary = "获取效果代码/事件码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint EffectGetCode(EgoEffect e) => (uint)e.Code;

    [EgoLuaMethod("Effect", "GetProperty", Summary = "获取效果标志位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public ulong EffectGetProperty(EgoEffect e) => (ulong)e.Property;

    [EgoLuaMethod("Effect", "GetCategory", Summary = "获取效果分类掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public ulong EffectGetCategory(EgoEffect e) => e.Category;

    [EgoLuaMethod("Effect", "GetDescription", Summary = "获取效果描述文本编号（支持 64 位扩展描述码）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public ulong EffectGetDescription(EgoEffect e) => e.ExtendedDescription != 0 ? e.ExtendedDescription : e.Description;

    [EgoLuaMethod("Effect", "GetValue", Summary = "获取效果静态数值或原始值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public object? EffectGetValue(EgoEffect e) => e.RawValue ?? e.IntValue;

    [EgoLuaMethod("Effect", "GetActivateLocation", Summary = "获取效果发动时所在区域", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int EffectGetActivateLocation(EgoEffect e)
    {
        EgoChainLink? link = _duel.Chains.ActiveContextLink;
        return link is not null && ReferenceEquals(link.Effect, e)
            ? (int)link.TriggerLocation
            : (int)e.Handler.Location;
    }

    [EgoLuaMethod("Effect", "GetActivateSequence", Summary = "获取效果发动时所在区域序号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int EffectGetActivateSequence(EgoEffect e)
    {
        EgoChainLink? link = _duel.Chains.ActiveContextLink;
        return link is not null && ReferenceEquals(link.Effect, e)
            ? link.TriggerSequence
            : e.Handler.Sequence;
    }

    [EgoLuaMethod("Effect", "IsHasType", Summary = "判断效果是否包含指定类型位", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool EffectIsHasType(EgoEffect e, EgoEffectType type) => e.IsHasType(type);

    [EgoLuaMethod("Effect", "IsHasProperty", Summary = "判断效果是否包含指定标志位（同时校验 flag1 与 flag2）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool EffectIsHasProperty(EgoEffect e, ulong flag1, ulong flag2 = 0) =>
        e.IsHasProperty((EgoEffectFlag)flag1, (EgoEffectFlag2)flag2);

    [EgoLuaMethod("Effect", "GetReset", Summary = "获取效果重置标志位", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint EffectGetReset(EgoEffect e) => (uint)e.Reset;

    [EgoLuaMethod("Effect", "IsDeleted", Summary = "判断该效果对象是否已被卸载失效", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool EffectIsDeleted(EgoEffect e) => !e.IsActive;

    [EgoLuaMethod("Effect", "IsHasCategory", Summary = "判断效果是否包含指定分类位", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool EffectIsHasCategory(EgoEffect e, ulong category) => e.IsHasCategory(category);

    [EgoLuaMethod("Effect", "IsActiveType", Summary = "判断效果发动时生效类型是否包含指定卡片类型（灵摆发动按灵摆+魔法判定）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool EffectIsActiveType(EgoEffect e, CardType cardType) => (e.GetActiveType() & (uint)cardType) != 0;

    [EgoLuaMethod("Effect", "IsActivated", Summary = "判断该效果是否为入连锁发动型效果", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool EffectIsActivated(EgoEffect e) => e.IsActivatableType;

    [EgoLuaMethod("Effect", "GetOwnerTargetCount", Summary = "获取效果持续对象数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int EffectGetOwnerTargetCount(EgoEffect e) => e.Handler.TargetCards.Count;

    [EgoLuaMethod("Effect", "GetCondition", Summary = "获取效果绑定的原始条件函数", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public object? EffectGetCondition(EgoEffect e) => e.RawCondition;

    [EgoLuaMethod("Effect", "GetCost", Summary = "获取效果绑定的原始代价函数", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public object? EffectGetCost(EgoEffect e) => e.RawCost;

    [EgoLuaMethod("Effect", "GetTarget", Summary = "获取效果绑定的原始取对象/目标过滤函数", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public object? EffectGetTarget(EgoEffect e) => e.RawTarget;

    [EgoLuaMethod("Effect", "GetOperation", Summary = "获取效果绑定的原始处理函数", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public object? EffectGetOperation(EgoEffect e) => e.RawOperation;

    [EgoLuaMethod("Effect", "IsCostChecked", Summary = "判断当前效果发动是否需要执行代价检查", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool EffectIsCostChecked(EgoEffect e) => e.IsCostChecked;

    [EgoLuaMethod("Effect", "SetCostCheck", Summary = "设置当前效果是否执行代价检查", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetCostCheck(EgoEffect e, bool check) => e.IsCostChecked = check;

    [EgoLuaMethod("Effect", "UseCountLimit", Summary = "手动消耗指定玩家对该效果的发动次数（支持 oathOnly 过滤）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectUseCountLimit(EgoEffect e, int player, int count = 1, bool oathOnly = false)
    {
        if (oathOnly && (e.EffectiveCountFlag & EgoEffectCountFlag.Oath) == 0)
            return;
        for (int i = 0; i < Math.Max(1, count); i++)
            _duel.Chains.RecordEffectUsage(player, e);
    }

    [EgoLuaMethod("Effect", "GetActiveType", Summary = "获取效果发动时的生效类型位掩码（对齐 C++ effect::get_active_type）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint EffectGetActiveType(EgoEffect e) => e.GetActiveType();

    [EgoLuaMethod("Effect", "GetFieldID", Summary = "获取效果在当前对局中的唯一场上编号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint EffectGetFieldID(EgoEffect e) => e.FieldId;

    [EgoLuaMethod("Effect", "GetRange", Summary = "获取效果生效的区域位掩码（LOCATION_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint EffectGetRange(EgoEffect e) => (uint)e.Range;

    [EgoLuaMethod("Effect", "GetTargetRange", Summary = "获取场地持续效果影响双方区域的范围（Lua 多返回 s_range, o_range）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint EffectGetTargetRange(EgoEffect e) => e.TargetRangeSelf;

    [EgoLuaMethod("Effect", "GetHintTiming", Summary = "获取效果双方自动提示时点（Lua 多返回 selfTiming, oppTiming）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint EffectGetHintTiming(EgoEffect e) => e.HintTimingSelf;

    [EgoLuaMethod("Effect", "GetCountLimit", Summary = "获取效果次数限制五元组（Lua 多返回 remaining, max, code, flag, hoptIndex）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public int EffectGetCountLimit(EgoEffect e) => _duel.Chains.GetRemainingCountLimit(EffectGetHandlerPlayer(e), e);

    [EgoLuaMethod("Effect", "GetLuaRef", Summary = "获取效果对象在当前会话中的唯一整数引用编号（EDOPro 扩展）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public int EffectGetLuaRef(EgoEffect e) => (int)e.EffectId;

    [EgoLuaMethod("Effect", "FromLuaRef", Summary = "按会话整数引用编号还原效果对象（EDOPro 扩展）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = false)]
    public EgoEffect? EffectFromLuaRef(int refId) => _duel.GetEffectById(unchecked((uint)refId));

    [EgoLuaMethod("Effect", "IsHasRange", Summary = "判断效果生效区域是否包含指定区域位", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool EffectIsHasRange(EgoEffect e, CardLocation range) => (e.Range & range) != 0;

    [EgoLuaMethod("Effect", "IsActivatable", Summary = "判断指定玩家在当前局面下是否可发动该效果", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool EffectIsActivatable(EgoEffect e, int player, bool neglectLoc = false, bool neglectTarget = false) =>
        _duel.Chains.IsEffectActivatable(e, player, neglectLoc, neglectTarget);
}
