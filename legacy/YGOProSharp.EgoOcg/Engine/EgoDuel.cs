using System.Buffers.Binary;
using System.Text;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Formats;
using YGOProSharp.EgoOcg.Formats.Legacy;
using YGOProSharp.EgoOcg.Protocol;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.EgoOcg.Engine;

/// <summary>
/// EgoOcg v2 纯 C# 零原生决斗引擎状态机（核心装配、卡片/效果注册表、双轨脚本加载与队伍轮换）：
/// - 阶段与回合推进见 <c>EgoDuel.PhasesAndTurns.cs</c>；
/// - 区域移动、LP、替代破坏与控制权操作见 <c>EgoDuel.Operations.cs</c>；
/// - 通常/上级/反转/特殊/灵摆召唤见 <c>EgoDuel.Summoning.cs</c>；
/// - 专属技能见 <c>EgoDuel.Skills.cs</c>。
/// </summary>
public sealed partial class EgoDuel : IDisposable
{
    private static readonly ulong[] DefaultRngSeed =
    [
        0x9E3779B97F4A7C15UL,
        0xBF58476D1CE4E5B9UL,
        0x94D049BB133111EBUL,
        0xD6E8FEB86659FD93UL
    ];

    private static readonly string[] LegacyCorePreloadScripts = ["constant.lua", "utility.lua", "procedure.lua"];

    private readonly EgoContentCatalog? _contentCatalog;
    private readonly EgoContentLayout _contentLayout;
    private readonly Func<string, byte[]?> _eraScriptReader;
    private readonly Func<uint, EgoCardData?> _cardReader;
    private readonly Func<string, byte[]?> _legacyLuaReader;
    private readonly EgoScriptRegistry _scriptRegistry;
    private readonly IEgoLuaRuntime? _luaRuntime;
    private readonly Action<string, EgoLogType>? _logHandler;
    private readonly HashSet<string> _loadedEraScripts = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _loadedLegacyScripts = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<EgoCard> _allCards = [];
    private readonly Dictionary<uint, EgoEffect> _effectsById = [];
    private readonly Dictionary<int, EgoGroup> _groupsByRef = [];
    private int _nextGroupRef = 1;
    private readonly List<EgoEffect> _fieldEffects = [];
    private readonly List<EgoCard> _assumedCards = [];
    private readonly List<EgoDuelEvent> _eventLog = [];
    private readonly List<EgoCard> _stepSummoningBuffer = [];
    private readonly EgoWireEventProjector _wireProjector;
    private EgoDuelHooks? _hooks;

    private uint _nextCardId = 1;
    private uint _nextEffectId = 1;
    private uint _nextCopyId = 1;
    private bool _started;
    private bool _disposed;
    private bool _legacyCorePreloaded;
    private bool _adjustingSelfDestroy;
    private bool _selfDestroyDisabled;
    private bool _revealSelectDeckSequence;
    private bool _forceTurnEndAfterRelay;
    private bool _phaseEventRaised;
    private bool _handLimitCheckedThisEndPhase;
    private readonly bool[] _pendulumSummonedThisTurn = new bool[2];
    private int _tagSwapTurnCounter;
    private byte[] _lastCoinResults = [];
    private readonly byte[] _lastDiceResults = new byte[5];
    private readonly Dictionary<(uint CounterId, int ActivityType), Func<EgoCard, bool>?> _customActivityFilters = [];
    private readonly Dictionary<uint, Func<EgoEffect, int, int, bool>?> _customChainActivityFilters = [];
    private readonly Dictionary<(int Player, uint CounterId, int ActivityType), int> _customActivityCounts = [];
    private readonly HashSet<(int Player, uint Code)> _spSummonedOnceThisTurn = [];

    private EgoPendingPrompt? _pendingPrompt;
    private EgoPendingPrompt? _promptAfterHint;
    private bool _hasResponse;
    private int _responseInt;
    // null 表示通过整数重载响应，长度为零的字节帧则是无效输入。
    private byte[]? _responseBytes;

    internal EgoZoneManager Zones { get; }
    internal EgoChainResolver Chains { get; }
    internal EgoBattleResolver Battle { get; }
    internal EgoEventBus EventBus { get; }
    internal EgoEventBus Events => EventBus;
    internal EgoInteractionGate Interactions { get; } = new();
    internal IReadOnlyList<EgoEffect> FieldEffects => _fieldEffects;

    public EgoDuelOptions Options { get; }
    public bool ShouldPromptZoneSelection => Options.PromptZoneSelection ?? false;
    internal bool UsesClassicProcessor { get; set; }
    internal bool PromptEmptyChains => Options.PromptEmptyChains ?? (UsesClassicProcessor || Options.Profile != EgoApiProfile.Classic);
    public EgoDuelRuleset Ruleset { get; private set; }
    public EgoDuelFlags Flags => Ruleset.Flags;
    public uint GlobalFlags { get; private set; }
    public int MasterRule => Ruleset.MasterRule;
    public IEgoRng Rng { get; }
    public EgoPlayerField[] Players { get; }
    public EgoMessageBuffer Messages { get; } = new();
    public EgoLuaBridge LuaBridge { get; }
    public EgoContentLayout ContentLayout => _contentLayout;
    public EgoPendingPrompt? CurrentPrompt => _pendingPrompt;
    public EgoGroup LastOperatedGroup { get; internal set; } = new();

    public int TurnCount { get; private set; }
    public int TurnPlayer { get; private set; }
    public DuelPhase CurrentPhase { get; private set; } = DuelPhase.Draw;
    public bool HasPhaseActivity { get; private set; }
    internal void MarkPhaseActivity() => HasPhaseActivity = true;
    public bool IsEnded { get; private set; }
    public int Winner { get; private set; } = -1;
    public EgoWinReason WinReason { get; private set; }
    public IReadOnlyList<EgoChainLink> CurrentChain => Chains.CurrentChain;
    public IReadOnlyCollection<string> LoadedEraScripts => _loadedEraScripts;
    public IReadOnlyCollection<string> LoadedLegacyScripts => _loadedLegacyScripts;
    public IReadOnlyList<EgoDuelEvent> PendingEvents => _eventLog;

    public event Action<EgoDuelEvent>? EventEmitted;

    /// <summary>仅属于本局的宿主钩子。未注册时不创建分发器。</summary>
    public EgoDuelHooks Hooks
    {
        get
        {
            ThrowIfDisposed();
            if (_hooks is null)
            {
                _hooks = new EgoDuelHooks(this);
                EventBus.EventRaised += _hooks.Raise;
            }
            return _hooks;
        }
    }

    public EgoDuel(EgoDuelOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        Options = options;
        Ruleset = EgoDuelRuleset.From(options.Flags, options.MasterRule);
        Rng = options.Rng ?? new EgoXoshiro256Rng(DefaultRngSeed);
        _contentCatalog = options.ContentCatalog;
        _contentLayout = options.ContentLayout ?? EgoContentLayout.Default;
        _eraScriptReader = options.EraScriptReader ?? (static _ => null);
        _cardReader = options.CardReader ?? (static _ => null);
        _legacyLuaReader = options.ScriptReader ?? (static _ => null);
        _scriptRegistry = options.ScriptRegistry ?? new EgoScriptRegistry();
        _luaRuntime = options.LuaRuntime;
        _logHandler = options.LogHandler;

        Messages.Profile = options.Profile;
        _wireProjector = new EgoWireEventProjector(Messages);

        EgoPlayerStartConfig p0 = options.GetPlayerConfig(0);
        EgoPlayerStartConfig p1 = options.GetPlayerConfig(1);
        Players =
        [
            new EgoPlayerField(0) { StartingLifePoints = p0.StartLp, LifePoints = p0.StartLp, StartHandCount = p0.StartHand, DrawCountPerTurn = p0.DrawCount },
            new EgoPlayerField(1) { StartingLifePoints = p1.StartLp, LifePoints = p1.StartLp, StartHandCount = p1.StartHand, DrawCountPerTurn = p1.DrawCount }
        ];

        Zones = new EgoZoneManager(this);
        Chains = new EgoChainResolver(this);
        Battle = new EgoBattleResolver(this);
        EventBus = new EgoEventBus(this);
        LuaBridge = new EgoLuaBridge(this);
        options.ConfigureHooks?.Invoke(Hooks);
        _luaRuntime?.Attach(this, LuaBridge);
    }

