namespace Orux.Application.ExecutionQueries;

internal sealed record ReceiptQuery(string Run, string Visit)
    : IQuery<string?>;

internal sealed class ReceiptHandler(
    ICheckpointReader ledger)
    : ISyncQueryHandler<ReceiptQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(ReceiptQuery message, CancellationToken cancellation)
    {
        return Result<string?>.Success(
            ledger.GetReceipt(message.Run, message.Visit));
    }
}
