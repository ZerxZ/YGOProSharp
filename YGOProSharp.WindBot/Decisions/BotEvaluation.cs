using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>仅统计当前可见资源。场上攻击力合计不代表能造成的伤害。</summary>
public readonly record struct BotEvaluation(
    int CardBalance, long OwnAttackPower, long OpponentAttackPower, int? StrongestOpponent, int HiddenMonsters)
{
    public static BotEvaluation From(BotObservation board)
    {
        ArgumentNullException.ThrowIfNull(board);
        int balance = board.Hand.Length + board.Monsters.Length + board.SpellsAndTraps.Length
            - board.OpponentHandCount - board.OpponentMonsters.Length - board.OpponentSpellCount;
        int? strongest = 0;
        int hidden = 0;
        foreach (var monster in board.OpponentMonsters)
        {
            if ((monster.Position & CardPosition.FaceDown) != 0)
                hidden++;
            int? stat = monster.Position switch
            {
                CardPosition.FaceUpAttack => monster.Attack,
                CardPosition.FaceUpDefence => monster.Defense,
                _ => null
            };
            strongest = strongest.HasValue && stat is >= 0 ? Math.Max(strongest.Value, stat.Value) : null;
        }
        return new(balance, AttackPower(board.Monsters), AttackPower(board.OpponentMonsters), strongest, hidden);
    }

    private static long AttackPower(IEnumerable<BotMonster> monsters) =>
        monsters.Where(m => m.Position == CardPosition.FaceUpAttack && m.Attack is > 0)
            .Sum(m => (long)m.Attack.Value);
}
