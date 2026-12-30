namespace Orux.Application.Brain.Queries;

/// <summary>Requests brain history data.</summary>
public sealed record BrainHistoryQuery(string Thread, string? EventId)
    : IQuery<BrainReceipt[]>;

internal sealed class BrainHistoryHandler(
    IBrainReader brainReader)
    : ISyncQueryHandler<BrainHistoryQuery, BrainReceipt[]>
{
    /// <inheritdoc />
    public Result<BrainReceipt[]> Handle(BrainHistoryQuery message, CancellationToken cancellation)
    {
        return Result<BrainReceipt[]>.Success(
            brainReader.BrainHistory(message.Thread, message.EventId)
            .AsEnumerable().Reverse().ToArray());
    }
}
