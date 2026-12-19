using YGOProSharp.Bot.Client;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Protocol.Prompts;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Bot.Mcp;

public sealed record McpPendingPromptView(
    PromptTicket Ticket,
    DuelMessageId MessageId,
    DuelWireFormat WireFormat,
    DuelPrompt? DecodedPrompt,
    EphemeralCardSelectionPrompt? CardSelection);

/// <summary>
/// 外部 AI / MCP 代理零特权席位桥接器（McpSeatBridge）。
/// 复用全仓唯一 SeatProtocolClient，绝不包含任何内置 LLM SDK 或出站模型调用，
/// 外部代理仅能观测经 SeatViewProjector 脱敏后的盘面并凭有效 PromptTicket 提交合法应答。
/// </summary>
public sealed class McpSeatBridge(SeatProtocolClient client)
{
    public SeatProtocolClient Client { get; } = client ?? throw new ArgumentNullException(nameof(client));

    public SeatClientObservation GetSanitizedObservation() => Client.GetObservationSnapshot();

    public McpPendingPromptView? GetPendingPrompt()
    {
        PendingClientPrompt? active = Client.ActivePromptDetail;
        if (active is null)
        {
            return null;
        }

        if (active.MessageId is DuelMessageId.SelectCard or DuelMessageId.SelectTribute)
        {
            EphemeralCardSelectionPrompt sel = EphemeralCardSelectionPrompt.DecodeSelectCard(active.SanitizedBody.Span, active.WireFormat);
            return new McpPendingPromptView(active.Ticket, active.MessageId, active.WireFormat, DecodedPrompt: null, CardSelection: sel);
        }

        DuelPrompt decoded = DuelPromptDecoder.Decode(active.MessageId, active.SanitizedBody.Span, active.WireFormat);
        return new McpPendingPromptView(active.Ticket, active.MessageId, active.WireFormat, DecodedPrompt: decoded, CardSelection: null);
    }

    public ValueTask SubmitPromptResponseAsync(
        PromptTicket ticket,
        ReadOnlyMemory<byte> rawEngineResponse,
        CancellationToken cancellationToken = default) =>
        Client.SubmitResponseAsync(ticket, rawEngineResponse, cancellationToken);
}
