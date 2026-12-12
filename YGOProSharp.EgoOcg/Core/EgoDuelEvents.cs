using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Core;

public enum EgoLpChangeKind
{
    Damage,
    Recover,
    PayCost,
    Set
}

/// <summary>
/// EgoOcg v2 强类型不可变领域事件基类：
/// 核心引擎仅发射领域事件，彻底解耦具体线协议格式（YGOPro 裸流 / EDOPro 分帧 / Web / MCP / 回放均可独立消费）。
/// </summary>
public abstract record EgoDuelEvent;

public sealed record EgoTurnStartedEvent(int TurnNumber, int TurnPlayer) : EgoDuelEvent;
public sealed record EgoPhaseChangedEvent(DuelPhase Phase) : EgoDuelEvent;
public sealed record EgoDeckShuffledEvent(int Player) : EgoDuelEvent;
public sealed record EgoHandShuffledEvent(int Player, IReadOnlyList<EgoCard> HandCards) : EgoDuelEvent;
public sealed record EgoExtraShuffledEvent(int Player, IReadOnlyList<EgoCard> ExtraCards) : EgoDuelEvent;
public sealed record EgoCardsDrawnEvent(int Player, IReadOnlyList<EgoCard> Cards) : EgoDuelEvent;
public sealed record EgoCardMovedEvent(EgoCard Card, uint PreviousInfoLocation, uint CurrentInfoLocation, EgoReason Reason) : EgoDuelEvent
{
    /// <summary>同一次批量操作中实际发生的第一张移动，单卡操作始终为 true。</summary>
    public bool FirstInBatch { get; init; } = true;
}
public sealed record EgoPositionChangedEvent(EgoCard Card, CardPosition PreviousPosition, CardPosition CurrentPosition) : EgoDuelEvent;
public sealed record EgoCardSetEvent(EgoCard Card) : EgoDuelEvent;
public sealed record EgoSummonAnnouncedEvent(EgoCard Card, GameMessage SummonMessage) : EgoDuelEvent;
public sealed record EgoCardSummonedEvent(EgoCard Card, GameMessage SummonMessage) : EgoDuelEvent
{
    public bool AlreadyAnnounced { get; init; }
}
public sealed record EgoLifePointsChangedEvent(int Player, int Amount, int CurrentLifePoints, EgoLpChangeKind Kind, EgoReason Reason = EgoReason.None) : EgoDuelEvent;
public sealed record EgoChainLinkAddedEvent(EgoChainLink Link) : EgoDuelEvent;
public sealed record EgoChainStepEvent(GameMessage StepMessage, int ChainNumber) : EgoDuelEvent;
public sealed record EgoChainEndedEvent() : EgoDuelEvent;
public sealed record EgoAttackAnnouncedEvent(EgoCard Attacker, EgoCard? Target) : EgoDuelEvent;
public sealed record EgoAttackDisabledEvent() : EgoDuelEvent;
public sealed record EgoBattleCalculatedEvent(
    EgoCard Attacker,
    int AttackerAttack,
    int AttackerDefense,
    bool AttackerDestroyed,
    EgoCard? Defender,
    int DefenderAttack,
    int DefenderDefense,
    bool DefenderDestroyed) : EgoDuelEvent;
public sealed record EgoDamageStepEvent(bool IsStart) : EgoDuelEvent;
public sealed record EgoHintEvent(byte HintType, int Player, ulong Data) : EgoDuelEvent;
// 牌堆内部排序只投影位置，禁止携带卡密。
public sealed record EgoDeckReorderedEvent(int Player, int PreviousSequence, int CurrentSequence,
    CardPosition Position, EgoReason Reason, int ReasonPlayer, bool FirstInBatch) : EgoDuelEvent;
public sealed record EgoConfirmCardsEvent(int Player, IReadOnlyList<EgoCard> Cards, bool SkipPanel = false) : EgoDuelEvent;
public sealed record EgoEquipEvent(EgoCard EquipCard, EgoCard TargetCard) : EgoDuelEvent;
public sealed record EgoBecomeTargetEvent(IReadOnlyList<EgoCard> Targets) : EgoDuelEvent;
public sealed record EgoTossCoinEvent(int Player, IReadOnlyList<byte> Results, bool IsDice = false) : EgoDuelEvent;
public sealed record EgoTagSwappedEvent(
    int Player,
    int MainDeckCount,
    IReadOnlyList<EgoCard> ExtraCards,
    int PendulumCount,
    IReadOnlyList<EgoCard> HandCards,
    uint TopDeckCode) : EgoDuelEvent;
public sealed record EgoPromptIssuedEvent(EgoPendingPrompt Prompt) : EgoDuelEvent;
public sealed record EgoRetryEvent() : EgoDuelEvent;
public sealed record EgoDuelEndedEvent(int Winner, EgoWinReason Reason) : EgoDuelEvent;
public sealed record EgoSkillActivatedEvent(int Player, string SkillKey, string SkillName, EgoSkillSpeed Speed, uint WireHintCode) : EgoDuelEvent;
