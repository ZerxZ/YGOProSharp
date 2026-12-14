namespace WindBot;

/// <summary>可独立组合的基础战术。由宿主显式选择，默认保留卡组执行器的优先级。</summary>
public static class BotSkills
{
    public static int? SummonStrongest(BotObservation board, BotAction action) =>
        action.Kind == BotActionKind.Summon ? action.Attack : null;

    public static int? DirectAttack(BotObservation board, BotAction action) =>
        action.Kind == BotActionKind.Attack && action.CanDirectAttack && board.OpponentMonsters.IsEmpty
            ? action.Attack : null;
}
