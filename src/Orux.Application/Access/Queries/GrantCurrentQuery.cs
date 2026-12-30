namespace Orux.Application.Access.Queries;

/// <summary>Requests grant current data.</summary>
public sealed record GrantCurrentQuery(string? Id)
    : IQuery<bool>;

internal sealed class GrantCurrentHandler(
    IGrantReader grantReader)
    : ISyncQueryHandler<GrantCurrentQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(GrantCurrentQuery message, CancellationToken cancellation)
    {
        string? id = message.Id;
        return Result<bool>.Success(grantReader.Current(id));
    }
}

internal static class GrantLookup
{
    internal static bool Current(this IGrantReader grants, string? id) =>
        id == null || grants.IsCurrent(id, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
}
