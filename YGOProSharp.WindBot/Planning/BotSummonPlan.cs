using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>主要阶段的一次通常召唤或规则特殊召唤。召唤是否合法由本次行动菜单决定。</summary>
public sealed class BotSummonPlan
{
    public int Code { get; }
    public int Score { get; }
    public BotActionKind Kind { get; }
    public CardLocation From { get; }
    public BotEffectPlan Trigger { get; }
    public BotMaterialPlan Materials { get; }
    public bool AcceptGenericPrompt { get; init; }
    public Func<BotObservation, bool> CanStart { get; init; }
    public BotInterruptionRisk Risk { get; init; }

    public BotSummonPlan(int code, int score, BotEffectPlan trigger = null,
        BotActionKind kind = BotActionKind.Summon, CardLocation from = CardLocation.Hand,
        BotMaterialPlan materials = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(code);
        if (kind is not (BotActionKind.Summon or BotActionKind.SpecialSummon))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (materials != null && kind != BotActionKind.SpecialSummon)
            throw new ArgumentException("素材计划必须绑定规则特殊召唤。", nameof(materials));
        if (materials?.Kind == BotMaterialKind.Pendulum)
        {
            if (from != CardLocation.SpellZone || trigger != null)
                throw new ArgumentException("灵摆召唤从刻度发动，不能绑定刻度本身的登场诱发。", nameof(from));
        }
        else if (from != CardLocation.Hand && (kind != BotActionKind.SpecialSummon
            || from is not (CardLocation.Grave or CardLocation.Extra)))
            throw new ArgumentOutOfRangeException(nameof(from));
        if (trigger != null && (trigger.SourceCode != code || trigger.SourceLocation != CardLocation.MonsterZone))
            throw new ArgumentException("诱发效果必须属于本次召唤的怪兽。", nameof(trigger));
        Code = code;
        Score = score;
        Kind = kind;
        From = from;
        Trigger = trigger;
        Materials = materials;
    }

    internal bool Matches(BotObservation board, BotAction action) =>
        board.IsMyTurn && board.Phase is DuelPhase.Main1 or DuelPhase.Main2
        && board.Chain == null && board.Selection == null && action.Kind == Kind
        && action.CardCode == Code && action.Location == From && action.IsOpponent == false
        && (From != CardLocation.Hand || board.Hand.Contains(Code))
        && (From != CardLocation.Grave || board.Graveyard.Contains(Code))
        && (From != CardLocation.SpellZone || board.SpellsAndTraps.Contains(Code))
        && CanStart?.Invoke(board) != false;

    internal bool MatchesTrigger(BotObservation board, BotAction action, int slot) =>
        Trigger != null && board.IsMyTurn && board.Phase is DuelPhase.Main1 or DuelPhase.Main2
        && board.Chain is { } window && board.Selection == null
        && MatchesSource(action, slot, window.IsEffectQuestion)
        && board.Monsters.Any(m => m.Code == Code && (m.Position & CardPosition.FaceUp) != 0);

    internal bool MatchesSource(BotAction action, int slot, bool isEffectQuestion) =>
        action is { Kind: BotActionKind.Chain, Location: CardLocation.MonsterZone, IsOpponent: false }
        && action.CardCode == Code && action.MonsterSlot == slot
        && (isEffectQuestion && action.Description == 221
            ? AcceptGenericPrompt : action.Description == Trigger.Description);
}
