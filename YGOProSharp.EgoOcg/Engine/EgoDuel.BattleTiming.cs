using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

public sealed partial class EgoDuel
{
    private EgoChainContinuation? _battleWindow;

    internal int MoveBattleDestroyedCard(EgoCard card, bool first)
    {
        using var batch = BeginMoveBatch();
        _firstInMoveBatch = first;
        return SendToGrave(card, EgoReason.Battle | EgoReason.Destroy);
    }

    // 原生在攻击宣言、时点提示、伤害计算、扣血与送墓后分别允许宿主查询状态。
    internal bool AdvanceBattle()
    {
        if (_battleWindow is not { } window)
            return Battle.AdvanceDamageStep();
        _battleWindow = null;
        if (!EventBus.TryProcessPendingTriggers(window))
            Chains.StartChainWindow(TurnPlayer, window);
        return true;
    }

    // 战斗指令本身的连锁仍由阶段处理器管理。下面的时点必须在双方放弃后恢复原攻击。
    internal bool IsBattleResponseWindow(EgoChainContinuation window) => window switch
    {
        EgoChainContinuation.AttackDeclaration or EgoChainContinuation.BeforeDamageStep => PromptEmptyChains,
        EgoChainContinuation.DamageStepStart or EgoChainContinuation.BattleConfirm or
        EgoChainContinuation.DamagePreCalculate or EgoChainContinuation.AfterDamageCalculation or
        EgoChainContinuation.DamageStepEnd => true,
        _ => false
    };

    internal void OpenBattleResponseWindow(EgoChainContinuation window)
    {
        if (IsEnded) return;
        // 伤害计算后保留受伤方的 DAMAGE 位，送墓后保留对应玩家的 DESTROY、TOGRAVE 等位。
        int hint = window switch
        {
            EgoChainContinuation.AttackDeclaration => 0,
            EgoChainContinuation.BeforeDamageStep => 24,
            EgoChainContinuation.DamageStepStart => 40,
            EgoChainContinuation.BattleConfirm => 41,
            EgoChainContinuation.DamagePreCalculate => 42,
            EgoChainContinuation.AfterDamageCalculation => 43,
            EgoChainContinuation.DamageStepEnd => 44,
            _ => throw new ArgumentOutOfRangeException(nameof(window))
        };
        switch (window)
        {
            case EgoChainContinuation.AttackDeclaration:
                _hintTiming[TurnPlayer] = EgoTiming.Attack;
                _hintTiming[1 - TurnPlayer] = 0;
                break;
            case EgoChainContinuation.BeforeDamageStep:
                Array.Fill(_hintTiming, EgoTiming.BattlePhase);
                break;
            case EgoChainContinuation.BattleConfirm:
                _hintTiming[TurnPlayer] = EgoTiming.DamageStep;
                break;
            case EgoChainContinuation.DamagePreCalculate:
                _hintTiming[TurnPlayer] = EgoTiming.DamageCal;
                break;
            case EgoChainContinuation.AfterDamageCalculation:
                _hintTiming[0] |= EgoTiming.Battled;
                _hintTiming[1] |= EgoTiming.Battled;
                break;
        }
        if (hint != 0)
        {
            Hint(1, 0, (ulong)hint);
            Hint(1, 1, (ulong)hint);
        }
        _battleWindow = window;
    }

    internal void CloseBattleResponseWindow()
    {
        _battleWindow = null;
        Array.Clear(_hintTiming);
    }
}
