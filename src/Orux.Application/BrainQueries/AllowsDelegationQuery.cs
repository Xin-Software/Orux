using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.BrainQueries;

internal sealed record AllowsDelegationQuery(string Run)
    : IQuery<bool>;

internal sealed class AllowsDelegationHandler(
    ILedgerReader ledgerReader,
    WorkflowCalls Calls)
    : ISyncQueryHandler<AllowsDelegationQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(AllowsDelegationQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(
                Calls.FindInitiator(run) is not { } source || IsOperatorEvent(source.EventId));
    }
}
