using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.RunQueries;

internal sealed record GetRunQuery(string Owner, string Id)
    : IQuery<Run>;

internal sealed class GetRunHandler(GetRunReader reader) : IQueryHandler<GetRunQuery, Run>
{
    /// <inheritdoc />
    public Result<Run> Handle(GetRunQuery query, CancellationToken cancellation) =>
        Result<Run>.Success(reader.Read(query));
}

internal sealed class GetRunReader(
    ExecutionTables executionTables,
    LedgerStorage writer,
    SessionCheckouts checkouts)
{
    internal Run Read(GetRunQuery message)
    {
        string id = message.Id;
        lock (writer.Sync)
        {
            Run run =
                executionTables.Runs.Get(id, message.Owner)
                    .Select(ReadRun).SingleOrDefault() ?? throw new ApiError(404, "unknown_run");
            return run with
            {
                Checkout = checkouts.Status(id),
                Reason = executionTables.Runs.CompletionReason(id, run.State),
            };
        }
    }
}
