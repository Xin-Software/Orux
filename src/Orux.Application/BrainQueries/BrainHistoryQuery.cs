using static Orux.Application.Ledger.BrainInbox;
using Orux.Core;

namespace Orux.Application.BrainQueries;

/// <summary>Requests brain history data.</summary>
public sealed record BrainHistoryQuery(string Thread, string? EventId)
    : IQuery<BrainReceipt[]>;

internal sealed class BrainHistoryHandler(
    BrainTables brainTables,
    LedgerStorage writer)
    : IQueryHandler<BrainHistoryQuery, BrainReceipt[]>
{
    /// <inheritdoc />
    public Result<BrainReceipt[]> Handle(BrainHistoryQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<BrainReceipt[]>.Success(
                brainTables.BrainInbox.BrainHistory(message.Thread, message.EventId)
                .Select(Receipt).ToList().AsEnumerable().Reverse().ToArray());
    }
}
