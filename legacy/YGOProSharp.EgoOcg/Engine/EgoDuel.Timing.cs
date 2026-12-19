using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

public sealed partial class EgoDuel
{
    private readonly EgoTiming[] _hintTiming = new EgoTiming[2];
    private DuelPhase _phaseAfterPass;

    public bool CheckTiming(uint mask) => ((uint)(_hintTiming[0] | _hintTiming[1]) & mask) != 0;

    internal void RecordTiming(EgoEffectCode code, int player)
    {
        if (player is not (0 or 1))
            return;
        _hintTiming[player] |= code switch
        {
            EgoEffectCode.EventDraw => EgoTiming.Draw | EgoTiming.ToHand,
            EgoEffectCode.EventDamage => EgoTiming.Damage,
            EgoEffectCode.EventRecover => EgoTiming.Recover,
            EgoEffectCode.EventSummonSuccess => EgoTiming.Summon,
            EgoEffectCode.EventSpSummonSuccess => EgoTiming.SpSummon,
            EgoEffectCode.EventFlipSummonSuccess => EgoTiming.FlipSummon,
            EgoEffectCode.EventMSet => EgoTiming.MSet,
            EgoEffectCode.EventSSet => EgoTiming.SSet,
            EgoEffectCode.EventChangePos => EgoTiming.PosChange,
            EgoEffectCode.EventAttackAnnounce => EgoTiming.Attack,
            EgoEffectCode.EventChainEnd => EgoTiming.ChainEnd,
            EgoEffectCode.EventDestroy => EgoTiming.Destroy,
            EgoEffectCode.EventRemove => EgoTiming.Remove,
            EgoEffectCode.EventToHand => EgoTiming.ToHand,
            EgoEffectCode.EventToDeck => EgoTiming.ToDeck,
            EgoEffectCode.EventToGrave => EgoTiming.ToGrave,
            EgoEffectCode.EventEquip => EgoTiming.Equip,
            EgoEffectCode.EventBattled => EgoTiming.Battled,
            _ => 0
        };
    }

    private static bool IsTwoSidedWindow(EgoChainContinuation window) => window is
        EgoChainContinuation.AfterDraw or EgoChainContinuation.NormalSummoning or
        EgoChainContinuation.AfterSummon or EgoChainContinuation.AfterChain or EgoChainContinuation.PhaseEvent;

    internal void BeginChainTiming() => Array.Clear(_hintTiming);

    internal void OfferChainEndResponse()
    {
        _hintTiming[0] |= EgoTiming.ChainEnd;
        _hintTiming[1] |= EgoTiming.ChainEnd;
        if (!EventBus.TryProcessPendingTriggers(EgoChainContinuation.AfterChain))
            OfferPhaseResponse(TurnPlayer, EgoChainContinuation.AfterChain);
    }

    internal void ResumeAfterSkippedTriggers(EgoChainContinuation window)
    {
        if (IsBattleResponseWindow(window))
            Chains.StartChainWindow(TurnPlayer, window);
        else if (window == EgoChainContinuation.AttackDeclaration)
            // 省略空询问的 Classic 模式仍要给守方快速响应机会，随后继续原攻击。
            Chains.StartChainWindow(1 - TurnPlayer, window);
        else if (IsTwoSidedWindow(window))
            OfferPhaseResponse(TurnPlayer, window);
    }

    // 即使先攻不抽牌，抽卡阶段和准备阶段仍允许双方发动自由连锁。没有候选时不发空询问。
    private bool ProcessOpeningPhaseEvent(EgoTiming timing)
    {
        EventBus.BeginActionStep();
        EventBus.Raise((EgoEffectCode)((uint)EgoEffectCode.EventPhase | (uint)CurrentPhase), TurnPlayer, null, EgoReason.Rule);
        if (IsEnded || EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase))
            return true;

        var previous = _hintTiming[TurnPlayer];
        _hintTiming[TurnPlayer] = timing;
        if (OfferPhaseResponse(TurnPlayer, EgoChainContinuation.PhaseEvent))
            return true;
        _hintTiming[TurnPlayer] = previous;
        return false;
    }

    private bool OfferPhaseResponse(int player, EgoChainContinuation window)
    {
        // 此处仅处理尚未起链的时点。实际发动后由连锁处理器接管，结算完回到原阶段。
        List<EgoEffect> effects = [];
        // 召唤无效时点只接受和宣言事件相关的效果，不允许普通自由连锁。
        if (window != EgoChainContinuation.NormalSummoning)
            Chains.CollectChainableResponses(player, effects);
        if (effects.Count == 0 && (!PromptEmptyChains || window == EgoChainContinuation.PhaseEvent))
        {
            if (IsTwoSidedWindow(window) && player == TurnPlayer)
                return OfferPhaseResponse(1 - player, window);
            return false;
        }
        if (window == EgoChainContinuation.PhaseEvent)
            Hint(1, player, CurrentPhase == DuelPhase.Draw ? 20u : 21u);
        IssuePrompt(new EgoChainPrompt(player, effects, window));
        return true;
    }

    private bool TryHandlePhasePass(EgoChainPrompt chain, int response)
    {
        if (response != -1 || chain.IsSegocPrompt || Chains.CurrentChain.Count != 0)
            return false;
        if (chain.Continuation is EgoChainContinuation.MainEnd or EgoChainContinuation.BattleStepEnd)
            FinishPhasePass();
        else if (IsTwoSidedWindow(chain.Continuation))
        {
            if (chain.Player != TurnPlayer || !OfferPhaseResponse(1 - TurnPlayer, chain.Continuation))
                Array.Clear(_hintTiming);
        }
        else
            return false;
        return true;
    }

    private void FinishPhasePass()
    {
        Array.Clear(_hintTiming);
        EnterPhase(_phaseAfterPass);
    }
}
