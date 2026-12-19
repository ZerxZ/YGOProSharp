using YGOProSharp.Engines.Managed.State;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Engines.Managed.Rules;

/// <summary>同步回调或协程调用上下文（Layer 2 <-> Layer 3 唯一数据契约）。</summary>
public sealed record ManagedCallbackContext(
    ManagedEffectInstance Effect,
    byte TriggeringPlayer,
    IReadOnlyList<ManagedCardInstance> EventCards,
    byte EventPlayer,
    int EventValue,
    ManagedEffectInstance? ReasonEffect,
    uint Reason,
    byte ReasonPlayer,
    int CheckFlag);

/// <summary>NLua 协程单步运行结果。</summary>
public readonly record struct ManagedCoroutineStepResult(
    bool IsCompleted,
    bool IsYielded,
    int YieldRequestId,
    string? FaultError)
{
    public static ManagedCoroutineStepResult Completed() => new(true, false, 0, null);
    public static ManagedCoroutineStepResult Yielded(int requestId) => new(false, true, requestId, null);
    public static ManagedCoroutineStepResult Faulted(string error) => new(false, false, 0, error);
}

/// <summary>Layer 2 Rules 调用 Layer 3 Scripting 的窄接口（倒置依赖，保持 Rules 零 NLua 引用）。</summary>
public interface IManagedScriptRuntime : IDisposable
{
    void InitializeCardScript(ManagedCardInstance card);
    bool EvaluateCondition(ManagedEffectInstance effect, ManagedCallbackContext context);
    bool EvaluateCheckCallback(int callbackId, ManagedCallbackContext context);
    bool EvaluateFilter(int filterCallbackId, ManagedCardInstance candidate, ManagedCallbackContext context);
    ManagedCoroutineStepResult StartCallbackCoroutine(int callbackId, ManagedCallbackContext context);
    ManagedCoroutineStepResult ResumeActiveCoroutine(object? answerPayload);
    void AbortActiveCoroutine();
    void SetActiveChainLink(ManagedChainLink? link);
}

/// <summary>当前规则管线挂起的玩家交互询问状态。</summary>
internal abstract record ManagedPendingPrompt(byte WaitingPlayer, DuelMessageId PromptMessageId);

internal sealed record PendingIdleCmdPrompt(
    byte WaitingPlayer,
    IReadOnlyList<ManagedCardInstance> Summonable,
    IReadOnlyList<ManagedCardInstance> SpSummonable,
    IReadOnlyList<ManagedCardInstance> Reposable,
    IReadOnlyList<ManagedCardInstance> MonsterSetable,
    IReadOnlyList<ManagedCardInstance> SpellSetable,
    IReadOnlyList<ManagedEffectInstance> Activatable,
    bool CanEnterBattlePhase,
    bool CanEndTurn) : ManagedPendingPrompt(WaitingPlayer, DuelMessageId.SelectIdleCmd);

internal sealed record PendingBattleCmdPrompt(
    byte WaitingPlayer,
    IReadOnlyList<ManagedEffectInstance> Activatable,
    IReadOnlyList<(ManagedCardInstance Card, bool CanDirectAttack)> Attackable,
    bool CanEnterMain2,
    bool CanEndTurn) : ManagedPendingPrompt(WaitingPlayer, DuelMessageId.SelectBattleCmd);

internal sealed record PendingChainPrompt(
    byte WaitingPlayer,
    IReadOnlyList<ManagedEffectInstance> Options,
    bool Forced,
    ManagedTriggeredEvent? TriggerEvent) : ManagedPendingPrompt(WaitingPlayer, DuelMessageId.SelectChain);

internal sealed record PendingEffectYnPrompt(
    byte WaitingPlayer,
    ManagedEffectInstance Effect,
    ManagedTriggeredEvent? TriggerEvent) : ManagedPendingPrompt(WaitingPlayer, DuelMessageId.SelectEffectYn);

internal sealed record PendingAttackTargetPrompt(
    byte WaitingPlayer,
    ManagedCardInstance Attacker,
    IReadOnlyList<ManagedCardInstance> Candidates) : ManagedPendingPrompt(WaitingPlayer, DuelMessageId.SelectCard);

internal sealed record PendingPlaceSelectionPrompt(
    byte WaitingPlayer,
    ManagedCardInstance Card,
    byte TargetLocation,
    byte TargetPosition,
    bool IsNormalSummon,
    uint UnavailableZoneMask) : ManagedPendingPrompt(WaitingPlayer, DuelMessageId.SelectPlace);

internal sealed record PendingTributeSelectionPrompt(
    byte WaitingPlayer,
    ManagedCardInstance SummoningCard,
    byte TargetPosition,
    int RequiredTributes,
    IReadOnlyList<ManagedCardInstance> Candidates) : ManagedPendingPrompt(WaitingPlayer, DuelMessageId.SelectTribute);

internal sealed record PendingScriptCardSelectPrompt(
    byte WaitingPlayer,
    int RequestId,
    bool Cancelable,
    int MinCount,
    int MaxCount,
    IReadOnlyList<ManagedCardInstance> Candidates,
    bool RegisterAsChainTargets) : ManagedPendingPrompt(WaitingPlayer, DuelMessageId.SelectCard);

internal sealed record PendingScriptYesNoPrompt(
    byte WaitingPlayer,
    int RequestId,
    ulong Description) : ManagedPendingPrompt(WaitingPlayer, DuelMessageId.SelectYesNo);

internal sealed record PendingScriptOptionPrompt(
    byte WaitingPlayer,
    int RequestId,
    IReadOnlyList<ulong> Options) : ManagedPendingPrompt(WaitingPlayer, DuelMessageId.SelectOption);
