using static Orux.Application.Ledger.ConversationAttention;

namespace Orux.Application.BrainQueries;

/// <summary>Requests integration stimulus data.</summary>
public sealed record IntegrationStimulusQuery(
    BrainReceipt Item,
    int Limit)
    : IQuery<string>;

internal sealed class IntegrationStimulusHandler(
    IBrainReader brainReader,
    ILedgerReader ledgerReader,
    BrainStimulus ledger)
    : ISyncQueryHandler<IntegrationStimulusQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(IntegrationStimulusQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            var history =
                brainReader.IntegrationStimulus(
                    message.Item.ConversationId,
                    message.Limit)
                    .Select(row => new { message = row.Message, reply = row.Reply });
            return Result<string>.Success(ledger.Stimulus(message.Item, RecentTurns(history), []));
        }
    }
}
