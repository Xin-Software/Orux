namespace Orux.Application.GrantQueries;

/// <summary>Requests grant current data.</summary>
public sealed record GrantCurrentQuery(string? Id)
    : IQuery<bool>;

internal sealed class GrantCurrentHandler(
    IGrantReader grantReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<GrantCurrentQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(GrantCurrentQuery message, CancellationToken cancellation)
    {
        string? id = message.Id;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(id == null || grantReader.IsCurrent(
                                id,
                                DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
    }
}
