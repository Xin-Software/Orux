using static Orux.Application.Ledger.DiscoveryCycle;

namespace Orux.Application.DiscoveryCommands;

internal sealed record FailDiscoveryCommand(string EventId, string Reason)
    : ICommand<int>;

internal sealed class FailDiscoveryHandler(DiscoveryTables discoveryTables)
    : ICommandHandler<FailDiscoveryCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(FailDiscoveryCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(discoveryTables.DiscoveryItems.UpdateFailDiscovery(
            DiscoveryItem(message.EventId),
            message.Reason));
    }
}
