using System.Text.Json;

namespace Orux.Application.DiscoveryCommands;

internal sealed record AvailableSessionCommand(BrainRevision Current)
    : ICommand<BrainRevision>;

internal sealed class AvailableSessionHandler(
    IDiscoveryStore discoveryStore,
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
        discoveryStore.UpdateAvailableSession(
            JsonSerializer.Serialize(next));
        return Result<BrainRevision>.Success(next);
    }
}
