using Orux.Core;

namespace Orux.Application.SessionQueries;

/// <summary>Lists sessions for an owner.</summary>
public sealed record ListSessionsQuery(string Owner, bool Archived)
    : IQuery<List<RunSession>>;

internal sealed class ListSessionsHandler(
    Catalog catalog,
    ISessionStateReader reader)
    : ISyncQueryHandler<ListSessionsQuery, List<RunSession>>
{
    /// <inheritdoc />
    public Result<List<RunSession>> Handle(
        ListSessionsQuery message,
        CancellationToken cancellation)
    {
        return Result<List<RunSession>>.Success(reader.List(
            catalog,
            message.Owner,
            message.Archived));
    }
}
