namespace WindBot.Game.AI;

/// <summary>按对局记录限时效果。只保存剩余回合和原卡号，不持有卡片或场地。</summary>
internal sealed class TurnRestrictions
{
    private readonly HashSet<int> _crossout = [];
    private HashSet<int> _calledThisTurn = [];
    private HashSet<int> _calledLastTurn = [];
    private int _shifterTurns;
    private int _mistakenArrestTurns;

    internal bool ShifterActive => _shifterTurns > 0;
    internal bool MistakenArrestActive => _mistakenArrestTurns > 0;

    internal void ApplyShifter() => _shifterTurns = 2;

    internal void ApplyMistakenArrest(bool onOpponentTurn) =>
        _mistakenArrestTurns = Math.Max(_mistakenArrestTurns, onOpponentTurn ? 3 : 2);

    internal void ApplyCrossout(int code) => _crossout.Add(code);
    internal void ApplyCalledBy(int code) => _calledThisTurn.Add(code);

    internal int CalledByTurns(int code) =>
        _calledThisTurn.Contains(code) ? 2 : _calledLastTurn.Contains(code) ? 1 : 0;

    internal bool IsNegated(int code) => _crossout.Contains(code) || CalledByTurns(code) != 0;

    internal void StartTurn(int turn)
    {
        _crossout.Clear();
        // 墓穴的指名者持续到下回合结束。交换两个集合，过期的卡号不再参与后续查询。
        (_calledLastTurn, _calledThisTurn) = (_calledThisTurn, _calledLastTurn);
        _calledThisTurn.Clear();
        if (turn <= 1)
        {
            _calledLastTurn.Clear();
            _shifterTurns = _mistakenArrestTurns = 0;
            return;
        }

        _shifterTurns = Math.Max(0, _shifterTurns - 1);
        _mistakenArrestTurns = Math.Max(0, _mistakenArrestTurns - 1);
    }
}
