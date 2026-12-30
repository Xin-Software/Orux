using static Orux.Application.Exploration.DiscoveryEvents;

namespace Orux.Application.Exploration.Commands;

internal sealed record FailDiscoveryCommand(string EventId, string Reason)
    : ICommand<int>;

internal sealed class FailDiscoveryHandler(IDiscoveryStore discoveryStore)
    : ISyncCommandHandler<FailDiscoveryCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(FailDiscoveryCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(discoveryStore.Fail(
            DiscoveryItem(message.EventId),
            message.Reason));
    }
}
