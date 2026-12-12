using System.Globalization;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Scripting;

/// <summary>
/// 脚本运行时可注入的回调适配契约：将脚本侧闭包（Lua / EraScript 函数）转换为托管 <see cref="EgoEffect"/> 同步、预检或可挂起异步委托。
/// </summary>
public interface IEgoScriptCallbackBinder
{
    Func<EgoEffectContext, bool> BindPredicate(object callable, bool passCheckFlag);
    Action<EgoEffectContext> BindOperation(object callable);
    Func<EgoEffectContext, bool>? BindCheckPredicate(object callable) => null;
    Func<EgoEffectContext, CancellationToken, ValueTask<bool>>? BindAsyncPredicate(object callable, bool passCheckFlag) => null;
    Func<EgoEffectContext, CancellationToken, ValueTask<bool>>? BindAsyncExecPredicate(object callable) => null;
    Func<EgoEffectContext, CancellationToken, ValueTask>? BindAsyncOperation(object callable) => null;
    Func<EgoEffect, EgoCard, bool>? BindTargetFilter(object callable) => null;
    Func<EgoEffect, EgoCard?, int>? BindValueInt(object callable) => null;
    Func<EgoEffect, EgoEffect, bool>? BindImmuneFilter(object callable) => null;
    Func<EgoEffect, int, int, bool>? BindChainLimit(object callable) => null;
    bool EvaluateCustomPredicate(object callable, ReadOnlySpan<object?> args) => false;
    void RefreshCardCode(EgoCard card) { }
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

    internal bool HasScriptCallback(object? callable) =>
        callable is not null && _callbackBinder is not null && callable is not Delegate and not ValueType and not string;

    internal bool EvaluateScriptPredicate(object? callable, ReadOnlySpan<object?> args) =>
        callable is not null && _callbackBinder is not null && _callbackBinder.EvaluateCustomPredicate(callable, args);

    // ==================== Debug 库 ====================

    [EgoLuaMethod("Debug", "Message", Summary = "输出调试日志至宿主 LogHandler（兼容任意类型与 EDOPro 变参）", Compat = EgoLuaApiCompat.All)]
    public void DebugMessage(object? message) => _duel.Log(Convert.ToString(message, CultureInfo.InvariantCulture) ?? "nil", EgoLogType.FromScript);

    [EgoLuaMethod("Debug", "AddCard", Summary = "调试/残局模式向指定区域直接放置一张卡片（目标怪兽格已占用时自动作为超量素材叠放）", Compat = EgoLuaApiCompat.All)]
    public EgoCard DebugAddCard(uint code, int owner, int controller, CardLocation rawLocation, int sequence, CardPosition pos, bool proc = false)
    {
        if (!_duel.Options.AllowDebugApi)
            throw new InvalidOperationException("Debug.AddCard is disabled unless EgoDuelOptions.AllowDebugApi is enabled.");
        _ = _duel.GetPlayerField(owner);
        _ = _duel.GetPlayerField(controller);

        // 对齐 EDOPro 符号子区域（LOCATION_STZONE=0x400, MMZONE=0x800, EMZONE=0x1000）与 YGOPro 物理区域
        uint locBits = (uint)rawLocation;
        CardLocation location = (CardLocation)(locBits & 0x3FFU);
        if ((locBits & 0x400U) != 0)
        {
            location = CardLocation.SpellZone;
            if (_duel.Ruleset.IsThreeColumnField) sequence += 1;
        }
        else if ((locBits & 0x800U) != 0)
        {
            location = CardLocation.MonsterZone;
            if (_duel.Ruleset.IsThreeColumnField) sequence += 1;
        }
        else if ((locBits & 0x1000U) != 0)
        {
            location = CardLocation.MonsterZone;
            sequence += 5;
        }

        if (location == CardLocation.Extra && pos == 0)
            pos = CardPosition.FaceDownDefence;

        // 对齐 ygopro-core / EDOPro libdebug.cpp：若场上目标格已有卡片，则将新卡作为该卡的超量素材叠放
        if (location == CardLocation.MonsterZone &&
            (uint)sequence < (uint)_duel.Players[controller].MonsterZones.Length &&
            _duel.Players[controller].MonsterZones[sequence] is { } hostMonster)
        {
            EgoCard mat = _duel.CreateDetachedCard(code, owner);
            _duel.Overlay(hostMonster, [mat]);
            if (proc)
                mat.Status |= EgoCardStatus.ProcComplete;
            return mat;
        }

        EgoCard card = _duel.AddCard(code, owner, controller, location, sequence, pos);
        if (proc)
            card.Status |= EgoCardStatus.ProcComplete;
        return card;
    }

