using System.Text.Json;
using Orux.Core;

namespace Orux.Application.DiscoveryCommands;

internal sealed record AvailableSessionCommand(BrainRevision Current)
    : ICommand<BrainRevision>;

internal sealed class AvailableSessionHandler(
    DiscoveryTables discoveryTables,
    DiscoveryCycle ledger)
    : ICommandHandler<AvailableSessionCommand, BrainRevision>
{
    /// <inheritdoc />
    public Result<BrainRevision> Handle(
        AvailableSessionCommand message,
        CancellationToken cancellation)
    {
        BrainRevision current = message.Current;
        BrainRevision next =
            ledger.Configuration.PinBrain(current.Workflow, current.Version, "none");
        discoveryTables.DiscoveryConfig.UpdateAvailableSession(
            JsonSerializer.Serialize(next));
        return Result<BrainRevision>.Success(next);
    }
}
