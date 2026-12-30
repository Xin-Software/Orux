using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Brain.Queries;

internal sealed record AllowsDelegationQuery(string Run)
    : IQuery<bool>;

internal sealed class AllowsDelegationHandler(
    WorkflowPolicyReader Calls)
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