    [EgoLuaMethod("Debug", "SetPlayerInfo", Summary = "调试/残局模式设置玩家生命值、起始手牌与每回合抽卡数", Compat = EgoLuaApiCompat.All)]
    public void DebugSetPlayerInfo(int player, int lp, int startHand, int drawCount)
    {
        if (!_duel.Options.AllowDebugApi)
            throw new InvalidOperationException("Debug.SetPlayerInfo is disabled unless EgoDuelOptions.AllowDebugApi is enabled.");
        _duel.SetPlayerInfo(player, lp, startHand, drawCount);
    }

    [EgoLuaMethod("Debug", "PreSummon", Summary = "调试/残局模式预设卡片的召唤方式与召唤来源区域", Compat = EgoLuaApiCompat.All)]
    public void DebugPreSummon(EgoCard card, EgoSummonType summonType, CardLocation summonLocation = 0, int summonSequence = 0, bool summonPzone = false)
    {
        if (!_duel.Options.AllowDebugApi)
            throw new InvalidOperationException("Debug.PreSummon is disabled unless EgoDuelOptions.AllowDebugApi is enabled.");
        card.SummonType = summonType;
        card.SummonLocation = summonLocation;
        card.PreviousSequence = summonSequence;
        card.PreviousInPendulumZone = summonPzone;
    }

    [EgoLuaMethod("Debug", "PreEquip", Summary = "调试/残局模式直接将装备卡装备到表侧怪兽", Compat = EgoLuaApiCompat.All)]
    public bool DebugPreEquip(EgoCard equipCard, EgoCard target)
    {
        if (!_duel.Options.AllowDebugApi)
            throw new InvalidOperationException("Debug.PreEquip is disabled unless EgoDuelOptions.AllowDebugApi is enabled.");
        if (equipCard.Location != CardLocation.SpellZone || target.Location != CardLocation.MonsterZone || target.IsFaceDown)
            return false;
        equipCard.EquipTarget = target;
        if (!target.EquipCards.Contains(equipCard))
            target.EquipCards.Add(equipCard);
        equipCard.SetCardTarget(target);
        return true;
    }

    [EgoLuaMethod("Debug", "PreSetTarget", Summary = "调试/残局模式直接建立持续取对象关系", Compat = EgoLuaApiCompat.All)]
    public void DebugPreSetTarget(EgoCard card, EgoCard target)
    {
        if (!_duel.Options.AllowDebugApi)
            throw new InvalidOperationException("Debug.PreSetTarget is disabled unless EgoDuelOptions.AllowDebugApi is enabled.");
        card.SetCardTarget(target);
    }

    [EgoLuaMethod("Debug", "PreAddCounter", Summary = "调试/残局模式直接向卡片放置指示物", Compat = EgoLuaApiCompat.All)]
    public void DebugPreAddCounter(EgoCard card, int counterType, int count = 1)
    {
        if (!_duel.Options.AllowDebugApi)
            throw new InvalidOperationException("Debug.PreAddCounter is disabled unless EgoDuelOptions.AllowDebugApi is enabled.");
        ushort normalizedType = (ushort)(counterType & ~0x1000);
        card.AddCounter(normalizedType, (ushort)Math.Max(0, count));
    }

    [EgoLuaMethod("Debug", "ReloadFieldBegin", Summary = "调试/残局模式清空场地并重设 64 位决斗标志与大师规则", Compat = EgoLuaApiCompat.All)]
    public void DebugReloadFieldBegin(ulong flag, int rule = 0, bool build = false) => _duel.ReloadFieldBegin(flag, rule, build);

    [EgoLuaMethod("Debug", "ReloadFieldEnd", Summary = "调试/残局模式结束布局并向客户端下发 MSG_RELOAD_FIELD", Compat = EgoLuaApiCompat.All)]
    public void DebugReloadFieldEnd() => _duel.ReloadFieldEnd();

