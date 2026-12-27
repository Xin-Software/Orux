namespace Orux.Application.RunQueries;

internal sealed record GetRunQuery(string Owner, string Id) : IQuery<Run>;

internal sealed class GetRunHandler(IRunReader reader) : ISyncQueryHandler<GetRunQuery, Run>
{
    /// <inheritdoc />
    public Result<Run> Handle(GetRunQuery query, CancellationToken cancellation) =>
        reader.Get(query.Owner, query.Id) is { } run
            ? Result<Run>.Success(run)
            : Result<Run>.Failure(new RequestError(404, "unknown_run"));
}
