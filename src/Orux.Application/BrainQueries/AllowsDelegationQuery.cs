using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.BrainQueries;

internal sealed record AllowsDelegationQuery(string Run)
    : IQuery<bool>;

internal sealed class AllowsDelegationHandler(
    IWorkflowCallsProjection Calls)
    : ISyncQueryHandler<AllowsDelegationQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(AllowsDelegationQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(
            Calls.FindInitiator(run) is not { } source || IsOperatorEvent(source.EventId));
    }
}
