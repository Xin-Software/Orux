using System.Text.Json;

namespace Orux.Application.Exploration.Commands;

internal sealed record AvailableSessionCommand(BrainRevision Current)
    : ICommand<BrainRevision>;

internal sealed class AvailableSessionHandler(
    BrainConfiguration configuration,
    IDiscoveryStore discoveryStore)
    : ISyncCommandHandler<AvailableSessionCommand, BrainRevision>
{
    /// <inheritdoc />
    public Result<BrainRevision> Handle(
        AvailableSessionCommand message,
        CancellationToken cancellation)
    {
        BrainRevision current = message.Current;
        BrainRevision next =
            configuration.PinBrain(current.Workflow, current.Version, "none");
        discoveryStore.PinRevision(
            JsonSerializer.Serialize(next));
        return Result<BrainRevision>.Success(next);
    }
}
