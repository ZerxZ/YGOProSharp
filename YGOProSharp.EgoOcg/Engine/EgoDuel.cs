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
/// - 内置 <see cref="EgoEventBus"/> 规则事件总线与 <see cref="EgoInteractionGate"/> 异步协程挂起门控。
/// </summary>
public sealed class EgoDuel : IDisposable
{
    private static readonly ulong[] DefaultRngSeed =
    [
        0x9E3779B97F4A7C15UL,
        0xBF58476D1CE4E5B9UL,
        0x94D049BB133111EBUL,
        0xD6E8FEB86659FD93UL
    ];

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
    private readonly List<EgoDuelEvent> _eventLog = [];
    private readonly EgoWireEventProjector _wireProjector;

    private uint _nextCardId = 1;
    private uint _nextEffectId = 1;
    private bool _started;
    private bool _disposed;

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
    public EgoDuelRuleset Ruleset { get; private set; }
    public EgoDuelFlags Flags => Ruleset.Flags;
    public int MasterRule => Ruleset.MasterRule;
    public IEgoRng Rng { get; }
    public EgoPlayerField[] Players { get; }
    public EgoMessageBuffer Messages { get; } = new();
    public EgoLuaBridge LuaBridge { get; }
    public EgoContentLayout ContentLayout => _contentLayout;
    public EgoPendingPrompt? CurrentPrompt => _pendingPrompt;