    public IReadOnlyList<EgoDuelEvent> DrainEvents()
    {
        if (_eventLog.Count == 0)
            return [];
        EgoDuelEvent[] drained = [.. _eventLog];
        _eventLog.Clear();
        return drained;
    }

    public EgoPlayerField GetPlayerField(int player)
    {
        if ((uint)player > 1U)
            throw new ArgumentOutOfRangeException(nameof(player), "Player index must be 0 or 1.");
        return Players[player];
    }

    public void SetPlayerInfo(int player, int lp, int startHand, int drawCount)
    {
        EgoPlayerField field = GetPlayerField(player);
        if (lp > 0)
        {
            field.StartingLifePoints = lp;
            field.LifePoints = lp;
        }
        if (startHand >= 0) field.StartHandCount = startHand;
        if (drawCount >= 0) field.DrawCountPerTurn = drawCount;
    }

    public EgoCard? GetCardByCardId(uint cardId)
    {
        for (int i = 0; i < _allCards.Count; i++)
        {
            if (_allCards[i].CardId == cardId)
                return _allCards[i];
        }
        return null;
    }

    internal void TrackAssumedCard(EgoCard card)
    {
        if (!_assumedCards.Contains(card))
            _assumedCards.Add(card);
    }

    /// <summary>清除本局所有卡片上通过 <c>Card.AssumeProperty</c> 设置的临时假定属性（对应 EDOPro <c>Duel.AssumeReset</c>）。</summary>
    public void AssumeReset()
    {
        for (int i = 0; i < _assumedCards.Count; i++)
            _assumedCards[i].ResetAssumeProperties();
        _assumedCards.Clear();
    }

    /// <summary>枚举当前作用于指定玩家（带 <see cref="EgoEffectFlag.PlayerTarget"/>）的全局/场地持续效果。</summary>
    public IEnumerable<EgoEffect> EnumeratePlayerEffects(int player, EgoEffectCode? code = null)
    {
        if ((uint)player > 1U)
            yield break;

        bool MatchesPlayerTarget(EgoEffect eff, int effectController)
        {
            if (!eff.IsActive || (eff.Type & EgoEffectType.Field) == 0 || eff.IsActionType || eff.IsProcedureCode || !eff.IsHasProperty(EgoEffectFlag.PlayerTarget))
                return false;
            if (code is { } targetCode && eff.Code != targetCode)
                return false;
            if (eff.IsEvaluatingConditionOrTarget)
                return false;
            bool isSelf = player == effectController;
            uint targetFlag = isSelf ? eff.TargetRangeSelf : eff.TargetRangeOpp;
            if (targetFlag == 0)
                return false;
            if (eff.Condition is not null)
            {
                eff.IsEvaluatingConditionOrTarget = true;
                bool condOk;
                try
                {
                    EgoEffectContext condCtx = new()
                    {
                        Duel = this,
                        Effect = eff,
                        Handler = eff.Handler,
                        TriggerPlayer = effectController
                    };
                    condOk = eff.Condition(condCtx);
                }
                finally
                {
                    eff.IsEvaluatingConditionOrTarget = false;
                }
                if (!condOk)
                    return false;
            }
            return true;
        }

        for (int i = 0; i < _fieldEffects.Count; i++)
        {
            EgoEffect eff = _fieldEffects[i];
            if (MatchesPlayerTarget(eff, eff.FieldPlayer))
                yield return eff;
        }

        for (int p = 0; p < 2; p++)
        {
            foreach (EgoCard source in Players[p].EnumerateMonsters().Concat(Players[p].EnumerateSpells()))
            {
                if (!source.IsFaceUp || source.IsDisabled)
                    continue;
                for (int j = 0; j < source.Effects.Count; j++)
                {
                    EgoEffect eff = source.Effects[j];
                    if (eff.IsInRange(source) && MatchesPlayerTarget(eff, source.Controller))
                        yield return eff;
                }
            }
        }
    }

    public bool IsPlayerAffectedByEffect(int player, EgoEffectCode code) =>
        EnumeratePlayerEffects(player, code).Any();

    public EgoEffect? GetPlayerEffect(int player, EgoEffectCode code) =>
        EnumeratePlayerEffects(player, code).FirstOrDefault();

    /// <summary>
    /// 扫描场上所有表侧卡的 <c>EFFECT_SELF_DESTROY</c>、<c>EFFECT_SELF_TOGRAVE</c> 与 <c>EFFECT_SET_CONTROL</c> 控制权归还。
    /// </summary>
    public void AdjustSelfDestroy()
    {
        if (IsEnded || _adjustingSelfDestroy)
            return;
        _adjustingSelfDestroy = true;
        try
        {
            AdjustFieldControl();
            if (IsEnded || _selfDestroyDisabled)
                return;

            List<EgoCard> toDestroy = [];
            List<EgoCard> toGrave = [];
            for (int p = 0; p < 2; p++)
            {
                foreach (EgoCard card in Players[p].EnumerateMonsters().Concat(Players[p].EnumerateSpells()))
                {
                    if (!card.IsFaceUp)
                        continue;
                    if (card.HasActiveEffect(EgoEffectCode.SelfDestroy))
                        toDestroy.Add(card);
                    else if (card.HasActiveEffect(EgoEffectCode.SelfToGrave))
                        toGrave.Add(card);
                }
            }

            for (int i = 0; i < toDestroy.Count && !IsEnded; i++)
                Destroy(toDestroy[i], EgoReason.Effect);
            for (int i = 0; i < toGrave.Count && !IsEnded; i++)
                SendToGrave(toGrave[i], EgoReason.Effect);
        }
        finally
        {
            _adjustingSelfDestroy = false;
        }
    }

    internal void AdjustFieldControl()
    {
        List<(EgoCard Card, int DesiredController)> pendingTransfers = [];
        for (int p = 0; p < 2; p++)
        {
            foreach (EgoCard monster in Players[p].EnumerateMonsters())
            {
                int desired = monster.FieldBaseController;
                foreach (EgoEffect ctrlEff in monster.EnumerateAppliedEffects(exactCode: EgoEffectCode.SetControl))
                {
                    int val = ctrlEff.EvaluateIntValue(monster);
                    if ((uint)val <= 1U)
                        desired = val;
                }
                if (desired != monster.Controller && !monster.HasActiveEffect(EgoEffectCode.CannotChangeControl))
                    pendingTransfers.Add((monster, desired));
            }
        }

        for (int i = 0; i < pendingTransfers.Count && !IsEnded; i++)
        {
            (EgoCard monster, int desired) = pendingTransfers[i];
            if (monster.Location != CardLocation.MonsterZone || monster.Controller == desired)
                continue;
            int slot = Zones.FindFirstFreeMonsterZone(desired);
            if (slot < 0)
            {
                SendToGrave(monster, EgoReason.Rule);
                continue;
            }
            Zones.MoveCard(monster, desired, CardLocation.MonsterZone, slot, monster.Position, EgoReason.Rule);
            EventBus.Raise(EgoEffectCode.EventControlChanged, desired, monster, EgoReason.Rule);
        }
    }

    public EgoEffect CreateEffect(EgoCard owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        EgoEffect eff = new(_nextEffectId++, owner);
        _effectsById[eff.EffectId] = eff;
        return eff;
    }

    public EgoEffect CloneEffect(EgoEffect source)
    {
        ArgumentNullException.ThrowIfNull(source);
        EgoEffect cloned = source.Clone(_nextEffectId++);
        _effectsById[cloned.EffectId] = cloned;
        return cloned;
    }

    public EgoEffect? GetEffectById(uint effectId) =>
        _effectsById.TryGetValue(effectId, out EgoEffect? eff) && eff.IsActive ? eff : null;

    public int RegisterGroupRef(EgoGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        foreach (KeyValuePair<int, EgoGroup> kv in _groupsByRef)
        {
            if (ReferenceEquals(kv.Value, group))
                return kv.Key;
        }
        int id = _nextGroupRef++;
        _groupsByRef[id] = group;
        return id;
    }

    public EgoGroup? GetGroupByRef(int refId) =>
        _groupsByRef.TryGetValue(refId, out EgoGroup? grp) ? grp : null;

