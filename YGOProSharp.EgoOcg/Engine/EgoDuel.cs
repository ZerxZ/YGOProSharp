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
/// EgoOcg v2 纯 C# 零原生决斗引擎状态机：
/// - 发射强类型不可变 <see cref="EgoDuelEvent"/> 领域事件流，由边缘 <see cref="EgoWireEventProjector"/> 自动投影至 YGOPro / EDOPro 线协议；
/// - 严格隔离独立 <c>ego/</c> EraScript 资产与传统 <c>script/*.lua</c> 兼容脚本；
/// - 严格对齐 <c>ygopro-core</c> 区域表示形式（魔陷区永不横置）、特召规则（<c>EFFECT_SPSUMMON_PROC</c>）、全场持续效果与阶段重置；
/// - 内置 <see cref="EgoEventBus"/> 规则事件总线与 <see cref="EgoInteractionGate"/> 异步协程挂起门控。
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
    private readonly EgoWireEventProjector _wireProjector;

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
    private int _tagSwapTurnCounter;
    private byte[] _lastCoinResults = [];
    private readonly byte[] _lastDiceResults = new byte[5];
    private readonly Dictionary<(uint CounterId, int ActivityType), Func<EgoCard, bool>?> _customActivityFilters = [];
    private readonly Dictionary<uint, Func<EgoEffect, int, int, bool>?> _customChainActivityFilters = [];
    private readonly Dictionary<(int Player, uint CounterId, int ActivityType), int> _customActivityCounts = [];
    private readonly HashSet<(int Player, uint Code)> _spSummonedOnceThisTurn = [];

    private EgoPendingPrompt? _pendingPrompt;
    private bool _hasResponse;
    private int _responseInt;
    private byte[] _responseBytes = [];

    internal EgoZoneManager Zones { get; }
    internal EgoChainResolver Chains { get; }
    internal EgoBattleResolver Battle { get; }
    internal EgoEventBus EventBus { get; }
    internal EgoInteractionGate Interactions { get; } = new();

    public EgoDuelOptions Options { get; }
    public bool ShouldPromptZoneSelection => Options.PromptZoneSelection ?? false;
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
                if (!source.IsFaceUp || (source.Status & EgoCardStatus.Disabled) != 0)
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
    /// 扫描场上所有表侧卡的 <c>EFFECT_SELF_DESTROY</c> 与 <c>EFFECT_SELF_TOGRAVE</c> 并立即执行自毁/自送墓调整。
    /// </summary>
    public void AdjustSelfDestroy()
    {
        if (IsEnded || _adjustingSelfDestroy || _selfDestroyDisabled)
            return;
        _adjustingSelfDestroy = true;
        try
        {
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
        Func<EgoEffectCode, bool>? codeFilter = null)
    {
        bool MatchesCode(EgoEffect eff)
        {
            if (exactCode.HasValue && eff.Code != exactCode.Value)
                return false;
            if (codeFilter is not null && !codeFilter(eff.Code))
                return false;
            return true;
        }

        // 1. Duel.RegisterEffect 注册的全局/玩家场地持续效果（严格排除 Actions/Continuous 与手续效果，并防重入递归）
        for (int i = 0; i < _fieldEffects.Count; i++)
        {
            EgoEffect eff = _fieldEffects[i];
            if (!eff.IsActive || (eff.Type & EgoEffectType.Field) == 0 || eff.IsActionType || eff.IsProcedureCode)
                continue;
            if (!MatchesCode(eff))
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
                if (!source.IsFaceUp || (source.Status & EgoCardStatus.Disabled) != 0)
                    continue;
                for (int j = 0; j < source.Effects.Count; j++)
                {
                    EgoEffect eff = source.Effects[j];
                    if (!eff.IsActive || (eff.Type & EgoEffectType.Field) == 0 || eff.IsActionType || eff.IsProcedureCode)
                        continue;
                    if (!MatchesCode(eff))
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

    public EgoCardData? TryReadCardData(uint code) => _cardReader(code)?.Clone();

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
            EgoActivityType.Summon => pf.NormalSummonsUsedThisTurn + pf.SpecialSummonsUsedThisTurn + pf.FlipSummonsUsedThisTurn,
            EgoActivityType.NormalSummon => pf.NormalSummonsUsedThisTurn,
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
            // 官方语义：filter 返回 false 时累计计数（表示做出了违反该限定条件的行为）
            bool allowed = false;
            try { allowed = kv.Value is null || kv.Value(card); } catch { allowed = true; }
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
            // 对齐 field.cpp:2268：向 ACTIVITY_CHAIN 过滤器传入 (re, tp, cid)，返回 false 时累计（发动无效时扣减）
            bool allowed = false;
            try { allowed = kv.Value is null || kv.Value(effect, player, chainNumber); } catch { allowed = true; }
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

    public bool MoveSequence(EgoCard card, int seq)
    {
        if ((uint)card.Controller > 1U)
            return false;
        EgoPlayerField pf = Players[card.Controller];
        if (card.Location == CardLocation.MonsterZone && (uint)seq < (uint)pf.MonsterZones.Length && pf.MonsterZones[seq] is null)
        {
            Zones.MoveCard(card, card.Controller, CardLocation.MonsterZone, seq, card.Position, EgoReason.Effect);
            return true;
        }
        if (card.Location == CardLocation.SpellZone && (uint)seq < (uint)pf.SpellZones.Length && pf.SpellZones[seq] is null)
        {
            Zones.MoveCard(card, card.Controller, CardLocation.SpellZone, seq, card.Position, EgoReason.Effect);
            return true;
        }
        if (card.Location == CardLocation.Deck)
        {
            int idx = pf.MainDeck.IndexOf(card);
            if (idx < 0) return false;
            pf.MainDeck.RemoveAt(idx);
            if (seq == 0)
                pf.MainDeck.Add(card); // 0 = SEQ_DECKTOP
            else
                pf.MainDeck.Insert(0, card); // 1 = SEQ_DECKBOTTOM
            for (int i = 0; i < pf.MainDeck.Count; i++)
                pf.MainDeck[i].Sequence = i;
            return true;
        }
        return false;
    }

    public bool ReturnToField(EgoCard card, CardPosition pos = CardPosition.FaceUpAttack, uint zone = 0xFF)
    {
        _ = zone;
        int destPlayer = (uint)card.PreviousController <= 1U ? card.PreviousController : card.Owner;
        CardLocation destLoc = card.PreviousLocation is CardLocation.MonsterZone or CardLocation.SpellZone
            ? card.PreviousLocation
            : (card.IsMonster ? CardLocation.MonsterZone : CardLocation.SpellZone);
        if (destLoc == CardLocation.MonsterZone)
        {
            int slot = Zones.FindFirstFreeMonsterZone(destPlayer);
            if (slot < 0) return false;
            Zones.MoveCard(card, destPlayer, CardLocation.MonsterZone, slot, pos == 0 ? CardPosition.FaceUpAttack : pos, EgoReason.Rule);
            return true;
        }
        int sSlot = Zones.FindFirstFreeSpellZone(destPlayer, card.IsType(CardType.Field));
        if (sSlot < 0) return false;
        Zones.MoveCard(card, destPlayer, CardLocation.SpellZone, sSlot, pos == 0 ? CardPosition.FaceUp : pos, EgoReason.Rule);
        return true;
    }

    public int NegateSummon(IEnumerable<EgoCard> cards)
    {
        int count = 0;
        foreach (EgoCard c in cards.ToList())
        {
            c.Status |= EgoCardStatus.SummonDisabled;
            count += SendToGrave(c, EgoReason.Effect | EgoReason.DisSummon);
        }
        return count;
    }

    public bool CanRemoveCounter(int player, CardLocation selfLoc, CardLocation oppLoc, ushort counterType, int count)
    {
        if (count <= 0)
            return true;
        int total = 0;
        foreach (EgoCard c in GetMatchingGroup(player, selfLoc, oppLoc))
        {
            total += c.GetCounter(counterType);
            if (total >= count)
                return true;
        }
        return false;
    }

    public bool RemoveCounter(int player, CardLocation selfLoc, CardLocation oppLoc, ushort counterType, int count)
    {
        if (!CanRemoveCounter(player, selfLoc, oppLoc, counterType, count))
            return false;
        int remaining = count;
        foreach (EgoCard c in GetMatchingGroup(player, selfLoc, oppLoc))
        {
            if (remaining <= 0)
                break;
            int has = c.GetCounter(counterType);
            if (has <= 0)
                continue;
            int take = Math.Min(has, remaining);
            if (c.RemoveCounter(counterType, (ushort)take))
                remaining -= take;
        }
        return remaining <= 0;
    }

    public void Log(string message, EgoLogType type = EgoLogType.Info) =>
        _logHandler?.Invoke(message, type);

    // ==================== 严格隔离的双轨脚本加载 ====================

    /// <summary>
    /// 按需预加载官方核心基础脚本（<c>constant.lua</c> / <c>utility.lua</c> / <c>procedure.lua</c>），
    /// 对齐原生 <c>ocgcore</c> 的 <c>interpreter.cpp</c> 启动行为（仅在传统 Lua 脚本源存在这些文件时触发）。
    /// </summary>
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

    /// <summary>
    /// 从独立 <c>ego/</c> 目录空间加载 EraScript（<c>.ers</c>），绝不读取传统 <c>script/</c> 目录。
    /// </summary>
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

    /// <summary>
    /// 从传统 <c>script/</c> 兼容空间加载 YGOPro / EDOPro Lua 脚本（仅限 <c>.lua</c>）。
    /// </summary>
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

    /// <summary>统一按扩展名安全分流：<c>.ers</c> 走独立 <c>ego/</c> 空间，<c>.lua</c> 走旧兼容空间。</summary>
    public bool LoadScript(string scriptName) =>
        scriptName.Trim().EndsWith(".ers", StringComparison.OrdinalIgnoreCase)
            ? LoadEraScript(scriptName)
            : LoadLegacyLuaScript(scriptName);

    public bool LoadScriptSource(string scriptName, ReadOnlySpan<byte> sourceBytes) =>
        scriptName.Trim().EndsWith(".ers", StringComparison.OrdinalIgnoreCase)
            ? LoadEraScriptSource(scriptName, sourceBytes)
            : LoadLegacyLuaSource(scriptName, sourceBytes);

    // ==================== 建卡、装填新一代卡组与开局 ====================

    /// <summary>使用新一代命名空间键 <see cref="EgoCardKey"/> 直接向场面/卡组添加卡片。</summary>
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
            data = _cardReader(legacyCode)?.Clone() ?? EgoCardData.CreateFallback(legacyCode);
        }
        else
        {
            data = EgoCardData.CreateFallback(cardKey.ComputeSyntheticWireCode());
        }

        EgoCard card = new(_nextCardId++, data, owner, cardKey, displayName, this)
        {
            Controller = controller,
            Location = location,
            Position = position
        };

        Zones.PlaceCardInternal(card, controller, location, sequence, position);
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

        EgoCardData data = _cardReader(code)?.Clone() ?? EgoCardData.CreateFallback(code);
        EgoCard card = new(_nextCardId++, data, owner, EgoCardKey.FromLegacyCode(code), duel: this)
        {
            Controller = controller,
            Location = location,
            Position = position
        };

        Zones.PlaceCardInternal(card, controller, location, sequence, position);
        _allCards.Add(card);
        InitializeCardScript(card);
        return card;
    }

    public EgoCard CreateToken(int owner, uint code)
    {
        ThrowIfDisposed();
        EgoCardData data = _cardReader(code) ?? EgoCardData.CreateSimpleMonster(code, 0, 0, 1, CardAttribute.Earth, EgoRace.Warrior);
        EgoCard token = new(_nextCardId++, data, owner, EgoCardKey.FromLegacyCode(code), duel: this)
        {
            Controller = owner,
            Location = 0,
            Position = CardPosition.FaceUpAttack
        };
        _allCards.Add(token);
        return token;
    }

    /// <summary>创建已初始化脚本但尚未放入场地槽位的卡片实例（供 <c>Debug.AddCard</c> 叠放超量素材等场景使用）。</summary>
    public EgoCard CreateDetachedCard(uint code, int owner)
    {
        ThrowIfDisposed();
        EgoCardData data = _cardReader(code)?.Clone() ?? EgoCardData.CreateFallback(code);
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

    /// <summary>直接将新一代 <see cref="EgoDeckManifest"/> 装填进指定玩家的主/额外卡组。</summary>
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

    /// <summary>
    /// 按队伍与队员编号装填卡片（支持 EDOPro 任意人数 2v2 / 3v3 / 不对称 Tag 与 Relay 模式）：
    /// <paramref name="duelistIndex"/> 为 0 时装入首发队员，>= 1 时自动扩展后备队员列表。
    /// </summary>
    public EgoCard AddTeamCard(uint code, int team, int duelistIndex, CardLocation location)
    {
        ThrowIfDisposed();
        if (duelistIndex <= 0)
            return AddCard(code, team, team, location);

        EgoCardData data = _cardReader(code)?.Clone() ?? EgoCardData.CreateFallback(code);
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
            reserve.ExtraDeck.Add(card);
            if (reserveIdx == 0)
                field.TagExtraDeck.Add(card);
        }
        else
        {
            reserve.MainDeck.Add(card);
            if (reserveIdx == 0)
                field.TagMainDeck.Add(card);
        }

        _allCards.Add(card);
        InitializeCardScript(card);
        return card;
    }

    public void Start(EgoDuelFlags? overrideFlags = null, int? overrideMasterRule = null)
    {
        ThrowIfDisposed();
        if (_started)
            return;

        EgoDuelFlags finalFlags = overrideFlags ?? Ruleset.Flags;
        int finalRule = overrideMasterRule ?? Ruleset.MasterRule;
        Ruleset = EgoDuelRuleset.From(finalFlags, finalRule);
        _started = true;

        if (!Ruleset.IsPseudoShuffle)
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
                    // 同步首号后备的遗留视图引用
                    SyncLegacyTagListsFromReserve0(p);
                }
                else if (Players[p].TagMainDeck.Count > 0)
                {
                    Rng.Shuffle(Players[p].TagMainDeck);
                }
            }
        }

        // Tag / Relay 模式预先给双方所有后备队友抽起始手牌
        if ((Ruleset.Flags & (EgoDuelFlags.ClassicTagMode | EgoDuelFlags.Relay)) != 0 ||
            Players[0].ReserveTeammates.Count > 0 ||
            Players[1].ReserveTeammates.Count > 0)
        {
            InitTagPartnerStartingHand(0);
            InitTagPartnerStartingHand(1);
        }

        Draw(0, Players[0].StartHandCount, EgoReason.Rule);
        Draw(1, Players[1].StartHandCount, EgoReason.Rule);

        if (!IsEnded)
            ExecuteOpeningSkills();

        if (!IsEnded)
            BeginNewTurn(0);
    }

    public void StartClassic(uint classicOptions)
    {
        (EgoDuelFlags flags, int masterRule) = EgoDuelOptions.ConvertClassicOptions(classicOptions);
        Start(flags, masterRule);
    }

    public void SetResponse(int response)
    {
        _responseInt = response;
        _responseBytes = [];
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

    public EgoDuelStatus Step()
    {
        ThrowIfDisposed();
        if (IsEnded)
            return EgoDuelStatus.End;

        if (!_started)
            Start();

        if (_pendingPrompt is not null)
        {
            if (!_hasResponse)
                return EgoDuelStatus.Awaiting;

            _hasResponse = false;
            HandlePendingResponse();

            if (IsEnded)
                return EgoDuelStatus.End;
            if (_pendingPrompt is not null)
                return EgoDuelStatus.Awaiting;
        }

        AdvanceStateMachine();
        return IsEnded ? EgoDuelStatus.End : (_pendingPrompt is not null ? EgoDuelStatus.Awaiting : EgoDuelStatus.Continue);
    }

    public ValueTask<EgoDuelStatus> StepAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Step());
    }

    // ==================== 协程交互原语（供 EgoScript v2 与兼容 Lua 零 await 挂起） ====================

    public async ValueTask<IReadOnlyList<EgoCard>> SelectCardsAsync(
        int player,
        IReadOnlyList<EgoCard> candidates,
        int min,
        int max,
        bool cancelable = false,
        string? message = null,
        CancellationToken ct = default)
    {
        if (candidates.Count == 0 || max <= 0)
            return [];

        int effectiveMin = Math.Clamp(min, 0, candidates.Count);
        int effectiveMax = Math.Clamp(max, effectiveMin, candidates.Count);

        EgoCardSelectPrompt prompt = new(player, candidates, effectiveMin, effectiveMax, cancelable, message);
        EgoInteractionAnswer answer = await Interactions.SuspendAsync(prompt, ct);
        return answer is EgoCardsSelectedAnswer cards ? cards.Cards : [];
    }

    public async ValueTask<EgoCard?> SelectUnselectCardAsync(
        int player,
        IReadOnlyList<EgoCard> selectCards,
        IReadOnlyList<EgoCard> unselectCards,
        bool finishable,
        bool cancelable,
        int min = 1,
        int max = 1,
        CancellationToken ct = default)
    {
        if ((selectCards.Count == 0 && unselectCards.Count == 0) || min > max)
            return null;

        int c1 = Math.Min(byte.MaxValue, selectCards.Count);
        int c2 = Math.Min(byte.MaxValue, unselectCards.Count);
        List<EgoCard> combined = new(c1 + c2);
        for (int i = 0; i < c1; i++)
            combined.Add(selectCards[i]);
        List<EgoCard> unselectBounded = new(c2);
        for (int i = 0; i < c2; i++)
        {
            combined.Add(unselectCards[i]);
            unselectBounded.Add(unselectCards[i]);
        }

        EgoCardSelectPrompt prompt = new(
            player,
            combined,
            MinCount: 1,
            MaxCount: 1,
            Cancelable: cancelable,
            Message: null,
            UnselectCandidates: unselectBounded,
            Finishable: finishable,
            DisplayMin: (byte)Math.Clamp(min, 0, byte.MaxValue),
            DisplayMax: (byte)Math.Clamp(max, 0, byte.MaxValue));

        EgoInteractionAnswer answer = await Interactions.SuspendAsync(prompt, ct);
        return answer is EgoCardsSelectedAnswer { Cards.Count: > 0 } res ? res.Cards[0] : null;
    }

    public async ValueTask<bool> SelectYesNoAsync(int player, string message, uint description = 0, CancellationToken ct = default)
    {
        EgoYesNoPrompt prompt = new(player, message, description);
        EgoInteractionAnswer answer = await Interactions.SuspendAsync(prompt, ct);
        return answer is EgoYesNoAnswer yn && yn.Accepted;
    }

    public async ValueTask<int> SelectOptionAsync(int player, IReadOnlyList<string> options, string? message = null, CancellationToken ct = default)
    {
        if (options.Count == 0)
            return -1;
        EgoOptionPrompt prompt = new(player, options, message);
        EgoInteractionAnswer answer = await Interactions.SuspendAsync(prompt, ct);
        return answer is EgoOptionSelectedAnswer opt ? opt.SelectedIndex : 0;
    }

    public async ValueTask<CardPosition> SelectPositionAsync(int player, EgoCard card, CardPosition allowedPositions, CancellationToken ct = default)
    {
        CardPosition masked = allowedPositions & (CardPosition.FaceUpAttack | CardPosition.FaceDownAttack | CardPosition.FaceUpDefence | CardPosition.FaceDownDefence);
        if (masked == 0)
            return CardPosition.FaceUpAttack;
        if (System.Numerics.BitOperations.PopCount((uint)masked) == 1)
            return masked;

        EgoPositionPrompt prompt = new(player, card, masked);
        EgoInteractionAnswer answer = await Interactions.SuspendAsync(prompt, ct);
        return answer is EgoPositionSelectedAnswer pos ? pos.Position : CardPosition.FaceUpAttack;
    }

    internal uint GetStructuralInvalidPlaceMask() =>
        0x00800080U | ((Flags & EgoDuelFlags.SeparatePZone) != 0 ? 0U : 0xC000C000U);

    internal uint BuildMonsterPlaceDisabledMask(
        int selectingPlayer,
        int targetPlayer,
        EgoCard card,
        int sumPlayer,
        uint allowedZoneMask = 0xFFU)
    {
        uint selectableLocal;
        if (card.Location == CardLocation.Extra)
        {
            (_, uint unusableEx) = GetLocationCountFromExWithMask(targetPlayer, sumPlayer, null, card, allowedZoneMask);
            selectableLocal = ~unusableEx & 0x7FU;
        }
        else
        {
            (_, uint unusableMain) = GetMZoneCountWithMask(targetPlayer, null, sumPlayer, 1U, allowedZoneMask);
            selectableLocal = ~unusableMain & 0x1FU;
        }

        uint selectable32 = selectableLocal << (selectingPlayer == targetPlayer ? 0 : 16);
        return ~selectable32 | GetStructuralInvalidPlaceMask();
    }

    internal uint BuildSpellPlaceDisabledMask(
        int selectingPlayer,
        int targetPlayer,
        bool isFieldSpell,
        bool isPendulumZone,
        uint allowedZoneMask = 0xFFU)
    {
        uint selectableLocal = 0U;
        if (isFieldSpell)
        {
            selectableLocal = 1U << Ruleset.FieldSpellSlot;
        }
        else if (isPendulumZone)
        {
            (int pLeft, int pRight) = Zones.GetPendulumZoneSlots();
            EgoPlayerField pf = Players[targetPlayer];
            uint disabledS = (GetDisabledPlayerZoneMask(targetPlayer) >> 8) & 0xFFU;
            if ((uint)pLeft < (uint)pf.SpellZones.Length && pf.SpellZones[pLeft] is null &&
                (disabledS & (1U << pLeft)) == 0U && (allowedZoneMask & 0x1U) != 0U)
                selectableLocal |= 1U << pLeft;
            if ((uint)pRight < (uint)pf.SpellZones.Length && pf.SpellZones[pRight] is null &&
                (disabledS & (1U << pRight)) == 0U && (allowedZoneMask & 0x2U) != 0U)
                selectableLocal |= 1U << pRight;
        }
        else
        {
            (_, uint unusableS) = GetSZoneCount(targetPlayer, null, selectingPlayer, 1U, allowedZoneMask);
            selectableLocal = ~unusableS & 0x1FU;
        }

        uint selectable32 = selectableLocal << (8 + (selectingPlayer == targetPlayer ? 0 : 16));
        return ~selectable32 | GetStructuralInvalidPlaceMask();
    }

    public async ValueTask<EgoPlaceSelectedAnswer> SelectPlaceAsync(
        int player,
        byte count,
        uint disabledZoneMask,
        bool isDisableField = false,
        uint hintCardCode = 0,
        CancellationToken ct = default)
    {
        disabledZoneMask |= GetStructuralInvalidPlaceMask();
        uint selectable = ~disabledZoneMask;
        int availCount = System.Numerics.BitOperations.PopCount(selectable);
        if (availCount == 0)
            return new EgoPlaceSelectedAnswer([], 0U, Canceled: count == 0);

        // 对齐 operations.cpp:4600 & playerop.cpp:398：仅 1 个合法格位且不可取消（或 DUEL_SIMPLE_AI）时直接落位，免去多余网络往返
        if ((count == 1 && availCount == 1) || (player == 1 && (Flags & EgoDuelFlags.SimpleAi) != 0))
        {
            List<EgoSelectedZone> autoZones = [];
            uint autoMask = 0U;
            int required = Math.Max(1, (int)count);
            ReadOnlySpan<int> pref = [6, 5, 2, 1, 3, 0, 4];
            foreach (int side in (ReadOnlySpan<int>)[0, 16])
            {
                foreach (int locOff in (ReadOnlySpan<int>)[0, 8])
                {
                    foreach (int s in pref)
                    {
                        if (autoZones.Count >= required)
                            break;
                        int bitIdx = side + locOff + s;
                        uint bit = 1U << bitIdx;
                        if ((selectable & bit) == 0U)
                            continue;
                        int p = side == 0 ? player : (1 - player);
                        CardLocation loc = locOff == 0 ? CardLocation.MonsterZone : CardLocation.SpellZone;
                        autoZones.Add(new EgoSelectedZone(p, loc, s));
                        autoMask |= bit;
                    }
                }
            }
            if (autoZones.Count > 0)
                return new EgoPlaceSelectedAnswer(autoZones, autoMask);
        }

        if (hintCardCode != 0)
            Hint(3, player, hintCardCode); // HINT_SELECTMSG = 3

        EgoPlacePrompt prompt = new(player, count, disabledZoneMask, isDisableField);
        EgoInteractionAnswer answer = await Interactions.SuspendAsync(prompt, ct);
        return answer as EgoPlaceSelectedAnswer ?? new EgoPlaceSelectedAnswer([], 0U, Canceled: count == 0);
    }

    public async ValueTask<uint> SelectFieldZoneMaskAsync(
        int player,
        int count,
        CardLocation selfLoc,
        CardLocation oppLoc,
        uint filterMask,
        bool requireEmpty,
        bool isDisableField,
        uint hintCode = 0,
        CancellationToken ct = default)
    {
        if ((uint)player > 1U || count <= 0)
            return 0U;

        uint selectable = 0U;
        void CollectSide(int p, CardLocation loc, int sideShift)
        {
            if ((uint)p > 1U || loc == 0)
                return;
            EgoPlayerField pf = Players[p];
            uint dis = GetDisabledPlayerZoneMask(p);
            if ((loc & CardLocation.MonsterZone) != 0)
            {
                int maxM = (Flags & EgoDuelFlags.EmZone) != 0 ? 7 : 5;
                for (int s = 0; s < maxM; s++)
                {
                    if ((s is 0 or 4) && Ruleset.MainMonsterSlots.Length == 3)
                        continue;
                    if (requireEmpty && (pf.MonsterZones[s] is not null || (dis & (1U << s)) != 0U))
                        continue;
                    selectable |= 1U << (sideShift + s);
                }
            }
            if ((loc & CardLocation.SpellZone) != 0)
            {
                foreach (int s in Ruleset.MainSpellSlots)
                {
                    if (requireEmpty && (pf.SpellZones[s] is not null || (dis & (1U << (8 + s))) != 0U))
                        continue;
                    selectable |= 1U << (sideShift + 8 + s);
                }
            }
            if ((loc & CardLocation.FieldZone) != 0)
            {
                int fs = Ruleset.FieldSpellSlot;
                if (!requireEmpty || pf.SpellZones[fs] is null)
                    selectable |= 1U << (sideShift + 8 + fs);
            }
            if ((loc & CardLocation.PendulumZone) != 0)
            {
                (int pL, int pR) = Zones.GetPendulumZoneSlots();
                if (!requireEmpty || pf.SpellZones[pL] is null)
                    selectable |= 1U << (sideShift + 8 + pL);
                if (!requireEmpty || pf.SpellZones[pR] is null)
                    selectable |= 1U << (sideShift + 8 + pR);
            }
        }

        CollectSide(player, selfLoc, 0);
        CollectSide(1 - player, oppLoc, 16);
        selectable &= ~filterMask;
        uint disabled = ~selectable | GetStructuralInvalidPlaceMask();
        EgoPlaceSelectedAnswer ans = await SelectPlaceAsync(
            player,
            (byte)Math.Clamp(count, 1, 21),
            disabled,
            isDisableField,
            hintCode,
            ct);
        return ans.SelectedMask;
    }

    // ==================== 核心规则动作 API ====================

    public int Draw(int player, int count, EgoReason reason)
    {
        if (IsEnded || count <= 0)
            return 0;
        if (reason != EgoReason.Rule && IsPlayerAffectedByEffect(player, EgoEffectCode.CannotDraw))
            return 0;

        EgoPlayerField field = GetPlayerField(player);
        List<EgoCard> drawn = new(count);
        for (int i = 0; i < count; i++)
        {
            if (field.MainDeck.Count == 0)
            {
                if (IsPlayerAffectedByEffect(player, EgoEffectCode.CannotLoseDeck))
                    return drawn.Count;
                if (TryPerformRelayAdvance(player))
                    return drawn.Count;
                DeclareWin(1 - player, EgoWinReason.DeckOut);
                return drawn.Count;
            }

            EgoCard top = field.MainDeck[^1];
            field.MainDeck.RemoveAt(field.MainDeck.Count - 1);
            top.PreviousController = top.Controller;
            top.PreviousLocation = top.Location;
            top.PreviousSequence = top.Sequence;
            top.PreviousPosition = top.Position;

            top.Controller = player;
            top.Location = CardLocation.Hand;
            top.Sequence = field.Hand.Count;
            top.Position = CardPosition.FaceDown;
            top.Reason = reason | EgoReason.Draw;
            field.Hand.Add(top);
            drawn.Add(top);
        }

        field.ReindexList(CardLocation.Deck);
        LastOperatedGroup = new EgoGroup(drawn);
        if (drawn.Count > 0)
        {
            EmitEvent(new EgoCardsDrawnEvent(player, drawn));
            if (reason != EgoReason.Rule)
            {
                for (int i = 0; i < drawn.Count; i++)
                    EventBus.Raise(EgoEffectCode.EventDraw, player, drawn[i], reason | EgoReason.Draw);
            }
        }
        return drawn.Count;
    }

    public int Damage(int player, int amount, EgoReason reason)
    {
        if (IsEnded || amount <= 0)
            return 0;

        EgoPlayerField field = GetPlayerField(player);
        field.LifePoints = Math.Max(0, field.LifePoints - amount);
        EmitEvent(new EgoLifePointsChangedEvent(player, amount, field.LifePoints, EgoLpChangeKind.Damage));
        EventBus.Raise(EgoEffectCode.EventDamage, player, null, reason);
        CheckLpWin();
        return amount;
    }

    public int Recover(int player, int amount, EgoReason reason)
    {
        if (IsEnded || amount <= 0)
            return 0;

        EgoPlayerField field = GetPlayerField(player);
        field.LifePoints += amount;
        EmitEvent(new EgoLifePointsChangedEvent(player, amount, field.LifePoints, EgoLpChangeKind.Recover));
        EventBus.Raise(EgoEffectCode.EventRecover, player, null, reason);
        return amount;
    }

    public bool PayLpCost(int player, int cost)
    {
        EgoPlayerField field = GetPlayerField(player);
        if (cost <= 0)
            return true;
        if (field.LifePoints < cost)
            return false;

        field.LifePoints -= cost;
        EmitEvent(new EgoLifePointsChangedEvent(player, cost, field.LifePoints, EgoLpChangeKind.PayCost));
        EventBus.Raise(EgoEffectCode.EventPayLpCost, player, null, EgoReason.Cost);
        CheckLpWin();
        return true;
    }

    public void SetLp(int player, int newLp)
    {
        EgoPlayerField field = GetPlayerField(player);
        field.LifePoints = Math.Max(0, newLp);
        EmitEvent(new EgoLifePointsChangedEvent(player, field.LifePoints, field.LifePoints, EgoLpChangeKind.Set));
        CheckLpWin();
    }

    public int Destroy(EgoCard card, EgoReason reason, CardLocation dest = CardLocation.Grave)
    {
        if (card is null)
            return 0;
        if ((reason & EgoReason.Effect) != 0 &&
            (card.HasActiveEffect(EgoEffectCode.IndestructibleEffect) || card.HasActiveEffect(EgoEffectCode.Indestructable)))
            return 0;

        int moved = dest switch
        {
            CardLocation.Removed => Remove(card, CardPosition.FaceUp, reason | EgoReason.Destroy),
            CardLocation.Hand => SendToHand(card, reason | EgoReason.Destroy),
            CardLocation.Deck => SendToDeck(card, null, 2, reason | EgoReason.Destroy),
            _ => SendToGrave(card, reason | EgoReason.Destroy)
        };
        if (moved > 0)
        {
            LastOperatedGroup = new EgoGroup([card]);
            EventBus.Raise(EgoEffectCode.EventDestroyed, card.Owner, card, reason | EgoReason.Destroy);
        }
        return moved;
    }

    public int Destroy(EgoGroup group, EgoReason reason, CardLocation dest = CardLocation.Grave)
    {
        List<EgoCard> operated = [];
        foreach (EgoCard card in group.ToList())
        {
            if (Destroy(card, reason, dest) > 0)
                operated.Add(card);
        }
        LastOperatedGroup = new EgoGroup(operated);
        return operated.Count;
    }

    public int Release(EgoCard card, EgoReason reason)
    {
        if (card is null)
            return 0;
        int moved = SendToGrave(card, reason | EgoReason.Release);
        if (moved > 0)
        {
            LastOperatedGroup = new EgoGroup([card]);
            EventBus.Raise(EgoEffectCode.EventRelease, card.Owner, card, reason | EgoReason.Release);
        }
        return moved;
    }

    public int Release(EgoGroup group, EgoReason reason)
    {
        List<EgoCard> operated = [];
        foreach (EgoCard card in group.ToList())
        {
            if (Release(card, reason) > 0)
                operated.Add(card);
        }
        LastOperatedGroup = new EgoGroup(operated);
        return operated.Count;
    }

    public int SendToGrave(EgoCard card, EgoReason reason)
    {
        if (card is null || card.Location == CardLocation.Grave)
            return 0;

        bool wasOnField = card.IsOnField;
        // Token 离场直接消灭不入墓地
        if (card.IsType(CardType.Token) && wasOnField)
        {
            Zones.RemoveCardFromCurrentLocation(card);
            card.Location = 0;
            LastOperatedGroup = new EgoGroup([card]);
            return 1;
        }

        // 官方灵摆规则：从场上送去墓地的灵摆卡改为表侧表示加入额外卡组（召唤无效等非场上来源仍入墓地）
        if (wasOnField && (card.Data.Type & (uint)CardType.Pendulum) != 0 && (reason & EgoReason.DisSummon) == 0)
        {
            Zones.MoveCard(card, card.Owner, CardLocation.Extra, Players[card.Owner].Extra.Count, CardPosition.FaceUp, reason);
            LastOperatedGroup = new EgoGroup([card]);
            EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
            EventBus.Raise(EgoEffectCode.EventToDeck, card.Owner, card, reason);
            return 1;
        }

        Zones.MoveCard(card, card.Owner, CardLocation.Grave, Players[card.Owner].Grave.Count, CardPosition.FaceUp, reason);
        LastOperatedGroup = new EgoGroup([card]);
        if (wasOnField)
            EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
        EventBus.Raise(EgoEffectCode.EventToGrave, card.Owner, card, reason);
        if ((reason & EgoReason.Discard) != 0)
            EventBus.Raise(EgoEffectCode.EventDiscard, card.Owner, card, reason);
        return 1;
    }

    public int SendToHand(EgoCard card, EgoReason reason, int? targetPlayer = null)
    {
        if (card is null)
            return 0;

        int destPlayer = targetPlayer is >= 0 and <= 1 ? targetPlayer.Value : card.Owner;
        bool wasOnField = card.IsOnField;

        // 融合/同调/超量/连接怪兽回手时自动改为返回额外卡组（对齐 ygopro-core operations.cpp）
        if (card.IsExtraDeckMonster)
        {
            Zones.MoveCard(card, card.Owner, CardLocation.Extra, Players[card.Owner].Extra.Count, CardPosition.FaceDownDefence, reason);
            LastOperatedGroup = new EgoGroup([card]);
            if (wasOnField)
                EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
            EventBus.Raise(EgoEffectCode.EventToDeck, card.Owner, card, reason);
            return 1;
        }

        Zones.MoveCard(card, destPlayer, CardLocation.Hand, Players[destPlayer].Hand.Count, CardPosition.FaceDown, reason);
        LastOperatedGroup = new EgoGroup([card]);
        if (wasOnField)
            EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
        EventBus.Raise(EgoEffectCode.EventToHand, destPlayer, card, reason);
        return 1;
    }

    public int SendToDeck(EgoCard card, int? targetPlayer, int seq, EgoReason reason)
    {
        if (card is null)
            return 0;

        int destPlayer = targetPlayer is >= 0 and <= 1 ? targetPlayer.Value : card.Owner;
        bool wasOnField = card.IsOnField;

        if (card.IsExtraDeckMonster)
        {
            Zones.MoveCard(card, destPlayer, CardLocation.Extra, Players[destPlayer].Extra.Count, CardPosition.FaceDownDefence, reason);
            LastOperatedGroup = new EgoGroup([card]);
            if (wasOnField)
                EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
            EventBus.Raise(EgoEffectCode.EventToDeck, destPlayer, card, reason);
            return 1;
        }

        bool toBottom = seq == 1; // SEQ_DECKBOTTOM = 1; SEQ_DECKTOP = 0; SEQ_DECKSHUFFLE = 2
        Zones.MoveCard(card, destPlayer, CardLocation.Deck, Players[destPlayer].MainDeck.Count, CardPosition.FaceDownDefence, reason, toDeckBottom: toBottom);
        if (seq == 2)
            ShuffleDeck(destPlayer);

        LastOperatedGroup = new EgoGroup([card]);
        if (wasOnField)
            EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
        EventBus.Raise(EgoEffectCode.EventToDeck, destPlayer, card, reason);
        return 1;
    }

    public int Remove(EgoCard card, CardPosition position, EgoReason reason)
    {
        if (card is null || card.Location == CardLocation.Removed)
            return 0;

        bool wasOnField = card.IsOnField;
        Zones.MoveCard(card, card.Owner, CardLocation.Removed, Players[card.Owner].Removed.Count, position, reason);
        LastOperatedGroup = new EgoGroup([card]);
        if (wasOnField)
            EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
        EventBus.Raise(EgoEffectCode.EventRemove, card.Owner, card, reason);
        return 1;
    }

    public int DiscardDeck(int player, int count, EgoReason reason)
    {
        if (count <= 0)
            return 0;
        EgoPlayerField field = GetPlayerField(player);
        List<EgoCard> moved = [];
        for (int i = 0; i < count && field.MainDeck.Count > 0; i++)
        {
            EgoCard top = field.MainDeck[^1];
            if (SendToGrave(top, reason) > 0)
                moved.Add(top);
        }
        LastOperatedGroup = new EgoGroup(moved);
        return moved.Count;
    }

    public int ChangePosition(EgoCard card, CardPosition newPos, bool noFlipEffect = false)
    {
        if (card is null || !card.IsOnField)
            return 0;

        CardPosition normalized = EgoZoneManager.NormalizePositionForLocation(card, card.Location, newPos);
        if (card.Position == normalized)
            return 0;

        CardPosition prev = card.Position;
        bool wasFaceDown = card.IsFaceDown;
        card.Position = normalized;
        if (card.IsFaceDown)
            card.RemoveResetEffects(EgoResetFlags.TurnSet);

        EmitEvent(new EgoPositionChangedEvent(card, prev, normalized));
        EventBus.Raise(EgoEffectCode.EventChangePos, card.Controller, card, EgoReason.Effect);
        if (wasFaceDown && card.IsFaceUp && !noFlipEffect)
            EventBus.Raise(EgoEffectCode.EventFlip, card.Controller, card, EgoReason.Flip);

        LastOperatedGroup = new EgoGroup([card]);
        return 1;
    }

    public bool Equip(int player, EgoCard equipCard, EgoCard targetMonster, bool up = true)
    {
        if (equipCard is null || targetMonster is null || targetMonster.Location != CardLocation.MonsterZone)
            return false;

        if (equipCard.Location != CardLocation.SpellZone)
        {
            int slot = Zones.FindFirstFreeSpellZone(player, isFieldSpell: false);
            if (slot < 0)
                return false;
            Zones.MoveCard(equipCard, player, CardLocation.SpellZone, slot, up ? CardPosition.FaceUp : CardPosition.FaceDown, EgoReason.Effect);
        }

        if (equipCard.EquipTarget is { } oldTarget)
            oldTarget.EquipCards.Remove(equipCard);

        equipCard.EquipTarget = targetMonster;
        if (!targetMonster.EquipCards.Contains(equipCard))
            targetMonster.EquipCards.Add(equipCard);

        EmitEvent(new EgoEquipEvent(equipCard, targetMonster));
        EventBus.Raise(EgoEffectCode.EventEquip, player, equipCard, EgoReason.Effect);
        return true;
    }

    public bool MoveToField(
        EgoCard card,
        int movePlayer,
        int targetPlayer,
        CardLocation dest,
        CardPosition pos,
        bool enabled = true,
        uint zone = 0xFFU,
        int? forcedSlot = null)
    {
        if (card is null)
            return false;

        bool isPendulumZone = dest == CardLocation.PendulumZone;
        CardLocation physicalLoc = dest is CardLocation.FieldZone or CardLocation.PendulumZone ? CardLocation.SpellZone : dest;
        int slot;
        if (forcedSlot is { } explicitSlot && explicitSlot >= 0)
            slot = explicitSlot;
        else if (physicalLoc == CardLocation.MonsterZone)
            slot = Zones.FindFirstFreeMonsterZoneForSummon(targetPlayer, card, movePlayer, zone);
        else if (isPendulumZone)
            slot = Zones.FindFirstFreePendulumZone(targetPlayer);
        else if (physicalLoc == CardLocation.SpellZone)
            slot = Zones.FindFirstFreeSpellZone(targetPlayer, dest == CardLocation.FieldZone || card.IsType(CardType.Field));
        else
            return false;

        if (slot < 0)
            return false;

        if (!isPendulumZone && physicalLoc == CardLocation.SpellZone && (dest == CardLocation.FieldZone || card.IsType(CardType.Field)))
        {
            if (Players[targetPlayer].SpellZones[slot] is { } existingField)
                SendToGrave(existingField, EgoReason.Rule);
            // MR1 / MR2 / GOAT (DUEL_1_FACEUP_FIELD)：表侧放置场地魔法时同时破坏对方原有表侧场地魔法
            if (Ruleset.HasOneFaceupField && (pos & CardPosition.FaceUp) != 0 &&
                Players[1 - targetPlayer].SpellZones[slot] is { IsFaceUp: true } oppField)
                SendToGrave(oppField, EgoReason.Rule);
        }

        Zones.MoveCard(card, targetPlayer, isPendulumZone ? CardLocation.PendulumZone : physicalLoc, slot, pos, EgoReason.Effect);
        if (enabled)
            card.Status |= EgoCardStatus.EffectEnabled;
        _ = movePlayer;
        return true;
    }

    public async ValueTask<bool> MoveToFieldAsync(
        EgoCard card,
        int movePlayer,
        int targetPlayer,
        CardLocation dest,
        CardPosition pos,
        bool enabled = true,
        uint zone = 0xFFU,
        CancellationToken ct = default)
    {
        if (card is null || (uint)targetPlayer > 1U)
            return false;
        if (!ShouldPromptZoneSelection || !Interactions.HasActiveCoroutine)
            return MoveToField(card, movePlayer, targetPlayer, dest, pos, enabled, zone);

        int selPlayer = (uint)movePlayer <= 1U ? movePlayer : targetPlayer;
        bool isPendulum = dest == CardLocation.PendulumZone;
        bool isField = dest == CardLocation.FieldZone || (!isPendulum && card.IsType(CardType.Field));
        uint disabledMask = dest == CardLocation.MonsterZone
            ? BuildMonsterPlaceDisabledMask(selPlayer, targetPlayer, card, selPlayer, zone)
            : BuildSpellPlaceDisabledMask(selPlayer, targetPlayer, isField, isPendulum, zone);

        if ((~disabledMask & ~GetStructuralInvalidPlaceMask()) == 0U)
            return false;

        EgoPlaceSelectedAnswer ans = await SelectPlaceAsync(selPlayer, 1, disabledMask, isDisableField: false, card.Data.Code, ct);
        if (ans.Canceled || ans.Zones.Count == 0)
            return false;

        return MoveToField(card, movePlayer, targetPlayer, dest, pos, enabled, zone, forcedSlot: ans.Zones[0].Sequence);
    }

    public bool SpecialSummon(
        EgoCard card,
        int targetPlayer,
        CardPosition position,
        EgoSummonType summonType = EgoSummonType.Special,
        int? sumPlayer = null,
        uint zone = 0xFFU,
        int? forcedSlot = null)
    {
        if (card is null || (uint)targetPlayer > 1U)
            return false;
        int actualSummonPlayer = sumPlayer ?? targetPlayer;
        if (IsPlayerAffectedByEffect(actualSummonPlayer, EgoEffectCode.CannotSpecialSummon) ||
            card.HasActiveEffect(EgoEffectCode.CannotSpecialSummon) ||
            HasUsedSpSummonOnce(actualSummonPlayer, card.SpSummonOnceCode))
            return false;

        int slot;
        if (forcedSlot is { } explicitSlot && explicitSlot >= 0)
        {
            uint disabledMask = BuildMonsterPlaceDisabledMask(actualSummonPlayer, targetPlayer, card, actualSummonPlayer, zone);
            int bitIdx = explicitSlot + (actualSummonPlayer == targetPlayer ? 0 : 16);
            slot = ((uint)bitIdx < 32U && (disabledMask & (1U << bitIdx)) == 0U)
                ? explicitSlot
                : Zones.FindFirstFreeMonsterZoneForSummon(targetPlayer, card, actualSummonPlayer, zone);
        }
        else
        {
            slot = Zones.FindFirstFreeMonsterZoneForSummon(targetPlayer, card, actualSummonPlayer, zone);
        }

        if (slot < 0)
            return false;

        CardLocation srcLoc = card.Location;
        Zones.MoveCard(card, targetPlayer, CardLocation.MonsterZone, slot, position, EgoReason.SpSummon);
        card.TurnId = TurnCount;
        card.SummonType = summonType == EgoSummonType.None ? EgoSummonType.Special : summonType;
        card.SummonLocation = srcLoc;
        card.SummonPlayer = actualSummonPlayer;
        card.Status |= EgoCardStatus.SpSummonTurn | EgoCardStatus.ProcComplete | EgoCardStatus.EffectEnabled;
        if ((uint)actualSummonPlayer <= 1U)
            Players[actualSummonPlayer].SpecialSummonsUsedThisTurn++;
        MarkPhaseActivity();
        MarkSpSummonOnceUsed(actualSummonPlayer, card.SpSummonOnceCode);
        RecordCardActivity(actualSummonPlayer, (int)EgoActivityType.Summon, card);
        RecordCardActivity(actualSummonPlayer, (int)EgoActivityType.SpSummon, card);
        LastOperatedGroup = new EgoGroup([card]);
        EmitEvent(new EgoCardSummonedEvent(card, GameMessage.SpSummoning));
        EventBus.Raise(EgoEffectCode.EventSpSummonSuccess, targetPlayer, card, EgoReason.SpSummon);
        return true;
    }

    public async ValueTask<bool> SpecialSummonAsync(
        EgoCard card,
        int targetPlayer,
        CardPosition allowedPositions,
        EgoSummonType summonType = EgoSummonType.Special,
        int? sumPlayer = null,
        uint zone = 0xFFU,
        CancellationToken ct = default)
    {
        if (card is null || (uint)targetPlayer > 1U)
            return false;
        int actualSummonPlayer = sumPlayer ?? targetPlayer;
        if (IsPlayerAffectedByEffect(actualSummonPlayer, EgoEffectCode.CannotSpecialSummon) ||
            card.HasActiveEffect(EgoEffectCode.CannotSpecialSummon) ||
            HasUsedSpSummonOnce(actualSummonPlayer, card.SpSummonOnceCode))
            return false;

        if (!ShouldPromptZoneSelection || !Interactions.HasActiveCoroutine)
            return SpecialSummon(card, targetPlayer, allowedPositions, summonType, actualSummonPlayer, zone);

        uint disabledMask = BuildMonsterPlaceDisabledMask(actualSummonPlayer, targetPlayer, card, actualSummonPlayer, zone);
        if ((~disabledMask & ~GetStructuralInvalidPlaceMask()) == 0U)
            return false;

        CardPosition chosenPos = card.IsType(CardType.Link)
            ? CardPosition.FaceUpAttack
            : await SelectPositionAsync(actualSummonPlayer, card, allowedPositions == 0 ? CardPosition.FaceUp : allowedPositions, ct);

        int selPlayer = (uint)actualSummonPlayer <= 1U ? actualSummonPlayer : targetPlayer;
        uint hintCode = (chosenPos & CardPosition.FaceUp) != 0 ? card.Data.Code : 0U;
        EgoPlaceSelectedAnswer placeAns = await SelectPlaceAsync(selPlayer, 1, disabledMask, isDisableField: false, hintCode, ct);
        if (placeAns.Canceled || placeAns.Zones.Count == 0)
            return false;

        return SpecialSummon(card, targetPlayer, chosenPos, summonType, actualSummonPlayer, zone, forcedSlot: placeAns.Zones[0].Sequence);
    }

    public void Overlay(EgoCard xyzMonster, IEnumerable<EgoCard> materials)
    {
        if (xyzMonster is null)
            return;

        List<EgoCard> detachedEquips = [];
        foreach (EgoCard mat in materials.ToList())
        {
            if (mat is null || ReferenceEquals(mat, xyzMonster) || ReferenceEquals(mat.OverlayTarget, xyzMonster))
                continue;

            uint prevInfoLoc = mat.GetInfoLocation();
            CardLocation oldLocation = mat.Location;
            int oldController = mat.Controller;
            int oldSequence = mat.Sequence;
            CardPosition oldPosition = mat.Position;
            bool oldInPZone = mat.IsInPendulumZone;
            bool wasOnField = mat.IsOnField;

            if (wasOnField)
            {
                mat.PreviousCodeOnField = mat.GetCode();
                mat.PreviousCode2OnField = mat.GetAnotherCode();
                mat.PreviousSetCodesOnField = mat.GetEffectiveSetCodes();
                mat.PreviousTypeOnField = mat.GetTypeFlags();
                mat.PreviousCardTypeOnField = mat.GetCardType();
                mat.PreviousLevelOnField = mat.GetLevel();
                mat.PreviousRankOnField = mat.GetRank();
                mat.PreviousAttributeOnField = mat.GetAttribute();
                mat.PreviousRaceOnField = mat.GetRace();
                mat.PreviousAttackOnField = mat.GetAttack();
                mat.PreviousDefenseOnField = mat.GetDefense();
                mat.PreviousOverlayCountOnField = mat.XyzMaterials.Count;

                mat.Counters.Clear();
                mat.AddedMonsterAttributeType = 0;
                mat.Status &= ~(EgoCardStatus.Disabled | EgoCardStatus.SetTurn | EgoCardStatus.SummonTurn |
                                EgoCardStatus.FlipSummonTurn | EgoCardStatus.SpSummonTurn | EgoCardStatus.CannotChangeForm |
                                EgoCardStatus.AttackCanceled | EgoCardStatus.BattleDestroyed);
                mat.AttackedCount = 0;
                mat.PositionChangedThisTurn = false;
                mat.AnnouncedAttackThisTurn = false;
                mat.DirectAttackedThisTurn = false;
                mat.AttackedCards.Clear();
                mat.BattledCards.Clear();

                if (mat.EquipTarget is { } equippedMon)
                {
                    mat.PreviousEquipTarget = equippedMon;
                    equippedMon.EquipCards.Remove(mat);
                    mat.EquipTarget = null;
                }
                if (mat.EquipCards.Count > 0)
                {
                    for (int i = 0; i < mat.EquipCards.Count; i++)
                    {
                        EgoCard eq = mat.EquipCards[i];
                        eq.PreviousEquipTarget = mat;
                        eq.EquipTarget = null;
                        detachedEquips.Add(eq);
                    }
                    mat.EquipCards.Clear();
                }
                mat.ClearAllCardTargets();
            }

            mat.RemoveResetEffects(EgoResetFlags.LeaveField | EgoResetFlags.Overlay);
            Zones.RemoveCardFromCurrentLocation(mat);

            mat.PreviousController = oldController;
            mat.PreviousLocation = oldLocation;
            mat.PreviousSequence = oldSequence;
            mat.PreviousPosition = oldPosition;
            mat.PreviousInPendulumZone = oldInPZone;
            mat.IsInPendulumZone = false;
            mat.Destination = CardLocation.Overlay;
            mat.Reason = EgoReason.Xyz | EgoReason.Material;
            mat.Controller = xyzMonster.Controller;
            mat.Location = CardLocation.Overlay;
            mat.Position = CardPosition.FaceUp;
            mat.OverlayTarget = xyzMonster;
            mat.Sequence = xyzMonster.XyzMaterials.Count;
            xyzMonster.XyzMaterials.Add(mat);

            EmitEvent(new EgoCardMovedEvent(mat, prevInfoLoc, mat.GetInfoLocation(), mat.Reason));

            if (oldLocation == CardLocation.Grave)
                EventBus.Raise(EgoEffectCode.EventLeaveGrave, oldController, mat, mat.Reason);
            else if (oldLocation is CardLocation.Deck or CardLocation.Extra)
                EventBus.Raise(EgoEffectCode.EventLeaveDeck, oldController, mat, mat.Reason);
        }

        if (detachedEquips.Count > 0 && (Flags & EgoDuelFlags.EquipNotSentIfMissingTarget) == 0)
        {
            for (int i = 0; i < detachedEquips.Count; i++)
            {
                if (detachedEquips[i].IsOnField)
                    Destroy(detachedEquips[i], EgoReason.Rule | EgoReason.LostTarget);
            }
        }
    }

    public void ShuffleDeck(int player)
    {
        EgoPlayerField field = GetPlayerField(player);
        if (!Ruleset.IsPseudoShuffle)
        {
            Rng.Shuffle(field.MainDeck);
            field.ReindexList(CardLocation.Deck);
        }
        EmitEvent(new EgoDeckShuffledEvent(player));
    }

    public void ShuffleHand(int player)
    {
        EgoPlayerField field = GetPlayerField(player);
        if (!Ruleset.IsPseudoShuffle)
        {
            Rng.Shuffle(field.Hand);
            field.ReindexList(CardLocation.Hand);
        }
        EmitEvent(new EgoHandShuffledEvent(player, [.. field.Hand]));
    }

    public void ShuffleExtra(int player)
    {
        EgoPlayerField field = GetPlayerField(player);
        if (!Ruleset.IsPseudoShuffle)
        {
            Rng.Shuffle(field.Extra);
            field.ReindexList(CardLocation.Extra);
        }
        EmitEvent(new EgoExtraShuffledEvent(player, [.. field.Extra]));
    }

    public void Hint(byte hintType, int player, uint data) =>
        EmitEvent(new EgoHintEvent(hintType, player, data));

    public void ConfirmCards(int player, IReadOnlyList<EgoCard> cards, bool skipPanel = false)
    {
        if (cards.Count > 0)
            EmitEvent(new EgoConfirmCardsEvent(player, cards, skipPanel));
    }

    public byte[] TossCoin(int player, int count)
    {
        int n = Math.Clamp(count, 1, 256);
        byte[] results = new byte[n];
        for (int i = 0; i < n; i++)
            results[i] = (byte)Rng.NextRange(0, 1);
        _lastCoinResults = results;
        EmitEvent(new EgoTossCoinEvent(player, results, IsDice: false));
        return results;
    }

    public byte[] TossDice(int player, int count)
    {
        int n = Math.Clamp(count, 1, 5);
        byte[] results = new byte[n];
        Array.Clear(_lastDiceResults);
        for (int i = 0; i < n; i++)
        {
            results[i] = (byte)Rng.NextRange(1, 6);
            _lastDiceResults[i] = results[i];
        }
        EmitEvent(new EgoTossCoinEvent(player, results, IsDice: true));
        return results;
    }

    public ReadOnlySpan<byte> GetLastCoinResults() => _lastCoinResults;
    public ReadOnlySpan<byte> GetLastDiceResults() => _lastDiceResults;

    public void SetCoinResults(ReadOnlySpan<int> values)
    {
        byte[] updated = new byte[Math.Clamp(values.Length, 0, 256)];
        for (int i = 0; i < updated.Length; i++)
            updated[i] = values[i] == 1 ? (byte)1 : (byte)0;
        _lastCoinResults = updated;
    }

    public void SetDiceResults(ReadOnlySpan<int> values)
    {
        Array.Clear(_lastDiceResults);
        int n = Math.Min(values.Length, _lastDiceResults.Length);
        for (int i = 0; i < n; i++)
            _lastDiceResults[i] = (byte)(values[i] is >= 1 and <= 255 ? values[i] : 1);
    }

    public void DisableSelfDestroyCheck(bool disable = true) => _selfDestroyDisabled = disable;
    public void RevealSelectDeckSequence(bool reveal = true) => _revealSelectDeckSequence = reveal;
    public bool IsRevealSelectDeckSequenceEnabled => _revealSelectDeckSequence;

    public int SendToExtraP(EgoCard card, int? targetPlayer, EgoReason reason)
    {
        if (card is null)
            return 0;
        int destPlayer = targetPlayer is >= 0 and <= 1 ? targetPlayer.Value : card.Owner;
        bool wasOnField = card.IsOnField;
        Zones.MoveCard(card, destPlayer, CardLocation.Extra, Players[destPlayer].Extra.Count, CardPosition.FaceUp, reason);
        LastOperatedGroup = new EgoGroup([card]);
        if (wasOnField)
            EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
        EventBus.Raise(EgoEffectCode.EventToDeck, destPlayer, card, reason);
        return 1;
    }

    public bool MSet(int player, EgoCard card, bool ignoreCount = true, EgoEffect? e = null, int minTribute = 0, uint zone = 0x1F)
    {
        _ = (e, minTribute, zone);
        if (card is null || (uint)player > 1U)
            return false;
        int slot = Zones.FindFirstFreeMonsterZone(player);
        if (slot < 0)
            return false;
        CardLocation srcLoc = card.Location;
        Zones.MoveCard(card, player, CardLocation.MonsterZone, slot, CardPosition.FaceDownDefence, EgoReason.Summon);
        if (!ignoreCount)
            Players[player].NormalSummonsUsedThisTurn++;
        card.TurnId = TurnCount;
        card.SummonLocation = srcLoc;
        card.SummonPlayer = player;
        card.Status |= EgoCardStatus.SummonTurn | EgoCardStatus.CannotChangeForm;
        MarkPhaseActivity();
        EmitEvent(new EgoCardSetEvent(card));
        EventBus.Raise(EgoEffectCode.EventMSet, player, card, EgoReason.Summon);
        return true;
    }

    public bool SpecialSummonRule(int player, EgoCard card, EgoSummonType sumType = EgoSummonType.Special)
    {
        if (card is null || (uint)player > 1U)
            return false;
        return SpecialSummon(card, player, CardPosition.FaceUpAttack, sumType == EgoSummonType.None ? EgoSummonType.Special : sumType, player);
    }

    public void ActivateEffectNow(EgoEffect effect)
    {
        if (effect is null || !effect.IsActive)
            return;
        int tp = effect.IsFieldGlobal ? effect.FieldPlayer : effect.Handler.Controller;
        Chains.BeginActivateEffect(effect, tp, EgoChainContinuation.IdleMainPhase, fallbackPrompt: null);
    }

    public bool SwapControl(EgoGroup g1, EgoGroup g2, EgoResetFlags resetPhase = 0, int resetCount = 0)
    {
        _ = (resetPhase, resetCount);
        if (g1 is null || g2 is null || g1.Count == 0 || g2.Count == 0)
            return false;
        List<EgoCard> list1 = [.. g1];
        List<EgoCard> list2 = [.. g2];
        int p1 = list1[0].Controller;
        int p2 = list2[0].Controller;
        if (p1 == p2 || (uint)p1 > 1U || (uint)p2 > 1U)
            return false;

        foreach (EgoCard c in list1)
            Zones.RemoveCardFromCurrentLocation(c);
        foreach (EgoCard c in list2)
            Zones.RemoveCardFromCurrentLocation(c);

        List<EgoCard> moved = [];
        foreach (EgoCard c in list1)
        {
            int slot = Zones.FindFirstFreeMonsterZone(p2);
            if (slot >= 0)
            {
                Zones.PlaceCardInternal(c, p2, CardLocation.MonsterZone, slot, c.Position);
                moved.Add(c);
            }
        }
        foreach (EgoCard c in list2)
        {
            int slot = Zones.FindFirstFreeMonsterZone(p1);
            if (slot >= 0)
            {
                Zones.PlaceCardInternal(c, p1, CardLocation.MonsterZone, slot, c.Position);
                moved.Add(c);
            }
        }
        LastOperatedGroup = new EgoGroup(moved);
        foreach (EgoCard c in moved)
            EventBus.Raise(EgoEffectCode.EventControlChanged, c.Controller, c, EgoReason.Effect);
        return moved.Count > 0;
    }

    public void ShuffleSetCard(EgoGroup group)
    {
        if (group is null || group.Count <= 1)
            return;
        List<EgoCard> cards = [.. group];
        int controller = cards[0].Controller;
        CardLocation loc = cards[0].Location;
        if ((uint)controller > 1U || (loc != CardLocation.MonsterZone && loc != CardLocation.SpellZone))
            return;
        if (cards.Any(c => c.Controller != controller || c.Location != loc || !c.IsFaceDown || c.Sequence > 4))
            return;

        int[] slots = [.. cards.Select(static c => c.Sequence)];
        Rng.Shuffle(cards);
        EgoPlayerField pf = Players[controller];
        EgoCard?[] zones = loc == CardLocation.MonsterZone ? pf.MonsterZones : pf.SpellZones;
        for (int i = 0; i < slots.Length; i++)
        {
            zones[slots[i]] = cards[i];
            cards[i].Sequence = slots[i];
        }
    }

    public void SwapDeckAndGrave(int player)
    {
        if ((uint)player > 1U)
            return;
        EgoPlayerField pf = Players[player];
        List<EgoCard> oldDeck = [.. pf.MainDeck];
        List<EgoCard> oldGrave = [.. pf.Grave];
        pf.MainDeck.Clear();
        pf.Grave.Clear();

        foreach (EgoCard c in oldGrave)
        {
            c.PreviousLocation = CardLocation.Grave;
            c.Location = CardLocation.Deck;
            c.Position = CardPosition.FaceDownDefence;
            c.Sequence = pf.MainDeck.Count;
            pf.MainDeck.Add(c);
        }
        foreach (EgoCard c in oldDeck)
        {
            c.PreviousLocation = CardLocation.Deck;
            c.Location = CardLocation.Grave;
            c.Position = CardPosition.FaceUp;
            c.Sequence = pf.Grave.Count;
            pf.Grave.Add(c);
        }
        ShuffleDeck(player);
    }

    public EgoGroup GetExtraTopGroup(int player, int count)
    {
        EgoGroup res = new();
        if ((uint)player > 1U || count <= 0)
            return res;
        EgoPlayerField pf = Players[player];
        List<EgoCard> faceDownExtra = [.. pf.Extra.Where(static c => c.IsFaceDown)];
        for (int i = faceDownExtra.Count - 1; i >= 0 && res.Count < count; i--)
            res.AddCard(faceDownExtra[i]);
        return res;
    }

    public void ConfirmExtratop(int player, int count)
    {
        EgoGroup top = GetExtraTopGroup(player, count);
        if (top.Count > 0)
            ConfirmCards(player, [.. top]);
    }

    public (uint Code, int Player) GetEnvironment()
    {
        for (int p = 0; p < 2; p++)
        {
            EgoCard? fz = Players[p].SpellZones[Ruleset.FieldSpellSlot];
            if (fz is { IsFaceUp: true } && (fz.Status & EgoCardStatus.Disabled) == 0)
                return (fz.GetCode(), fz.Controller);
        }
        for (int p = 0; p < 2; p++)
        {
            foreach (EgoCard c in Players[p].EnumerateMonsters().Concat(Players[p].EnumerateSpells()))
            {
                if (!c.IsFaceUp || (c.Status & EgoCardStatus.Disabled) != 0)
                    continue;
                for (int i = 0; i < c.Effects.Count; i++)
                {
                    EgoEffect eff = c.Effects[i];
                    if (eff.IsActive && eff.Code == EgoEffectCode.ChangeEnvironment && eff.IsInRange(c))
                        return (unchecked((uint)eff.EvaluateIntValue(c)), c.Controller);
                }
            }
        }
        for (int i = _fieldEffects.Count - 1; i >= 0; i--)
        {
            EgoEffect eff = _fieldEffects[i];
            if (eff.IsActive && eff.Code == EgoEffectCode.ChangeEnvironment)
                return (unchecked((uint)eff.EvaluateIntValue(eff.Handler)), eff.FieldPlayer);
        }
        return (0U, 2);
    }

    public EgoGroup GetDeckbottomGroup(int player, int count)
    {
        EgoGroup res = new();
        if ((uint)player > 1U || count <= 0)
            return res;
        List<EgoCard> main = Players[player].MainDeck;
        int n = Math.Min(count, main.Count);
        for (int i = 0; i < n; i++)
            res.AddCard(main[i]);
        return res;
    }

    public void RemoveCardsFromDuel(IEnumerable<EgoCard> cards)
    {
        foreach (EgoCard c in cards.ToList())
        {
            Zones.RemoveCardFromCurrentLocation(c);
            c.Location = 0;
            c.Sequence = 0;
        }
    }

    public bool IsEnvironment(uint code, int player = 2, CardLocation loc = CardLocation.Onfield)
    {
        for (int p = 0; p < 2; p++)
        {
            if (player is 0 or 1 && p != player)
                continue;
            EgoPlayerField pf = Players[p];
            if ((loc & (CardLocation.FieldZone | CardLocation.SpellZone)) != 0)
            {
                EgoCard? fz = pf.SpellZones[Ruleset.FieldSpellSlot];
                if (fz is { IsFaceUp: true } && fz.IsCode(code))
                    return true;
            }
            foreach (EgoCard c in GetMatchingGroup(p, loc, 0))
            {
                if (!c.IsFaceUp && (c.Location is CardLocation.MonsterZone or CardLocation.SpellZone))
                    continue;
                if (c.IsCode(code))
                    return true;
                foreach (EgoEffect eff in c.EnumerateAppliedEffects(exactCode: EgoEffectCode.ChangeEnvironment))
                {
                    if (unchecked((uint)eff.EvaluateIntValue(c)) == code)
                        return true;
                }
            }
        }
        return false;
    }

    public EgoGroup GetOverlayGroup(int player, CardLocation selfLoc, CardLocation oppLoc)
    {
        EgoGroup res = new();
        foreach (EgoCard c in GetMatchingGroup(player, selfLoc, oppLoc))
        {
            for (int i = 0; i < c.XyzMaterials.Count; i++)
                res.AddCard(c.XyzMaterials[i]);
        }
        return res;
    }

    public int RemoveOverlayCards(int player, CardLocation selfLoc, CardLocation oppLoc, int min, int max, EgoReason reason)
    {
        EgoGroup mats = GetOverlayGroup(player, selfLoc, oppLoc);
        if (mats.Count < Math.Max(1, min))
            return 0;
        int take = Math.Clamp(min, 0, Math.Min(mats.Count, Math.Max(min, max)));
        int removed = 0;
        for (int i = 0; i < take; i++)
            removed += SendToGrave(mats[i], reason);
        return removed;
    }

    public EgoGroup GetTributeGroup(EgoCard target)
    {
        if (target is null || (uint)target.Controller > 1U)
            return new EgoGroup();
        return GetMatchingGroup(target.Controller, CardLocation.MonsterZone, 0,
            static m => !m.HasActiveEffect(EgoEffectCode.UnreleasableSum) && !m.HasActiveEffect(EgoEffectCode.CannotRelease));
    }

    public bool CheckTribute(EgoCard target, int min, int max, EgoGroup? mg = null, int toPlayer = -1, uint zone = 0x1F)
    {
        _ = (toPlayer, zone);
        if (target is null)
            return false;
        int needed = Math.Max(0, min);
        if (needed == 0)
            return true;
        EgoGroup pool = mg ?? GetTributeGroup(target);
        int power = 0;
        foreach (EgoCard m in pool)
        {
            if (m.HasActiveEffect(EgoEffectCode.UnreleasableSum) || m.HasActiveEffect(EgoEffectCode.CannotRelease))
                continue;
            power += m.HasActiveEffect(EgoEffectCode.TripleTribute) ? 3 : (m.HasActiveEffect(EgoEffectCode.DoubleTribute) ? 2 : 1);
            if (power >= needed)
                return true;
        }
        return false;
    }

    public void IncreaseSummonedCount(EgoCard? card = null)
    {
        int p = Chains.ActiveContextLink?.TriggerPlayer ?? TurnPlayer;
        if ((uint)p <= 1U)
            Players[p].NormalSummonsUsedThisTurn++;
        _ = card;
    }

    public bool CheckSummonedCount(EgoCard? card = null)
    {
        int p = Chains.ActiveContextLink?.TriggerPlayer ?? TurnPlayer;
        if ((uint)p > 1U)
            return false;
        if (card is not null && card.HasActiveEffect(EgoEffectCode.ExtraSummonCount))
            return true;
        int limit = Ruleset.AllowsUnlimitedNormalSummons ? int.MaxValue : 1;
        foreach (EgoEffect eff in EnumeratePlayerEffects(p, EgoEffectCode.SetSummonCountLimit))
            limit = Math.Max(limit, eff.EvaluateIntValue(card));
        return Players[p].NormalSummonsUsedThisTurn < limit;
    }

    private uint GetDisabledPlayerZoneMask(int player)
    {
        uint disabled = 0U;
        for (int i = 0; i < _fieldEffects.Count; i++)
        {
            EgoEffect eff = _fieldEffects[i];
            if (!eff.IsActive || eff.Code != EgoEffectCode.DisableField)
                continue;
            uint raw = unchecked((uint)eff.EvaluateIntValue(eff.Handler));
            disabled |= eff.FieldPlayer == player ? (raw & 0xFFFFU) : (raw >> 16);
        }
        for (int p = 0; p < 2; p++)
        {
            foreach (EgoCard src in Players[p].EnumerateMonsters().Concat(Players[p].EnumerateSpells()))
            {
                if (!src.IsFaceUp || (src.Status & EgoCardStatus.Disabled) != 0)
                    continue;
                for (int j = 0; j < src.Effects.Count; j++)
                {
                    EgoEffect eff = src.Effects[j];
                    if (!eff.IsActive || eff.Code != EgoEffectCode.DisableField || !eff.IsInRange(src))
                        continue;
                    uint raw = unchecked((uint)eff.EvaluateIntValue(src));
                    disabled |= src.Controller == player ? (raw & 0xFFFFU) : (raw >> 16);
                }
            }
        }
        return disabled;
    }

    private static HashSet<EgoCard>? BuildIgnoredSet(object? ignored) => ignored switch
    {
        EgoCard c => new HashSet<EgoCard>(ReferenceEqualityComparer.Instance) { c },
        EgoGroup g => new HashSet<EgoCard>(g, ReferenceEqualityComparer.Instance),
        _ => null
    };

    /// <summary>
    /// 严格对齐 C++ <c>field::get_useable_count(..., LOCATION_SZONE, ..., &amp;list)</c>：
    /// 第 2 返回值为不可用/已占用/被封锁的魔陷区位掩码（低 5 位 0..4，全空时为 0）。
    /// </summary>
    public (int Count, uint UnusableZoneMask) GetSZoneCount(int player, object? ignored = null, int usePlayer = -1, uint reason = 1U, uint zone = 0xFFU)
    {
        _ = (usePlayer, reason);
        if ((uint)player > 1U)
            return (0, 0x1FU);
        HashSet<EgoCard>? skip = BuildIgnoredSet(ignored);
        EgoPlayerField pf = Players[player];
        uint disabled = (GetDisabledPlayerZoneMask(player) >> 8) & 0x1FU;
        uint unusable = disabled | (~zone & 0x1FU);
        ReadOnlySpan<int> mainSlots = Ruleset.MainSpellSlots.AsSpan();
        for (int i = 0; i < 5; i++)
        {
            if (mainSlots.IndexOf(i) < 0)
            {
                unusable |= 1U << i;
                continue;
            }
            EgoCard? occ = pf.SpellZones[i];
            if (occ is not null && (skip is null || !skip.Contains(occ)))
                unusable |= 1U << i;
        }
        unusable &= 0x1FU;
        int count = 5 - System.Numerics.BitOperations.PopCount(unusable);
        return (count, unusable);
    }

    /// <summary>
    /// 严格对齐 C++ <c>field::get_useable_count(..., LOCATION_MZONE, ..., &amp;list)</c>：
    /// 第 2 返回值为不可用主怪兽区位掩码，且恒置位 5 与 6（<c>| 0x60</c>）。
    /// </summary>
    public (int Count, uint UnusableZoneMask) GetMZoneCountWithMask(int player, object? ignored = null, int usePlayer = -1, uint reason = 1U, uint zone = 0xFFU)
    {
        _ = (usePlayer, reason);
        if ((uint)player > 1U)
            return (0, 0x7FU);
        HashSet<EgoCard>? skip = BuildIgnoredSet(ignored);
        EgoPlayerField pf = Players[player];
        uint disabled = GetDisabledPlayerZoneMask(player) & 0x1FU;
        uint unusable = disabled | (~zone & 0x1FU);
        ReadOnlySpan<int> mainSlots = Ruleset.MainMonsterSlots.AsSpan();
        for (int i = 0; i < 5; i++)
        {
            if (mainSlots.IndexOf(i) < 0)
            {
                unusable |= 1U << i;
                continue;
            }
            EgoCard? occ = pf.MonsterZones[i];
            if (occ is not null && (skip is null || !skip.Contains(occ)))
                unusable |= 1U << i;
        }
        unusable &= 0x1FU;
        int count = 5 - System.Numerics.BitOperations.PopCount(unusable);
        return (count, unusable | 0x60U);
    }

    public (int Count, uint UnusableZoneMask) GetLocationCountWithMask(int player, CardLocation location, int usePlayer = -1, uint reason = 1U, uint zone = 0xFFU)
    {
        if ((uint)player > 1U)
            return (0, 0x7FU);
        return location switch
        {
            CardLocation.MonsterZone => GetMZoneCountWithMask(player, null, usePlayer, reason, zone),
            CardLocation.SpellZone => GetSZoneCount(player, null, usePlayer, reason, zone),
            CardLocation.FieldZone => Players[player].SpellZones[Ruleset.FieldSpellSlot] is null ? (1, 0U) : (0, 1U),
            _ => (0, 0U)
        };
    }

    /// <summary>
    /// 严格对齐 C++ <c>field::get_useable_count_fromex</c>（同时支持第 4 参传 <see cref="EgoCard"/> 或怪兽类型位掩码 <see cref="uint"/>）。
    /// </summary>
    public (int Count, uint UnusableZoneMask) GetLocationCountFromExWithMask(
        int player,
        int sumPlayer = -1,
        object? ignored = null,
        object? summonerCardOrType = null,
        uint zone = 0xFFU)
    {
        if ((uint)player > 1U)
            return (0, 0x7FU);
        if ((Flags & EgoDuelFlags.EmZone) == 0)
            return GetMZoneCountWithMask(player, ignored, sumPlayer, 1U, zone);

        HashSet<EgoCard>? skip = BuildIgnoredSet(ignored);
        EgoPlayerField self = Players[player];
        EgoPlayerField opp = Players[1 - player];
        bool fsxToMmz = (Flags & EgoDuelFlags.FsxMmZone) != 0;

        bool IsFree(EgoPlayerField f, int slot) =>
            f.MonsterZones[slot] is null || (skip is not null && skip.Contains(f.MonsterZones[slot]!));

        bool requiresEmzOrLink = summonerCardOrType switch
        {
            EgoCard sc => !fsxToMmz || sc.IsType(CardType.Link) || (sc.IsType(CardType.Pendulum) && sc.IsFaceUp),
            uint typeFlags => !fsxToMmz || (typeFlags & (uint)CardType.Link) != 0 || (typeFlags & (uint)CardType.Pendulum) != 0,
            _ => !fsxToMmz
        };

        uint disabled = GetDisabledPlayerZoneMask(player) & 0x7FU;
        uint flag = disabled | (~zone & 0x7FU);
        uint linkedMask = requiresEmzOrLink ? Zones.GetAllLinkedMainMonsterZoneMask(player, skip) : 0x1FU;
        ReadOnlySpan<int> mainSlots = Ruleset.MainMonsterSlots.AsSpan();
        for (int i = 0; i < 5; i++)
        {
            if (mainSlots.IndexOf(i) < 0 || !IsFree(self, i) || (linkedMask & (1U << i)) == 0)
                flag |= 1U << i;
        }

        bool selfOwns5 = !IsFree(self, 5);
        bool selfOwns6 = !IsFree(self, 6);
        if (selfOwns5 || selfOwns6)
        {
            flag |= (1U << 5) | (1U << 6);
        }
        else
        {
            if (!(IsFree(self, 5) && IsFree(opp, 6)))
                flag |= 1U << 5;
            if (!(IsFree(self, 6) && IsFree(opp, 5)))
                flag |= 1U << 6;
        }

        flag &= 0x7FU;
        int count = 5 - System.Numerics.BitOperations.PopCount(flag & 0x1FU);
        if ((~flag & 0x60U) != 0)
            count++;
        return (count, flag);
    }

    public uint CopyCardEffects(EgoCard dst, uint sourceCode, EgoResetFlags reset, int resetCount = 1, bool replaceExisting = false)
    {
        if (dst is null || sourceCode == 0)
            return 0U;
        uint copyId = _nextCopyId++;
        if (replaceExisting)
        {
            for (int i = dst.Effects.Count - 1; i >= 0; i--)
            {
                if (!dst.Effects[i].IsHasProperty(EgoEffectFlag.Uncopyable))
                {
                    dst.Effects[i].IsActive = false;
                    dst.Effects.RemoveAt(i);
                }
            }
            dst.Status |= EgoCardStatus.EffectReplaced;
        }

        // 创建临时卡片以加载源卡密脚本并克隆其可复制效果
        EgoCardData data = _cardReader(sourceCode) ?? EgoCardData.CreateFallback(sourceCode);
        EgoCard temp = new(0, data, dst.Owner, EgoCardKey.FromLegacyCode(sourceCode), duel: this)
        {
            Controller = dst.Controller,
            Location = dst.Location,
            Position = dst.Position
        };
        InitializeCardScript(temp);

        int count = Math.Max(1, resetCount);
        for (int i = 0; i < temp.Effects.Count; i++)
        {
            EgoEffect srcEff = temp.Effects[i];
            if (srcEff.IsHasProperty(EgoEffectFlag.Uncopyable))
                continue;
            EgoEffect cloned = srcEff.Clone(_nextEffectId++);
            cloned.Owner = dst;
            cloned.Handler = dst;
            cloned.CopyId = copyId;
            cloned.Property = (cloned.Property & ~EgoEffectFlag.Initial) | EgoEffectFlag.Copy;
            cloned.Reset = reset;
            cloned.ResetCount = count;
            dst.RegisterEffect(cloned);
        }
        return copyId;
    }

    public void MajesticCopy(EgoCard dst, EgoCard src)
    {
        if (dst is null || src is null)
            return;
        for (int i = 0; i < src.Effects.Count; i++)
        {
            EgoEffect srcEff = src.Effects[i];
            if (!srcEff.IsActivatableType || (srcEff.Type & (EgoEffectType.Activate | EgoEffectType.XMaterial)) != 0)
                continue;
            EgoEffect cloned = srcEff.Clone(_nextEffectId++);
            cloned.Owner = dst;
            cloned.Handler = dst;
            cloned.Property &= ~EgoEffectFlag.Initial;
            cloned.Reset = EgoResetFlags.Event | EgoResetFlags.Standard | EgoResetFlags.PhaseEnd | EgoResetFlags.SelfTurn | EgoResetFlags.OppoTurn;
            cloned.ResetCount = 1;
            if ((cloned.Type & EgoEffectType.TriggerForced) != 0)
            {
                cloned.Type = (cloned.Type & ~EgoEffectType.TriggerForced) | EgoEffectType.TriggerOptional;
                cloned.Property |= EgoEffectFlag.Delay;
            }
            if ((cloned.Type & EgoEffectType.QuickForced) != 0)
                cloned.Type = (cloned.Type & ~EgoEffectType.QuickForced) | EgoEffectType.QuickOptional;
            dst.RegisterEffect(cloned);
        }
    }

    public void ReloadFieldBegin(ulong rawFlags, int rule = 0, bool build = false)
    {
        if (!Options.AllowDebugApi)
            throw new InvalidOperationException("Debug.ReloadFieldBegin is disabled unless EgoDuelOptions.AllowDebugApi is enabled.");

        EgoDuelFlags finalFlags;
        int finalRule;
        if (rawFlags > uint.MaxValue || (rawFlags & (ulong)(EgoDuelFlags.PZone | EgoDuelFlags.EmZone | EgoDuelFlags.ThreeColumnsField)) != 0)
        {
            // EDOPro 64 位 DUEL_* 标志路径
            finalFlags = (EgoDuelFlags)rawFlags;
            int effectiveRule = rule > 0 ? rule : 3;
            if (!build)
            {
                finalFlags |= effectiveRule switch
                {
                    1 => EgoDuelFlags.ModeMr1,
                    2 => EgoDuelFlags.ModeMr2,
                    3 => EgoDuelFlags.ModeMr3,
                    4 => EgoDuelFlags.ModeMr4,
                    5 => EgoDuelFlags.ModeMr5,
                    _ => EgoDuelFlags.None
                };
            }
            finalRule = rule > 0 ? rule : ((finalFlags & EgoDuelFlags.FsxMmZone) != 0 ? 5 : ((finalFlags & EgoDuelFlags.EmZone) != 0 ? 4 : 3));
        }
        else
        {
            // YGOPro 经典 32 位 options 路径
            (EgoDuelFlags converted, int parsedRule) = EgoDuelOptions.ConvertClassicOptions(unchecked((uint)rawFlags));
            finalRule = rule > 0 ? rule : parsedRule;
            finalFlags = Ruleset.Flags | converted;
        }

        Ruleset = EgoDuelRuleset.From(finalFlags, finalRule);
        _allCards.Clear();
        _fieldEffects.Clear();
        _assumedCards.Clear();
        Chains.Clear();
        Battle.ClearPendingAttack();
        for (int p = 0; p < 2; p++)
        {
            EgoPlayerField pf = Players[p];
            pf.MainDeck.Clear();
            pf.Hand.Clear();
            pf.Grave.Clear();
            pf.Removed.Clear();
            pf.Extra.Clear();
            Array.Clear(pf.MonsterZones);
            Array.Clear(pf.SpellZones);
            pf.EffectUsageThisTurn.Clear();
            pf.EffectUsageThisDuel.Clear();
            pf.EffectUsageThisChain.Clear();
            pf.PlayerFlagEffects.Clear();
            pf.NormalSummonsUsedThisTurn = 0;
            pf.SpecialSummonsUsedThisTurn = 0;
            pf.FlipSummonsUsedThisTurn = 0;
            pf.AttacksDeclaredThisTurn = 0;
            pf.BattlePhasesEnteredThisTurn = 0;
            pf.ChainsActivatedThisTurn = 0;
            pf.BattledCountThisTurn = 0;
        }
    }

    public void ReloadFieldEnd()
    {
        if (!Options.AllowDebugApi)
            throw new InvalidOperationException("Debug.ReloadFieldEnd is disabled unless EgoDuelOptions.AllowDebugApi is enabled.");
        byte[] buf = new byte[512];
        int len = QueryFieldInfo(buf);
        if (len > 1)
            Messages.WriteMessage(GameMessage.ReloadField, w => w.WriteBytes(buf.AsSpan(1, len - 1)));
    }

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
        Interactions.CancelAll();
        EmitEvent(new EgoDuelEndedEvent(winnerPlayer, reason));
    }

    // ==================== 标准 QUERY_* 委托 ====================

    public int QueryFieldCount(int player, CardLocation location) => Zones.QueryFieldCount(player, location);
    public int QueryCard(int player, CardLocation location, int sequence, Span<byte> destination, uint queryFlag) =>
        Zones.QueryCard(player, location, sequence, destination, queryFlag);
    public int QueryFieldCard(int player, CardLocation location, Span<byte> destination, uint queryFlag) =>
        Zones.QueryFieldCard(player, location, destination, queryFlag);
    public int QueryFieldInfo(Span<byte> destination) => Zones.QueryFieldInfo(destination);
    public EgoCard? GetCardAt(int player, CardLocation location, int sequence) => Zones.GetCardAt(player, location, sequence);

    /// <summary>
    /// 以 EDOPro 自描述 TLV 格式查询单张卡片，并按指定视角（全知/持有者/对手观战）执行两级战争迷雾过滤。
    /// </summary>
    public byte[] QueryCardTlv(int player, CardLocation location, int sequence, EgoTlvQueryTag mask = EgoTlvQueryTag.All, EgoQueryViewer viewer = EgoQueryViewer.OmniscientReplay)
    {
        EgoCard? card = Zones.GetCardAt(player, location, sequence);
        if (card is null)
            return [];
        byte[] raw = EgoTlvQueryCodec.WriteCardTlv(card, mask);
        return EgoTlvQueryCodec.SanitizeCardTlv(raw, viewer);
    }

    // ==================== 内部协调供子系统调用 ====================

    internal void EmitEvent(EgoDuelEvent duelEvent)
    {
        _eventLog.Add(duelEvent);
        _wireProjector.Project(duelEvent);
        EventEmitted?.Invoke(duelEvent);
    }

    internal void IssuePrompt(EgoPendingPrompt prompt)
    {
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

    // ==================== 回合、阶段与命令分发 ====================

    private void BeginNewTurn(int player)
    {
        int prevTurnPlayer = TurnPlayer;
        TurnCount++;
        TurnPlayer = player;
        if (TurnCount > 1)
        {
            ResetPhaseEffects(DuelPhase.End, prevTurnPlayer);
            Players[0].ResetTurnCounters(prevTurnPlayer);
            Players[1].ResetTurnCounters(prevTurnPlayer);
            _customActivityCounts.Clear();
            _spSummonedOnceThisTurn.Clear();
        }

        EmitEvent(new EgoTurnStartedEvent(TurnCount, player));

        // 对齐 ocgcore processor.cpp：2v2 / 3v3 Tag Duel 从第 2 回合起（TurnCount > 1）在 MSG_NEW_TURN 之后执行回合交替切手；
        // Relay 模式下不在回合初轮换，改为败北接力切手。
        if (!Ruleset.IsRelayMode &&
            ((Ruleset.Flags & EgoDuelFlags.ClassicTagMode) != 0 || Players[player].ReserveTeammates.Count > 0) &&
            TurnCount > 1 &&
            HasTagPartnerDeck(player))
        {
            PerformTagSwap(player);
        }

        EnterPhase(DuelPhase.Draw);
    }

    private void EnterPhase(DuelPhase phase)
    {
        if (CurrentPhase != phase)
            ResetPhaseEffects(CurrentPhase, TurnPlayer);
        CurrentPhase = phase;
        if (phase == DuelPhase.BattleStart && (uint)TurnPlayer <= 1U)
            Players[TurnPlayer].BattlePhasesEnteredThisTurn++;
        HasPhaseActivity = false;
        EmitEvent(new EgoPhaseChangedEvent(phase));
    }

    private void ResetPhaseEffects(DuelPhase endedPhase, int turnPlayer)
    {
        uint phaseMask = (uint)endedPhase;
        for (int i = _fieldEffects.Count - 1; i >= 0; i--)
        {
            EgoEffect eff = _fieldEffects[i];
            if (!EgoCard.MatchesPhaseReset(eff.Reset, phaseMask, eff.FieldPlayer, turnPlayer))
                continue;
            eff.ResetCount--;
            if (eff.ResetCount <= 0)
            {
                eff.IsActive = false;
                _fieldEffects.RemoveAt(i);
            }
        }

        for (int p = 0; p < 2; p++)
        {
            foreach (EgoCard card in Players[p].EnumerateAllCards())
                card.RemoveResetEffectsOnPhase(endedPhase, turnPlayer);
        }
    }

    private void AdvanceStateMachine()
    {
        while (!IsEnded && _pendingPrompt is null)
        {
            AdjustSelfDestroy();
            if (IsEnded)
                return;

            if (_forceTurnEndAfterRelay)
            {
                _forceTurnEndAfterRelay = false;
                EnterPhase(DuelPhase.End);
            }

            if (EventBus.TryProcessPendingTriggers(CurrentPhase == DuelPhase.BattleStep ? EgoChainContinuation.BattlePhase : EgoChainContinuation.IdleMainPhase))
                return;

            switch (CurrentPhase)
            {
                case DuelPhase.Draw:
                    NotifyRelicEvent(EgoEffectCode.EventPreDraw, TurnPlayer, null, EgoReason.Rule);
                    int drawCount = Ruleset.GetTurnDrawCount(TurnCount, Players[TurnPlayer]);
                    if (drawCount > 0)
                        Draw(TurnPlayer, drawCount, EgoReason.Rule);
                    if (!IsEnded)
                        EnterPhase(Ruleset.GetPhaseAfterDraw());
                    break;

                case DuelPhase.Standby:
                    EnterPhase(DuelPhase.Main1);
                    break;

                case DuelPhase.Main1:
                case DuelPhase.Main2:
                    PromptIdleCommands();
                    return;

                case DuelPhase.BattleStart:
                    EnterPhase(DuelPhase.BattleStep);
                    break;

                case DuelPhase.BattleStep:
                    PromptBattleCommands();
                    return;

                case DuelPhase.Battle:
                    EnterPhase(Ruleset.GetPhaseAfterBattleEnd());
                    break;

                case DuelPhase.End:
                    NotifyRelicEvent(EgoEffectCode.EventTurnEnd, TurnPlayer, null, EgoReason.Rule);
                    EnforceHandLimit(TurnPlayer);
                    if (!IsEnded)
                        BeginNewTurn(1 - TurnPlayer);
                    break;

                default:
                    EnterPhase(DuelPhase.End);
                    break;
            }
        }
    }

    private void PromptIdleCommands()
    {
        EgoPlayerField self = Players[TurnPlayer];
        bool canNormalSummonMore = Ruleset.AllowsUnlimitedNormalSummons || self.NormalSummonsUsedThisTurn == 0;
        int freeMonsterZone = Zones.FindFirstFreeMonsterZone(TurnPlayer);
        int monsterCount = self.GetMainMonsterCount();

        List<EgoCard> summonable = [];
        List<EgoCard> spSummonable = [];
        List<EgoCard> reposable = [];
        List<EgoCard> mSetable = [];
        List<EgoCard> sSetable = [];
        List<EgoEffect> activatable = [];

        foreach (EgoCard card in self.Hand)
        {
            if (card.IsMonster)
            {
                if (canNormalSummonMore && Ruleset.CanNormalSummonOrSet(card, freeMonsterZone, monsterCount))
                {
                    summonable.Add(card);
                    mSetable.Add(card);
                }
            }
            else if (card.IsSpell || card.IsTrap)
            {
                if (Zones.FindFirstFreeSpellZone(TurnPlayer, card.IsType(CardType.Field)) >= 0)
                    sSetable.Add(card);
            }
        }

        // 扫描可通过规则特召（EFFECT_SPSUMMON_PROC）上场的怪兽（手牌/墓地/除外/额外）
        // 注意：绝不能仅以 freeMonsterZone >= 0 短路（满 5 格主怪兽区时仍可进空置 EMZ，或通过接触融合/超量叠放/同调/连接/解放素材腾出格子）
        foreach (EgoCard candidate in self.Hand.Concat(self.Grave).Concat(self.Removed).Concat(self.Extra))
        {
            if (!candidate.IsMonster)
                continue;
            if (FindUsableSpSummonProc(TurnPlayer, candidate) is not null)
                spSummonable.Add(candidate);
        }

        foreach (EgoCard monster in self.EnumerateMonsters())
        {
            bool allowedThisTurn = monster.TurnId < TurnCount ||
                                   (Ruleset.CanRepositionIfNonSummonPlayer && monster.SummonPlayer != TurnPlayer);
            bool blockedByFormStatus = monster.IsStatus(EgoCardStatus.CannotChangeForm) &&
                                       !(Ruleset.CanRepositionIfNonSummonPlayer && monster.SummonPlayer != TurnPlayer);
            if (allowedThisTurn &&
                !monster.PositionChangedThisTurn &&
                !monster.AnnouncedAttackThisTurn &&
                !blockedByFormStatus &&
                !monster.IsType(CardType.Link) &&
                !monster.HasActiveEffect(EgoEffectCode.CannotChangePosition))
            {
                reposable.Add(monster);
            }
        }

        Chains.CollectActivatableEffects(TurnPlayer, quickOnly: false, activatable);
        List<EgoSkillInstance> activatableSkills = CollectActivatableSkills(TurnPlayer);

        bool canEnterBattle = Ruleset.CanEnterBattlePhase(TurnCount, CurrentPhase) ||
                              (CurrentPhase == DuelPhase.Main1 && IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.BpFirstTurn));

        EgoIdlePrompt prompt = new(
            TurnPlayer,
            summonable,
            spSummonable,
            reposable,
            mSetable,
            sSetable,
            activatable,
            CanEnterBattle: canEnterBattle,
            CanEnterEnd: true,
            ActivatableSkills: activatableSkills);

        IssuePrompt(prompt);
    }

    private EgoEffect? FindUsableSpSummonProc(int player, EgoCard card)
    {
        if (IsPlayerAffectedByEffect(player, EgoEffectCode.CannotSpecialSummon) ||
            card.HasActiveEffect(EgoEffectCode.CannotSpecialSummon) ||
            HasUsedSpSummonOnce(player, card.SpSummonOnceCode))
            return null;

        for (int i = 0; i < card.Effects.Count; i++)
        {
            EgoEffect eff = card.Effects[i];
            if (!eff.IsActive || eff.Code != EgoEffectCode.SpSummonProc)
                continue;
            if (!eff.IsInRange(card.Location))
                continue;
            if (!Chains.CanUseEffectCountLimit(player, eff))
                continue;
            if (eff.Condition is not null)
            {
                EgoEffectContext ctx = new()
                {
                    Duel = this,
                    Effect = eff,
                    Handler = card,
                    TriggerPlayer = player
                };
                if (!eff.Condition(ctx))
                    continue;
            }
            else
            {
                int availZones = card.Location == CardLocation.Extra
                    ? Zones.CountFreeExtraDeckZones(player, card)
                    : Zones.CountFreeMonsterZones(player);
                if (availZones <= 0)
                    continue;
            }
            return eff;
        }
        return null;
    }

    private void ExecuteSpecialSummonProc(EgoCard card, EgoPendingPrompt fallback)
    {
        EgoEffect? proc = FindUsableSpSummonProc(TurnPlayer, card);
        if (proc is null)
        {
            SpecialSummon(card, TurnPlayer, CardPosition.FaceUpAttack);
            return;
        }

        EgoEffectContext ctx = new()
        {
            Duel = this,
            Effect = proc,
            Handler = card,
            TriggerPlayer = TurnPlayer
        };

        EgoSummonType ResolveProcSummonType()
        {
            EgoSummonType st = (EgoSummonType)proc.EvaluateIntValue(card);
            return st == EgoSummonType.None ? EgoSummonType.Special : (st | EgoSummonType.Special);
        }

        if (proc.AsyncTarget is not null || proc.AsyncOperation is not null || ShouldPromptZoneSelection)
        {
            bool passed = true;
            EgoPendingPrompt? suspended = Interactions.StartAndPump(
                async ct =>
                {
                    if (proc.AsyncTarget is not null && !await proc.AsyncTarget(ctx, ct))
                    {
                        passed = false;
                        return;
                    }
                    if (proc.Target is not null && !proc.Target(ctx))
                    {
                        passed = false;
                        return;
                    }
                    if (proc.AsyncOperation is not null)
                        await proc.AsyncOperation(ctx, ct);
                    else
                        proc.Operation?.Invoke(ctx);

                    Chains.RecordEffectUsage(TurnPlayer, proc);
                    if (!IsEnded)
                    {
                        if (!await SpecialSummonAsync(card, TurnPlayer, CardPosition.FaceUp, ResolveProcSummonType(), TurnPlayer, 0xFFU, ct))
                            passed = false;
                    }
                },
                onCompleted: () =>
                {
                    if (!passed && !IsEnded)
                        RejectAndRetry(fallback);
                });

            if (suspended is not null)
                IssuePrompt(suspended);
            return;
        }

        if (proc.Target is not null && !proc.Target(ctx))
        {
            RejectAndRetry(fallback);
            return;
        }
        proc.Operation?.Invoke(ctx);
        Chains.RecordEffectUsage(TurnPlayer, proc);
        if (!IsEnded)
            SpecialSummon(card, TurnPlayer, CardPosition.FaceUpAttack, ResolveProcSummonType(), TurnPlayer);
    }

    private void PromptBattleCommands()
    {
        EgoPlayerField self = Players[TurnPlayer];
        bool oppHasMonsters = Players[1 - TurnPlayer].GetMainMonsterCount() > 0;

        List<EgoEffect> activatable = [];
        List<EgoAttackCandidate> attackable = [];

        Chains.CollectActivatableEffects(TurnPlayer, quickOnly: true, activatable);

        foreach (EgoCard monster in self.EnumerateMonsters())
        {
            bool canPosAttack = monster.Position == CardPosition.FaceUpAttack ||
                (monster.Position == CardPosition.FaceUpDefence && monster.HasActiveEffect(EgoEffectCode.DefenseAttack));
            int maxAttacks = 1 + monster.GetEffectSum(EgoEffectCode.ExtraAttack);

            if (canPosAttack &&
                monster.AttackedCount < maxAttacks &&
                !monster.HasActiveEffect(EgoEffectCode.CannotAttack) &&
                !monster.HasActiveEffect(EgoEffectCode.CannotAttackAnnounce))
            {
                bool direct = (!oppHasMonsters || monster.HasActiveEffect(EgoEffectCode.DirectAttack)) &&
                              !monster.HasActiveEffect(EgoEffectCode.CannotDirectAttack);
                if (oppHasMonsters || direct)
                    attackable.Add(new EgoAttackCandidate(monster, direct));
            }
        }

        IssuePrompt(new EgoBattlePrompt(
            TurnPlayer,
            activatable,
            attackable,
            CanEnterMain2: Ruleset.HasMainPhase2,
            CanEnterEnd: true));
    }

    private void HandlePendingResponse()
    {
        EgoPendingPrompt? prompt = _pendingPrompt;
        _pendingPrompt = null;

        switch (prompt)
        {
            case EgoIdlePrompt idle:
                HandleIdlePromptResponse(idle);
                break;
            case EgoBattlePrompt battle:
                HandleBattlePromptResponse(battle);
                break;
            case EgoChainPrompt chain:
                Chains.HandleChainResponse(chain, _responseInt);
                break;
            case EgoTributePrompt tribute:
                HandleTributePromptResponse(tribute);
                break;
            case EgoAttackTargetPrompt attackTarget:
                Battle.HandleAttackTargetResponse(attackTarget, _responseBytes, _responseInt);
                break;
            case EgoCardSelectPrompt selectCard:
                HandleCoroutineCardSelectResponse(selectCard);
                break;
            case EgoYesNoPrompt yesNo:
                HandleCoroutineYesNoResponse(yesNo);
                break;
            case EgoOptionPrompt option:
                HandleCoroutineOptionResponse(option);
                break;
            case EgoPositionPrompt pos:
                HandleCoroutinePositionResponse(pos);
                break;
            case EgoPlacePrompt place:
                HandleCoroutinePlaceResponse(place);
                break;
        }
    }

    private void HandleCoroutineCardSelectResponse(EgoCardSelectPrompt prompt)
    {
        if ((prompt.Cancelable || prompt.Finishable) && _responseInt == -1)
        {
            ResumeCoroutine(new EgoCardsSelectedAnswer([]));
            return;
        }

        if (!EgoResponseDecoder.TrySelectCards(_responseBytes, _responseInt, prompt.Candidates, prompt.MinCount, prompt.MaxCount, out List<EgoCard> selected))
        {
            RejectAndRetry(prompt);
            return;
        }

        ResumeCoroutine(new EgoCardsSelectedAnswer(selected));
    }

    private void HandleCoroutineYesNoResponse(EgoYesNoPrompt prompt) =>
        ResumeCoroutine(new EgoYesNoAnswer(_responseInt != 0));

    private void HandleCoroutineOptionResponse(EgoOptionPrompt prompt)
    {
        if ((uint)_responseInt >= (uint)prompt.Options.Count)
        {
            RejectAndRetry(prompt);
            return;
        }
        ResumeCoroutine(new EgoOptionSelectedAnswer(_responseInt));
    }

    private void HandleCoroutinePositionResponse(EgoPositionPrompt prompt)
    {
        CardPosition chosen = (CardPosition)_responseInt;
        if (chosen == 0 || (chosen & prompt.AllowedPositions) == 0)
        {
            RejectAndRetry(prompt);
            return;
        }
        ResumeCoroutine(new EgoPositionSelectedAnswer(chosen));
    }

    private void HandleCoroutinePlaceResponse(EgoPlacePrompt prompt)
    {
        if (!EgoResponseDecoder.TryDecodePlaceSelection(
            _responseBytes,
            _responseInt,
            prompt.Player,
            prompt.Count,
            prompt.DisabledZoneMask,
            out List<EgoSelectedZone> selectedZones,
            out uint selectedMask,
            out bool canceled))
        {
            RejectAndRetry(prompt);
            return;
        }

        ResumeCoroutine(new EgoPlaceSelectedAnswer(selectedZones, selectedMask, canceled));
    }

    private void ResumeCoroutine(EgoInteractionAnswer answer)
    {
        EgoPendingPrompt? nextPrompt = Interactions.ResumeAndPump(answer);
        if (nextPrompt is not null && !IsEnded)
            IssuePrompt(nextPrompt);
    }

    private void HandleIdlePromptResponse(EgoIdlePrompt prompt)
    {
        (ushort rawCmd, int idx) = EgoResponseDecoder.DecodeActionResponse(_responseInt);
        switch ((EgoIdleCommand)rawCmd)
        {
            case EgoIdleCommand.Summon when (uint)idx < (uint)prompt.Summonable.Count:
                BeginNormalSummonOrSet(prompt.Summonable[idx], isSet: false, prompt);
                break;
            case EgoIdleCommand.SpecialSummon when (uint)idx < (uint)prompt.SpSummonable.Count:
                ExecuteSpecialSummonProc(prompt.SpSummonable[idx], prompt);
                break;
            case EgoIdleCommand.Reposition when (uint)idx < (uint)prompt.Reposable.Count:
                ExecuteReposition(prompt.Reposable[idx]);
                break;
            case EgoIdleCommand.MonsterSet when (uint)idx < (uint)prompt.MonsterSetable.Count:
                BeginNormalSummonOrSet(prompt.MonsterSetable[idx], isSet: true, prompt);
                break;
            case EgoIdleCommand.SpellTrapSet when (uint)idx < (uint)prompt.SpellTrapSetable.Count:
                ExecuteSpellTrapSet(prompt.SpellTrapSetable[idx]);
                break;
            case EgoIdleCommand.Activate when (uint)idx < (uint)prompt.Activatable.Count:
                Chains.BeginActivateEffect(prompt.Activatable[idx], TurnPlayer, EgoChainContinuation.IdleMainPhase, prompt);
                break;
            case EgoIdleCommand.ToBattlePhase when prompt.CanEnterBattle:
                EnterPhase(DuelPhase.BattleStart);
                break;
            case EgoIdleCommand.ToEndPhase when prompt.CanEnterEnd:
                EnterPhase(DuelPhase.End);
                break;
            case EgoIdleCommand.ActivateSkill when prompt.ActivatableSkills is not null && (uint)idx < (uint)prompt.ActivatableSkills.Count:
                ActivateSkill(TurnPlayer, prompt.ActivatableSkills[idx], prompt);
                break;
            default:
                RejectAndRetry(prompt);
                break;
        }
    }

    private void HandleBattlePromptResponse(EgoBattlePrompt prompt)
    {
        (ushort rawCmd, int idx) = EgoResponseDecoder.DecodeActionResponse(_responseInt);
        switch ((EgoBattleCommand)rawCmd)
        {
            case EgoBattleCommand.Activate when (uint)idx < (uint)prompt.Activatable.Count:
                Chains.BeginActivateEffect(prompt.Activatable[idx], TurnPlayer, EgoChainContinuation.BattlePhase, prompt);
                break;
            case EgoBattleCommand.Attack when (uint)idx < (uint)prompt.Attackable.Count:
                Battle.BeginAttackDeclaration(prompt.Attackable[idx].Card);
                break;
            case EgoBattleCommand.ToMainPhase2 when prompt.CanEnterMain2:
                EnterPhase(DuelPhase.Battle);
                break;
            case EgoBattleCommand.ToEndPhase when prompt.CanEnterEnd:
                EnterPhase(DuelPhase.End);
                break;
            default:
                RejectAndRetry(prompt);
                break;
        }
    }

    private void BeginNormalSummonOrSet(EgoCard card, bool isSet, EgoPendingPrompt fallback)
    {
        int requiredTributes = Ruleset.GetRequiredTributes(card);
        if (requiredTributes == 0)
        {
            CompleteNormalSummonOrSet(card, isSet, isAdvance: false);
            return;
        }

        List<EgoCard> candidates = [.. Players[TurnPlayer].EnumerateMonsters()
            .Where(static m => !m.HasActiveEffect(EgoEffectCode.UnreleasableSum))];
        if (candidates.Count < requiredTributes)
        {
            RejectAndRetry(fallback);
            return;
        }

        IssuePrompt(new EgoTributePrompt(TurnPlayer, card, isSet, requiredTributes, candidates));
    }

    private void HandleTributePromptResponse(EgoTributePrompt prompt)
    {
        if (_responseInt == -1)
            return;

        if (!EgoResponseDecoder.TrySelectCards(_responseBytes, _responseInt, prompt.Candidates, prompt.RequiredCount, prompt.RequiredCount, out List<EgoCard> selected))
        {
            RejectAndRetry(prompt);
            return;
        }

        foreach (EgoCard tribute in selected)
            Release(tribute, EgoReason.Summon | EgoReason.Material);

        CompleteNormalSummonOrSet(prompt.TargetCard, prompt.IsSet, isAdvance: true);
    }

    private bool CanNormalSummonFaceUpDefense(EgoCard card) =>
        Ruleset.AllowsNormalSummonFaceupDefense ||
        card.HasActiveEffect(EgoEffectCode.NormalSummonFaceupDefense) ||
        IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.NormalSummonFaceupDefense);

    private void CompleteNormalSummonOrSet(EgoCard card, bool isSet, bool isAdvance)
    {
        bool askPos = !isSet && CanNormalSummonFaceUpDefense(card);
        if (askPos || ShouldPromptZoneSelection)
        {
            CardPosition chosenPos = isSet ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack;
            int? chosenSlot = null;
            bool aborted = false;

            EgoPendingPrompt? suspended = Interactions.StartAndPump(
                async ct =>
                {
                    if (askPos)
                        chosenPos = await SelectPositionAsync(TurnPlayer, card, CardPosition.FaceUpAttack | CardPosition.FaceUpDefence, ct);

                    if (ShouldPromptZoneSelection)
                    {
                        uint disabledMask = BuildMonsterPlaceDisabledMask(TurnPlayer, TurnPlayer, card, TurnPlayer);
                        EgoPlaceSelectedAnswer placeAns = await SelectPlaceAsync(TurnPlayer, 1, disabledMask, isDisableField: false, card.Data.Code, ct);
                        if (placeAns.Canceled || placeAns.Zones.Count == 0)
                        {
                            aborted = true;
                            return;
                        }
                        chosenSlot = placeAns.Zones[0].Sequence;
                    }
                },
                onCompleted: () =>
                {
                    if (!IsEnded && !aborted)
                        FinalizeNormalSummonOrSet(card, isSet, isAdvance, chosenPos, chosenSlot);
                });

            if (suspended is not null)
                IssuePrompt(suspended);
            return;
        }

        FinalizeNormalSummonOrSet(card, isSet, isAdvance, isSet ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack);
    }

    private void FinalizeNormalSummonOrSet(EgoCard card, bool isSet, bool isAdvance, CardPosition pos, int? forcedSlot = null)
    {
        int slot = forcedSlot is { } explicitSlot && explicitSlot >= 0 && Zones.GetCardAt(TurnPlayer, CardLocation.MonsterZone, explicitSlot) is null
            ? explicitSlot
            : Zones.FindFirstFreeMonsterZone(TurnPlayer);
        if (slot < 0)
            return;

        CardLocation srcLoc = card.Location;
        Zones.MoveCard(card, TurnPlayer, CardLocation.MonsterZone, slot, pos, EgoReason.Summon);
        Players[TurnPlayer].NormalSummonsUsedThisTurn++;
        card.TurnId = TurnCount;
        card.SummonLocation = srcLoc;
        card.SummonPlayer = TurnPlayer;

        if (isSet)
        {
            // 对齐 ygopro-core operations.cpp:2408：怪兽里侧放置置 STATUS_SUMMON_TURN + STATUS_CANNOT_CHANGE_FORM
            card.Status |= EgoCardStatus.SummonTurn | EgoCardStatus.CannotChangeForm;
            EmitEvent(new EgoCardSetEvent(card));
            EventBus.Raise(EgoEffectCode.EventMSet, TurnPlayer, card, EgoReason.Summon);
        }
        else
        {
            card.SummonType = isAdvance ? (EgoSummonType.Normal | EgoSummonType.Advance) : EgoSummonType.Normal;
            card.Status |= EgoCardStatus.SummonTurn | EgoCardStatus.CannotChangeForm | EgoCardStatus.EffectEnabled;
            RecordCardActivity(TurnPlayer, (int)EgoActivityType.Summon, card);
            RecordCardActivity(TurnPlayer, (int)EgoActivityType.NormalSummon, card);
            EmitEvent(new EgoCardSummonedEvent(card, GameMessage.Summoning));
            EventBus.Raise(EgoEffectCode.EventSummonSuccess, TurnPlayer, card, EgoReason.Summon);
            EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase);
        }
    }

    private void ExecuteReposition(EgoCard card)
    {
        CardPosition prev = card.Position;
        card.PositionChangedThisTurn = true;

        if (card.IsFaceDown)
        {
            // 对齐 ygopro-core operations.cpp:2016：反转召唤直接更新为表侧攻击并发送 FlipSummoning + FlipSummoned，不重复发送 PosChange
            card.Position = CardPosition.FaceUpAttack;
            card.SummonType = EgoSummonType.Flip;
            card.SummonPlayer = TurnPlayer;
            card.Status |= EgoCardStatus.FlipSummonTurn | EgoCardStatus.EffectEnabled;
            if ((uint)TurnPlayer <= 1U)
                Players[TurnPlayer].FlipSummonsUsedThisTurn++;
            RecordCardActivity(TurnPlayer, (int)EgoActivityType.Summon, card);
            RecordCardActivity(TurnPlayer, (int)EgoActivityType.FlipSummon, card);
            EmitEvent(new EgoCardSummonedEvent(card, GameMessage.FlipSummoning));
            EventBus.Raise(EgoEffectCode.EventFlip, TurnPlayer, card, EgoReason.Flip);
            EventBus.Raise(EgoEffectCode.EventFlipSummonSuccess, TurnPlayer, card, EgoReason.Flip);
            EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase);
        }
        else
        {
            card.Position = card.IsAttackPosition ? CardPosition.FaceUpDefence : CardPosition.FaceUpAttack;
            EmitEvent(new EgoPositionChangedEvent(card, prev, card.Position));
            EventBus.Raise(EgoEffectCode.EventChangePos, TurnPlayer, card, EgoReason.Rule);
        }
    }

    private void ExecuteSpellTrapSet(EgoCard card)
    {
        bool isField = card.IsType(CardType.Field);
        if (!isField && ShouldPromptZoneSelection && !Interactions.HasActiveCoroutine)
        {
            uint disabledMask = BuildSpellPlaceDisabledMask(TurnPlayer, TurnPlayer, isFieldSpell: false, isPendulumZone: false);
            if ((~disabledMask & ~GetStructuralInvalidPlaceMask()) == 0U)
                return;

            int? chosenSlot = null;
            bool canceled = false;
            EgoPendingPrompt? suspended = Interactions.StartAndPump(
                async ct =>
                {
                    // 对齐 operations.cpp:2449：Idle SSet 使用 count=0（允许右键取消）
                    EgoPlaceSelectedAnswer placeAns = await SelectPlaceAsync(TurnPlayer, 0, disabledMask, isDisableField: false, card.Data.Code, ct);
                    if (placeAns.Canceled || placeAns.Zones.Count == 0)
                    {
                        canceled = true;
                        return;
                    }
                    chosenSlot = placeAns.Zones[0].Sequence;
                },
                onCompleted: () =>
                {
                    if (!IsEnded && !canceled && chosenSlot is { } s)
                        FinalizeSpellTrapSet(card, isField: false, s);
                });

            if (suspended is not null)
                IssuePrompt(suspended);
            return;
        }

        int slot = Zones.FindFirstFreeSpellZone(TurnPlayer, isField);
        if (slot < 0)
            return;

        FinalizeSpellTrapSet(card, isField, slot);
    }

    private void FinalizeSpellTrapSet(EgoCard card, bool isField, int slot)
    {
        if (isField && Players[TurnPlayer].SpellZones[slot] is { } existingField)
            SendToGrave(existingField, EgoReason.Rule);

        // 对齐 ygopro-core operations.cpp:2486 / 2596：魔陷区盖放必须使用 POS_FACEDOWN (0xA) 竖置背面，绝不能使用 FaceDownDefence (0x8) 横置！
        Zones.MoveCard(card, TurnPlayer, CardLocation.SpellZone, slot, CardPosition.FaceDown, EgoReason.Rule);
        card.TurnId = TurnCount;
        card.Status |= EgoCardStatus.SetTurn;
        EmitEvent(new EgoCardSetEvent(card));
        EventBus.Raise(EgoEffectCode.EventSSet, TurnPlayer, card, EgoReason.Rule);
    }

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

    /// <summary>执行队伍轮换切手（支持任意人数 2v2 / 3v3 环形队列轮换，供 Tag 回合切换与 <c>Duel.TagSwap</c> 共用）。</summary>
    public void PerformTagSwap(int player)
    {
        EgoPlayerField field = GetPlayerField(player);
        _tagSwapTurnCounter++;

        if (field.ReserveTeammates.Count > 0)
        {
            // 将当前执子队员的卡组/额外/手牌压入队尾，并从队首取出下一位队友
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
        // 对齐 ocgcore field.cpp：仅在卡组反转状态才暴露卡组顶卡号，常态传 0 避免透视牌堆顶。
        uint topCode = 0U;
        EmitEvent(new EgoTagSwappedEvent(player, field.MainDeck.Count, [.. field.Extra], pCount, [.. field.Hand], topCode));
    }

    /// <summary>
    /// EDOPro 接力模式（<see cref="EgoDuelFlags.Relay"/>）：当当前执子队员 LP 归零或抽干卡组时，
    /// 若本队仍有未出场的后备队员，则切换为下一位队友、重置 LP 为 <see cref="EgoPlayerField.StartingLifePoints"/> 并保留场面继续对局。
    /// </summary>
    private bool TryPerformRelayAdvance(int losingTeam)
    {
        if (!Ruleset.IsRelayMode)
            return false;

        EgoPlayerField field = Players[losingTeam];
        if (!HasTagPartnerDeck(losingTeam))
            return false;

        if (field.ReserveTeammates.Count > 0)
        {
            // Relay 为单向接力（已败队员不回到轮换队列）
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

        // 1. 强类型 C# 卡脚 / Blueprint 注册表（最高优先级，零解释开销）
        if (_scriptRegistry.TryGetCardScript(key, code, out IEgoCardScript? managedScript) && managedScript is not null)
        {
            managedScript.InitializeCard(this, card);
            return;
        }

        if (_luaRuntime is null)
            return;

        // 2. 独立 ego/ 空间的新一代 EraScript (.ers) 卡脚（按 EgoCardKey 或卡片定义的 script 字段查找，绝不触碰 script/）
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

        // 独立 ego/cards/ 自动探测（只找 .ers，绝不碰 script/）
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

        // 3. 传统 YGOPro / EDOPro Lua 兼容路径（严格只加载 .lua，先按需预载 constant/utility/procedure）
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

    private void EnforceHandLimit(int player)
    {
        if (Ruleset.EndPhaseHandLimit is not int limit)
            return;
        EgoPlayerField field = Players[player];
        while (field.Hand.Count > limit)
            SendToGrave(field.Hand[^1], EgoReason.Rule | EgoReason.Discard);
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
        Interactions.CancelAll();
        _luaRuntime?.Dispose();
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
