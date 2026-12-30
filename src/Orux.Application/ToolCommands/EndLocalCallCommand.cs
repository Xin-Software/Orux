using System.Text.Json;
using Orux.Core;
using static Orux.Application.RunManagement.RunDispatch;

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
    IDispatchStore dispatchStore,
    IExecutionChanges changes)
    : ISyncCommandHandler<EndLocalCallCommand, int>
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
        dispatchStore.EndLocalCall(
            message.Run,
            message.Call,
            message.Completed,
            Now(),
            captured.Body,
            captured.Availability);
        changes.Changed(message.Run);
        return Result<int>.Success(0);
    }
}
