using Orux.Core;
using static Orux.Application.Ledger.ConversationAttention;

namespace Orux.Application.BrainQueries;

internal sealed record IntegrationStimulusQuery(
    BrainReceipt Item,
    int Limit)
    : IQuery<string>;

internal sealed class IntegrationStimulusHandler(
    BrainTables brainTables,
    LedgerStorage writer,
    BrainStimulus ledger)
    : IQueryHandler<IntegrationStimulusQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(IntegrationStimulusQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
        {
            var history =
                brainTables.BrainInbox.IntegrationStimulus(
                    message.Item.ConversationId,
                    message.Limit)
                    .Select(row => new { message = row.Message, reply = row.Reply });
            return Result<string>.Success(ledger.Stimulus(message.Item, RecentTurns(history), []));
        }
    }
}
