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

        Span<int> attackers = stackalloc int[7];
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
                if (count == attackers.Length)
                    return null;
                if (action.MonsterSlot is int slot)
                {
                    foreach (int previous in attackers[..count])
                        if (actions[previous].MonsterSlot == slot)
                            return null;
                }
                attackers[count++] = i;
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

    internal static int? Damage(int attack, BotMonster monster) => monster.Position switch
    {
        CardPosition.FaceUpAttack when monster.Attack is >= 0 && monster.Attack < attack => attack - monster.Attack,
        CardPosition.FaceUpDefence when monster.Defense is >= 0 && monster.Defense < attack => 0,
        _ => null
    };
}
