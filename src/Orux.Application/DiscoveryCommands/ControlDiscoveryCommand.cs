using Orux.Core;

namespace Orux.Application.DiscoveryCommands;

internal sealed record ControlDiscoveryCommand(
    string Action,
    string? Id,
    long Hourly)
    : ICommand<int>;

internal sealed class ControlDiscoveryHandler(
    DiscoveryTables discoveryTables,
    LedgerStorage writer,
    LedgerRunLifecycle Runs,
    DiscoveryCycle ledger)
    : ICommandHandler<ControlDiscoveryCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ControlDiscoveryCommand message, CancellationToken cancellation)
    {
        string action = message.Action;
        string? id = message.Id;
        if (ledger.DiscoveryRevision() == null)
            throw new ApiError(409, "discovery_not_installed");
        if (action == "discard" && id != null)
            ledger.ReleaseDiscovery(id);
        int changed = action switch
        {
            "discard" => discoveryTables.DiscoveryItems.UpdateControlDiscoveryState(id),
            "retry" => discoveryTables.DiscoveryItems.UpdateControlDiscovery(id),
            _ => ledger.ConfigureDiscovery(action, message.Hourly),
        };
        if (changed == 0)
            throw new ApiError(409, "discovery_conflict");
        writer.AfterCommit(Runs.Wake);
        return Result<int>.Success(changed);
    }
}