    public EgoEffect CreateGlobalEffect()
    {
        EgoCard dummyOwner = _allCards.Count > 0
            ? _allCards[0]
            : new EgoCard(0, EgoCardData.CreateFallback(0), 0, duel: this);
        EgoEffect eff = new(_nextEffectId++, dummyOwner)
        {
            IsFieldGlobal = true,
            Property = EgoEffectFlag.FieldOnly
        };
        _effectsById[eff.EffectId] = eff;
        return eff;
    }

    public void RegisterFieldEffect(EgoEffect effect, int player)
    {
        ArgumentNullException.ThrowIfNull(effect);
        effect.IsFieldGlobal = true;
        effect.FieldPlayer = (uint)player <= 1U ? player : 0;
        effect.Property |= EgoEffectFlag.FieldOnly;
        _fieldEffects.Add(effect);
    }

    public void RemoveFieldEffect(EgoEffect effect) => _fieldEffects.Remove(effect);

    public IEnumerable<EgoEffect> EnumerateFieldEffectsForCard(
        EgoCard target,
        EgoEffectCode? exactCode = null,
        Func<EgoEffectCode, bool>? codeFilter = null,
        bool ignoreDisableCheck = false)
    {
        bool MatchesCode(EgoEffect eff)
        {
            if (exactCode.HasValue && eff.Code != exactCode.Value)
                return false;
            if (codeFilter is not null && !codeFilter(eff.Code))
                return false;
            return true;
        }

        bool IsValidFieldAuraTarget(EgoEffect eff)
        {
            // 对齐 ygopro-core field.cpp：场上里侧卡默认不受 EFFECT_DISABLE 等仅限表侧的场地光环影响（除非声明 EFFECT_FLAG_SET_AVAILABLE）
            if (target.IsOnField && target.IsFaceDown && !eff.IsHasProperty(EgoEffectFlag.SetAvailable))
                return false;
            return true;
        }

        // 1. Duel.RegisterEffect 注册的全局/玩家场地持续效果
        for (int i = 0; i < _fieldEffects.Count; i++)
        {
            EgoEffect eff = _fieldEffects[i];
            if (!eff.IsActive || (eff.Type & EgoEffectType.Field) == 0 || eff.IsActionType || eff.IsProcedureCode)
                continue;
            if (!MatchesCode(eff) || !IsValidFieldAuraTarget(eff))
                continue;
            if (eff.IsEvaluatingConditionOrTarget)
                continue;
            if (!eff.MatchesFieldTargetRange(eff.FieldPlayer, target))
                continue;

            eff.IsEvaluatingConditionOrTarget = true;
            bool ok = true;
            try
            {
                if (eff.TargetFilter is not null && !eff.TargetFilter(eff, target))
                    ok = false;
                if (ok && eff.Condition is not null)
                {
                    EgoEffectContext condCtx = new()
                    {
                        Duel = this,
                        Effect = eff,
                        Handler = eff.Handler,
                        TriggerPlayer = eff.FieldPlayer
                    };
                    if (!eff.Condition(condCtx))
                        ok = false;
                }
            }
            finally
            {
                eff.IsEvaluatingConditionOrTarget = false;
            }
            if (ok)
                yield return eff;
        }

        // 2. 场上所有表侧卡片自带的 EFFECT_TYPE_FIELD 持续光环
        for (int p = 0; p < 2; p++)
        {
            EgoPlayerField pf = Players[p];
            foreach (EgoCard source in pf.EnumerateMonsters().Concat(pf.EnumerateSpells()))
            {
                if (!source.IsFaceUp)
                    continue;
                // 防递归：判定 EFFECT_DISABLE 本身时使用物理 Status.Disabled；判定其他光环时检查 source.IsDisabled
                bool checkSourceDisable = !ignoreDisableCheck && exactCode is not (EgoEffectCode.Disable or EgoEffectCode.DisableEffect or EgoEffectCode.CannotDisable);
                if (checkSourceDisable ? source.IsDisabled : (source.Status & EgoCardStatus.Disabled) != 0)
                    continue;

                for (int j = 0; j < source.Effects.Count; j++)
                {
                    EgoEffect eff = source.Effects[j];
                    if (!eff.IsActive || (eff.Type & EgoEffectType.Field) == 0 || eff.IsActionType || eff.IsProcedureCode)
                        continue;
                    if (!MatchesCode(eff) || !IsValidFieldAuraTarget(eff))
                        continue;
                    if (eff.IsEvaluatingConditionOrTarget)
                        continue;
                    if (!eff.IsInRange(source))
                        continue;
                    if (!eff.MatchesFieldTargetRange(source.Controller, target))
                        continue;

                    eff.IsEvaluatingConditionOrTarget = true;
                    bool ok = true;
                    try
                    {
                        if (eff.TargetFilter is not null && !eff.TargetFilter(eff, target))
                            ok = false;
                        if (ok && eff.Condition is not null)
                        {
                            EgoEffectContext condCtx = new()
                            {
                                Duel = this,
                                Effect = eff,
                                Handler = source,
                                TriggerPlayer = source.Controller
                            };
                            if (!eff.Condition(condCtx))
                                ok = false;
                        }
                    }
                    finally
                    {
                        eff.IsEvaluatingConditionOrTarget = false;
                    }
                    if (ok)
                        yield return eff;
                }
            }
        }
    }

    public IEnumerable<uint> EnumerateCardCodes()
    {
        ThrowIfDisposed();
        IEnumerable<uint> local = _contentCatalog?.Cards.Values.Select(static c => c.EffectiveWireCode) ?? [];
        return local.Concat(Options.CardCodes?.Invoke() ?? []).Where(static c => c != 0).Distinct().Order();
    }

    public EgoCardData? TryReadCardData(uint code)
    {
        ThrowIfDisposed();
        if (_contentCatalog is not null && _contentCatalog.TryGetCardByWireCode(code, out var def) && def is not null)
            return EgoLegacyFormatAdapter.ToEgoCardData(def, _contentCatalog);
        EgoCardData? data = _cardReader(code);
        if (data is null)
            return null;
        try { return data.Clone(); }
        finally { Options.CardReaderDone?.Invoke(data); }
    }

    public EgoEffect RegisterPlayerFlagEffect(int player, uint code, EgoResetFlags reset, EgoEffectFlag property, int resetCount, long label = 0)
    {
        EgoPlayerField field = GetPlayerField(player);
        EgoEffect eff = CreateGlobalEffect();
        eff.FieldPlayer = player;
        eff.Type = EgoEffectType.Field;
        eff.Code = (EgoEffectCode)(0x10000000U | (code & 0x0FFFFFFFU));
        eff.Property = property | EgoEffectFlag.PlayerTarget | EgoEffectFlag.CannotDisable;
        eff.SetOfficialReset(reset, resetCount);
        eff.SetLabels([label]);
        field.PlayerFlagEffects.Add(new EgoFlagEffect
        {
            Code = code,
            Effect = eff
        });
        return eff;
    }

    public int GetPlayerFlagEffect(int player, uint code)
    {
        EgoPlayerField field = GetPlayerField(player);
        int count = 0;
        for (int i = 0; i < field.PlayerFlagEffects.Count; i++)
        {
            if (field.PlayerFlagEffects[i].Code == code)
                count++;
        }
        return count;
    }

    public void ResetPlayerFlagEffect(int player, uint code)
    {
        EgoPlayerField field = GetPlayerField(player);
        for (int i = field.PlayerFlagEffects.Count - 1; i >= 0; i--)
        {
            if (field.PlayerFlagEffects[i].Code == code)
            {
                field.PlayerFlagEffects[i].Effect.IsActive = false;
                field.PlayerFlagEffects.RemoveAt(i);
            }
        }
    }

    public long? GetPlayerFlagEffectLabel(int player, uint code)
    {
        EgoPlayerField field = GetPlayerField(player);
        for (int i = 0; i < field.PlayerFlagEffects.Count; i++)
        {
            if (field.PlayerFlagEffects[i].Code == code)
                return field.PlayerFlagEffects[i].Label;
        }
        return null;
    }

