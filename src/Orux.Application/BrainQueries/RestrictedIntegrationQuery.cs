using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.BrainQueries;

internal sealed record RestrictedIntegrationQuery(string Run)
    : IQuery<bool>;

internal sealed class RestrictedIntegrationHandler(
    IWorkflowCallsProjection Calls)
    : ISyncQueryHandler<RestrictedIntegrationQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(RestrictedIntegrationQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(
            Calls.FindInitiator(run) is { } source && EventGrant(source.EventId) != null);
    }
}
