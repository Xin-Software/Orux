using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record ExternalStatusQuery(string Owner, string Run)
    : IQuery<object>;

internal sealed class ExternalStatusHandler(
    IDispatchReader dispatchReader,
    ILedgerReader ledgerReader,
    EventIngressStore ledger)
    : ISyncQueryHandler<ExternalStatusQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ExternalStatusQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return Result<object>.Success(
                dispatchReader.ExternalStatus(message.Run).Select(r => (object)new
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
