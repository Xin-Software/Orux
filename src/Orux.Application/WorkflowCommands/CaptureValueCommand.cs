using System.Text.Json;
using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record CaptureValueCommand(
    string Visit,
    string Direction,
    string Port,
    string Value,
    string ResultCase)
    : ICommand<int>;

internal sealed class CaptureValueHandler(
    IExecutionStore executionStore,
    IExecutionChanges changes,
    EvidencePolicy evidencePolicy,
    Catalog Catalog,
    BlockMutations blockMutations)
    : ISyncCommandHandler<CaptureValueCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(CaptureValueCommand message, CancellationToken cancellation)
    {
        if (executionStore.GetRunByVisit(message.Visit) is string run)
            changes.Changed(run);
        CapturedEvidence evidence = EvidenceCapture.Capture(
            evidencePolicy.Capture,
            Catalog.Secrets,
            JsonSerializer.Deserialize<JsonElement>(
                message.Value));
        return Result<int>.Success(blockMutations.WriteEvidence(
            message.Visit,
            message.Direction,
            message.Port,
            evidence,
            message.ResultCase));
    }
}
