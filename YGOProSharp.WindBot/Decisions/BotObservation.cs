using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>按当前执子者的视角构造。只包含己方手牌、公开怪兽与计数。</summary>
public sealed record BotObservation(
    int Turn, DuelPhase Phase, int LifePoints, int OpponentLifePoints,
    ImmutableArray<int> Hand, int OpponentHandCount,
    ImmutableArray<BotMonster> Monsters, ImmutableArray<BotMonster> OpponentMonsters)
{
    public BotChainWindow? Chain { get; init; }
    public BotCardSelection? Selection { get; init; }
}

public readonly record struct BotChainWindow(int Timing, bool CanPass, int ChainLength, bool? LastByOpponent);

/// <summary>逐步选择时 Min、Max 表示整体要求。本次只能选一张或显式结束。</summary>
public readonly record struct BotCardSelection(int Hint, int Min, int Max, bool CanCancel = false,
    bool Stepwise = false, bool CanFinish = false, int SelectedCount = 0)
{
    internal BotActionKind? StopKind => Stepwise && CanFinish ? BotActionKind.FinishSelection
        : CanCancel ? BotActionKind.CancelSelection : null;
}

/// <summary>里侧怪兽保留占位，未知的卡号和数值为 null。</summary>
public readonly record struct BotMonster(int? Code, int? Attack, int? Defense, CardPosition Position);

public enum BotActionKind
{
    Summon, SpecialSummon, Reposition, SetMonster, SetSpell, Activate,
    Attack, BattlePhase, MainPhaseTwo, EndPhase,
    Chain, PassChain, SelectCard, CancelSelection, FinishSelection
}

/// <summary>一次询问中的一个可选动作。同卡同效果可能多次出现，按列表索引区分。</summary>
public readonly record struct BotAction(
    BotActionKind Kind, int? CardCode = null, int? Attack = null,
    int? Description = null, bool CanDirectAttack = false)
{
    public bool IsForced { get; init; }
    public CardLocation? Location { get; init; }
    public bool? IsOpponent { get; init; }
}

/// <summary>仅包含战术建议的合法动作。预览时由原卡组执行器实际响应。</summary>
public sealed record BotSuggestion(BotObservation Board, ImmutableArray<BotAction> Actions);

public readonly record struct BotDecision(int ActionIndex, int Score);
