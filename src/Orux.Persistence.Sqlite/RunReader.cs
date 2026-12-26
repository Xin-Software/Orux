using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed class FindPriorRunHandler(
    SqliteWriteContext writer)
    : QueryHandler<FindPriorRunQuery, Run?>
{
    /// <inheritdoc />
    protected override Run? Execute(FindPriorRunQuery message)
    {
        lock (writer.Sync)
        {
            (string Run, string Fingerprint) prior =
                writer.Execution.Runs.Prior(message.Owner, message.Key)
                    .Select(r => (Run: r.Id, Fingerprint: r.Fingerprint)).SingleOrDefault();
            if (prior.Run == null)
                return null;
            if (prior.Fingerprint != message.Fingerprint)
                throw new ApiError(409, "idempotency_conflict");
            return writer.Queries.Get<GetRunQuery, Run>(
                new GetRunQuery(message.Owner, prior.Run)).Value;
        }
    }
}

internal sealed class GetRunHandler(
    SqliteWriteContext writer,
    SessionCheckouts checkouts)
    : QueryHandler<GetRunQuery, Run>
{
    /// <inheritdoc />
    protected override Run Execute(GetRunQuery message)
    {
        string id = message.Id;
        lock (writer.Sync)
        {
            Run run =
                writer.Execution.Runs.Get(id, message.Owner)
                    .Select(ReadRun).SingleOrDefault() ?? throw new ApiError(404, "unknown_run");
            return run with
            {
                Checkout = checkouts.Status(id),
                Reason = writer.Execution.Runs.CompletionReason(id, run.State),
            };
        }
    }
}

internal sealed record FindPriorRunQuery(
    string Owner,
    string Key,
    string Fingerprint)
    : IQuery<Run?>;

internal sealed record GetRunQuery(string Owner, string Id)
    : IQuery<Run>;
