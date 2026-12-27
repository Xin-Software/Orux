namespace Orux.Application.GrantQueries;

/// <summary>Requests grant current data.</summary>
public sealed record GrantCurrentQuery(string? Id)
    : IQuery<bool>;

internal sealed class GrantCurrentHandler(
    GrantTables grantTables,
    LedgerStorage writer)
    : IQueryHandler<GrantCurrentQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(GrantCurrentQuery message, CancellationToken cancellation)
    {
        string? id = message.Id;
        lock (writer.Sync)
            return Result<bool>.Success(id == null || grantTables.BearerGrants.ReadGrantCurrent(
                                id,
                                DateTimeOffset.UtcNow.ToUnixTimeSeconds()) != null);
    }
}
