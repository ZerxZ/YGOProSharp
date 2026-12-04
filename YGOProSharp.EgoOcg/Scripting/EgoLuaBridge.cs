using System.Globalization;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Scripting;

/// <summary>
/// 脚本运行时可注入的回调适配契约：将脚本侧闭包（Lua / EraScript 函数）转换为托管 <see cref="EgoEffect"/> 同步或可挂起异步委托。
/// </summary>
public interface IEgoScriptCallbackBinder
{
    Func<EgoEffectContext, bool> BindPredicate(object callable, bool passCheckFlag);
    Action<EgoEffectContext> BindOperation(object callable);
    Func<EgoEffectContext, CancellationToken, ValueTask<bool>>? BindAsyncPredicate(object callable, bool passCheckFlag) => null;
    Func<EgoEffectContext, CancellationToken, ValueTask>? BindAsyncOperation(object callable) => null;
}

/// <summary>
/// EgoOcg 的 5 大标准脚本库托管桥接层（Card / Effect / Group / Duel / Debug）。
/// 通过 Roslyn 源生成器 <c>EgoOcgBindingGenerator</c> 在编译期自动生成：
/// 1) 零反射 API 目录 <c>GeneratedMethods</c>；
/// 2) 零反射静态分发器 <c>TryInvoke(library, methodName, args, out result)</c>；
/// 3) 驱动 <see cref="EgoLuaApiGenerator"/> 与 <c>EraScriptEgoRuntime</c> 自动投影全部接口。
/// </summary>
[GenerateEgoLuaBindings]
public sealed partial class EgoLuaBridge(EgoDuel duel)
{
    private readonly EgoDuel _duel = duel ?? throw new ArgumentNullException(nameof(duel));
    private IEgoScriptCallbackBinder? _callbackBinder;

    public void SetCallbackBinder(IEgoScriptCallbackBinder? binder) => _callbackBinder = binder;

    // ==================== Duel 库 ====================

    [EgoLuaMethod("Duel", "GetLP", Summary = "获取指定玩家当前生命值", Compat = EgoLuaApiCompat.All)]
    public int DuelGetLP(int player) => _duel.GetPlayerField(player).LifePoints;

    [EgoLuaMethod("Duel", "SetLP", Summary = "设置指定玩家生命值并检测胜负", Compat = EgoLuaApiCompat.All)]
    public void DuelSetLP(int player, int lp) => _duel.SetLp(player, lp);

    [EgoLuaMethod("Duel", "GetTurnPlayer", Summary = "获取当前回合玩家编号（0 或 1）", Compat = EgoLuaApiCompat.All)]
    public int DuelGetTurnPlayer() => _duel.TurnPlayer;