    public int TurnCount { get; private set; }
    public int TurnPlayer { get; private set; }
    public DuelPhase CurrentPhase { get; private set; } = DuelPhase.Draw;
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
            new EgoPlayerField(0) { LifePoints = p0.StartLp, StartHandCount = p0.StartHand, DrawCountPerTurn = p0.DrawCount },
            new EgoPlayerField(1) { LifePoints = p1.StartLp, StartHandCount = p1.StartHand, DrawCountPerTurn = p1.DrawCount }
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
        if (lp > 0) field.LifePoints = lp;
        if (startHand >= 0) field.StartHandCount = startHand;
        if (drawCount >= 0) field.DrawCountPerTurn = drawCount;
    }

    public EgoEffect CreateEffect(EgoCard owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return new EgoEffect(_nextEffectId++, owner);
    }

    public void Log(string message, EgoLogType type = EgoLogType.Info) =>
        _logHandler?.Invoke(message, type);

    // ==================== 严格隔离的双轨脚本加载 ====================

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
            data = _cardReader(legacyCode) ?? EgoCardData.CreateFallback(legacyCode);
        }
        else
        {
            data = EgoCardData.CreateFallback(cardKey.ComputeSyntheticWireCode());
        }

        EgoCard card = new(_nextCardId++, data, owner, cardKey, displayName)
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

        EgoCardData data = _cardReader(code) ?? EgoCardData.CreateFallback(code);
        EgoCard card = new(_nextCardId++, data, owner, EgoCardKey.FromLegacyCode(code))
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

    /// <summary>直接将新一代 <see cref="EgoDeckManifest"/> 装填进指定玩家的主/额外卡组。</summary>
    public void AddDeck(EgoDeckManifest deck, int owner)
    {
        ArgumentNullException.ThrowIfNull(deck);
        foreach (EgoCardKey key in deck.Main)
            AddCard(key, owner, owner, CardLocation.Deck);
        foreach (EgoCardKey key in deck.Extra)
            AddCard(key, owner, owner, CardLocation.Extra);
    }

    public EgoCard AddTagCard(uint code, int owner, CardLocation location)
    {
        ThrowIfDisposed();
        EgoCardData data = _cardReader(code) ?? EgoCardData.CreateFallback(code);
        EgoCard card = new(_nextCardId++, data, owner, EgoCardKey.FromLegacyCode(code))
        {
            Controller = owner,
            Location = location,
            Position = CardPosition.FaceDownDefence
        };

        EgoPlayerField field = GetPlayerField(owner);
        if (location == CardLocation.Extra)
            field.TagExtraDeck.Add(card);
        else
            field.TagMainDeck.Add(card);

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
        }

        Draw(0, Players[0].StartHandCount, EgoReason.Rule);
        Draw(1, Players[1].StartHandCount, EgoReason.Rule);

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
        EgoPositionPrompt prompt = new(player, card, allowedPositions);
        EgoInteractionAnswer answer = await Interactions.SuspendAsync(prompt, ct);
        return answer is EgoPositionSelectedAnswer pos ? pos.Position : CardPosition.FaceUpAttack;
    }

    // ==================== 核心规则动作 API ====================

    public int Draw(int player, int count, EgoReason reason)
    {
        if (IsEnded || count <= 0)
            return 0;

        EgoPlayerField field = GetPlayerField(player);
        List<EgoCard> drawn = new(count);
        for (int i = 0; i < count; i++)
        {
            if (field.MainDeck.Count == 0)
            {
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
            top.Position = CardPosition.FaceDownDefence;
            top.Reason = reason;
            field.Hand.Add(top);
            drawn.Add(top);
        }

        field.ReindexList(CardLocation.Deck);
        if (drawn.Count > 0)
            EmitEvent(new EgoCardsDrawnEvent(player, drawn));
        return drawn.Count;
    }

    public int Damage(int player, int amount, EgoReason reason)
    {
        if (IsEnded || amount <= 0)
            return 0;

        EgoPlayerField field = GetPlayerField(player);
        field.LifePoints = Math.Max(0, field.LifePoints - amount);
        EmitEvent(new EgoLifePointsChangedEvent(player, amount, field.LifePoints, EgoLpChangeKind.Damage));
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

    public int Destroy(EgoCard card, EgoReason reason)
    {
        if (card is null || (HasEffectCode(card, EgoEffectCode.IndestructibleEffect) && (reason & EgoReason.Effect) != 0))
            return 0;
        int moved = SendToGrave(card, reason | EgoReason.Destroy);
        if (moved > 0)
            EventBus.Raise(EgoEffectCode.EventDestroyed, card.Owner, card, reason | EgoReason.Destroy);
        return moved;
    }

    public int Destroy(EgoGroup group, EgoReason reason)
    {
        int count = 0;
        foreach (EgoCard card in group.ToList())
            count += Destroy(card, reason);
        return count;
    }

    public int SendToGrave(EgoCard card, EgoReason reason)
    {
        if (card is null || card.Location == CardLocation.Grave)
            return 0;
        Zones.MoveCard(card, card.Owner, CardLocation.Grave, Players[card.Owner].Grave.Count, CardPosition.FaceUpAttack, reason);
        EventBus.Raise(EgoEffectCode.EventToGrave, card.Owner, card, reason);
        return 1;
    }

    public int SendToHand(EgoCard card, EgoReason reason)
    {
        if (card is null)
            return 0;
        Zones.MoveCard(card, card.Owner, CardLocation.Hand, Players[card.Owner].Hand.Count, CardPosition.FaceDownDefence, reason);
        return 1;
    }

    public int Remove(EgoCard card, CardPosition position, EgoReason reason)
    {
        if (card is null || card.Location == CardLocation.Removed)
            return 0;
        Zones.MoveCard(card, card.Owner, CardLocation.Removed, Players[card.Owner].Removed.Count, position, reason);
        return 1;
    }

    public bool SpecialSummon(EgoCard card, int targetPlayer, CardPosition position)
    {
        int slot = Zones.FindFirstFreeMonsterZone(targetPlayer);
        if (slot < 0)
            return false;

        Zones.MoveCard(card, targetPlayer, CardLocation.MonsterZone, slot, position, EgoReason.SpSummon);
        card.TurnId = TurnCount;
        card.Status |= EgoCardStatus.SpSummonTurn | EgoCardStatus.ProcComplete;
        EmitEvent(new EgoCardSummonedEvent(card, GameMessage.SpSummoning));
        EventBus.Raise(EgoEffectCode.EventSpSummonSuccess, targetPlayer, card, EgoReason.SpSummon);
        return true;
    }

    public void ShuffleDeck(int player)
    {
        EgoPlayerField field = GetPlayerField(player);
        Rng.Shuffle(field.MainDeck);
        field.ReindexList(CardLocation.Deck);
        EmitEvent(new EgoDeckShuffledEvent(player));
    }

    public bool NegateActivation(int chainNumber) => Chains.NegateActivation(chainNumber);
    public bool NegateEffect(int chainNumber) => Chains.NegateEffect(chainNumber);

    public EgoEffect AddAttackModifier(EgoCard card, int delta, EgoResetFlags reset = EgoResetFlags.PhaseEnd) =>
        AddStatModifier(card, EgoEffectCode.UpdateAttack, delta, reset);

    public EgoEffect AddDefenseModifier(EgoCard card, int delta, EgoResetFlags reset = EgoResetFlags.PhaseEnd) =>
        AddStatModifier(card, EgoEffectCode.UpdateDefense, delta, reset);

    public EgoGroup GetMatchingGroup(int player, CardLocation selfLocations, CardLocation oppLocations, Func<EgoCard, bool>? filter = null) =>
        Zones.GetMatchingGroup(player, selfLocations, oppLocations, filter);

    public void DeclareWin(int winnerPlayer, EgoWinReason reason)
    {
        if (IsEnded)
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

    internal static bool HasEffectCode(EgoCard card, EgoEffectCode code)
    {
        for (int i = 0; i < card.Effects.Count; i++)
        {
            if (card.Effects[i].IsActive && card.Effects[i].Code == code)
                return true;
        }
        return false;
    }

    // ==================== 回合、阶段与命令分发 ====================

    private void BeginNewTurn(int player)
    {
        TurnCount++;
        TurnPlayer = player;
        Players[0].ResetTurnCounters();
        Players[1].ResetTurnCounters();
        EmitEvent(new EgoTurnStartedEvent(TurnCount, player));
        EnterPhase(DuelPhase.Draw);
    }

    private void EnterPhase(DuelPhase phase)
    {
        CurrentPhase = phase;
        EmitEvent(new EgoPhaseChangedEvent(phase));
    }

    private void AdvanceStateMachine()
    {
        while (!IsEnded && _pendingPrompt is null)
        {
            if (EventBus.TryProcessPendingTriggers(CurrentPhase == DuelPhase.BattleStep ? EgoChainContinuation.BattlePhase : EgoChainContinuation.IdleMainPhase))
                return;

            switch (CurrentPhase)
            {
                case DuelPhase.Draw:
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

        foreach (EgoCard monster in self.EnumerateMonsters())
        {
            if (monster.TurnId < TurnCount &&
                !monster.PositionChangedThisTurn &&
                !monster.AnnouncedAttackThisTurn &&
                !monster.IsType(CardType.Link))
            {
                reposable.Add(monster);
            }
        }

        Chains.CollectActivatableEffects(TurnPlayer, quickOnly: false, activatable);

        EgoIdlePrompt prompt = new(
            TurnPlayer,
            summonable,
            spSummonable,
            reposable,
            mSetable,
            sSetable,
            activatable,
            CanEnterBattle: Ruleset.CanEnterBattlePhase(TurnCount, CurrentPhase),
            CanEnterEnd: true);

        IssuePrompt(prompt);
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
            if (monster.Position == CardPosition.FaceUpAttack &&
                monster.AttackedCount == 0 &&
                !HasEffectCode(monster, EgoEffectCode.CannotAttack))
            {
                bool direct = !oppHasMonsters || HasEffectCode(monster, EgoEffectCode.DirectAttack);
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
        }
    }

    private void HandleCoroutineCardSelectResponse(EgoCardSelectPrompt prompt)
    {
        if (prompt.Cancelable && _responseInt == -1)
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
                SpecialSummon(prompt.SpSummonable[idx], TurnPlayer, CardPosition.FaceUpAttack);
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
            CompleteNormalSummonOrSet(card, isSet);
            return;
        }

        List<EgoCard> candidates = [.. Players[TurnPlayer].EnumerateMonsters()];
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
            SendToGrave(tribute, EgoReason.Release | EgoReason.Summon);

        CompleteNormalSummonOrSet(prompt.TargetCard, prompt.IsSet);
    }

    private void CompleteNormalSummonOrSet(EgoCard card, bool isSet)
    {
        int slot = Zones.FindFirstFreeMonsterZone(TurnPlayer);
        if (slot < 0)
            return;

        CardPosition pos = isSet ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack;
        Zones.MoveCard(card, TurnPlayer, CardLocation.MonsterZone, slot, pos, EgoReason.Summon);
        Players[TurnPlayer].NormalSummonsUsedThisTurn++;
        card.TurnId = TurnCount;
        card.Status |= isSet ? EgoCardStatus.SetTurn : EgoCardStatus.SummonTurn;

        if (isSet)
        {
            EmitEvent(new EgoCardSetEvent(card));
        }
        else
        {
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
            card.Position = CardPosition.FaceUpAttack;
            card.Status |= EgoCardStatus.FlipSummonTurn;
            EmitEvent(new EgoPositionChangedEvent(card, prev, card.Position));
            EmitEvent(new EgoCardSummonedEvent(card, GameMessage.FlipSummoning));
            EventBus.Raise(EgoEffectCode.EventFlipSummonSuccess, TurnPlayer, card, EgoReason.Flip);
            EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase);
        }
        else
        {
            card.Position = card.IsAttackPosition ? CardPosition.FaceUpDefence : CardPosition.FaceUpAttack;
            EmitEvent(new EgoPositionChangedEvent(card, prev, card.Position));
        }
    }

    private void ExecuteSpellTrapSet(EgoCard card)
    {
        bool isField = card.IsType(CardType.Field);
        int slot = Zones.FindFirstFreeSpellZone(TurnPlayer, isField);
        if (slot < 0)
            return;

        if (isField && Players[TurnPlayer].SpellZones[slot] is { } existingField)
            SendToGrave(existingField, EgoReason.Rule);

        Zones.MoveCard(card, TurnPlayer, CardLocation.SpellZone, slot, CardPosition.FaceDownDefence, EgoReason.Rule);
        card.TurnId = TurnCount;
        card.Status |= EgoCardStatus.SetTurn;
        EmitEvent(new EgoCardSetEvent(card));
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

        // 3. 传统 YGOPro / EDOPro Lua 兼容路径（严格只加载 .lua，绝不混入 .ers）
        if (_scriptRegistry.TryGetLegacyLuaCardSource(code, out string? luaSource, out string? luaFileName) && luaSource is not null)
        {
            string file = luaFileName ?? $"c{code}.lua";
            if (!_loadedLegacyScripts.Contains(file))
                LoadLegacyLuaSource(file, Encoding.UTF8.GetBytes(luaSource));
            _luaRuntime.InvokeCardInitialEffect(card);
            return;
        }

        string[] legacyLuaProbes = [$"c{code}.lua", $"{_contentLayout.LegacyLuaRoot}/c{code}.lua"];
        foreach (string probe in legacyLuaProbes)
        {
            if (_loadedLegacyScripts.Contains(probe) || LoadLegacyLuaScript(probe))
            {
                _luaRuntime.InvokeCardInitialEffect(card);
                return;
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

        bool p0Zero = Players[0].LifePoints <= 0;
        bool p1Zero = Players[1].LifePoints <= 0;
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
