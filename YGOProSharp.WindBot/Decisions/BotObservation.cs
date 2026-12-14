using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot;

/// <summary>按当前执子者的视角构造。只包含己方手牌、公开怪兽与计数。</summary>
public sealed record BotObservation(
    int Turn, DuelPhase Phase, int LifePoints, int OpponentLifePoints,
    ImmutableArray<int> Hand, int OpponentHandCount,
    ImmutableArray<BotMonster> Monsters, ImmutableArray<BotMonster> OpponentMonsters);

/// <summary>里侧怪兽保留占位，未知的卡号和数值为 null。</summary>
public readonly record struct BotMonster(int? Code, int? Attack, int? Defense, CardPosition Position);

public enum BotActionKind
{
    Summon, SpecialSummon, Reposition, SetMonster, SetSpell, Activate,
    Attack, BattlePhase, MainPhaseTwo, EndPhase
}

/// <summary>一次询问中的一个可选动作。同卡同效果可能多次出现，按列表索引区分。</summary>
public readonly record struct BotAction(
    BotActionKind Kind, int? CardCode = null, int? Attack = null,
    int? Description = null, bool CanDirectAttack = false);

public readonly record struct BotDecision(int ActionIndex, int Score);
