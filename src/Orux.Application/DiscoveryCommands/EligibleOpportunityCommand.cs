namespace Orux.Application.DiscoveryCommands;

internal sealed record EligibleOpportunityCommand(string Id)
    : ICommand<int>;

internal sealed class EligibleOpportunityHandler(
    IDiscoveryStore discoveryStore)
    : ICommandHandler<EligibleOpportunityCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(EligibleOpportunityCommand message, CancellationToken cancellation)
    {
        string id = message.Id;
        return Result<int>.Success(discoveryStore.UpdateEligibleOpportunity(id));
    }
}
