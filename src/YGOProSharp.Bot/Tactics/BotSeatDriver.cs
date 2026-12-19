using YGOProSharp.Bot.Client;

namespace YGOProSharp.Bot.Tactics;

/// <summary>
/// 声明式 Bot 席位驱动器。
/// 严格通过 SeatProtocolClient 零特权消费询问并回发应答，支持单机人机与多 Bot 并发自博弈。
/// </summary>
public sealed class BotSeatDriver(SeatProtocolClient client, IDeckTactic tactic, bool enablePartnerProtection = false)
{
    public SeatProtocolClient Client { get; } = client ?? throw new ArgumentNullException(nameof(client));
    public IDeckTactic Tactic { get; } = tactic ?? throw new ArgumentNullException(nameof(tactic));
    public bool EnablePartnerProtection { get; } = enablePartnerProtection;
    public int DecisionsSubmitted { get; private set; }

    public async ValueTask<bool> RespondToPendingPromptAsync(CancellationToken cancellationToken = default)
    {
        PendingClientPrompt? prompt = Client.ActivePromptDetail;
        if (prompt is null)
        {
            return false;
        }

        SeatClientObservation obs = Client.GetObservationSnapshot();
        int ownLp = Client.LogicalTeamSide == 0 ? obs.Team0LifePoints : obs.Team1LifePoints;
        int oppLp = Client.LogicalTeamSide == 0 ? obs.Team1LifePoints : obs.Team0LifePoints;

        var ctx = new BotDecisionContext(
            Ticket: prompt.Ticket,
            TurnNumber: obs.TurnNumber,
            OwnTeamLifePoints: ownLp,
            OpponentTeamLifePoints: oppLp,
            IsPartnerProtectedTurn: EnablePartnerProtection,
            WireFormat: prompt.WireFormat,
            MessageId: prompt.MessageId,
            OwnTeamSide: Client.LogicalTeamSide,
            Catalog: Client.Catalog,
            Observation: obs);

        ReadOnlyMemory<byte> answer = Tactic.DecideResponse(ctx, prompt.SanitizedBody.Span);
        await Client.SubmitResponseAsync(prompt.Ticket, answer, cancellationToken).ConfigureAwait(false);
        DecisionsSubmitted++;
        return true;
    }

    public async Task RunUntilDuelEndsAsync(CancellationToken cancellationToken = default)
    {
        while (!Client.IsDuelEnded && !cancellationToken.IsCancellationRequested)
        {
            PendingClientPrompt? next = await Client.ReceiveNextPromptAsync(cancellationToken).ConfigureAwait(false);
            if (next is null)
            {
                break;
            }

            await RespondToPendingPromptAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
