using YGOProSharp.Engines.Managed.State;

namespace YGOProSharp.Engines.Managed.Rules;

/// <summary>
/// 入链四步标准时序阶段（Layer 2: Rules）。
/// 组合式 C# 组件与传统 Lua 脚本必须共用同一入链管线，严禁绕过 Cost / Target 直接结算。
/// </summary>
public enum ChainActivationStage
{
    DeclareChaining = 0,
    PayCost = 1,
    SelectTargets = 2,
    EmitChained = 3,
    Resolve = 4,
}

/// <summary>托管微内核内部只读领域事件契约，供 Wire 层单向订阅投影。</summary>
public abstract record ManagedDuelDomainEvent;

public sealed record TurnStartedDomainEvent(int TurnNumber, byte TurnPlayer) : ManagedDuelDomainEvent;

public sealed record PhaseChangedDomainEvent(ushort Phase) : ManagedDuelDomainEvent;

public sealed record CardsDrawnDomainEvent(byte TeamSide, IReadOnlyList<(uint Code, byte Position)> Cards) : ManagedDuelDomainEvent;

public sealed record DeckShuffledDomainEvent(byte TeamSide) : ManagedDuelDomainEvent;

public sealed record CardMovedDomainEvent(
    uint Code,
    ManagedCardLocation Previous,
    ManagedCardLocation Current,
    uint Reason) : ManagedDuelDomainEvent;

public sealed record CardSummoningDomainEvent(uint Code, ManagedCardLocation Location) : ManagedDuelDomainEvent;

public sealed record CardSummonedDomainEvent : ManagedDuelDomainEvent;

public sealed record CardSpSummoningDomainEvent(uint Code, ManagedCardLocation Location) : ManagedDuelDomainEvent;

public sealed record CardSpSummonedDomainEvent : ManagedDuelDomainEvent;

public sealed record CardSetDomainEvent(uint Code, ManagedCardLocation Location) : ManagedDuelDomainEvent;

public sealed record PositionChangedDomainEvent(
    uint Code,
    byte Controller,
    byte Location,
    int Sequence,
    byte PreviousPosition,
    byte CurrentPosition) : ManagedDuelDomainEvent;

public sealed record EffectChainingDomainEvent(
    uint Code,
    ManagedCardLocation HandlerLocation,
    byte TriggeringController,
    byte TriggeringLocation,
    int TriggeringSequence,
    ulong Description,
    int ChainNumber) : ManagedDuelDomainEvent;

public sealed record EffectChainedDomainEvent(int ChainNumber) : ManagedDuelDomainEvent;

public sealed record ChainSolvingDomainEvent(int ChainNumber) : ManagedDuelDomainEvent;

public sealed record ChainSolvedDomainEvent(int ChainNumber) : ManagedDuelDomainEvent;

public sealed record ChainEndedDomainEvent : ManagedDuelDomainEvent;

public sealed record ChainNegatedDomainEvent(int ChainNumber) : ManagedDuelDomainEvent;

public sealed record AttackDeclaredDomainEvent(ManagedCardLocation Attacker, ManagedCardLocation? Target) : ManagedDuelDomainEvent;

public sealed record BattleOccurredDomainEvent(
    ManagedCardLocation Attacker,
    int AttackerAttack,
    int AttackerDefense,
    bool AttackerDestroyed,
    ManagedCardLocation? Target,
    int TargetAttack,
    int TargetDefense,
    bool TargetDestroyed) : ManagedDuelDomainEvent;

public sealed record DamageStepStartedDomainEvent : ManagedDuelDomainEvent;

public sealed record DamageStepEndedDomainEvent : ManagedDuelDomainEvent;

public sealed record DamageInflictedDomainEvent(byte TeamSide, int Amount) : ManagedDuelDomainEvent;

public sealed record LifeRecoveredDomainEvent(byte TeamSide, int Amount) : ManagedDuelDomainEvent;

public sealed record LifeCostPaidDomainEvent(byte TeamSide, int Amount) : ManagedDuelDomainEvent;

public sealed record LifePointsChangedDomainEvent(byte TeamSide, int PreviousLp, int CurrentLp) : ManagedDuelDomainEvent;

public sealed record DuelWonDomainEvent(byte Winner, byte Reason) : ManagedDuelDomainEvent;

public sealed record RetryRequestedDomainEvent(byte TeamSide) : ManagedDuelDomainEvent;

// 玩家交互询问领域事件（由 Wire 层独立投影为 Classic 或 Modern TLV 询问包）
public sealed record SelectIdleCmdPromptEvent(
    byte Player,
    IReadOnlyList<ManagedCardInstance> Summonable,
    IReadOnlyList<ManagedCardInstance> SpSummonable,
    IReadOnlyList<ManagedCardInstance> Reposable,
    IReadOnlyList<ManagedCardInstance> MonsterSetable,
    IReadOnlyList<ManagedCardInstance> SpellSetable,
    IReadOnlyList<ManagedEffectInstance> Activatable,
    bool CanEnterBattlePhase,
    bool CanEndTurn,
    bool CanShuffleHand) : ManagedDuelDomainEvent;

public sealed record SelectBattleCmdPromptEvent(
    byte Player,
    IReadOnlyList<ManagedEffectInstance> Activatable,
    IReadOnlyList<(ManagedCardInstance Card, bool CanDirectAttack)> Attackable,
    bool CanEnterMain2,
    bool CanEndTurn) : ManagedDuelDomainEvent;

public sealed record SelectChainPromptEvent(
    byte Player,
    IReadOnlyList<ManagedEffectInstance> Options,
    bool Forced) : ManagedDuelDomainEvent;

public sealed record SelectPlacePromptEvent(
    byte Player,
    byte Count,
    uint UnavailableZoneMask) : ManagedDuelDomainEvent;

public sealed record SelectPositionPromptEvent(
    byte Player,
    uint Code,
    byte AllowedPositionsMask) : ManagedDuelDomainEvent;

public sealed record SelectCardPromptEvent(
    byte Player,
    bool Cancelable,
    int MinCount,
    int MaxCount,
    IReadOnlyList<ManagedCardInstance> Candidates) : ManagedDuelDomainEvent;

public sealed record SelectTributePromptEvent(
    byte Player,
    bool Cancelable,
    int MinCount,
    int MaxCount,
    IReadOnlyList<ManagedCardInstance> Candidates) : ManagedDuelDomainEvent;

public sealed record SelectYesNoPromptEvent(byte Player, ulong Description) : ManagedDuelDomainEvent;

public sealed record SelectEffectYnPromptEvent(byte Player, ManagedEffectInstance Effect) : ManagedDuelDomainEvent;

public sealed record SelectOptionPromptEvent(byte Player, IReadOnlyList<ulong> Options) : ManagedDuelDomainEvent;
