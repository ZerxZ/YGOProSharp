using System.Buffers;
using System.Numerics;

namespace WindBot;

/// <summary>单次战斗搜索。两个七位掩码拼成下标，保存此轮已经算过的局面，不跨询问缓存。</summary>
internal readonly ref struct BattleSearch
{
    internal readonly record struct Line(int Index, int? Target, int Damage, long Total, int Defeated)
    {
        internal static readonly Line Empty = new(-1, null, 0, 0, 0);

        // 立即直攻击胜 > 立即战斗击胜 > 本轮预计可胜 > 其他。完全同分保留菜单顺序。
        private int WinPriority(int life) => Damage >= life ? (Target == null ? 3 : 2) : Total >= life ? 1 : 0;

        internal bool Beats(in Line other, int life)
        {
            int priority = WinPriority(life), previous = other.WinPriority(life);
            if (priority != previous)
                return priority > previous;
            if (Defeated != other.Defeated)
                return Defeated > other.Defeated;
            if (Total != other.Total)
                return Total > other.Total;
            return Damage != other.Damage ? Damage > other.Damage : Index < other.Index;
        }
    }

    internal readonly record struct Choice(int Index, int DirectIndex);
    private readonly record struct Attacker(Choice Choice, int Attack, int Targets);
    private readonly ReadOnlySpan<Attacker> _attackers;
    private readonly ReadOnlySpan<int> _damage;
    private readonly int _defenderCount;
    private readonly int _life;
    private readonly Span<Line> _memo;
    private readonly Span<uint> _visited;

    private BattleSearch(ReadOnlySpan<Attacker> attackers, ReadOnlySpan<int> damage, int defenderCount,
        int life, Span<Line> memo, Span<uint> visited)
    {
        _attackers = attackers;
        _damage = damage;
        _defenderCount = defenderCount;
        _life = life;
        _memo = memo;
        _visited = visited;
    }

    internal static Line Find(ReadOnlySpan<BotAction> actions, ReadOnlySpan<Choice> choices,
        ReadOnlySpan<BotMonster> defenders, int life)
    {
        if (choices.IsEmpty)
            return Line.Empty;

        // 同一对怪兽的战斗数值在本次快照中固定，未公开或无法击破的目标不进入掩码。
        Span<Attacker> attackers = stackalloc Attacker[choices.Length];
        Span<int> damage = stackalloc int[choices.Length * defenders.Length];
        for (int a = 0; a < choices.Length; a++)
        {
            ref readonly var action = ref actions[choices[a].Index];
            int attack = action.Attack.Value;
            int targets = 0;
            for (int d = 0; d < defenders.Length; d++)
            {
                if (BotBattlePlan.Damage(attack, defenders[d]) is not int value)
                    continue;
                damage[a * defenders.Length + d] = value;
                targets |= 1 << d;
            }
            attackers[a] = new(choices[a], attack, targets);
        }

        // 小场面直接用栈。大场面租用纯数值表，只读取本次已写入的项，最多 2^14 个状态。
        int size = 1 << (choices.Length + defenders.Length);
        Span<uint> visited = stackalloc uint[(size + 31) / 32];
        visited.Clear();
        Line[] rented = null;
        Span<Line> memo = size <= 128 ? stackalloc Line[size] : (rented = ArrayPool<Line>.Shared.Rent(size));
        try
        {
            var search = new BattleSearch(attackers, damage, defenders.Length, life, memo, visited);
            return search.Solve((1 << choices.Length) - 1, (1 << defenders.Length) - 1);
        }
        finally
        {
            if (rented != null)
                ArrayPool<Line>.Shared.Return(rented);
        }
    }

    private Line Solve(int ready, int remaining)
    {
        if (ready == 0)
            return Line.Empty;
        int key = (ready << _defenderCount) | remaining;
        ref uint word = ref _visited[key >> 5];
        uint bit = 1u << (key & 31);
        if ((word & bit) != 0)
            return _memo[key];

        var best = Line.Empty;
        // 每次取最低有效位，保持原始候选顺序。每条路线最多递归七层。
        for (int available = ready; available != 0; available &= available - 1)
        {
            int a = BitOperations.TrailingZeroCount((uint)available);
            var attacker = _attackers[a];
            int rest = ready ^ (1 << a);
            // 清场后仅估算后续直攻。当前宣言仍须由引擎菜单授权。
            if (attacker.Choice.DirectIndex >= 0 || remaining == 0 && _defenderCount != 0)
            {
                var tail = Solve(rest, remaining);
                int index = attacker.Choice.DirectIndex >= 0 ? attacker.Choice.DirectIndex : attacker.Choice.Index;
                var line = new Line(index, null, attacker.Attack, attacker.Attack + tail.Total, tail.Defeated);
                if (line.Beats(best, _life))
                    best = line;
            }
            for (int targets = remaining & attacker.Targets; targets != 0; targets &= targets - 1)
            {
                int d = BitOperations.TrailingZeroCount((uint)targets);
                int damage = _damage[a * _defenderCount + d];
                var tail = Solve(rest, remaining ^ (1 << d));
                var line = new Line(attacker.Choice.Index, d, damage, damage + tail.Total, tail.Defeated + 1);
                if (line.Beats(best, _life))
                    best = line;
            }
        }
        word |= bit;
        return _memo[key] = best;
    }
}
