using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>按当前执子者的视角构造。手牌和魔陷明细只含己方，卡组仅提供无序计数。</summary>
public sealed record BotObservation(
    int Turn, DuelPhase Phase, int LifePoints, int OpponentLifePoints,
    ImmutableArray<int> Hand, int OpponentHandCount,
    ImmutableArray<BotMonster> Monsters, ImmutableArray<BotMonster> OpponentMonsters)
{
    public bool IsMyTurn { get; init; }
    public ImmutableArray<int> SpellsAndTraps { get; init; } = [];
    public ImmutableArray<int> Graveyard { get; init; } = [];
    public int OpponentSpellCount { get; init; }
    public int OpponentSetSpellCount { get; init; }
    /// <summary>仅包含对方表侧且未被标为无效的魔陷。盖卡只计数。</summary>
    public ImmutableArray<int> OpponentActiveSpells { get; init; } = [];

    /// <summary>仅己方的无序剩余张数。追踪不可靠时为空。</summary>
    public ImmutableDictionary<int, int> RemainingDeck { get; init; } = ImmutableDictionary<int, int>.Empty;

    public BotChainWindow? Chain { get; init; }
    public BotCardSelection? Selection { get; init; }
}

public readonly record struct BotChainWindow(int Timing, bool CanPass, int ChainLength, bool? LastByOpponent)
{
    /// <summary>单个诱发效果的是否发动询问。Classic 的通用提示 221 并非实际效果编号。</summary>
    public bool IsEffectQuestion { get; init; }
}

/// <summary>逐步选择时 Min、Max 表示整体要求。本次只能选一张或显式结束。</summary>
public readonly record struct BotCardSelection(int Hint, int Min, int Max, bool CanCancel = false,
    bool Stepwise = false, bool CanFinish = false, int SelectedCount = 0)
{
    internal BotActionKind? StopKind => Stepwise && CanFinish ? BotActionKind.FinishSelection
        : CanCancel ? BotActionKind.CancelSelection : null;
}

/// <summary>里侧怪兽保留占位，未知的卡号和数值为 null。</summary>
public readonly record struct BotMonster(int? Code, int? Attack, int? Defense, CardPosition Position)
{
    public bool IsDisabled { get; init; }
    public int? Slot { get; init; }
}

public enum BotActionKind
{
    Summon, SpecialSummon, Reposition, SetMonster, SetSpell, Activate,
    Attack, BattlePhase, MainPhaseTwo, EndPhase,
    Chain, PassChain, SelectCard, CancelSelection, FinishSelection,
    AcceptEffect, DeclineEffect
}

/// <summary>一次询问中的一个可选动作。同卡同效果可能多次出现，按列表索引区分。</summary>
public readonly record struct BotAction(
    BotActionKind Kind, int? CardCode = null, int? Attack = null,
    int? Description = null, bool CanDirectAttack = false)
{
    public bool IsForced { get; init; }
    /// <summary>用于区分己方怪兽区发动、连锁或攻击候选的不同副本。</summary>
    public int? MonsterSlot { get; init; }
    public CardLocation? Location { get; init; }
    public bool? IsOpponent { get; init; }
}

/// <summary>仅包含战术建议的合法动作。预览时由原卡组执行器实际响应。</summary>
public sealed record BotSuggestion(BotObservation Board, ImmutableArray<BotAction> Actions)
{
    public BotSearchIntent Search { get; init; }
    public BotEffectIntent Effect { get; init; }
    public BotSummonPlan Summon { get; init; }
    public BotAttackIntent? Attack { get; init; }
}

public readonly record struct BotDecision(int ActionIndex, int Score)
{
    public BotSearchIntent Search { get; init; }
    public BotEffectIntent Effect { get; init; }
    public BotSummonPlan Summon { get; init; }
    public BotAttackIntent? Attack { get; init; }
}
