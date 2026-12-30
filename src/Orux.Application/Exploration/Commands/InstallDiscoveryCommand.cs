namespace Orux.Application.Exploration.Commands;

internal sealed record InstallDiscoveryCommand(
    string Workflow,
    string Version,
    long Hourly,
    string? Intake)
    : ICommand<int>;

internal sealed class InstallDiscoveryHandler(DiscoveryConfiguration ledger)
    : ISyncCommandHandler<InstallDiscoveryCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(InstallDiscoveryCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(ledger.SaveDiscovery(
            message.Workflow,
            message.Version,
            message.Hourly,
            message.Intake,
            paused: true));
    }
}
