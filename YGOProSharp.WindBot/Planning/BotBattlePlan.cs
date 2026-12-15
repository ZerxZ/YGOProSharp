using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>当前宣言的建议。目标下标属于本次 OpponentMonsters 快照，直攻时为空。</summary>
public readonly record struct BotAttackIntent(int? TargetIndex, int? TargetSlot, int Damage, long ProjectedDamage,
    int MonstersDefeated)
{
    public bool Direct => TargetIndex == null;

    /// <summary>仅在引擎发来攻击对象询问时调用。按新数值复核原格位，失效时选择其他有利的合法目标。</summary>
    public int? PickTarget(int attack, int opponentLifePoints, ReadOnlySpan<BotMonster> candidates)
    {
        int? preferred = null, best = null;
        int bestDamage = -1;
        for (int i = 0; i < candidates.Length; i++)
        {
            if (BotBattlePlan.Damage(attack, candidates[i]) is not int damage)
                continue;
            if (damage >= opponentLifePoints)
                return i;
            if (TargetSlot != null && candidates[i].Slot == TargetSlot)
                preferred = i;
            if (damage > bestDamage)
            {
                best = i;
                bestDamage = damage;
            }
        }
        return preferred ?? best;
    }
}

/// <summary>按公开战斗数值比较本轮的攻击顺序。每轮只执行第一步，不假设卡片效果一定生效。</summary>
public sealed class BotBattlePlan(int score = 100)
{
    public int Score { get; } = score;
    /// <summary>可选。仅在主要阶段 1 的合法菜单中考虑进入战斗阶段。</summary>
    public int? EnterBattleScore { get; init; }

    public BotDecision? Decide(BotObservation board, ReadOnlySpan<BotAction> actions)
    {
        ArgumentNullException.ThrowIfNull(board);
        if (!board.IsMyTurn || board.Chain != null || board.Selection != null)
            return null;
        if (board.Phase == DuelPhase.Main1 && EnterBattleScore is int enter
            && board.Monsters.Any(m => m.Position == CardPosition.FaceUpAttack && m.Attack > 0))
        {
            for (int i = 0; i < actions.Length; i++)
                if (actions[i].Kind == BotActionKind.BattlePhase)
                    return new(i, enter);
        }
        if (board.Phase is not (DuelPhase.Battle or DuelPhase.BattleStep or DuelPhase.BattleStart)
            || board.OpponentMonsters.Length > 7 || board.OpponentLifePoints <= 0)
            return null;

        Span<BattleSearch.Choice> attackers = stackalloc BattleSearch.Choice[7];
        int count = 0;
        int? main2 = null, end = null;
        for (int i = 0; i < actions.Length; i++)
        {
            var action = actions[i];
            if (action.Kind == BotActionKind.MainPhaseTwo)
                main2 ??= i;
            else if (action.Kind == BotActionKind.EndPhase)
                end ??= i;
            else if (action is { Kind: BotActionKind.Attack, Attack: > 0, IsOpponent: not true,
                Location: null or CardLocation.MonsterZone })
            {
                if (!IncludeAttacker(actions, i, attackers, ref count))
                    return null;
            }
        }

        var defenders = board.OpponentMonsters;
        var best = BattleSearch.Find(actions, attackers[..count], defenders.AsSpan(), board.OpponentLifePoints);
        if (best.Index < 0)
            return (main2 ?? end) is int exit ? new BotDecision(exit, Score) : null;
        return new BotDecision(best.Index, Score)
        {
            Attack = new BotAttackIntent(best.Target, best.Target is int defender ? defenders[defender].Slot : null,
                best.Damage, best.Total, best.Defeated)
        };
    }

    // 同一格只能用一次。保留首个攻击选项和首个获准直攻的选项，避免把两种宣言当作两只怪兽。
    private static bool IncludeAttacker(ReadOnlySpan<BotAction> actions, int index,
        Span<BattleSearch.Choice> attackers, ref int count)
    {
        ref readonly var action = ref actions[index];
        if (action.MonsterSlot is int slot)
        {
            for (int i = 0; i < count; i++)
            {
                ref var choice = ref attackers[i];
                ref readonly var previous = ref actions[choice.Index];
                if (previous.MonsterSlot != slot)
                    continue;
                if (previous.CardCode != action.CardCode || previous.Attack != action.Attack)
                    return false;
                if (choice.DirectIndex < 0 && action.CanDirectAttack)
                    choice = choice with { DirectIndex = index };
                return true;
            }
        }

        if (count == attackers.Length)
            return false;
        attackers[count++] = new(index, action.CanDirectAttack ? index : -1);
        return true;
    }

    internal static int? Damage(int attack, BotMonster monster) => monster.Position switch
    {
        CardPosition.FaceUpAttack when monster.Attack is >= 0 && monster.Attack < attack => attack - monster.Attack,
        CardPosition.FaceUpDefence when monster.Defense is >= 0 && monster.Defense < attack => 0,
        _ => null
    };
}
