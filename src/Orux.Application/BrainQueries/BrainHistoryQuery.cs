namespace Orux.Application.BrainQueries;

/// <summary>Requests brain history data.</summary>
public sealed record BrainHistoryQuery(string Thread, string? EventId)
    : IQuery<BrainReceipt[]>;

internal sealed class BrainHistoryHandler(
    IBrainReader brainReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<BrainHistoryQuery, BrainReceipt[]>
{
    /// <inheritdoc />
    public Result<BrainReceipt[]> Handle(BrainHistoryQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<BrainReceipt[]>.Success(
                brainReader.BrainHistory(message.Thread, message.EventId)
                .AsEnumerable().Reverse().ToArray());
    }
}
