using Orux.Core;

namespace Orux.Application.ExecutionQueries;

/// <summary>Requests working checkpoint data.</summary>
public sealed record WorkingCheckpointQuery(BrainReceipt Item)
    : IQuery<object?>;

internal sealed class WorkingCheckpointHandler(
    LedgerStorage writer,
    LedgerConversation ledger)
    : IQueryHandler<WorkingCheckpointQuery, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(WorkingCheckpointQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            if (ledger.CurrentCheckpoint(item) is not { } note)
                return Result<object?>.Success(null);
            if (note.Body.Length == 0)
                return Result<object?>.Success(new { revision = note.Revision });
            return Result<object?>.Success(
                new { eventId = note.EventId, text = note.Body, revision = note.Revision });
        }
    }
}