    public List<long> GetPlayerFlagEffectLabels(int player, uint code)
    {
        EgoPlayerField field = GetPlayerField(player);
        List<long> labels = [];
        for (int i = 0; i < field.PlayerFlagEffects.Count; i++)
        {
            if (field.PlayerFlagEffects[i].Code == code)
                labels.Add(field.PlayerFlagEffects[i].Label);
        }
        return labels;
    }

    public bool SetPlayerFlagEffectLabel(int player, uint code, long label)
    {
        EgoPlayerField field = GetPlayerField(player);
        for (int i = 0; i < field.PlayerFlagEffects.Count; i++)
        {
            if (field.PlayerFlagEffects[i].Code == code)
            {
                field.PlayerFlagEffects[i].Label = label;
                return true;
            }
        }
        return false;
    }

    public void EnableGlobalFlag(uint flag) => GlobalFlags |= flag;

    public void RegisterCustomActivityCounter(uint counterId, int activityType, Func<EgoCard, bool>? filter)
    {
        _customActivityFilters[(counterId, activityType)] = filter;
    }

    public void RegisterCustomChainActivityCounter(uint counterId, Func<EgoEffect, int, int, bool>? filter)
    {
        _customChainActivityFilters[counterId] = filter;
    }

    public int GetCustomActivityCount(uint counterId, int player, int activityType) =>
        _customActivityCounts.TryGetValue((player, counterId, activityType), out int cnt) ? cnt : 0;

    public int GetActivityCount(int player, int activityType)
    {
        if ((uint)player > 1U)
            return 0;
        EgoPlayerField pf = Players[player];
        return (EgoActivityType)activityType switch
        {
            EgoActivityType.Summon => pf.NormalSummonActivity + pf.SpecialSummonsUsedThisTurn + pf.FlipSummonsUsedThisTurn,
            EgoActivityType.NormalSummon => pf.NormalSummonActivity + pf.MonsterSetActivity,
            EgoActivityType.SpSummon => pf.SpecialSummonsUsedThisTurn,
            EgoActivityType.FlipSummon => pf.FlipSummonsUsedThisTurn,
            EgoActivityType.Attack => pf.AttacksDeclaredThisTurn,
            EgoActivityType.BattlePhase => pf.BattlePhasesEnteredThisTurn,
            EgoActivityType.Chain => pf.ChainsActivatedThisTurn,
            _ => 0
        };
    }

    internal void RecordCardActivity(int player, int activityType, EgoCard? card)
    {
        if (card is null || _customActivityFilters.Count == 0)
            return;
        foreach (KeyValuePair<(uint CounterId, int ActivityType), Func<EgoCard, bool>?> kv in _customActivityFilters)
        {
            if (kv.Key.ActivityType != activityType)
                continue;
            bool allowed;
            try
            {
                allowed = kv.Value is null || kv.Value(card);
            }
            catch (Exception ex)
            {
                Log($"[LuaError] CustomActivityFilter ({kv.Key.CounterId}): {ex.Message}", EgoLogType.Error);
                allowed = true;
            }
            if (!allowed)
            {
                var countKey = (player, kv.Key.CounterId, activityType);
                _customActivityCounts[countKey] = _customActivityCounts.GetValueOrDefault(countKey) + 1;
            }
        }
    }

    internal void RecordChainActivity(int player, EgoEffect? effect, int chainNumber, bool cancel = false)
    {
        if (effect is null || _customChainActivityFilters.Count == 0 || (uint)player > 1U)
            return;

        foreach (KeyValuePair<uint, Func<EgoEffect, int, int, bool>?> kv in _customChainActivityFilters)
        {
            bool allowed;
            try
            {
                allowed = kv.Value is null || kv.Value(effect, player, chainNumber);
            }
            catch (Exception ex)
            {
                Log($"[LuaError] CustomChainActivityFilter ({kv.Key}): {ex.Message}", EgoLogType.Error);
                allowed = true;
            }
            if (!allowed)
            {
                var countKey = (player, kv.Key, (int)EgoActivityType.Chain);
                int cur = _customActivityCounts.GetValueOrDefault(countKey);
                if (!cancel)
                    _customActivityCounts[countKey] = cur + 1;
                else if (cur > 0)
                    _customActivityCounts[countKey] = cur - 1;
            }
        }
    }

    public bool HasUsedSpSummonOnce(int player, uint code) =>
        code != 0 && _spSummonedOnceThisTurn.Contains((player, code));

    public void MarkSpSummonOnceUsed(int player, uint code)
    {
        if (code != 0)
            _spSummonedOnceThisTurn.Add((player, code));
    }

    public EgoCard? GetFieldCard(int player, CardLocation location, int sequence)
    {
        if ((uint)player > 1U)
            return null;
        EgoPlayerField pf = Players[player];
        if (location == CardLocation.FieldZone)
            return pf.SpellZones[Ruleset.FieldSpellSlot];
        if (location == CardLocation.PendulumZone)
        {
            (int pLeft, int pRight) = Zones.GetPendulumZoneSlots();
            int pSeq = sequence == 0 ? pLeft : (sequence == 1 ? pRight : sequence);
            return (uint)pSeq < (uint)pf.SpellZones.Length && pf.SpellZones[pSeq] is { IsInPendulumZone: true } pCard ? pCard : null;
        }
        if (location == CardLocation.MonsterZone)
            return (uint)sequence < (uint)pf.MonsterZones.Length ? pf.MonsterZones[sequence] : null;
        if (location == CardLocation.SpellZone)
            return (uint)sequence < (uint)pf.SpellZones.Length ? pf.SpellZones[sequence] : null;
        if (location == CardLocation.Hand)
            return (uint)sequence < (uint)pf.Hand.Count ? pf.Hand[sequence] : null;
        if (location == CardLocation.Grave)
            return (uint)sequence < (uint)pf.Grave.Count ? pf.Grave[sequence] : null;
        if (location == CardLocation.Removed)
            return (uint)sequence < (uint)pf.Removed.Count ? pf.Removed[sequence] : null;
        if (location == CardLocation.Extra)
            return (uint)sequence < (uint)pf.Extra.Count ? pf.Extra[sequence] : null;
        if (location == CardLocation.Deck)
            return (uint)sequence < (uint)pf.MainDeck.Count ? pf.MainDeck[sequence] : null;
        return null;
    }

    public bool CheckLocation(int player, CardLocation location, int sequence)
    {
        if ((uint)player > 1U)
            return false;
        EgoPlayerField pf = Players[player];
        if (location == CardLocation.FieldZone)
            return pf.SpellZones[Ruleset.FieldSpellSlot] is null;
        if (location == CardLocation.PendulumZone)
        {
            (int pLeft, int pRight) = Zones.GetPendulumZoneSlots();
            int pSeq = sequence == 0 ? pLeft : (sequence == 1 ? pRight : sequence);
            return (uint)pSeq < (uint)pf.SpellZones.Length && pf.SpellZones[pSeq] is null;
        }
        if (location == CardLocation.MonsterZone)
            return (uint)sequence < (uint)pf.MonsterZones.Length && pf.MonsterZones[sequence] is null;
        if (location == CardLocation.SpellZone)
            return (uint)sequence < (uint)pf.SpellZones.Length && pf.SpellZones[sequence] is null;
        return false;
    }

    public string LastLogMessage { get; private set; } = string.Empty;

    public void Log(string message, EgoLogType type = EgoLogType.Info)
    {
        LastLogMessage = message;
        _logHandler?.Invoke(message, type);
    }

    // ==================== 严格隔离的双轨脚本加载 ====================

    public void EnsureLegacyCoreScriptsPreloaded()
    {
        if (_legacyCorePreloaded || _luaRuntime is null)
            return;
        _legacyCorePreloaded = true;

        for (int i = 0; i < LegacyCorePreloadScripts.Length; i++)
        {
            string coreScript = LegacyCorePreloadScripts[i];
            if (_loadedLegacyScripts.Contains(coreScript))
                continue;
            byte[]? bytes = _legacyLuaReader(coreScript);
            if (bytes is { Length: > 0 })
                LoadLegacyLuaSource(coreScript, bytes);
        }
    }

