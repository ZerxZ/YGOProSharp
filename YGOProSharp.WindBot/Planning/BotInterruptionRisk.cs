using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>可选的保守评分。三类信号分别至多扣一次分，未知卡不作卡号推断。</summary>
public sealed class BotInterruptionRisk
{
    private readonly int _hand;
    private readonly int _set;
    private readonly int _visible;
    private readonly ImmutableHashSet<int> _threats;

    public BotInterruptionRisk(int handPenalty = 0, int setPenalty = 0, int visiblePenalty = 0,
        params int[] threatCodes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(handPenalty);
        ArgumentOutOfRangeException.ThrowIfNegative(setPenalty);
        ArgumentOutOfRangeException.ThrowIfNegative(visiblePenalty);
        ArgumentNullException.ThrowIfNull(threatCodes);
        if (threatCodes.Any(code => code <= 0) || visiblePenalty > 0 && threatCodes.Length == 0)
            throw new ArgumentException("公开威胁需要指定有效卡号。", nameof(threatCodes));
        _hand = handPenalty;
        _set = setPenalty;
        _visible = visiblePenalty;
        _threats = [.. threatCodes];
    }

    public int Adjust(BotObservation board, int score)
    {
        ArgumentNullException.ThrowIfNull(board);
        long value = score;
        if (board.OpponentHandCount > 0)
            value -= _hand;
        if (board.OpponentSetSpellCount > 0)
            value -= _set;
        if (_visible > 0 && (board.OpponentActiveSpells.Any(_threats.Contains)
            || board.OpponentMonsters.Any(m => !m.IsDisabled && (m.Position & CardPosition.FaceUp) != 0
                && m.Code is int id && _threats.Contains(id))))
            value -= _visible;
        return (int)Math.Max(int.MinValue, value);
    }
}
