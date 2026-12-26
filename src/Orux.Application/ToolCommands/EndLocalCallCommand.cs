using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.ToolCommands;

internal sealed record EndLocalCallCommand(
    string Run,
    string Call,
    bool Completed,
    object? Evidence)
    : ICommand<int>;

internal sealed class EndLocalCallHandler(
    EvidencePolicy evidencePolicy,
    Catalog Catalog,
    DispatchTables dispatchTables,
    LedgerStorage writer)
    : ICommandHandler<EndLocalCallCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(EndLocalCallCommand message, CancellationToken cancellation)
    {
        JsonElement? original = evidencePolicy.Capture && message.Evidence != null
        ? JsonSerializer.SerializeToElement(message.Evidence, JsonSerializerOptions.Web)
        : (JsonElement?)null;
        CapturedEvidence captured = EvidenceCapture.Capture(
            evidencePolicy.Capture,
            Catalog.Secrets,
            original);
        dispatchTables.LocalCalls.UpdateEndLocalCall(
            message.Run,
            message.Call,
            message.Completed,
            Now(),
            captured.Body,
            captured.Availability);
        writer.Changed(message.Run);
        return Result<int>.Success(0);
    }
}