    [EgoLuaMethod("Debug", "SetAIName", Summary = "调试/残局模式设置对手 AI 显示名称", Compat = EgoLuaApiCompat.All)]
    public void DebugSetAIName(string name)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(name ?? string.Empty);
        int len = Math.Min(bytes.Length, 100);
        _duel.Messages.WriteMessage(GameMessage.AiName, w =>
        {
            w.WriteUInt16((ushort)len);
            w.WriteBytes(bytes.AsSpan(0, len));
            w.WriteByte(0);
        });
    }

    [EgoLuaMethod("Debug", "ShowHint", Summary = "调试/残局模式向客户端弹出提示文本消息", Compat = EgoLuaApiCompat.All)]
    public void DebugShowHint(string message)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(message ?? string.Empty);
        int len = Math.Min(bytes.Length, 1024);
        _duel.Messages.WriteMessage(GameMessage.ShowHint, w =>
        {
            w.WriteUInt16((ushort)len);
            w.WriteBytes(bytes.AsSpan(0, len));
            w.WriteByte(0);
        });
    }

    [EgoLuaMethod("Debug", "PrintStacktrace", Summary = "输出当前脚本调用栈至调试日志（对齐 EDOPro Debug.PrintStacktrace）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public void DebugPrintStacktrace() => _duel.Log("Lua stacktrace requested.", EgoLogType.ForDebug);

    [EgoLuaMethod("Debug", "CardToStringWrapper", Summary = "将卡片对象格式化为可读调试字符串（对齐 EDOPro Debug.CardToStringWrapper）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public string DebugCardToStringWrapper(object? target) =>
        target is EgoCard c ? $"Card: c{c.Code} (id={c.CardId}, loc={c.Location}, seq={c.Sequence})" : $"Object: {target}";

    /// <summary>
    /// 兼容 Lua 64 位整数 / 双精度浮点位掩码的无溢出参数转换（对齐 C++ <c>lua_tointeger</c> 截断语义）。
    /// </summary>
    private static T ConvertArg<T>(object? value)
    {
        if (value is T typed)
            return typed;
        if (value is null)
            return default!;

        if (typeof(T) == typeof(int) || typeof(T) == typeof(int?))
            return (T)(object)ToInt32Unchecked(value);
        if (typeof(T) == typeof(uint) || typeof(T) == typeof(uint?))
            return (T)(object)ToUInt32Unchecked(value);
        if (typeof(T) == typeof(long) || typeof(T) == typeof(long?))
            return (T)(object)ToInt64Unchecked(value);
        if (typeof(T) == typeof(ulong) || typeof(T) == typeof(ulong?))
            return (T)(object)ToUInt64Unchecked(value);
        if (typeof(T) == typeof(byte))
            return (T)(object)unchecked((byte)ToInt64Unchecked(value));
        if (typeof(T) == typeof(ushort))
            return (T)(object)unchecked((ushort)ToInt64Unchecked(value));
        if (typeof(T) == typeof(bool))
            return (T)(object)(value is bool b ? b : value is not false);
        if (typeof(T) == typeof(string))
            return (T)(object)(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);

        return (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture);
    }

    private static long ToInt64Unchecked(object value) => value switch
    {
        long l => l,
        int i => i,
        uint u => u,
        ulong ul => unchecked((long)ul),
        double d => double.IsFinite(d) ? unchecked((long)d) : 0L,
        float f => float.IsFinite(f) ? unchecked((long)f) : 0L,
        short s => s,
        ushort us => us,
        byte b => b,
        sbyte sb => sb,
        bool bo => bo ? 1L : 0L,
        Enum e => Convert.ToInt64(e, CultureInfo.InvariantCulture),
        _ => Convert.ToInt64(value, CultureInfo.InvariantCulture)
    };

    private static ulong ToUInt64Unchecked(object value) => value switch
    {
        ulong ul => ul,
        long l => unchecked((ulong)l),
        uint u => u,
        int i => unchecked((ulong)i),
        double d => double.IsFinite(d) ? (d >= 0.0 ? unchecked((ulong)d) : unchecked((ulong)(long)d)) : 0UL,
        float f => float.IsFinite(f) ? (f >= 0.0f ? unchecked((ulong)f) : unchecked((ulong)(long)f)) : 0UL,
        Enum e => Convert.ToUInt64(e, CultureInfo.InvariantCulture),
        _ => unchecked((ulong)ToInt64Unchecked(value))
    };

    private static int ToInt32Unchecked(object value) => unchecked((int)ToInt64Unchecked(value));
    private static uint ToUInt32Unchecked(object value) => unchecked((uint)ToInt64Unchecked(value));
}
