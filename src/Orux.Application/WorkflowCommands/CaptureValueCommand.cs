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
    ExecutionTables executionTables,
    LedgerStorage writer,
    EvidencePolicy evidencePolicy,
    Catalog Catalog,
    LedgerBlockState ledger)
    : ICommandHandler<CaptureValueCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(CaptureValueCommand message, CancellationToken cancellation)
    {
        if (executionTables.ActivityOccurrences.GetRunByVisit(message.Visit) is string run)
            writer.Changed(run);
        CapturedEvidence evidence = EvidenceCapture.Capture(
            evidencePolicy.Capture,
            Catalog.Secrets,
            JsonSerializer.Deserialize<JsonElement>(
                message.Value));
        return Result<int>.Success(ledger.WriteEvidence(
            message.Visit,
            message.Direction,
            message.Port,
            evidence,
            message.ResultCase));
    }
}