    [EgoLuaMethod("Duel", "GetTurnCount", Summary = "获取当前总回合数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetTurnCount() => _duel.TurnCount;

    [EgoLuaMethod("Duel", "GetCurrentPhase", Summary = "获取当前对局阶段（PHASE_*）", Compat = EgoLuaApiCompat.All)]
    public int DuelGetCurrentPhase() => (int)_duel.CurrentPhase;

    [EgoLuaMethod("Duel", "Draw", Summary = "令指定玩家从主卡组抽卡，牌库空时判负", Compat = EgoLuaApiCompat.All)]
    public int DuelDraw(int player, int count, EgoReason reason = EgoReason.Effect) => _duel.Draw(player, count, reason);

    [EgoLuaMethod("Duel", "Damage", Summary = "对指定玩家造成生命值伤害", Compat = EgoLuaApiCompat.All)]
    public int DuelDamage(int player, int value, EgoReason reason = EgoReason.Effect) => _duel.Damage(player, value, reason);

    [EgoLuaMethod("Duel", "Recover", Summary = "回复指定玩家生命值", Compat = EgoLuaApiCompat.All)]
    public int DuelRecover(int player, int value, EgoReason reason = EgoReason.Effect) => _duel.Recover(player, value, reason);

    [EgoLuaMethod("Duel", "CheckLPCost", Summary = "检查指定玩家是否拥有足够生命值支付代价", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckLpCost(int player, int cost) => cost <= 0 || _duel.GetPlayerField(player).LifePoints >= cost;

    [EgoLuaMethod("Duel", "PayLPCost", Summary = "支付生命值代价，LP 不足时返回 false", Compat = EgoLuaApiCompat.All)]
    public bool DuelPayLpCost(int player, int cost) => _duel.PayLpCost(player, cost);

    [EgoLuaMethod("Duel", "Destroy", Summary = "破坏单张卡或卡片集合并送入墓地", Compat = EgoLuaApiCompat.All)]
    public int DuelDestroy(object? target, EgoReason reason = EgoReason.Effect) => target switch
    {
        EgoCard card => _duel.Destroy(card, reason),
        EgoGroup group => _duel.Destroy(group, reason),
        _ => 0
    };

    [EgoLuaMethod("Duel", "SendtoGrave", Summary = "将单张卡或卡片集合送去墓地", Compat = EgoLuaApiCompat.All)]
    public int DuelSendToGrave(object? target, EgoReason reason = EgoReason.Effect) => target switch
    {
        EgoCard card => _duel.SendToGrave(card, reason),
        EgoGroup group => group.ToList().Sum(c => _duel.SendToGrave(c, reason)),
        _ => 0
    };

    [EgoLuaMethod("Duel", "SendtoHand", Summary = "将单张卡或卡片集合加入手牌", Compat = EgoLuaApiCompat.All)]
    public int DuelSendToHand(object? target, EgoReason reason = EgoReason.Effect) => target switch
    {
        EgoCard card => _duel.SendToHand(card, reason),
        EgoGroup group => group.ToList().Sum(c => _duel.SendToHand(c, reason)),
        _ => 0
    };

    [EgoLuaMethod("Duel", "Remove", Summary = "将单张卡或卡片集合以指定表示形式除外", Compat = EgoLuaApiCompat.All)]
    public int DuelRemove(object? target, CardPosition pos = CardPosition.FaceUpAttack, EgoReason reason = EgoReason.Effect) => target switch
    {
        EgoCard card => _duel.Remove(card, pos, reason),
        EgoGroup group => group.ToList().Sum(c => _duel.Remove(c, pos, reason)),
        _ => 0
    };

    [EgoLuaMethod("Duel", "SpecialSummon", Summary = "特殊召唤怪兽至指定玩家场上", Compat = EgoLuaApiCompat.All)]
    public bool DuelSpecialSummon(EgoCard card, int targetPlayer, CardPosition pos = CardPosition.FaceUpAttack) => _duel.SpecialSummon(card, targetPlayer, pos);

    [EgoLuaMethod("Duel", "ShuffleDeck", Summary = "洗切指定玩家主卡组", Compat = EgoLuaApiCompat.All)]
    public void DuelShuffleDeck(int player) => _duel.ShuffleDeck(player);

    [EgoLuaMethod("Duel", "GetFieldGroupCount", Summary = "查询双方指定区域的卡片总数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetFieldGroupCount(int player, CardLocation selfLocation, CardLocation oppLocation) =>
        _duel.GetMatchingGroup(player, selfLocation, oppLocation).Count;

    [EgoLuaMethod("Duel", "GetMatchingGroup", Summary = "获取双方指定区域的卡片集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetMatchingGroup(int player, CardLocation selfLocation, CardLocation oppLocation) =>
        _duel.GetMatchingGroup(player, selfLocation, oppLocation);

    [EgoLuaMethod("Duel", "GetCurrentChain", Summary = "获取当前连锁堆叠数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetCurrentChain() => _duel.CurrentChain.Count;

    [EgoLuaMethod("Duel", "NegateActivation", Summary = "无效指定连锁序号的发动", Compat = EgoLuaApiCompat.All)]
    public bool DuelNegateActivation(int chainNumber) => _duel.NegateActivation(chainNumber);

    [EgoLuaMethod("Duel", "NegateEffect", Summary = "无效指定连锁序号的效果处理", Compat = EgoLuaApiCompat.All)]
    public bool DuelNegateEffect(int chainNumber) => _duel.NegateEffect(chainNumber);

    [EgoLuaMethod("Duel", "Win", Summary = "宣告指定玩家获胜（0/1/2=平局）", Compat = EgoLuaApiCompat.All)]
    public void DuelWin(int winnerPlayer, EgoWinReason reason = EgoWinReason.Effect) => _duel.DeclareWin(winnerPlayer, reason);

    [EgoLuaMethod("Duel", "LoadScript", Summary = "按任意字符串文件名动态加载辅助脚本（EDOPro / EgoOcg 特性）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public bool DuelLoadScript(string scriptName) => _duel.LoadScript(scriptName);

    [EgoLuaMethod("Duel", "GetDuelFlags", Summary = "获取 64 位规则标志掩码（EgoOcg / EDOPro）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public ulong DuelGetFlags() => (ulong)_duel.Flags;

    // ==================== Card 库 ====================

    [EgoLuaMethod("Card", "GetCode", Summary = "获取卡片当前卡密", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetCode(EgoCard c) => c.Code;

    [EgoLuaMethod("Card", "GetOriginalCode", Summary = "获取卡片原始卡密（异画返回 Alias）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetOriginalCode(EgoCard c) => c.OriginalCode;

    [EgoLuaMethod("Card", "GetType", Summary = "获取卡片类型位掩码（TYPE_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetType(EgoCard c) => c.Data.Type;

    [EgoLuaMethod("Card", "IsType", Summary = "判断卡片是否包含指定类型标志", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsType(EgoCard c, CardType type) => c.IsType(type);

    [EgoLuaMethod("Card", "GetLevel", Summary = "获取怪兽等级", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetLevel(EgoCard c) => c.GetLevel();

    [EgoLuaMethod("Card", "GetRank", Summary = "获取超量怪兽阶级", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetRank(EgoCard c) => c.GetRank();

    [EgoLuaMethod("Card", "GetLink", Summary = "获取连接怪兽连接数", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetLink(EgoCard c) => c.GetLink();

    [EgoLuaMethod("Card", "GetAttribute", Summary = "获取怪兽属性位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetAttribute(EgoCard c) => c.Data.Attribute;

    [EgoLuaMethod("Card", "GetRace", Summary = "获取 64 位怪兽种族位掩码（兼容 32 位与 EDO 64 位扩展种族）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public ulong CardGetRace(EgoCard c) => (ulong)c.Data.Race;

    [EgoLuaMethod("Card", "GetAttack", Summary = "获取怪兽当前攻击力（含增减修正）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetAttack(EgoCard c) => c.GetAttack();

    [EgoLuaMethod("Card", "GetDefense", Summary = "获取怪兽当前守备力（含增减修正）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetDefense(EgoCard c) => c.GetDefense();

    [EgoLuaMethod("Card", "GetBaseAttack", Summary = "获取怪兽原本攻击力", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetBaseAttack(EgoCard c) => c.BaseAttack;

    [EgoLuaMethod("Card", "GetBaseDefense", Summary = "获取怪兽原本守备力", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetBaseDefense(EgoCard c) => c.BaseDefense;

    [EgoLuaMethod("Card", "GetControler", Summary = "获取卡片当前控制者编号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetControler(EgoCard c) => c.Controller;

    [EgoLuaMethod("Card", "GetOwner", Summary = "获取卡片持有者编号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetOwner(EgoCard c) => c.Owner;

    [EgoLuaMethod("Card", "GetLocation", Summary = "获取卡片当前所在区域（LOCATION_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetLocation(EgoCard c) => (int)c.Location;

    [EgoLuaMethod("Card", "GetSequence", Summary = "获取卡片在当前区域内的序号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetSequence(EgoCard c) => c.Sequence;

    [EgoLuaMethod("Card", "GetPosition", Summary = "获取卡片当前表示形式（POS_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetPosition(EgoCard c) => (int)c.Position;

    [EgoLuaMethod("Card", "IsFaceup", Summary = "判断卡片是否为表侧表示", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsFaceup(EgoCard c) => c.IsFaceUp;

    [EgoLuaMethod("Card", "IsFacedown", Summary = "判断卡片是否为里侧表示", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsFacedown(EgoCard c) => c.IsFaceDown;

    [EgoLuaMethod("Card", "IsSetCard", Summary = "判断卡片是否属于指定字段（SetCode）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsSetCard(EgoCard c, uint setCode) => c.Data.IsSetCode(setCode);

    [EgoLuaMethod("Card", "RegisterEffect", Summary = "向卡片注册效果对象", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardRegisterEffect(EgoCard c, EgoEffect e) => c.RegisterEffect(e);

    [EgoLuaMethod("Card", "AddCounter", Summary = "为卡片放置指示物", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardAddCounter(EgoCard c, int counterType, int count) => c.AddCounter((ushort)counterType, (ushort)count);

    [EgoLuaMethod("Card", "GetCounter", Summary = "查询卡片上的指示物数量（0 表示全部）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetCounter(EgoCard c, int counterType = 0) => c.GetCounter((ushort)counterType);

    // ==================== Effect 库 ====================

    [EgoLuaMethod("Effect", "CreateEffect", Summary = "创建归属于指定卡片的新效果对象", Compat = EgoLuaApiCompat.All, IsInstanceMethod = false)]
    public EgoEffect EffectCreateEffect(EgoCard owner) => _duel.CreateEffect(owner);

    [EgoLuaMethod("Effect", "SetType", Summary = "设置效果类型（EFFECT_TYPE_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetType(EgoEffect e, EgoEffectType type) => e.Type = type;

    [EgoLuaMethod("Effect", "SetCode", Summary = "设置效果代码/触发事件（EFFECT_* / EVENT_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetCode(EgoEffect e, EgoEffectCode code) => e.Code = code;

    [EgoLuaMethod("Effect", "SetRange", Summary = "设置效果有效区域（LOCATION_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetRange(EgoEffect e, CardLocation range) => e.Range = range;

    [EgoLuaMethod("Effect", "SetCountLimit", Summary = "设置每回合发动次数上限及共享卡名计数码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetCountLimit(EgoEffect e, int count, uint code = 0)
    {
        e.CountLimit = count;
        e.CountLimitCode = code;
    }

    [EgoLuaMethod("Effect", "SetDescription", Summary = "设置效果提示文本编号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetDescription(EgoEffect e, uint desc) => e.Description = desc;

    [EgoLuaMethod("Effect", "SetValue", Summary = "设置持续效果的数值修正量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetValue(EgoEffect e, int value) => e.IntValue = value;

    [EgoLuaMethod("Effect", "SetReset", Summary = "设置效果重置时机标志（RESET_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetReset(EgoEffect e, EgoResetFlags reset) => e.Reset = reset;

    [EgoLuaMethod("Effect", "SetCondition", Summary = "绑定效果发动条件回调", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetCondition(EgoEffect e, object? callback)
    {
        e.Condition = callback switch
        {
            null => null,
            Func<EgoEffectContext, bool> fn => fn,
            _ when _callbackBinder is not null => _callbackBinder.BindPredicate(callback, passCheckFlag: false),
            _ => e.Condition
        };
    }

    [EgoLuaMethod("Effect", "SetCost", Summary = "绑定效果发动代价回调", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetCost(EgoEffect e, object? callback)
    {
        if (callback is null)
        {
            e.Cost = null;
            e.AsyncCost = null;
            return;
        }
        if (callback is Func<EgoEffectContext, bool> fn)
        {
            e.Cost = fn;
            e.AsyncCost = null;
            return;
        }
        if (_callbackBinder?.BindAsyncPredicate(callback, passCheckFlag: true) is { } asyncFn)
        {
            e.AsyncCost = asyncFn;
            e.Cost = null;
            return;
        }
        if (_callbackBinder is not null)
            e.Cost = _callbackBinder.BindPredicate(callback, passCheckFlag: true);
    }

    [EgoLuaMethod("Effect", "SetTarget", Summary = "绑定效果取对象与校验回调", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetTarget(EgoEffect e, object? callback)
    {
        if (callback is null)
        {
            e.Target = null;
            e.AsyncTarget = null;
            return;
        }
        if (callback is Func<EgoEffectContext, bool> fn)
        {
            e.Target = fn;
            e.AsyncTarget = null;
            return;
        }
        if (_callbackBinder?.BindAsyncPredicate(callback, passCheckFlag: true) is { } asyncFn)
        {
            e.AsyncTarget = asyncFn;
            e.Target = null;
            return;
        }
        if (_callbackBinder is not null)
            e.Target = _callbackBinder.BindPredicate(callback, passCheckFlag: true);
    }

    [EgoLuaMethod("Effect", "SetOperation", Summary = "绑定效果处理执行回调", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void EffectSetOperation(EgoEffect e, object? callback)
    {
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

    [EgoLuaMethod("Effect", "GetHandler", Summary = "获取效果当前挂载的卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard EffectGetHandler(EgoEffect e) => e.Handler;

    // ==================== Group 库 ====================

    [EgoLuaMethod("Group", "CreateGroup", Summary = "创建一个空的卡片集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = false)]
    public EgoGroup GroupCreateGroup() => new();

    [EgoLuaMethod("Group", "GetCount", Summary = "获取集合内的卡片数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int GroupGetCount(EgoGroup g) => g.Count;

    [EgoLuaMethod("Group", "AddCard", Summary = "向集合添加卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void GroupAddCard(EgoGroup g, EgoCard c) => g.AddCard(c);

    [EgoLuaMethod("Group", "RemoveCard", Summary = "从集合移除卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool GroupRemoveCard(EgoGroup g, EgoCard c) => g.RemoveCard(c);

    [EgoLuaMethod("Group", "GetFirst", Summary = "重置迭代游标并返回首张卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? GroupGetFirst(EgoGroup g) => g.GetFirst();

    [EgoLuaMethod("Group", "GetNext", Summary = "推进迭代游标并返回下一张卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? GroupGetNext(EgoGroup g) => g.GetNext();

    [EgoLuaMethod("Group", "Merge", Summary = "合并另一集合的所有卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void GroupMerge(EgoGroup g, EgoGroup other) => g.Merge(other);

    [EgoLuaMethod("Group", "Sub", Summary = "从当前集合剔除另一集合的卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void GroupSub(EgoGroup g, EgoGroup other) => g.Sub(other);

    // ==================== Debug 库 ====================

    [EgoLuaMethod("Debug", "Message", Summary = "输出调试日志至宿主 LogHandler", Compat = EgoLuaApiCompat.All)]
    public void DebugMessage(string message) => _duel.Log(message, EgoLogType.ForDebug);

    [EgoLuaMethod("Debug", "AddCard", Summary = "调试/残局模式向指定区域直接放置一张卡片", Compat = EgoLuaApiCompat.All)]
    public EgoCard DebugAddCard(uint code, int owner, int controller, CardLocation location, int sequence, CardPosition pos)
    {
        if (!_duel.Options.AllowDebugApi)
            throw new InvalidOperationException("Debug.AddCard is disabled unless EgoDuelOptions.AllowDebugApi is enabled.");
        return _duel.AddCard(code, owner, controller, location, sequence, pos);
    }

    [EgoLuaMethod("Debug", "SetPlayerInfo", Summary = "调试/残局模式设置玩家生命值、起始手牌与每回合抽卡数", Compat = EgoLuaApiCompat.All)]
    public void DebugSetPlayerInfo(int player, int lp, int startHand, int drawCount)
    {
        if (!_duel.Options.AllowDebugApi)
            throw new InvalidOperationException("Debug.SetPlayerInfo is disabled unless EgoDuelOptions.AllowDebugApi is enabled.");
        _duel.SetPlayerInfo(player, lp, startHand, drawCount);
    }

    private static T ConvertArg<T>(object? value)
    {
        if (value is T typed)
            return typed;
        if (value is null)
            return default!;
        if (typeof(T) == typeof(int))
            return (T)(object)Convert.ToInt32(value, CultureInfo.InvariantCulture);
        if (typeof(T) == typeof(uint))
            return (T)(object)Convert.ToUInt32(value, CultureInfo.InvariantCulture);
        if (typeof(T) == typeof(ulong))
            return (T)(object)Convert.ToUInt64(value, CultureInfo.InvariantCulture);
        if (typeof(T) == typeof(byte))
            return (T)(object)Convert.ToByte(value, CultureInfo.InvariantCulture);
        if (typeof(T) == typeof(bool))
            return (T)(object)Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        if (typeof(T) == typeof(string))
            return (T)(object)(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
        return (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture);
    }
}
