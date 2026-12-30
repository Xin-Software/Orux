namespace Orux.Application.Runs.Queries;

internal sealed record FindPriorRunQuery(
    string Owner,
    string Key,
    string Fingerprint) : IQuery<Run?>;

internal sealed class FindPriorRunHandler(IRunReader reader)
    : ISyncQueryHandler<FindPriorRunQuery, Run?>
{
    /// <inheritdoc />
    public Result<Run?> Handle(FindPriorRunQuery query, CancellationToken cancellation)
    {
        PriorSubmission? prior = reader.Prior(query.Owner, query.Key);
        return prior != null && prior.Fingerprint != query.Fingerprint
            ? Result<Run?>.Failure(new RequestError(409, "idempotency_conflict"))
            : Result<Run?>.Success(prior?.Run);
    }
}