    public bool LoadEraScript(string relativeEraPath)
    {
        if (!_contentLayout.IsIsolatedEraPath(relativeEraPath))
        {
            Log($"Rejected non-isolated EraScript path: {relativeEraPath}", EgoLogType.Error);
            return false;
        }

        string normalized = relativeEraPath.Trim().Replace('\\', '/').TrimStart('/');
        if (_loadedEraScripts.Contains(normalized))
            return true;

        if (_scriptRegistry.TryGetEraNamedSource(normalized, out string? registered) && registered is not null)
            return LoadEraScriptSource(normalized, Encoding.UTF8.GetBytes(registered));

        byte[]? bytes = _eraScriptReader(normalized);
        if (bytes is { Length: > 0 })
            return LoadEraScriptSource(normalized, bytes);

        return false;
    }

    public bool LoadEraScriptSource(string relativeEraPath, ReadOnlySpan<byte> sourceBytes, EgoCardKey? cardKey = null)
    {
        if (!_contentLayout.IsIsolatedEraPath(relativeEraPath) || sourceBytes.IsEmpty)
            return false;

        string normalized = relativeEraPath.Trim().Replace('\\', '/').TrimStart('/');
        if (_luaRuntime is null)
            return false;

        bool ok = cardKey is { IsEmpty: false } key
            ? _luaRuntime.ExecuteCardEraScript(key, normalized, sourceBytes)
            : _luaRuntime.ExecuteScript(normalized, sourceBytes);

        if (ok)
            _loadedEraScripts.Add(normalized);
        return ok;
    }

    public bool LoadLegacyLuaScript(string scriptName)
    {
        if (!OcgScriptSecurity.IsSafeLuaScriptName(scriptName, requireLuaExtension: true))
        {
            Log($"Rejected unsafe legacy Lua script path: {scriptName}", EgoLogType.Error);
            return false;
        }

        string normalized = scriptName.Trim().Replace('\\', '/');
        if (_loadedLegacyScripts.Contains(normalized))
            return true;

        if (_scriptRegistry.TryGetLegacyLuaNamedSource(normalized, out string? registered) && registered is not null)
            return LoadLegacyLuaSource(normalized, Encoding.UTF8.GetBytes(registered));

        byte[]? bytes = _legacyLuaReader(normalized);
        if (bytes is { Length: > 0 })
            return LoadLegacyLuaSource(normalized, bytes);

        return false;
    }

    public bool LoadLegacyLuaSource(string scriptName, ReadOnlySpan<byte> sourceBytes)
    {
        if (!OcgScriptSecurity.IsSafeLuaScriptName(scriptName, requireLuaExtension: true))
            return false;
        if (!OcgScriptSecurity.IsSafeLuaScriptPayload(sourceBytes, out string? rejectionReason))
        {
            Log($"Rejected unsafe legacy Lua payload ({scriptName}): {rejectionReason}", EgoLogType.Error);
            return false;
        }

        string normalized = scriptName.Trim().Replace('\\', '/');
        if (_luaRuntime is not null && _luaRuntime.ExecuteScript(normalized, sourceBytes))
        {
            _loadedLegacyScripts.Add(normalized);
            return true;
        }
        return false;
    }

    public bool LoadScript(string scriptName) =>
        scriptName.Trim().EndsWith(".ers", StringComparison.OrdinalIgnoreCase)
            ? LoadEraScript(scriptName)
            : LoadLegacyLuaScript(scriptName);

    public bool LoadScriptSource(string scriptName, ReadOnlySpan<byte> sourceBytes) =>
        scriptName.Trim().EndsWith(".ers", StringComparison.OrdinalIgnoreCase)
            ? LoadEraScriptSource(scriptName, sourceBytes)
            : LoadLegacyLuaSource(scriptName, sourceBytes);

    // ==================== 建卡、装填卡组与生命周期入口 ====================

    public EgoCard AddCard(
        EgoCardKey cardKey,
        int owner,
        int controller,
        CardLocation location,
        int sequence = 0,
        CardPosition position = CardPosition.FaceDownDefence)
    {
        ThrowIfDisposed();

        EgoCardData data;
        string? displayName = null;
        if (_contentCatalog is not null && _contentCatalog.TryGetCard(cardKey, out EgoCardDefinition? def) && def is not null)
        {
            data = EgoLegacyFormatAdapter.ToEgoCardData(def, _contentCatalog);
            displayName = def.Name;
        }
        else if (cardKey.TryGetLegacyCode(out uint legacyCode))
        {
            data = TryReadCardData(legacyCode) ?? EgoCardData.CreateFallback(legacyCode);
        }
        else
        {
            data = EgoCardData.CreateFallback(cardKey.ComputeSyntheticWireCode());
        }

        EgoCard card = new(_nextCardId++, data, owner, cardKey, displayName, this)
        {
            Controller = controller,
            FieldBaseController = controller,
            Location = location,
            Position = position
        };

        PlaceInitialCard(card, controller, location, sequence, position);
        _allCards.Add(card);
        InitializeCardScript(card);
        return card;
    }

    public EgoCard AddCard(
        uint code,
        int owner,
        int controller,
        CardLocation location,
        int sequence = 0,
        CardPosition position = CardPosition.FaceDownDefence)
    {
        ThrowIfDisposed();

        if (_contentCatalog is not null && _contentCatalog.TryGetCardByWireCode(code, out EgoCardDefinition? def) && def is not null)
            return AddCard(def.Key, owner, controller, location, sequence, position);

        EgoCardData data = TryReadCardData(code) ?? EgoCardData.CreateFallback(code);
        EgoCard card = new(_nextCardId++, data, owner, EgoCardKey.FromLegacyCode(code), duel: this)
        {
            Controller = controller,
            FieldBaseController = controller,
            Location = location,
            Position = position
        };

        PlaceInitialCard(card, controller, location, sequence, position);
        _allCards.Add(card);
        InitializeCardScript(card);
        return card;
    }

    private void PlaceInitialCard(EgoCard card, int controller, CardLocation location, int sequence, CardPosition position)
    {
        if (location is CardLocation.Deck or CardLocation.Hand && card.IsExtraDeckMonster)
            location = CardLocation.Extra;
        Zones.PlaceCardInternal(card, controller, location, sequence, position,
            toDeckBottom: location == CardLocation.Deck && sequence == 1);
    }

    public EgoCard CreateToken(int owner, uint code)
    {
        ThrowIfDisposed();
        EgoCardData data = TryReadCardData(code) ?? EgoCardData.CreateSimpleMonster(code, 0, 0, 1, CardAttribute.Earth, EgoRace.Warrior);
        data.Type |= (uint)(CardType.Monster | CardType.Token);
        EgoCard token = new(_nextCardId++, data, owner, EgoCardKey.FromLegacyCode(code), duel: this)
        {
            Controller = owner,
            Location = 0,
            Position = CardPosition.FaceUpAttack
        };
        _allCards.Add(token);
        return token;
    }

    public EgoCard CreateDetachedCard(uint code, int owner)
    {
        ThrowIfDisposed();
        EgoCardData data = TryReadCardData(code) ?? EgoCardData.CreateFallback(code);
        EgoCard card = new(_nextCardId++, data, owner, EgoCardKey.FromLegacyCode(code), duel: this)
        {
            Controller = owner,
            Location = 0,
            Position = CardPosition.FaceUpAttack
        };
        _allCards.Add(card);
        InitializeCardScript(card);
        return card;
    }

    public void AddDeck(EgoDeckManifest deck, int owner)
    {
        ArgumentNullException.ThrowIfNull(deck);
        foreach (EgoCardKey key in deck.Main)
            AddCard(key, owner, owner, CardLocation.Deck);
        foreach (EgoCardKey key in deck.Extra)
            AddCard(key, owner, owner, CardLocation.Extra);
    }

    public EgoCard AddTagCard(uint code, int owner, CardLocation location) =>
        AddTeamCard(code, owner, duelistIndex: 1, location);

