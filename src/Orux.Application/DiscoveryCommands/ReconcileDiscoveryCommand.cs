using Orux.Core;

namespace Orux.Application.DiscoveryCommands;

internal sealed record ReconcileDiscoveryCommand(
    Run Run,
    string State,
    string? Detail,
    long? Wake,
    string? Reference,
    BrainDisposition? Verdict)
    : ICommand<int>;

internal sealed class ReconcileDiscoveryHandler(
    ExperimentReviews experiments,
    DiscoveryCycle ledger)
    : ISyncCommandHandler<ReconcileDiscoveryCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ReconcileDiscoveryCommand message, CancellationToken cancellation)
    {
        int changed = ledger.CompleteDiscovery(
            message.Run.RunId,
            message.State,
            message.Detail,
            message.Wake);
        experiments.CloseExperiment(message.Reference, message.State, message.Verdict);
        return Result<int>.Success(changed);
    }
}
