using YGOProSharp.Bot.Client;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Bot.Tactics;

/// <summary>声明式战术决策上下文，仅包含当前席位经战争迷雾脱敏后的合法可见信息。</summary>
public sealed record BotDecisionContext(
    PromptTicket Ticket,
    int TurnNumber,
    int OwnTeamLifePoints,
    int OpponentTeamLifePoints,
    bool IsPartnerProtectedTurn,
    DuelWireFormat WireFormat = DuelWireFormat.ModernTlv,
    DuelMessageId MessageId = default,
    byte OwnTeamSide = 0,
    CardCatalogSnapshot? Catalog = null,
    SeatClientObservation? Observation = null);

/// <summary>
/// 轻量声明式 Bot 战术策略契约（彻底替代旧版 11.7 万行过程式 Decks/*.cs 遗产代码）。
/// </summary>
public interface IDeckTactic
{
    string TacticId { get; }
    ReadOnlyMemory<byte> DecideResponse(BotDecisionContext context, ReadOnlySpan<byte> legalPromptPayload);
}