    public EgoCard AddTeamCard(uint code, int team, int duelistIndex, CardLocation location)
    {
        ThrowIfDisposed();
        if (duelistIndex <= 0)
            return AddCard(code, team, team, location);

        EgoCardData data = TryReadCardData(code) ?? EgoCardData.CreateFallback(code);
        EgoCard card = new(_nextCardId++, data, team, EgoCardKey.FromLegacyCode(code), duel: this)
        {
            Controller = team,
            Location = location,
            Position = CardPosition.FaceDownDefence
        };

        EgoPlayerField field = GetPlayerField(team);
        int reserveIdx = duelistIndex - 1;
        while (field.ReserveTeammates.Count <= reserveIdx)
            field.ReserveTeammates.Add(new EgoTeamMemberDeck());

        EgoTeamMemberDeck reserve = field.ReserveTeammates[reserveIdx];
        if (location == CardLocation.Extra)
        {
            card.Sequence = reserve.ExtraDeck.Count;
            reserve.ExtraDeck.Add(card);
            if (reserveIdx == 0)
                field.TagExtraDeck.Add(card);
        }
        else
        {
            card.Sequence = reserve.MainDeck.Count;
            reserve.MainDeck.Add(card);
            if (reserveIdx == 0)
                field.TagMainDeck.Add(card);
        }

        _allCards.Add(card);
        InitializeCardScript(card);
        return card;
    }

    private enum StartupStage { None, FirstHand, SecondHand, FirstTurn }
    private StartupStage _startup;

    public void Start(EgoDuelFlags? overrideFlags = null, int? overrideMasterRule = null)
    {
        QueueStart(overrideFlags, overrideMasterRule);
        while (_startup != StartupStage.None && !IsEnded)
            AdvanceStartup();
    }

    internal void QueueStart(EgoDuelFlags? overrideFlags = null, int? overrideMasterRule = null)
    {
        ThrowIfDisposed();
        if (_started)
            return;

        EgoDuelFlags finalFlags = overrideFlags ?? Ruleset.Flags;
        int finalRule = overrideMasterRule ?? Ruleset.MasterRule;
        Ruleset = EgoDuelRuleset.From(finalFlags, finalRule);
        _started = true;
        _hooks?.Starting();
        if (IsEnded)
            return;

        if (Options.ShuffleOnStart && !Ruleset.IsPseudoShuffle)
        {
            Rng.Shuffle(Players[0].MainDeck);
            Rng.Shuffle(Players[1].MainDeck);
            Players[0].ReindexList(CardLocation.Deck);
            Players[1].ReindexList(CardLocation.Deck);

            for (int p = 0; p < 2; p++)
            {
                if (Players[p].ReserveTeammates.Count > 0)
                {
                    foreach (EgoTeamMemberDeck mate in Players[p].ReserveTeammates)
                    {
                        if (mate.MainDeck.Count > 0)
                            Rng.Shuffle(mate.MainDeck);
                    }
                    SyncLegacyTagListsFromReserve0(p);
                }
                else if (Players[p].TagMainDeck.Count > 0)
                {
                    Rng.Shuffle(Players[p].TagMainDeck);
                }
            }
        }

        if ((Ruleset.Flags & (EgoDuelFlags.ClassicTagMode | EgoDuelFlags.Relay)) != 0 ||
            Players[0].ReserveTeammates.Count > 0 ||
            Players[1].ReserveTeammates.Count > 0)
        {
            InitTagPartnerStartingHand(0);
            InitTagPartnerStartingHand(1);
        }

        _startup = StartupStage.FirstHand;
    }

    private void AdvanceStartup()
    {
        switch (_startup)
        {
            case StartupStage.FirstHand:
                _startup = StartupStage.SecondHand;
                if (Options.Profile != EgoApiProfile.Classic)
                    EventBus.Raise(EgoEffectCode.EventStartup, 0, continuousOnly: true);
                if (!IsEnded)
                    Draw(0, Players[0].StartHandCount, EgoReason.Rule);
                break;
            case StartupStage.SecondHand:
                _startup = StartupStage.FirstTurn;
                Draw(1, Players[1].StartHandCount, EgoReason.Rule);
                break;
            case StartupStage.FirstTurn:
                _startup = StartupStage.None;
                if (Options.Profile == EgoApiProfile.Classic)
                    EventBus.Raise(EgoEffectCode.EventStartup, 0, continuousOnly: true);
                if (!IsEnded)
                    ExecuteOpeningSkills();
                if (!IsEnded)
                    BeginNewTurn(0);
                break;
        }
    }

    public void StartClassic(uint classicOptions)
    {
        if (_started) return;
        ClassicOptions = (EgoClassicStartFlags)(classicOptions & 0xFFFF);
        (EgoDuelFlags flags, int masterRule) = EgoDuelOptions.ConvertClassicOptions(classicOptions);
        Start(flags, masterRule);
    }

    public EgoClassicStartFlags ClassicOptions { get; private set; }

    public void SetResponse(int response)
    {
        _responseInt = response;
        _responseBytes = null;
        _hasResponse = true;
    }

    public void SetResponse(ReadOnlySpan<byte> response)
    {
        _responseBytes = response.ToArray();
        _responseInt = response.Length >= 4
            ? BinaryPrimitives.ReadInt32LittleEndian(response)
            : (response.Length > 0 ? response[0] : 0);
        _hasResponse = true;
    }

    public EgoDuelStatus Step() => StepCore(stopOnOutput: false);

    // 原生宿主可在每个输出批次后立即查询场面。直接调用 Step 的宿主则推进至交互点。
    internal EgoDuelStatus StepCore(bool stopOnOutput)
    {
        ThrowIfDisposed();
        if (IsEnded)
            return EgoDuelStatus.End;
        if (!_started)
            QueueStart();

        for (int guard = 0; guard < 64 && !IsEnded; guard++)
        {
            if (_promptAfterHint is { } nextPrompt)
            {
                _promptAfterHint = null;
                _pendingPrompt = nextPrompt;
                EmitEvent(new EgoPromptIssuedEvent(nextPrompt));
                break;
            }
            if (_pendingPrompt is not null)
            {
                if (!_hasResponse)
                    return EgoDuelStatus.Awaiting;

                _hasResponse = false;
                if (_hooks is not null)
                {
                    bool accepted = _hooks.AcceptResponse(new EgoResponseRequest(_pendingPrompt, _responseInt, _responseBytes));
                    if (IsEnded)
                        break;
                    if (!accepted)
                    {
                        RejectAndRetry(_pendingPrompt);
                        break;
                    }
                }
                HandlePendingResponse();
            }
            else if (_startup != StartupStage.None)
                AdvanceStartup();
            else
                AdvanceStateMachine();

            if (_pendingPrompt is not null || (stopOnOutput && Messages.HasMessages))
                break;
        }
        return IsEnded ? EgoDuelStatus.End : (_pendingPrompt is not null ? EgoDuelStatus.Awaiting : EgoDuelStatus.Continue);
    }

