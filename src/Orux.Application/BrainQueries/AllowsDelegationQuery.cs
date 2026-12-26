using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.BrainQueries;

internal sealed record AllowsDelegationQuery(string Run)
    : IQuery<bool>;

internal sealed class AllowsDelegationHandler(
    LedgerStorage writer,
    WorkflowCalls Calls)
    : IQueryHandler<AllowsDelegationQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(AllowsDelegationQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<bool>.Success(
                Calls.FindInitiator(run) is not { } source || IsOperatorEvent(source.EventId));
    }
}
