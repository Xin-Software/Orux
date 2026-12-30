using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record RecordModelResponseCommand(
    string Run,
    string Attempt,
    IReadOnlyList<PromptPart> Response)
    : ICommand<int>;

internal sealed class RecordModelResponseHandler(
    IUsageStore usageStore,
    IExecutionChanges changes,
    ModelEvidenceCapture ledger)
    : ISyncCommandHandler<RecordModelResponseCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RecordModelResponseCommand message, CancellationToken cancellation)
    {
        string attempt = message.Attempt;
        if (!usageStore.HasModelEvidence(message.Run, attempt))
            throw new InvalidOperationException("unknown_attempt");
        ledger.CaptureModelEvidence(attempt, "response", message.Response);
        ledger.RecordProposals(attempt, message.Response);
        changes.Changed(message.Run);
        return Result<int>.Success(0);
    }
}