    public ValueTask<EgoDuelStatus> StepAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Step());
    }

    // ==================== 委托查询与拓扑捷径 ====================

    public bool NegateActivation(int chainNumber) => Chains.NegateActivation(chainNumber);
    public bool NegateEffect(int chainNumber) => Chains.NegateEffect(chainNumber);
    public bool NegateAttack() => Battle.NegateAttack();

    public EgoEffect AddAttackModifier(EgoCard card, int delta, EgoResetFlags reset = EgoResetFlags.PhaseEnd) =>
        AddStatModifier(card, EgoEffectCode.UpdateAttack, delta, reset);

    public EgoEffect AddDefenseModifier(EgoCard card, int delta, EgoResetFlags reset = EgoResetFlags.PhaseEnd) =>
        AddStatModifier(card, EgoEffectCode.UpdateDefense, delta, reset);

    public EgoGroup GetMatchingGroup(int player, CardLocation selfLocations, CardLocation oppLocations, Func<EgoCard, bool>? filter = null) =>
        Zones.GetMatchingGroup(player, selfLocations, oppLocations, filter);

    public int GetLocationCount(int player, CardLocation location) => location switch
    {
        CardLocation.MonsterZone => Zones.CountFreeMonsterZones(player),
        CardLocation.SpellZone => Zones.CountFreeSpellZones(player),
        CardLocation.FieldZone => Players[player].SpellZones[Ruleset.FieldSpellSlot] is null ? 1 : 0,
        _ => 0
    };

    public int GetLocationCountFromEx(int player, EgoCard? summonerCard = null, ISet<EgoCard>? ignoredCards = null) =>
        Zones.CountFreeExtraDeckZones(player, summonerCard, ignoredCards);

    public EgoGroup GetColumnGroup(EgoCard card, int left = 0, int right = 0) => Zones.GetColumnGroup(card, left, right);
    public EgoGroup GetLinkedGroup(EgoCard card) => Zones.GetLinkedGroup(card);
    public EgoGroup GetMutualLinkedGroup(EgoCard card) => Zones.GetMutualLinkedGroup(card);
    public bool IsLinked(EgoCard card) => Zones.IsLinked(card);
    public bool IsExtraLinked(EgoCard card) => Zones.IsExtraLinked(card);

    public bool CheckEffectCountLimit(int player, EgoEffect effect) => Chains.CanUseEffectCountLimit(player, effect);
    public void RecordEffectUsage(int player, EgoEffect effect) => Chains.RecordEffectUsage(player, effect);
    public void RestoreEffectCountLimit(int player, EgoEffect effect, int count = 1) => Chains.RestoreEffectCountLimit(player, effect, count);
    public void ClearChainState() => Chains.Clear();

    public void DeclareWin(int winnerPlayer, EgoWinReason reason)
    {
        if (IsEnded)
            return;

        if (reason == EgoWinReason.Effect && winnerPlayer is 0 or 1 && IsPlayerAffectedByEffect(1 - winnerPlayer, EgoEffectCode.CannotLoseEffect))
            return;

        IsEnded = true;
        Winner = winnerPlayer;
        WinReason = reason;
        _pendingPrompt = null;
        _promptAfterHint = null;
        Interactions.CancelAll();
        EmitEvent(new EgoDuelEndedEvent(winnerPlayer, reason));
    }

    public int QueryFieldCount(int player, CardLocation location) => Zones.QueryFieldCount(player, location);
    public int QueryCard(int player, CardLocation location, int sequence, Span<byte> destination, uint queryFlag) =>
        QueryCard(player, location, sequence, destination, queryFlag, false);
    public int QueryFieldCard(int player, CardLocation location, Span<byte> destination, uint queryFlag) =>
        QueryFieldCard(player, location, destination, queryFlag, false);
    public int QueryFieldInfo(Span<byte> destination) => Zones.QueryFieldInfo(destination);
    public EgoCard? GetCardAt(int player, CardLocation location, int sequence) => Zones.GetCardAt(player, location, sequence);

    public byte[] QueryCardTlv(int player, CardLocation location, int sequence, EgoTlvQueryTag mask = EgoTlvQueryTag.All, EgoQueryViewer viewer = EgoQueryViewer.OmniscientReplay)
    {
        EgoCard? card = Zones.GetCardAt(player, location, sequence);
        if (card is null)
            return [];
        return EgoTlvQueryCodec.WriteCardTlv(card, mask, viewer);
    }

    // ==================== 内部事件、Tag/Relay 与脚本绑定 ====================

    internal void EmitEvent(EgoDuelEvent duelEvent)
    {
        duelEvent = MarkMoveBatch(duelEvent);
        _eventLog.Add(duelEvent);
        _wireProjector.Project(duelEvent);
        _hooks?.Emit(duelEvent);
        EventEmitted?.Invoke(duelEvent);
    }

    internal void IssuePrompt(EgoPendingPrompt prompt)
    {
        if (prompt is EgoChainPrompt chain)
            prompt = chain with
            {
                HintTimingSelf = (uint)_hintTiming[chain.Player],
                HintTimingOpponent = (uint)_hintTiming[1 - chain.Player]
            };
        // 现代宿主可先消费 HINT_SELECTMSG，下一次 Process 才进入等待状态。
        if (Options.Profile != EgoApiProfile.Classic && Messages.HasMessages &&
            prompt is EgoPlacePrompt or EgoAttackTargetPrompt)
        {
            _promptAfterHint = prompt;
            return;
        }
        _pendingPrompt = prompt;
        EmitEvent(new EgoPromptIssuedEvent(prompt));
    }

    internal void RejectAndRetry(EgoPendingPrompt? prompt)
    {
        _pendingPrompt = prompt;
        EmitEvent(new EgoRetryEvent());
    }

    internal void ResetChainEffects()
    {
        for (int i = _fieldEffects.Count - 1; i >= 0; i--)
        {
            if ((_fieldEffects[i].Reset & EgoResetFlags.Chain) != 0)
            {
                _fieldEffects[i].IsActive = false;
                _fieldEffects.RemoveAt(i);
            }
        }
        for (int p = 0; p < 2; p++)
        {
            foreach (EgoCard card in Players[p].EnumerateAllCards())
                card.RemoveResetEffects(EgoResetFlags.Chain);
        }
    }

    internal static bool HasEffectCode(EgoCard card, EgoEffectCode code) => card.HasActiveEffect(code);

    private bool HasTagPartnerDeck(int player)
    {
        EgoPlayerField f = Players[player];
        if (f.ReserveTeammates.Count > 0)
            return f.ReserveTeammates.Any(static m => m.HasCards);
        return f.TagMainDeck.Count > 0 || f.TagHand.Count > 0 || f.TagExtraDeck.Count > 0;
    }

    private void SyncLegacyTagListsFromReserve0(int player)
    {
        EgoPlayerField field = Players[player];
        if (field.ReserveTeammates.Count == 0)
            return;
        EgoTeamMemberDeck first = field.ReserveTeammates[0];
        field.TagMainDeck.Clear();
        field.TagMainDeck.AddRange(first.MainDeck);
        field.TagExtraDeck.Clear();
        field.TagExtraDeck.AddRange(first.ExtraDeck);
        field.TagHand.Clear();
        field.TagHand.AddRange(first.Hand);
    }

    private void InitTagPartnerStartingHand(int player)
    {
        EgoPlayerField field = Players[player];
        if (field.ReserveTeammates.Count > 0)
        {
            for (int m = 0; m < field.ReserveTeammates.Count; m++)
            {
                EgoTeamMemberDeck mate = field.ReserveTeammates[m];
                int drawCount = Math.Min(field.StartHandCount, mate.MainDeck.Count);
                for (int i = 0; i < drawCount; i++)
                {
                    EgoCard top = mate.MainDeck[^1];
                    mate.MainDeck.RemoveAt(mate.MainDeck.Count - 1);
                    top.Location = CardLocation.Hand;
                    top.Position = CardPosition.FaceDown;
                    top.Sequence = mate.Hand.Count;
                    mate.Hand.Add(top);
                }
            }
            SyncLegacyTagListsFromReserve0(player);
            return;
        }

        if (field.TagMainDeck.Count == 0)
            return;

        int legacyDrawCount = Math.Min(field.StartHandCount, field.TagMainDeck.Count);
        for (int i = 0; i < legacyDrawCount; i++)
        {
            EgoCard top = field.TagMainDeck[^1];
            field.TagMainDeck.RemoveAt(field.TagMainDeck.Count - 1);
            top.Location = CardLocation.Hand;
            top.Position = CardPosition.FaceDown;
            top.Sequence = field.TagHand.Count;
            field.TagHand.Add(top);
        }
    }

    public void PerformTagSwap(int player)
    {
        EgoPlayerField field = GetPlayerField(player);
        _tagSwapTurnCounter++;

        if (field.ReserveTeammates.Count > 0)
        {
            EgoTeamMemberDeck outgoing = new();
            outgoing.MainDeck.AddRange(field.MainDeck);
            outgoing.ExtraDeck.AddRange(field.Extra);
            outgoing.Hand.AddRange(field.Hand);

            EgoTeamMemberDeck incoming = field.ReserveTeammates[0];
            field.ReserveTeammates.RemoveAt(0);
            field.ReserveTeammates.Add(outgoing);

            field.MainDeck.Clear();
            field.MainDeck.AddRange(incoming.MainDeck);
            field.Extra.Clear();
            field.Extra.AddRange(incoming.ExtraDeck);
            field.Hand.Clear();
            field.Hand.AddRange(incoming.Hand);

            field.ActiveDuelistIndex = (field.ActiveDuelistIndex + 1) % field.PlayerCount;
            SyncLegacyTagListsFromReserve0(player);
        }
        else
        {
            List<EgoCard> tmpDeck = [.. field.MainDeck];
            List<EgoCard> tmpExtra = [.. field.Extra];
            List<EgoCard> tmpHand = [.. field.Hand];

            field.MainDeck.Clear();
            field.MainDeck.AddRange(field.TagMainDeck);
            field.TagMainDeck.Clear();
            field.TagMainDeck.AddRange(tmpDeck);

            field.Extra.Clear();
            field.Extra.AddRange(field.TagExtraDeck);
            field.TagExtraDeck.Clear();
            field.TagExtraDeck.AddRange(tmpExtra);

            field.Hand.Clear();
            field.Hand.AddRange(field.TagHand);
            field.TagHand.Clear();
            field.TagHand.AddRange(tmpHand);

            field.ActiveDuelistIndex = 1 - field.ActiveDuelistIndex;
        }

        field.ReindexList(CardLocation.Deck);
        field.ReindexList(CardLocation.Extra);
        field.ReindexList(CardLocation.Hand);

        int pCount = field.Extra.Count(static c => c.IsFaceUp);
        uint topCode = 0U;
        EmitEvent(new EgoTagSwappedEvent(player, field.MainDeck.Count, [.. field.Extra], pCount, [.. field.Hand], topCode));
    }

    private bool TryPerformRelayAdvance(int losingTeam)
    {
        if (!Ruleset.IsRelayMode)
            return false;

        EgoPlayerField field = Players[losingTeam];
        if (!HasTagPartnerDeck(losingTeam))
            return false;

        if (field.ReserveTeammates.Count > 0)
        {
            EgoTeamMemberDeck nextMate = field.ReserveTeammates[0];
            field.ReserveTeammates.RemoveAt(0);

            field.MainDeck.Clear();
            field.MainDeck.AddRange(nextMate.MainDeck);
            field.Extra.Clear();
            field.Extra.AddRange(nextMate.ExtraDeck);
            field.Hand.Clear();
            field.Hand.AddRange(nextMate.Hand);
            field.ActiveDuelistIndex++;
            field.EliminatedTeammatesCount++;
            if (field.ReserveTeammates.Count > 0)
            {
                SyncLegacyTagListsFromReserve0(losingTeam);
            }
            else
            {
                field.TagMainDeck.Clear();
                field.TagExtraDeck.Clear();
                field.TagHand.Clear();
            }
        }
        else
        {
            field.MainDeck.Clear();
            field.MainDeck.AddRange(field.TagMainDeck);
            field.TagMainDeck.Clear();
            field.Extra.Clear();
            field.Extra.AddRange(field.TagExtraDeck);
            field.TagExtraDeck.Clear();
            field.Hand.Clear();
            field.Hand.AddRange(field.TagHand);
            field.TagHand.Clear();
            field.ActiveDuelistIndex++;
            field.EliminatedTeammatesCount++;
        }

        field.ReindexList(CardLocation.Deck);
        field.ReindexList(CardLocation.Extra);
        field.ReindexList(CardLocation.Hand);

        int pCount = field.Extra.Count(static c => c.IsFaceUp);
        uint topCode = field.MainDeck.Count > 0 ? field.MainDeck[^1].Code : 0U;
        EmitEvent(new EgoTagSwappedEvent(losingTeam, field.MainDeck.Count, [.. field.Extra], pCount, [.. field.Hand], topCode));

        field.LifePoints = field.StartingLifePoints;
        EmitEvent(new EgoLifePointsChangedEvent(losingTeam, field.LifePoints, field.LifePoints, EgoLpChangeKind.Set));

        if (losingTeam == TurnPlayer)
            _forceTurnEndAfterRelay = true;

        return true;
    }

    private void InitializeCardScript(EgoCard card)
    {
        uint code = card.OriginalCode;
        EgoCardKey key = card.CardKey;

        if (_scriptRegistry.TryGetCardScript(key, code, out IEgoCardScript? managedScript) && managedScript is not null)
        {
            managedScript.InitializeCard(this, card);
            return;
        }

        if (_luaRuntime is null)
            return;

        if (_scriptRegistry.TryGetCardEraSource(key, code, out string? eraSource, out string? eraFileName) && eraSource is not null)
        {
            string relPath = eraFileName ?? $"cards/{key.Value.Replace(':', '_')}.ers";
            if (!_loadedEraScripts.Contains(relPath))
                LoadEraScriptSource(relPath, Encoding.UTF8.GetBytes(eraSource), key);
            _luaRuntime.InvokeCardInitialEffect(card);
            return;
        }

        if (_contentCatalog is not null &&
            _contentCatalog.TryGetCard(key, out EgoCardDefinition? cardDef) &&
            cardDef is not null &&
            !string.IsNullOrWhiteSpace(cardDef.Script))
        {
            string rel = cardDef.Script.Trim().Replace('\\', '/').TrimStart('/');
            if (_contentLayout.IsIsolatedEraPath(rel))
            {
                byte[]? eraBytes = _eraScriptReader(rel);
                if (eraBytes is { Length: > 0 } && LoadEraScriptSource(rel, eraBytes, key))
                {
                    _luaRuntime.InvokeCardInitialEffect(card);
                    return;
                }
            }
        }

        string[] eraProbes =
        [
            $"{_contentLayout.EraCardsSubdir}/{key.Value.Replace(':', '_')}.ers",
            $"{_contentLayout.EraCardsSubdir}/c{code}.ers"
        ];
        foreach (string probe in eraProbes)
        {
            if (_loadedEraScripts.Contains(probe))
            {
                _luaRuntime.InvokeCardInitialEffect(card);
                return;
            }
            byte[]? eraBytes = _eraScriptReader(probe);
            if (eraBytes is { Length: > 0 } && LoadEraScriptSource(probe, eraBytes, key))
            {
                _luaRuntime.InvokeCardInitialEffect(card);
                return;
            }
        }

        if (_scriptRegistry.TryGetLegacyLuaCardSource(code, out string? luaSource, out string? luaFileName) && luaSource is not null)
        {
            EnsureLegacyCoreScriptsPreloaded();
            string file = luaFileName ?? $"c{code}.lua";
            if (!_loadedLegacyScripts.Contains(file))
                LoadLegacyLuaSource(file, Encoding.UTF8.GetBytes(luaSource));
            _luaRuntime.InvokeCardInitialEffect(card);
            return;
        }

        string[] legacyLuaProbes = [$"c{code}.lua", $"{_contentLayout.LegacyLuaRoot}/c{code}.lua"];
        foreach (string probe in legacyLuaProbes)
        {
            if (_loadedLegacyScripts.Contains(probe))
            {
                _luaRuntime.InvokeCardInitialEffect(card);
                return;
            }
            byte[]? rawLua = _legacyLuaReader(probe);
            if (rawLua is { Length: > 0 })
            {
                EnsureLegacyCoreScriptsPreloaded();
                if (LoadLegacyLuaSource(probe, rawLua))
                {
                    _luaRuntime.InvokeCardInitialEffect(card);
                    return;
                }
            }
        }
    }

    private EgoEffect AddStatModifier(EgoCard card, EgoEffectCode code, int delta, EgoResetFlags reset)
    {
        EgoEffect eff = CreateEffect(card);
        eff.Type = EgoEffectType.Single;
        eff.Code = code;
        eff.IntValue = delta;
        eff.Reset = reset;
        card.RegisterEffect(eff);
        return eff;
    }

    private void CheckLpWin()
    {
        if (IsEnded)
            return;

        bool p0Zero = Players[0].LifePoints <= 0 && !IsPlayerAffectedByEffect(0, EgoEffectCode.CannotLoseLp);
        bool p1Zero = Players[1].LifePoints <= 0 && !IsPlayerAffectedByEffect(1, EgoEffectCode.CannotLoseLp);

        if (p0Zero && TryPerformRelayAdvance(0))
            p0Zero = false;
        if (p1Zero && TryPerformRelayAdvance(1))
            p1Zero = false;

        if (p0Zero && p1Zero)
            DeclareWin(2, EgoWinReason.LpZero);
        else if (p0Zero)
            DeclareWin(1, EgoWinReason.LpZero);
        else if (p1Zero)
            DeclareWin(0, EgoWinReason.LpZero);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_hooks is not null)
        {
            EventBus.EventRaised -= _hooks.Raise;
            _hooks.Close();
        }
        Interactions.CancelAll();
        _luaRuntime?.Dispose();
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
