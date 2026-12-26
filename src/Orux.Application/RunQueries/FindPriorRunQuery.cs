using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record FindPriorRunQuery(
    string Owner,
    string Key,
    string Fingerprint)
    : IQuery<Run?>;

internal sealed class FindPriorRunHandler(
    GetRunReader getRunReader,
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<FindPriorRunQuery, Run?>
{
    /// <inheritdoc />
    public Result<Run?> Handle(FindPriorRunQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
        {
            (string Run, string Fingerprint) prior =
                executionTables.Runs.Prior(message.Owner, message.Key)
                    .Select(r => (Run: r.Id, Fingerprint: r.Fingerprint)).SingleOrDefault();
            if (prior.Run == null)
                return Result<Run?>.Success(null);
            if (prior.Fingerprint != message.Fingerprint)
                throw new ApiError(409, "idempotency_conflict");
            return Result<Run?>.Success(
                getRunReader.Read(new GetRunQuery(message.Owner, prior.Run)));
        }
    }
}
