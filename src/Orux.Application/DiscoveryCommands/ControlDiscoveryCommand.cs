using Orux.Core;

namespace Orux.Application.DiscoveryCommands;

internal sealed record ControlDiscoveryCommand(
    string Action,
    string? Id,
    long Hourly)
    : ICommand<int>;

internal sealed class ControlDiscoveryHandler(
    IDiscoveryStore discoveryStore,
    ICommitActions commit,
    RunSignals runSignals,
    DiscoveryAssignments assignments)
    : ISyncCommandHandler<ControlDiscoveryCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ControlDiscoveryCommand message, CancellationToken cancellation)
    {
        string action = message.Action;
        string? id = message.Id;
        if (discoveryStore.LoadPolicy() is not { } policy)
            throw new ApiError(409, "discovery_not_installed");
        if (action == "discard" && id != null)
            assignments.ReleaseDiscovery(id);
        bool changed;
        if (action is "discard" or "retry")
        {
            DiscoveryWork? current = id == null ? null : discoveryStore.Load(id);
            DiscoveryWork? next = action == "discard"
                ? current?.Discard() : current?.Retry(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            changed = current != null && next != null && discoveryStore.Save(current, next);
        }
        else
        {
            changed = discoveryStore.ChangePolicy(
                policy.Change(action, message.Hourly)
                    ?? throw new ApiError(422, "invalid_discovery_action"));
        }
        if (!changed)
            throw new ApiError(409, "discovery_conflict");
        commit.AfterCommit(runSignals.Wake);
        return Result<int>.Success(1);
    }
}
