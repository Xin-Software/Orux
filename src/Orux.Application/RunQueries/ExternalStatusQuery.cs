using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record ExternalStatusQuery(string Owner, string Run)
    : IQuery<object>;

internal sealed class ExternalStatusHandler(
    DispatchTables dispatchTables,
    LedgerStorage writer,
    EventIngressStore ledger)
    : IQueryHandler<ExternalStatusQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ExternalStatusQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return Result<object>.Success(
                dispatchTables.External.ExternalStatus(message.Run).Select(r => (object)new
                {
                    externalId = r.Remote,
                    contractRevision = r.Revision,
                    polls = r.Polls,
                    humanOnlyCheckpoint = r.Checkpoint,
                    historyComplete = false
                }).SingleOrDefault() ?? throw new ApiError(404, "unknown_external_operation"));
        }
    }
}
