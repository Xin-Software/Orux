namespace Orux.Application.DiscoveryCommands;

internal sealed record EligibleOpportunityCommand(string Id)
    : ICommand<int>;

internal sealed class EligibleOpportunityHandler(
    DiscoveryTables discoveryTables)
    : ICommandHandler<EligibleOpportunityCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(EligibleOpportunityCommand message, CancellationToken cancellation)
    {
        string id = message.Id;
        return Result<int>.Success(discoveryTables.DiscoveryItems.UpdateEligibleOpportunity(id));
    }
}
