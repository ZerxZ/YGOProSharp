namespace WindBot;

/// <summary>可独立组合的基础战术。由宿主显式选择，默认保留卡组执行器的优先级。</summary>
public static class BotSkills
{
    public static int? SummonStrongest(BotObservation board, BotAction action) =>
        action.Kind == BotActionKind.Summon ? action.Attack : null;

    /// <summary>只在已知能越过对手全部怪兽的战斗数值时建议通常召唤。</summary>
    public static int? SummonOverOpponent(BotObservation board, BotAction action)
    {
        if (action.Kind != BotActionKind.Summon || board.OpponentMonsters.IsEmpty)
            return null;
        return action.Attack > BotEvaluation.From(board).StrongestOpponent ? action.Attack : null;
    }

    public static int? DirectAttack(BotObservation board, BotAction action) =>
        action.Kind == BotActionKind.Attack && action.CanDirectAttack && board.OpponentMonsters.IsEmpty
            ? action.Attack : null;

    /// <summary>仅对指定时点提示中的卡给出建议，例如检索或回收。</summary>
    public static BotSkill PreferCard(int code, int hint, int score = 100) =>
        (board, action) => action.Kind == BotActionKind.SelectCard && action.CardCode == code
            && board.Selection?.Hint == hint ? score : null;

    public static BotSkill ChainEffect(int code, int? description = null, int score = 100) =>
        (_, action) => action.Kind == BotActionKind.Chain && action.CardCode == code
            && (description == null || action.Description == description) ? score : null;
}
